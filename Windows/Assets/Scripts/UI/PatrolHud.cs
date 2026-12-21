using System.Collections.Generic;
using System.Text;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// La interfaz de la patrulla: el aviso de la central (T), la radio con subtítulos, la indicación del GPS (G), el mapa (M),
    /// los objetivos (Tab), la salud y lo que lleva el agente en la mano, el informe al decir «Código 4» y la pantalla de
    /// «Agente caído». Todo se lee del <see cref="CaseDirector"/>; no decide nada.
    /// </summary>
    public sealed class PatrolHud : MonoBehaviour
    {
        private const float FeedSeconds = 14f;
        private const float FeedWidth = 700f;
        private const float ReportSeconds = 40f;
        private const string AccentHex = "#FBC22E";
        private const string RadioHex = "#7FD1FF";

        private readonly List<(string text, float until)> _feed = new();
        private readonly List<Vector3> _routePoints = new();
        private CaseDirector _director;
        private PlayerController _player;
        private AgentCombat _combat;
        private Canvas _canvas;
        private GameObject _radioPanel, _noticePanel, _gpsPanel, _mapPanel, _objectivesPanel, _reportPanel, _downPanel, _statusPanel;
        private Text _radioText, _noticeText, _gpsText, _objectivesTitle, _objectivesBody, _reportHead, _reportBody, _healthText, _heldText;
        private Image _noticeBack, _healthFill;
        private MapGraphic _map;
        private RectTransform _mapLabels;
        private InputAction _mapFoot, _mapCar, _objFoot, _objCar;
        private float _reportUntil;
        private bool _built;
        private GameObject _eventSystem;

        public bool MapOpen => _mapPanel != null && _mapPanel.activeSelf;
        public bool ObjectivesOpen => _objectivesPanel != null && _objectivesPanel.activeSelf;
        public bool ReportOpen => _reportPanel != null && _reportPanel.activeSelf;
        public bool DownOpen => _downPanel != null && _downPanel.activeSelf;
        public bool NoticeVisible => _noticePanel != null && _noticePanel.activeSelf;
        public bool GpsVisible => _gpsPanel != null && _gpsPanel.activeSelf;
        public bool RadioVisible => _radioPanel != null && _radioPanel.activeSelf;
        public string NoticeText => NoticeVisible ? _noticeText.text : string.Empty;
        public string GpsLine => GpsVisible ? _gpsText.text : string.Empty;
        public string RadioFeed => RadioVisible ? _radioText.text : string.Empty;
        public string ObjectivesText => ObjectivesOpen ? _objectivesBody.text : string.Empty;
        public string ReportHeadline => ReportOpen ? _reportHead.text : string.Empty;
        public string ReportText => ReportOpen ? _reportBody.text : string.Empty;
        public string HealthLine => _healthText != null ? _healthText.text : string.Empty;
        public string HeldLine => _heldText != null ? _heldText.text : string.Empty;
        public MapGraphic Map => _map;
        public string MapLabelsText { get; private set; } = string.Empty;

        private void Start()
        {
            _director = CaseDirector.Current;
            if (_director == null) return;
            _player = FindAnyObjectByType<PlayerController>();
            if (_player != null) _combat = _player.GetComponent<AgentCombat>();

            var foot = LocalControls.Map(ControlNames.Maps.OnFoot);
            var car = LocalControls.Map(ControlNames.Maps.Vehicle);
            _mapFoot = foot.FindAction(ControlNames.OnFoot.Map, true);
            _mapCar = car.FindAction(ControlNames.Vehicle.Map, true);
            _objFoot = foot.FindAction(ControlNames.OnFoot.Objectives, true);
            _objCar = car.FindAction(ControlNames.Vehicle.Objectives, true);

            Build();
            _director.RadioSpoke += OnRadio;
            _director.Subtitle += OnSubtitle;
            _director.CaseClosed += OnCaseClosed;
            _director.AgentFell += OnAgentFell;
            _built = true;
        }

        private void OnDestroy()
        {
            if (_director == null) return;
            _director.RadioSpoke -= OnRadio;
            _director.Subtitle -= OnSubtitle;
            _director.CaseClosed -= OnCaseClosed;
            _director.AgentFell -= OnAgentFell;
        }

        private void Update()
        {
            if (!_built) return;
            var context = LocalControls.Context;
            if (context == InputContext.OnFoot || context == InputContext.Vehicle)
            {
                if (_mapFoot.WasPressedThisFrame() || _mapCar.WasPressedThisFrame()) ToggleMap();
                if (_objFoot.WasPressedThisFrame() || _objCar.WasPressedThisFrame()) ToggleObjectives();
            }

            RefreshNotice();
            RefreshGps();
            RefreshFeed();
            RefreshStatus();
            if (MapOpen) RefreshMap();
            if (ObjectivesOpen) RefreshObjectives();
            if (ReportOpen && Time.unscaledTime >= _reportUntil) _reportPanel.SetActive(false);
        }

        // ── Paneles de la derecha: mapa y objetivos (uno u otro) ──

        public void ToggleMap() => SetMap(!MapOpen);

        public void SetMap(bool open)
        {
            if (open) _objectivesPanel.SetActive(false);
            _mapPanel.SetActive(open);
            if (open) RefreshMap();
        }

        public void ToggleObjectives() => SetObjectives(!ObjectivesOpen);

        public void SetObjectives(bool open)
        {
            if (open)
            {
                _mapPanel.SetActive(false);
                _reportPanel.SetActive(false);
            }
            _objectivesPanel.SetActive(open);
            if (open) RefreshObjectives();
        }

        // ── Construcción ──

        private void Build()
        {
            _canvas = UiKit.CreateCanvas("HUD_Patrulla", 11, transform);
            _canvas.GetComponent<GraphicRaycaster>().enabled = false;
            var root = _canvas.transform;

            // Aviso de la central y GPS: debajo del bloque de arriba a la izquierda.
            _noticePanel = Banner("Aviso", root, 980, 64, -210, out _noticeText, out _noticeBack);
            _gpsPanel = Banner("Gps", root, 980, 64, -284, out _gpsText, out _);
            _noticePanel.SetActive(false);
            _gpsPanel.SetActive(false);

            // Radio y subtítulos: arriba a la izquierda, debajo del GPS. Abajo quedan libres el cartel de la acción (E), los avisos del
            // vehículo y el velocímetro. El alto del cuadro sigue al texto.
            var radio = UiKit.Fill("Radio", root, new Color(0.03f, 0.05f, 0.09f, 0.72f));
            radio.raycastTarget = false;
            radio.rectTransform.anchorMin = radio.rectTransform.anchorMax = new Vector2(0, 1);
            radio.rectTransform.pivot = new Vector2(0, 1);
            radio.rectTransform.sizeDelta = new Vector2(FeedWidth, 120);
            radio.rectTransform.anchoredPosition = new Vector2(24, -362);
            _radioPanel = radio.gameObject;
            _radioText = UiKit.Label("Texto", radio.transform, string.Empty, 23, UiKit.Text, TextAnchor.UpperLeft, wrap: true);
            UiKit.Stretch(_radioText.rectTransform);
            _radioText.rectTransform.offsetMin = new Vector2(14, 10);
            _radioText.rectTransform.offsetMax = new Vector2(-14, -10);
            _radioText.supportRichText = true;
            Destroy(_radioText.GetComponent<LayoutElement>());
            _radioPanel.SetActive(false);

            // Salud y lo que lleva en la mano: abajo a la derecha, sobre el velocímetro.
            var status = UiKit.Fill("Estado", root, new Color(0.03f, 0.05f, 0.09f, 0.72f));
            status.raycastTarget = false;
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(1, 0);
            status.rectTransform.pivot = new Vector2(1, 0);
            status.rectTransform.sizeDelta = new Vector2(420, 96);
            status.rectTransform.anchoredPosition = new Vector2(-24, 170);
            _statusPanel = status.gameObject;
            _healthText = UiKit.Label("Salud", status.transform, "Salud 100", 24, UiKit.Text, TextAnchor.UpperLeft, FontStyle.Bold, wrap: false);
            Place(_healthText.rectTransform, 16, -8, 388, 32);
            Destroy(_healthText.GetComponent<LayoutElement>());
            var barBack = UiKit.Fill("BarraFondo", status.transform, new Color(0.15f, 0.18f, 0.24f, 1f));
            barBack.raycastTarget = false;
            Place(barBack.rectTransform, 16, -44, 388, 12);
            _healthFill = UiKit.Fill("Barra", barBack.transform, new Color(0.35f, 0.82f, 0.45f, 1f));
            _healthFill.raycastTarget = false;
            _healthFill.type = Image.Type.Simple;
            _heldText = UiKit.Label("Mano", status.transform, "Manos libres", 24, UiKit.Muted, TextAnchor.UpperLeft, wrap: false);
            Place(_heldText.rectTransform, 16, -60, 388, 32);
            Destroy(_heldText.GetComponent<LayoutElement>());

            BuildMap(root);
            BuildObjectives(root);
            BuildReport(root);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static GameObject Banner(string name, Transform parent, float width, float height, float top, out Text text, out Image back)
        {
            back = UiKit.Fill(name, parent, new Color(0.03f, 0.05f, 0.09f, 0.78f));
            back.raycastTarget = false;
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0, 1);
            back.rectTransform.pivot = new Vector2(0, 1);
            back.rectTransform.sizeDelta = new Vector2(width, height);
            back.rectTransform.anchoredPosition = new Vector2(24, top);
            text = UiKit.Label("Texto", back.transform, string.Empty, 25, UiKit.Text, TextAnchor.MiddleLeft, wrap: false);
            text.supportRichText = true;
            UiKit.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(18, 0);
            text.rectTransform.offsetMax = new Vector2(-18, 0);
            Destroy(text.GetComponent<LayoutElement>());
            return back.gameObject;
        }

        private GameObject RightPanel(string name, Transform parent, float width, float height, float top, out Text title)
        {
            var panel = UiKit.Fill(name, parent, new Color(0.04f, 0.07f, 0.12f, 0.92f));
            panel.raycastTarget = false;
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(1, 1);
            panel.rectTransform.pivot = new Vector2(1, 1);
            panel.rectTransform.sizeDelta = new Vector2(width, height);
            panel.rectTransform.anchoredPosition = new Vector2(-24, top);
            title = UiKit.Label("Titulo", panel.transform, string.Empty, 28, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold, wrap: false);
            Place(title.rectTransform, 18, -10, width - 36, 40);
            Destroy(title.GetComponent<LayoutElement>());
            return panel.gameObject;
        }

        private void BuildMap(Transform root)
        {
            _mapPanel = RightPanel("Mapa", root, 880, 650, -170, out var title);
            title.text = "Mapa de Puerto Sur";
            var hint = UiKit.Label("Cierre", _mapPanel.transform, "M: cerrar", 22, UiKit.Muted, TextAnchor.UpperRight, wrap: false);
            Place(hint.rectTransform, 460, -14, 400, 32);
            Destroy(hint.GetComponent<LayoutElement>());

            var area = UiKit.Fill("Plano", _mapPanel.transform, new Color(0.08f, 0.11f, 0.15f, 1f));
            area.raycastTarget = false;
            area.rectTransform.anchorMin = area.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            area.rectTransform.pivot = new Vector2(0.5f, 0f);
            area.rectTransform.sizeDelta = new Vector2(844, 564);
            area.rectTransform.anchoredPosition = new Vector2(0, 16);

            var graphicObject = UiKit.Rect("Calles", area.transform);
            UiKit.Stretch(graphicObject);
            graphicObject.pivot = new Vector2(0.5f, 0.5f);
            _map = graphicObject.gameObject.AddComponent<MapGraphic>();
            _map.raycastTarget = false;
            _mapLabels = UiKit.Rect("Rotulos", area.transform);
            UiKit.Stretch(_mapLabels);

            var roads = WaypointNetwork.Roads;
            if (roads != null)
            {
                _map.SetWorld(roads.Bounds(20f));
                var streetTaken = new HashSet<string>();
                var labels = new StringBuilder();
                for (var i = 0; i < roads.EdgeCount; i++)
                {
                    var (from, to, street, width) = roads.Edge(i);
                    var a = roads.Graph.Position(from);
                    var b = roads.Graph.Position(to);
                    _map.AddRoad(a, b, width, new Color(0.30f, 0.34f, 0.42f, 1f));
                    if (string.IsNullOrEmpty(street) || street == "el garaje" || !streetTaken.Add(street)) continue;
                    var along = (b - a).normalized;
                    var horizontal = Mathf.Abs(along.x) > Mathf.Abs(along.z);
                    var offset = horizontal ? new Vector2(0f, -22f) : new Vector2(54f, 0f);
                    // Las calles que cruzan la avenida se rotulan lejos de ella, donde no se pisan con los lugares.
                    MapLabel(street, horizontal ? (a + b) / 2f : Vector3.Lerp(a, b, 0.62f), offset, 20, UiKit.Muted);
                    labels.Append(street).Append(';');
                }
                foreach (var marker in roads.Markers)
                {
                    _map.AddMark(marker.position, 9f, marker.open ? UiKit.Accent : new Color(0.45f, 0.5f, 0.58f, 1f));
                    // Los lugares cerrados van en gris (la leyenda dice «Próximamente»). «La Parada» queda pegada a «La Esquina»: se rotula
                    // debajo de su marca para que no se encimen.
                    MapLabel(marker.name, marker.position, new Vector2(0f, marker.name == "La Parada" ? -26f : 22f), 21, marker.open ? UiKit.Text : UiKit.Muted);
                    labels.Append(marker.name).Append(';');
                }
                var legend = UiKit.Label("Leyenda", _mapLabels, "Amarillo: disponible   ·   Gris: Próximamente", 20, UiKit.Muted, TextAnchor.UpperLeft, wrap: false);
                Destroy(legend.GetComponent<LayoutElement>());
                legend.rectTransform.anchorMin = legend.rectTransform.anchorMax = new Vector2(0f, 1f);
                legend.rectTransform.pivot = new Vector2(0f, 1f);
                legend.rectTransform.sizeDelta = new Vector2(600, 30);
                legend.rectTransform.anchoredPosition = new Vector2(14, -10);
                MapLabelsText = labels.ToString();
            }
            _mapPanel.SetActive(false);
        }

        private void MapLabel(string text, Vector3 world, Vector2 offset, int size, Color color)
        {
            var label = UiKit.Label($"Rotulo_{text}", _mapLabels, text, size, color, TextAnchor.MiddleCenter, FontStyle.Bold, wrap: false);
            Destroy(label.GetComponent<LayoutElement>());
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(320, 30);
            rect.anchoredPosition = _map.ToLocal(world) + offset;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private void BuildObjectives(Transform root)
        {
            _objectivesPanel = RightPanel("Objetivos", root, 640, 520, -170, out _objectivesTitle);
            _objectivesTitle.text = "Objetivos";
            _objectivesBody = UiKit.Label("Cuerpo", _objectivesPanel.transform, string.Empty, 26, UiKit.Text, TextAnchor.UpperLeft, wrap: true);
            _objectivesBody.supportRichText = true;
            _objectivesBody.lineSpacing = 1.15f;
            Place(_objectivesBody.rectTransform, 18, -60, 604, 440);
            Destroy(_objectivesBody.GetComponent<LayoutElement>());
            _objectivesPanel.SetActive(false);
        }

        private void BuildReport(Transform root)
        {
            var back = UiKit.Fill("Informe", root, new Color(0.03f, 0.05f, 0.09f, 0.98f));
            back.raycastTarget = false;
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            back.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            back.rectTransform.sizeDelta = new Vector2(1000, 700);
            back.rectTransform.anchoredPosition = Vector2.zero;
            _reportPanel = back.gameObject;
            _reportHead = UiKit.Label("Titulo", back.transform, string.Empty, 40, UiKit.Accent, TextAnchor.UpperCenter, FontStyle.Bold, wrap: false);
            Place(_reportHead.rectTransform, 24, -20, 952, 60);
            Destroy(_reportHead.GetComponent<LayoutElement>());
            _reportBody = UiKit.Label("Cuerpo", back.transform, string.Empty, 26, UiKit.Text, TextAnchor.UpperLeft, wrap: true);
            _reportBody.supportRichText = true;
            _reportBody.lineSpacing = 1.15f;
            Place(_reportBody.rectTransform, 40, -90, 920, 540);
            Destroy(_reportBody.GetComponent<LayoutElement>());
            var foot = UiKit.Label("Pie", back.transform, "Seguí patrullando. Tab: ver los objetivos de nuevo. Volvé a la comisaría para cerrar el turno.", 22, UiKit.Muted, TextAnchor.LowerCenter, wrap: false);
            foot.rectTransform.anchorMin = new Vector2(0, 0);
            foot.rectTransform.anchorMax = new Vector2(1, 0);
            foot.rectTransform.pivot = new Vector2(0.5f, 0);
            foot.rectTransform.sizeDelta = new Vector2(0, 36);
            foot.rectTransform.anchoredPosition = new Vector2(0, 14);
            Destroy(foot.GetComponent<LayoutElement>());
            _reportPanel.SetActive(false);
        }

        // ── Actualización ──

        private void RefreshNotice()
        {
            var dispatch = _director.Dispatch;
            var key = _director.RadioKeyLabel;
            string text = null;
            if (dispatch.Phase == DispatchPhase.NoticePending)
            {
                var seconds = Mathf.CeilToInt(dispatch.NoticeSecondsLeft);
                text = $"<color={RadioHex}><b>Aviso de la central</b></color>   ·   <color={AccentHex}><b>{key}</b></color>: aceptarlo   ({seconds} s)";
                if (_noticeBack != null) _noticeBack.color = new Color(0.05f + 0.07f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f), 0.09f, 0.16f, 0.88f);
            }
            else if (dispatch.Phase == DispatchPhase.Patrolling && dispatch.NoticePassed)
            {
                text = $"Dejaste pasar el aviso   ·   <color={AccentHex}><b>{key}</b></color>: pedirlo de nuevo por radio";
                if (_noticeBack != null) _noticeBack.color = new Color(0.03f, 0.05f, 0.09f, 0.78f);
            }
            else if (dispatch.Phase == DispatchPhase.CaseControlled)
            {
                text = $"Situación controlada   ·   <color={AccentHex}><b>{key}</b></color>: «Código 4» por radio";
                if (_noticeBack != null) _noticeBack.color = new Color(0.05f, 0.18f, 0.10f, 0.88f);
            }

            var show = !string.IsNullOrEmpty(text);
            if (_noticePanel.activeSelf != show) _noticePanel.SetActive(show);
            if (show) _noticeText.text = text;
        }

        private void RefreshGps()
        {
            var gps = _director.Gps;
            var show = gps != null && gps.HasDestination;
            if (_gpsPanel.activeSelf != show) _gpsPanel.SetActive(show);
            if (!show) return;

            if (!gps.Enabled)
            {
                _gpsText.text = $"GPS apagado   ·   <color={AccentHex}><b>{GpsKey()}</b></color>: encenderlo   ·   destino: {gps.DestinationName}";
                return;
            }

            var guidance = _director.Guidance;
            var line = $"<color={RadioHex}><b>GPS</b></color>   {guidance.Text}";
            if (guidance.Status == GpsStatus.Following)
                line += $"   <color=#A9B4C6>{Distance(guidance.DistanceRemaining)}  ·  {Minutes(guidance.EtaSeconds)}</color>";
            _gpsText.text = line;
        }

        private string GpsKey()
        {
            var action = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Gps, false);
            return action != null ? ControlLabels.Keys(action) : "G";
        }

        private static string Distance(float meters) =>
            meters >= 1000f ? $"{meters / 1000f:0.0} km" : $"{Mathf.Max(10, Mathf.RoundToInt(meters / 10f) * 10)} m";

        private static string Minutes(float seconds)
        {
            var minutes = Mathf.CeilToInt(seconds / 60f);
            return minutes <= 1 ? "menos de 1 min" : $"{minutes} min";
        }

        private void OnRadio(RadioLine line)
        {
            var color = line.Speaker == RadioSpeaker.Central ? RadioHex : AccentHex;
            var who = line.Speaker == RadioSpeaker.Central ? "Central" : "Unidad Cuatro";
            Push($"<color={color}><b>{who}:</b></color> {line.Text}");
        }

        private void OnSubtitle(string speaker, string text) => Push($"<b>{speaker}:</b> {text}");

        private void Push(string line)
        {
            _feed.Add((line, Time.unscaledTime + FeedSeconds));
            while (_feed.Count > 5) _feed.RemoveAt(0);
        }

        private void RefreshFeed()
        {
            _feed.RemoveAll(entry => Time.unscaledTime >= entry.until);
            var show = _feed.Count > 0 && !ReportOpen; // con el informe a la vista, la radio no tapa ni se transparenta
            if (_radioPanel.activeSelf != show) _radioPanel.SetActive(show);
            if (!show) return;
            var builder = new StringBuilder();
            for (var i = 0; i < _feed.Count; i++)
            {
                if (i > 0) builder.Append('\n');
                builder.Append(_feed[i].text);
            }
            _radioText.text = builder.ToString();
            ((RectTransform)_radioPanel.transform).sizeDelta = new Vector2(FeedWidth, Mathf.Ceil(_radioText.preferredHeight) + 24f);
        }

        private void RefreshStatus()
        {
            var vitals = _director.Vitals;
            if (vitals == null) return;
            var fraction = Mathf.Clamp01(vitals.Health.Fraction);
            _healthText.text = $"Salud {Mathf.CeilToInt(vitals.Health.Health)}";
            _healthFill.rectTransform.anchorMin = Vector2.zero;
            _healthFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            _healthFill.rectTransform.offsetMin = _healthFill.rectTransform.offsetMax = Vector2.zero;
            _healthFill.color = fraction > 0.5f ? new Color(0.35f, 0.82f, 0.45f, 1f) : fraction > 0.25f ? new Color(0.95f, 0.75f, 0.2f, 1f) : new Color(0.9f, 0.25f, 0.2f, 1f);

            var seat = VehicleSeat.Local;
            var seated = seat != null && seat.IsOccupied;
            _statusPanel.SetActive(!seated);
            _heldText.text = _combat != null && _combat.Weapons != null ? _combat.Weapons.HudText : "Manos libres";
        }

        private void RefreshMap()
        {
            var gps = _director.Gps;
            if (gps != null && gps.HasDestination && gps.Enabled && !gps.HasArrived)
            {
                gps.GetRemainingRoute(_director.AgentPosition, _routePoints);
                _map.SetRoute(_routePoints);
            }
            else
            {
                _map.SetRoute(null);
            }

            var seat = VehicleSeat.Local;
            var forward = seat != null && seat.IsOccupied ? seat.Vehicle.transform.forward : _director.Agent.forward;
            _map.SetPlayer(true, _director.AgentPosition, forward);
        }

        private void RefreshObjectives()
        {
            var builder = new StringBuilder();
            var ledger = _director.Ledger;
            var dispatch = _director.Dispatch;
            if (ledger == null)
            {
                _objectivesTitle.text = "Objetivos";
                builder.Append("Patrullá la avenida Costanera. La central va a avisar cuando haya un llamado.");
            }
            else
            {
                _objectivesTitle.text = $"Caso: {ledger.Title}";
                foreach (var line in ledger.Objectives())
                {
                    var mark = line.Done ? "[X]" : "[  ]";
                    var color = line.Done ? "#7FE08A" : line.Optional ? "#A9B4C6" : "#EEF2F8";
                    builder.Append($"<color={color}>{mark}  {line.Text}{(line.Optional ? " (opcional)" : string.Empty)}</color>\n");
                }
                if (dispatch.Phase == DispatchPhase.CaseClosed && _director.Report != null)
                {
                    builder.Append($"\n<color={AccentHex}><b>{_director.Report.Headline}</b></color>\n");
                    var shift = ShiftDirector.Current;
                    if (shift != null)
                    {
                        builder.Append($"\n<color={AccentHex}><b>Cierre del turno</b></color>\n");
                        foreach (var item in shift.Checklist())
                            if (item.Id != ShiftChecklist.CaseId)
                                builder.Append($"<color={(item.Done ? "#7FE08A" : "#EEF2F8")}>{item.Line}</color>\n");
                    }
                }
                else if (dispatch.Phase == DispatchPhase.CaseControlled)
                    builder.Append($"\n<color={AccentHex}>Situación controlada: decí «Código 4» por radio ({_director.RadioKeyLabel}).</color>");
            }
            _objectivesBody.text = builder.ToString();
        }

        // ── Cierre del caso y agente caído ──

        private void OnCaseClosed(CaseReport report)
        {
            _mapPanel.SetActive(false);
            _objectivesPanel.SetActive(false);
            _reportHead.text = report.Headline;
            _reportBody.text = report.FullText;
            _reportPanel.SetActive(true);
            _reportUntil = Time.unscaledTime + ReportSeconds;
        }

        private void OnAgentFell()
        {
            if (_downPanel != null) return;
            LocalControls.SetContext(InputContext.UI);
            _eventSystem = UiKit.EnsureEventSystem().gameObject;

            var canvas = UiKit.CreateCanvas("Agente_Caido", 90, transform);
            _downPanel = canvas.gameObject;
            UiKit.Fill("Velo", canvas.transform, new Color(0.25f, 0.02f, 0.03f, 0.72f));
            var column = UiKit.Column("Columna", canvas.transform, 760);
            UiKit.Label("Titulo", column, "Agente caído", 64, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, 90);
            UiKit.Label("Texto", column, "Te alcanzaron. La central manda una ambulancia. El caso no se cierra.", 28, UiKit.Muted, TextAnchor.MiddleCenter, height: 80);
            var retry = UiKit.Button("Btn_Reintentar", column, "Reintentar el turno", () => SceneManager.LoadScene(SceneNames.Comisaria));
            UiKit.Button("Btn_VolverAlMenu", column, "Volver al menú principal", () => SceneManager.LoadScene(SceneNames.Bootstrap));
            UiKit.Select(retry.gameObject);
        }
    }
}
