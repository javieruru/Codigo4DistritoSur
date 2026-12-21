using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Distribution;
using Codigo4.Input;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// Entrada de la escena del turno: pasa los controles al contexto «a pie», corre el reloj del juego, dibuja el HUD
    /// (lugar, vista, equipo, acción disponible, avisos y mira), el estampado de la bodycam y de la dashcam (hora, agente o
    /// móvil y REC solo si esa cámara graba), la pantalla de la armería, el detalle del baúl, los datos del vehículo
    /// y maneja la pausa con Esc.
    /// </summary>
    public sealed class TurnSceneHost : MonoBehaviour
    {
        private const float ToastSeconds = 4f;
        private const string AccentHex = "#FBC22E";

        [SerializeField] private PlayerController player;

        private const float InfoSeconds = 14f;

        private Text _placeLabel, _viewLabel, _gearLabel, _loadoutLabel, _speedLabel, _hintLabel;
        private GameObject _promptPanel, _toastPanel, _osd, _osdLogo, _infoPanel;
        private Text _promptText, _toastText, _osdTime, _osdId, _osdRec, _infoTitle, _infoBody;
        private float _toastUntil, _infoUntil;
        private InputAction _pauseVehicle;
        private InputContext _resumeContext = InputContext.OnFoot;
        private ArmoryScreen _armory;
        private ShiftScreen _shiftScreen;
        private ShiftDirector _shiftDirector;
        private GameObject _pausePanel;
        private GameObject _eventSystem;
        private InputAction _pause;
        private InputAction _cancel;
        private int _pausedFrame;
        private InteractionSensor _sensor;
        private AgentGear _gear;

        public bool IsPaused { get; private set; }
        public PlayerController Player => player;

        // Lo que muestra el HUD, expuesto para pruebas.
        public string PromptPlain { get; private set; } = string.Empty;
        public string ToastPlain => _toastPanel != null && _toastPanel.activeSelf ? _toastText.text : string.Empty;
        public string GearLine => _gearLabel != null ? _gearLabel.text : string.Empty;
        public bool BodycamOsdVisible => _osd != null && _osd.activeSelf;
        public string BodycamOsdTime => _osdTime != null ? _osdTime.text : string.Empty;
        /// <summary>Segunda línea del estampado: agente (o móvil), equipo y serie.</summary>
        public string BodycamOsdId => _osdId != null ? _osdId.text : string.Empty;
        public bool BodycamOsdLogoVisible => _osdLogo != null && _osdLogo.activeInHierarchy;
        public bool BodycamOsdRecVisible => _osdRec != null && _osdRec.gameObject.activeSelf;

        /// <summary>El estampado de la cámara que se está mirando (bodycam o dashcam): lo mismo que las propiedades de bodycam.</summary>
        public bool StampVisible => BodycamOsdVisible;
        public string StampText => BodycamOsdTime;
        public string StampId => BodycamOsdId;
        public bool StampLogoVisible => BodycamOsdLogoVisible;
        public bool StampRecVisible => BodycamOsdRecVisible;

        public string LoadoutLine => _loadoutLabel != null ? _loadoutLabel.text : string.Empty;
        public string PlaceLine => _placeLabel != null ? _placeLabel.text : string.Empty;
        public string SpeedText => _speedLabel != null && _speedLabel.gameObject.activeSelf ? _speedLabel.text : string.Empty;
        public string HintText => _hintLabel != null && _hintLabel.gameObject.activeSelf ? _hintLabel.text : string.Empty;
        public string VehicleLine { get; private set; } = string.Empty;
        public bool InfoVisible => _infoPanel != null && _infoPanel.activeSelf;
        public string InfoTitle => _infoTitle != null ? _infoTitle.text : string.Empty;
        public string InfoText => _infoBody != null ? _infoBody.text : string.Empty;
        public ArmoryScreen Armory => _armory != null && _armory.IsOpen ? _armory : null;

        /// <summary>La pantalla de la terminal de grabaciones y cierre de turno, si está abierta.</summary>
        public ShiftScreen Shift => _shiftScreen != null && _shiftScreen.IsOpen ? _shiftScreen : null;

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            Time.timeScale = 1f;
            GameClock.StartNew();

            LocalControls.SetContext(InputContext.OnFoot);
            _pause = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Pause, true);
            _pauseVehicle = LocalControls.Map(ControlNames.Maps.Vehicle).FindAction(ControlNames.Vehicle.Pause, true);
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            BuildHud();
            if (CaseDirector.Current != null && GetComponent<PatrolHud>() == null) gameObject.AddComponent<PatrolHud>();
            _shiftDirector = ShiftDirector.Current;
            if (_shiftDirector != null) _shiftDirector.TerminalRequested += OpenShiftTerminal;
            if (player != null)
            {
                _sensor = player.GetComponent<InteractionSensor>();
                _gear = player.GetComponent<AgentGear>();
                if (_gear != null)
                {
                    _gear.Message += ShowToast;
                    _gear.Info += ShowInfo;
                    _gear.InfoCleared += HideInfo;
                    _gear.LoadoutRequested += OpenArmory;
                }
                if (player.CameraRig != null)
                {
                    player.CameraRig.ViewChanged += ShowView;
                    ShowView(player.CameraRig.CurrentView);
                }
            }
            Debug.Log($"[Código 4] Turno iniciado en la comisaría. Modo: {GameSession.Mode}. Desde el menú: {GameSession.StartedFromMenu}.");
        }

        private void OnDestroy()
        {
            if (_shiftDirector != null) _shiftDirector.TerminalRequested -= OpenShiftTerminal;
            if (player != null && player.CameraRig != null) player.CameraRig.ViewChanged -= ShowView;
            if (_gear != null)
            {
                _gear.Message -= ShowToast;
                _gear.Info -= ShowInfo;
                _gear.InfoCleared -= HideInfo;
                _gear.LoadoutRequested -= OpenArmory;
            }
            Time.timeScale = 1f; // nunca dejar el tiempo detenido al salir
            GameClock.Clear();
        }

        private void Update()
        {
            GameClock.Current?.Advance(Time.deltaTime);

            if (!IsPaused)
            {
                var context = LocalControls.Context;
                var pressed = context == InputContext.OnFoot ? _pause.WasPressedThisFrame()
                    : context == InputContext.Vehicle && _pauseVehicle.WasPressedThisFrame();
                if (pressed) OpenPause();
            }
            else if (Time.frameCount != _pausedFrame && _cancel.WasPressedThisFrame())
            {
                ClosePause();
            }

            RefreshHud();
        }

        // ── Pausa ──

        public void OpenPause()
        {
            if (IsPaused) return;
            IsPaused = true;
            _pausedFrame = Time.frameCount; // el mismo Esc que abre la pausa no debe cerrarla
            _resumeContext = LocalControls.Context; // a pie o en vehículo: se vuelve al mismo
            LocalControls.SetContext(InputContext.UI);
            _eventSystem = UiKit.EnsureEventSystem().gameObject;
            if (GameSession.Mode == GameMode.Solo) Time.timeScale = 0f; // en cooperativo el mundo no se detiene
            BuildPause();
        }

        public void ClosePause()
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = 1f;
            if (_pausePanel != null) Destroy(_pausePanel);
            if (_eventSystem != null) Destroy(_eventSystem);
            LocalControls.SetContext(_resumeContext);
        }

        // ── Armería y detalle del baúl ──

        private void OpenArmory(IReadOnlyList<EquipmentItemDefinition> options)
        {
            if (IsPaused || Armory != null) return;
            _armory = ArmoryScreen.Open(transform, _gear, options);
        }

        private void OpenShiftTerminal()
        {
            if (IsPaused || Armory != null || Shift != null || _shiftDirector == null) return;
            _shiftScreen = ShiftScreen.Open(transform, _shiftDirector, this);
        }

        private void ShowInfo(string title, string body)
        {
            if (_infoPanel == null) return;
            _infoTitle.text = title;
            _infoBody.text = body;
            _infoPanel.SetActive(true);
            _infoUntil = Time.unscaledTime + InfoSeconds;
        }

        private void HideInfo()
        {
            if (_infoPanel != null) _infoPanel.SetActive(false);
        }

        public void ReturnToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.Bootstrap);
        }

        private void BuildPause()
        {
            var canvas = UiKit.CreateCanvas("Pausa", 100, transform);
            _pausePanel = canvas.gameObject;
            UiKit.Fill("Velo", canvas.transform, new Color(0.02f, 0.03f, 0.06f, 0.82f));

            var column = UiKit.Column("Pausa", canvas.transform, 640);
            UiKit.Label("Titulo", column, "Pausa", 56, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, 80);
            var line = UiKit.Fill("Linea", column, UiKit.Accent).gameObject.AddComponent<LayoutElement>();
            line.preferredHeight = line.minHeight = 4;
            UiKit.Label("Espacio", column, string.Empty, 10, UiKit.Muted, height: 14);

            var resume = UiKit.Button("Btn_Continuar", column, "Continuar", ClosePause);
            UiKit.Button("Btn_VolverAlMenu", column, "Volver al menú principal", ReturnToMenu);
            UiKit.Select(resume.gameObject);
        }

        // ── HUD ──

        private static Text Row(string name, Transform parent, int size, Color color, float top, FontStyle style = FontStyle.Normal)
        {
            var label = UiKit.Label(name, parent, string.Empty, size, color, TextAnchor.UpperLeft, style, wrap: false);
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0, 1);
            rect.offsetMin = new Vector2(16, -(top + size * 1.4f));
            rect.offsetMax = new Vector2(-16, -top);
            return label;
        }

        private static GameObject Pill(string name, Transform parent, float width, float height, float bottom)
        {
            var image = UiKit.Fill(name, parent, new Color(0.03f, 0.05f, 0.09f, 0.72f));
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, bottom);
            return image.gameObject;
        }

        private static Text Centered(string name, Transform parent, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var label = UiKit.Label(name, parent, string.Empty, size, color, TextAnchor.MiddleCenter, style, wrap: false);
            UiKit.Stretch(label.rectTransform);
            label.supportRichText = true;
            return label;
        }

        private void BuildHud()
        {
            var canvas = UiKit.CreateCanvas("HUD", 10, transform);
            // El HUD no debe capturar clics.
            canvas.GetComponent<GraphicRaycaster>().enabled = false;

            var panel = UiKit.Fill("Panel", canvas.transform, new Color(0.03f, 0.05f, 0.09f, 0.62f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0, 1);
            panel.rectTransform.pivot = new Vector2(0, 1);
            panel.rectTransform.sizeDelta = new Vector2(980, 178);
            panel.rectTransform.anchoredPosition = new Vector2(24, -24);
            panel.raycastTarget = false;

            _placeLabel = Row("Lugar", panel.transform, 26, UiKit.Text, 10, FontStyle.Bold);
            _placeLabel.text = "Comisaría del Distrito Sur";
            _viewLabel = Row("Vista", panel.transform, 24, UiKit.Accent, 54);
            _gearLabel = Row("Equipo", panel.transform, 24, UiKit.Muted, 94);
            _loadoutLabel = Row("Armamento", panel.transform, 24, UiKit.Muted, 134);

            var dot = UiKit.Fill("Mira", canvas.transform, new Color(1f, 1f, 1f, 0.8f));
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(6, 6);
            dot.rectTransform.anchoredPosition = Vector2.zero;
            dot.raycastTarget = false;

            // Acción disponible (tecla de interactuar) y avisos.
            _promptPanel = Pill("Accion", canvas.transform, 860, 64, 200);
            _promptText = Centered("Texto", _promptPanel.transform, 34, UiKit.Text);
            _toastPanel = Pill("Aviso", canvas.transform, 1300, 60, 280);
            _toastText = Centered("Texto", _toastPanel.transform, 28, UiKit.Text);
            _promptPanel.SetActive(false);
            _toastPanel.SetActive(false);

            // Detalle del baúl: una lista corta a la izquierda, a la altura de la mirada.
            var info = UiKit.Fill("Detalle", canvas.transform, new Color(0.03f, 0.05f, 0.09f, 0.82f));
            info.raycastTarget = false;
            info.rectTransform.anchorMin = info.rectTransform.anchorMax = new Vector2(0, 0.5f);
            info.rectTransform.pivot = new Vector2(0, 0.5f);
            info.rectTransform.sizeDelta = new Vector2(640, 500);
            info.rectTransform.anchoredPosition = new Vector2(24, -90);
            _infoPanel = info.gameObject;
            _infoTitle = Row("Titulo", info.transform, 28, UiKit.Accent, 14, FontStyle.Bold);
            _infoBody = UiKit.Label("Cuerpo", info.transform, string.Empty, 25, UiKit.Text, TextAnchor.UpperLeft, wrap: true);
            _infoBody.rectTransform.anchorMin = Vector2.zero;
            _infoBody.rectTransform.anchorMax = Vector2.one;
            _infoBody.rectTransform.offsetMin = new Vector2(18, 14);
            _infoBody.rectTransform.offsetMax = new Vector2(-18, -62);
            _infoBody.lineSpacing = 1.15f;
            _infoPanel.SetActive(false);

            // Velocímetro y teclas del vehículo (solo se ven sentado).
            _speedLabel = UiKit.Label("Velocimetro", canvas.transform, string.Empty, 64, UiKit.Text, TextAnchor.LowerRight, FontStyle.Bold, wrap: false);
            _speedLabel.rectTransform.anchorMin = _speedLabel.rectTransform.anchorMax = new Vector2(1, 0);
            _speedLabel.rectTransform.pivot = new Vector2(1, 0);
            _speedLabel.rectTransform.sizeDelta = new Vector2(520, 90);
            _speedLabel.rectTransform.anchoredPosition = new Vector2(-32, 56);
            _speedLabel.gameObject.SetActive(false);
            _hintLabel = UiKit.Label("Teclas", canvas.transform, string.Empty, 24, UiKit.Muted, TextAnchor.MiddleCenter, wrap: false);
            _hintLabel.rectTransform.anchorMin = _hintLabel.rectTransform.anchorMax = new Vector2(0.5f, 0);
            _hintLabel.rectTransform.pivot = new Vector2(0.5f, 0);
            _hintLabel.rectTransform.sizeDelta = new Vector2(1500, 40);
            _hintLabel.rectTransform.anchoredPosition = new Vector2(0, 150);
            var hintShadow = _hintLabel.gameObject.AddComponent<Shadow>(); // se lee también sobre el asfalto claro
            hintShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            hintShadow.effectDistance = new Vector2(2f, -2f);
            _hintLabel.gameObject.SetActive(false);

            // Estampado de la cámara que se mira, como el de una cámara corporal real: fecha, hora y huso; agente, equipo y serie;
            // el logo de la marca (ficticia) en la esquina y REC solo si esa cámara graba.
            var osd = UiKit.Rect("EstampadoBodycam", canvas.transform);
            osd.anchorMin = osd.anchorMax = new Vector2(1, 1);
            osd.pivot = new Vector2(1, 1);
            osd.sizeDelta = new Vector2(900, 130);
            osd.anchoredPosition = new Vector2(-32, -28);
            _osd = osd.gameObject;

            var logoRect = UiKit.Rect("Logo", osd);
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(1, 1);
            logoRect.pivot = new Vector2(1, 1);
            logoRect.sizeDelta = new Vector2(84, 84);
            logoRect.anchoredPosition = Vector2.zero;
            var logo = logoRect.gameObject.AddComponent<Image>();
            logo.sprite = BrandLogo.Sprite;
            logo.raycastTarget = false;
            _osdLogo = logoRect.gameObject;
            var four = UiKit.Label("Cuatro", logoRect, "4", 46, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold, wrap: false);
            UiKit.Stretch(four.rectTransform);
            four.rectTransform.offsetMax = new Vector2(0, 2);
            Destroy(four.GetComponent<LayoutElement>());

            _osdTime = OsdLine("Fecha", osd, -4f);
            _osdId = OsdLine("Equipo", osd, -44f);
            _osdRec = OsdLine("REC", osd, -88f);
            _osdRec.text = "● REC";
            _osdRec.color = new Color(0.95f, 0.18f, 0.18f, 1f);
            _osd.SetActive(false);

            var version = UiKit.Label("Version", canvas.transform, $"v{InstallInfo.Version}", 22, UiKit.Muted, TextAnchor.LowerRight);
            version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(1, 0);
            version.rectTransform.pivot = new Vector2(1, 0);
            version.rectTransform.sizeDelta = new Vector2(300, 36);
            version.rectTransform.anchoredPosition = new Vector2(-24, 16);
        }

        private void RefreshHud()
        {
            if (_promptPanel == null) return;

            var seat = VehicleSeat.Local;
            var seated = seat != null && seat.IsOccupied;

            // Acción disponible: «E · Abrir casillero». Si no se puede hacer, solo se informa. Sentado, la acción es bajar.
            var prompt = InteractionPrompt.None;
            var key = "E";
            if (!IsPaused && Armory == null && Shift == null)
            {
                if (seated)
                {
                    prompt = seat.ExitPrompt;
                    key = seat.ExitKeyLabel;
                }
                else if (_sensor != null)
                {
                    prompt = _sensor.Prompt;
                    key = _sensor.KeyLabel;
                }
            }

            if (prompt.IsEmpty)
            {
                PromptPlain = string.Empty;
                _promptPanel.SetActive(false);
            }
            else
            {
                PromptPlain = prompt.Available ? $"{key} — {prompt.Text}" : prompt.Text;
                _promptText.text = prompt.Available ? $"<color={AccentHex}><b>{key}</b></color>   {prompt.Text}" : prompt.Text;
                _promptText.color = prompt.Available ? UiKit.Text : UiKit.Muted;
                _promptPanel.SetActive(true);
            }

            // Avisos y detalle: duran unos segundos de tiempo real (también durante la pausa).
            if (_toastPanel.activeSelf && Time.unscaledTime >= _toastUntil) _toastPanel.SetActive(false);
            if (_infoPanel.activeSelf && (Time.unscaledTime >= _infoUntil || seated)) _infoPanel.SetActive(false);

            // Lugar: sale de la posición del agente.
            if (player != null) {
                var place = Places.Name(player.transform.position);
                _placeLabel.text = place == Places.Street || place == Places.Store ? $"{place}  ·  Puerto Sur" : $"{place}  ·  Comisaría del Distrito Sur";
            }

            // Equipo (y, sentado, datos del vehículo).
            if (_gear != null)
            {
                _gearLabel.text = GearText(_gear.Equipment);
                _loadoutLabel.text = LoadoutText(_gear.Loadout);
            }
            RefreshVehicle(seat, seated);

            // Estampado de la cámara que se mira: hora del juego, agente o móvil, y REC solo si esa cámara graba.
            var view = player != null && player.CameraRig != null ? player.CameraRig.CurrentView : CameraView.FirstPerson;
            var stamped = view == CameraView.Bodycam || (view == CameraView.Dashcam && seated);
            if (_osd.activeSelf != stamped) _osd.SetActive(stamped);
            if (stamped)
            {
                var seconds = GameClock.Current?.TotalSeconds ?? GameClock.DefaultStartSeconds;
                var agent = AgentIdentity.StampName(LocalSettingsStore.Current);
                bool recording;
                _osdTime.text = CameraStamp.DateTimeLine(seconds);
                if (view == CameraView.Bodycam)
                {
                    _osdId.text = CameraStamp.BodycamLine(agent);
                    recording = _gear != null && _gear.Equipment.BodycamRecording;
                }
                else
                {
                    _osdId.text = CameraStamp.DashcamLine(seat.Vehicle.Definition.callsign, agent);
                    recording = seat.Vehicle.State.DashcamRecording;
                }
                if (_osdRec.gameObject.activeSelf != recording) _osdRec.gameObject.SetActive(recording);
            }
        }

        /// <summary>Una línea del estampado: pegada a la derecha, dejando lugar al logo, con sombra para leerse sobre cualquier imagen.</summary>
        private static Text OsdLine(string name, RectTransform parent, float top)
        {
            var line = UiKit.Label(name, parent, string.Empty, 32, Color.white, TextAnchor.UpperRight, FontStyle.Bold, wrap: false);
            var rect = line.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.sizeDelta = new Vector2(800, 40);
            rect.anchoredPosition = new Vector2(-100, top);
            Destroy(line.GetComponent<LayoutElement>());
            var shadow = line.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return line;
        }

        private void RefreshVehicle(VehicleSeat seat, bool seated)
        {
            if (_speedLabel.gameObject.activeSelf != seated) _speedLabel.gameObject.SetActive(seated);
            if (_hintLabel.gameObject.activeSelf != seated) _hintLabel.gameObject.SetActive(seated);
            if (!seated)
            {
                VehicleLine = string.Empty;
                return;
            }

            var vehicle = seat.Vehicle;
            var effects = vehicle.Effects;
            _speedLabel.text = $"{Mathf.RoundToInt(vehicle.SpeedKmh)} km/h";
            _hintLabel.text = seat.HintLine();

            var parts = new List<string>
            {
                vehicle.Definition.callsign,
                vehicle.EngineOn ? "motor encendido" : "motor apagado",
            };
            if (vehicle.State.Handbrake) parts.Add("freno de mano");
            if (effects != null && effects.LightbarOn) parts.Add("balizas");
            if (effects != null && effects.SirenOn) parts.Add("sirena");
            parts.Add(vehicle.State.DashcamRecording ? "dashcam grabando ●" : "dashcam apagada");
            VehicleLine = string.Join("  ·  ", parts);
            _gearLabel.text = VehicleLine;
        }

        private static string LoadoutText(Loadout loadout) =>
            loadout == null ? "Armamento: sin retirar (pasá por la armería)" : $"Armamento: {loadout.Summary}";

        private static string GearText(AgentEquipment equipment)
        {
            var vest = equipment.VestWorn ? "chaleco puesto" : "sin chaleco";
            var cam = !equipment.BodycamWorn ? "sin bodycam" : equipment.BodycamRecording ? "bodycam grabando ●" : "bodycam apagada";
            return $"Equipo: {vest}  ·  {cam}";
        }

        private void ShowToast(string text)
        {
            if (_toastPanel == null) return;
            _toastText.text = text;
            _toastPanel.SetActive(true);
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }

        private void ShowView(CameraView view)
        {
            if (_viewLabel != null) _viewLabel.text = $"Vista: {ViewRules.SpanishName(view)}   ·   V para cambiar   ·   Esc: pausa";
        }
    }
}
