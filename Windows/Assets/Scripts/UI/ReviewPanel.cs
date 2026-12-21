using System;
using System.Text;
using Codigo4.Core;
using Codigo4.Patrol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// La pantalla de revisión de grabaciones de la comisaría: muestra la repetición local desde la bodycam o desde la dashcam, con el
    /// mismo estampado que la cámara real (fecha, hora, agente, equipo y REC solo si esa cámara grababa en ese instante). Se puede pausar,
    /// adelantar, atrasar, cambiar la velocidad y pasar de bodycam a dashcam en el mismo instante. Si esa cámara estaba apagada, muestra
    /// «Sin grabación». Teclas: Espacio pausa o sigue, ← → ±5 s (con Mayús ±30 s), ↑ ↓ velocidad, Tab o C cambia de cámara,
    /// Re Pág / Av Pág saltan entre eventos y Esc vuelve. Mientras está abierta el mundo se detiene y todo lo que se mueve se restituye al salir.
    /// </summary>
    public sealed class ReviewPanel : MonoBehaviour
    {
        private const int VideoWidth = 1456, VideoHeight = 819;
        private static readonly Color BodycamColor = new(0.35f, 0.75f, 1f, 0.95f);
        private static readonly Color DashcamColor = new(0.98f, 0.76f, 0.18f, 0.95f);

        private ShiftDirector _shift;
        private ReviewSession _session;
        private ReplayStage _stage;
        private GameObject _canvasObject;
        private RawImage _image;
        private GameObject _osd, _logo, _noRecording;
        private Text _osdTime, _osdId, _osdRec, _noRecordingText, _noRecordingSub, _captions, _cameraTag, _timeLabel;
        private Text _playText, _speedText, _bodyText, _dashText;
        private RectTransform _cursor;
        private float _previousScale = 1f;
        private bool _previousNavigation = true;
        private int _openedFrame;

        public bool IsOpen { get; private set; }
        public ReviewSession Session => _session;
        public ReplayStage Stage => _stage;

        /// <summary>Se cerró la revisión (la pantalla de la terminal vuelve a mostrarse).</summary>
        public event Action Closed;

        // Lo que muestra, expuesto para pruebas.
        public bool StampVisible => _osd != null && _osd.activeSelf;
        public string StampTime => _osdTime != null ? _osdTime.text : string.Empty;
        public string StampId => _osdId != null ? _osdId.text : string.Empty;
        public bool RecVisible => _osdRec != null && _osdRec.gameObject.activeSelf;
        public bool LogoVisible => _logo != null && _logo.activeInHierarchy;
        public bool NoRecordingVisible => _noRecording != null && _noRecording.activeSelf;
        public string NoRecordingLabel => _noRecordingText != null ? _noRecordingText.text : string.Empty;
        public string NoRecordingDetail => _noRecordingSub != null ? _noRecordingSub.text : string.Empty;
        public string CaptionsText => _captions != null ? _captions.text : string.Empty;
        public string CameraTag => _cameraTag != null ? _cameraTag.text : string.Empty;
        public string TimeText => _timeLabel != null ? _timeLabel.text : string.Empty;
        public string PlayButtonText => _playText != null ? _playText.text : string.Empty;
        public string SpeedButtonText => _speedText != null ? _speedText.text : string.Empty;
        public string BodycamButtonText => _bodyText != null ? _bodyText.text : string.Empty;
        public string DashcamButtonText => _dashText != null ? _dashText.text : string.Empty;

        public static ReviewPanel Open(Transform parent, ShiftDirector shift)
        {
            var go = new GameObject("PantallaRevision");
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<ReviewPanel>();
            panel.Build(shift);
            return panel;
        }

        private void Build(ShiftDirector shift)
        {
            _shift = shift;
            _session = shift.Review;
            _openedFrame = Time.frameCount;
            IsOpen = true;

            _previousScale = Time.timeScale;
            Time.timeScale = 0f; // el mundo se detiene: las personas y los vehículos reales hacen de títeres de la repetición
            var system = EventSystem.current;
            if (system != null)
            {
                _previousNavigation = system.sendNavigationEvents;
                system.sendNavigationEvents = false; // las flechas y Tab son de la revisión, no mueven la selección de los botones
            }

            _stage = ReplayStage.Begin(shift);
            if (_session.AtEnd) _session.Seek(0d);

            var canvas = UiKit.CreateCanvas("Revision_Grabaciones", 95, transform);
            _canvasObject = canvas.gameObject;
            UiKit.Fill("Velo", canvas.transform, new Color(0.01f, 0.015f, 0.03f, 1f));

            var title = Anchored("Titulo", canvas.transform, "Revisión de grabaciones · Comisaría del Distrito Sur", 28, UiKit.Muted, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(232f, -18f), new Vector2(900f, 40f), shadow: false);
            _timeLabel = Anchored("Tiempo", canvas.transform, string.Empty, 28, UiKit.Text, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-232f, -18f), new Vector2(900f, 40f), shadow: false);
            title.fontStyle = FontStyle.Bold;

            BuildVideo(canvas.transform);
            BuildTimeline(canvas.transform);
            BuildControls(canvas.transform);
            RefreshNow();
        }

        private void BuildVideo(Transform parent)
        {
            var video = UiKit.Rect("Video", parent);
            video.anchorMin = video.anchorMax = new Vector2(0.5f, 1f);
            video.pivot = new Vector2(0.5f, 1f);
            video.sizeDelta = new Vector2(VideoWidth, VideoHeight);
            video.anchoredPosition = new Vector2(0f, -66f);
            UiKit.Fill("Fondo", video, new Color(0.03f, 0.035f, 0.05f, 1f));

            var imageRect = UiKit.Rect("Imagen", video);
            UiKit.Stretch(imageRect);
            _image = imageRect.gameObject.AddComponent<RawImage>();
            _image.texture = _stage.Target;
            _image.raycastTarget = false;

            _cameraTag = Anchored("Camara", video, string.Empty, 34, Color.white, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(520f, 46f));
            _cameraTag.fontStyle = FontStyle.Bold;

            // Estampado: igual al de la cámara real.
            var osd = UiKit.Rect("Estampado", video);
            osd.anchorMin = osd.anchorMax = new Vector2(1f, 1f);
            osd.pivot = new Vector2(1f, 1f);
            osd.sizeDelta = new Vector2(900f, 130f);
            osd.anchoredPosition = new Vector2(-28f, -24f);
            _osd = osd.gameObject;

            var logoRect = UiKit.Rect("Logo", osd);
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(1f, 1f);
            logoRect.pivot = new Vector2(1f, 1f);
            logoRect.sizeDelta = new Vector2(84f, 84f);
            logoRect.anchoredPosition = Vector2.zero;
            var logo = logoRect.gameObject.AddComponent<Image>();
            logo.sprite = BrandLogo.Sprite;
            logo.raycastTarget = false;
            _logo = logoRect.gameObject;
            var four = UiKit.Label("Cuatro", logoRect, "4", 46, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold, wrap: false);
            UiKit.Stretch(four.rectTransform);
            four.rectTransform.offsetMax = new Vector2(0f, 2f);
            Destroy(four.GetComponent<LayoutElement>());

            _osdTime = StampLine("Fecha", osd, -4f);
            _osdId = StampLine("Equipo", osd, -44f);
            _osdRec = StampLine("REC", osd, -88f);
            _osdRec.text = "● REC";
            _osdRec.color = new Color(0.95f, 0.18f, 0.18f, 1f);

            // Subtítulos: lo último que se dijo o pasó hasta ese instante.
            _captions = Anchored("Subtitulos", video, string.Empty, 26, Color.white, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 22f), new Vector2(1180f, 190f), wrap: true);

            // «Sin grabación»: la cámara estaba apagada en ese instante.
            var none = UiKit.Rect("SinGrabacion", video);
            UiKit.Stretch(none);
            _noRecording = none.gameObject;
            _noRecordingText = Anchored("Texto", none, ReviewSession.NoRecordingText, 84, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1100f, 120f));
            _noRecordingText.fontStyle = FontStyle.Bold;
            _noRecordingSub = Anchored("Detalle", none, string.Empty, 30, UiKit.Muted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1200f, 90f), wrap: true);
        }

        private void BuildTimeline(Transform parent)
        {
            var bar = UiKit.Rect("LineaDeTiempo", parent);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(VideoWidth, 52f);
            bar.anchoredPosition = new Vector2(0f, -66f - VideoHeight - 12f);
            var background = bar.gameObject.AddComponent<Image>();
            background.color = new Color(0.08f, 0.11f, 0.18f, 1f);
            var click = bar.gameObject.AddComponent<TimelineBar>();
            click.Picked = fraction => _session.Seek(fraction * _session.Duration);

            AddRow(bar, "Bodycam", ReviewCamera.Bodycam, 0.5f, 1f, BodycamColor);
            AddRow(bar, "Dashcam", ReviewCamera.Dashcam, 0f, 0.5f, DashcamColor);

            var cursor = UiKit.Fill("Cursor", bar, Color.white);
            cursor.raycastTarget = false;
            _cursor = cursor.rectTransform;
            _cursor.anchorMin = new Vector2(0f, 0f);
            _cursor.anchorMax = new Vector2(0f, 1f);
            _cursor.pivot = new Vector2(0.5f, 0.5f);
            _cursor.sizeDelta = new Vector2(5f, 0f);
        }

        private void AddRow(RectTransform bar, string label, ReviewCamera camera, float yMin, float yMax, Color color)
        {
            var row = UiKit.Rect($"Fila_{label}", bar);
            row.anchorMin = new Vector2(0f, yMin);
            row.anchorMax = new Vector2(1f, yMax);
            row.offsetMin = new Vector2(0f, 3f);
            row.offsetMax = new Vector2(0f, -3f);

            var duration = Math.Max(0.001d, _session.Duration);
            foreach (var (start, end) in _session.SpansOnAxis(camera))
            {
                var span = UiKit.Fill("Tramo", row, color);
                span.raycastTarget = false;
                span.rectTransform.anchorMin = new Vector2((float)(start / duration), 0f);
                span.rectTransform.anchorMax = new Vector2((float)(end / duration), 1f);
                span.rectTransform.offsetMin = span.rectTransform.offsetMax = Vector2.zero;
            }

            var text = Anchored($"Etiqueta_{label}", row, label, 18, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(200f, 24f));
            text.fontStyle = FontStyle.Bold;
        }

        private void BuildControls(Transform parent)
        {
            var row = UiKit.Rect("Controles", parent);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(VideoWidth, 62f);
            row.anchoredPosition = new Vector2(0f, -66f - VideoHeight - 12f - 52f - 12f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;

            Small(row, "Btn_Menos30", "−30 s", () => _session.Step(-ReviewSession.BigStep));
            Small(row, "Btn_Menos5", "−5 s", () => _session.Step(-ReviewSession.SmallStep));
            _playText = Small(row, "Btn_Pausa", "Pausa", () => _session.TogglePlay());
            Small(row, "Btn_Mas5", "+5 s", () => _session.Step(ReviewSession.SmallStep));
            Small(row, "Btn_Mas30", "+30 s", () => _session.Step(ReviewSession.BigStep));
            Small(row, "Btn_EventoAnterior", "◄ Evento", () => _session.JumpToEvent(-1));
            Small(row, "Btn_EventoSiguiente", "Evento ►", () => _session.JumpToEvent(1));
            _speedText = Small(row, "Btn_Velocidad", "Vel. 1×", CycleSpeed);
            _bodyText = Small(row, "Btn_Bodycam", "Bodycam", () => Select(ReviewCamera.Bodycam));
            _dashText = Small(row, "Btn_Dashcam", "Dashcam", () => Select(ReviewCamera.Dashcam));
            Small(row, "Btn_Volver", "Volver", Close);
        }

        private static Text Small(Transform parent, string name, string text, UnityEngine.Events.UnityAction onClick)
        {
            var button = UiKit.Button(name, parent, text, onClick);
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 22;
            return label;
        }

        private static Text Anchored(string name, Transform parent, string text, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 sizeDelta, bool wrap = false, bool shadow = true)
        {
            var label = UiKit.Label(name, parent, text, size, color, align, FontStyle.Normal, wrap: wrap);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = sizeDelta;
            rect.anchoredPosition = position;
            Destroy(label.GetComponent<LayoutElement>());
            if (shadow)
            {
                var s = label.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.9f);
                s.effectDistance = new Vector2(2f, -2f);
            }
            return label;
        }

        private static Text StampLine(string name, RectTransform parent, float top)
        {
            var line = Anchored(name, parent, string.Empty, 32, Color.white, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, top), new Vector2(800f, 40f));
            line.fontStyle = FontStyle.Bold;
            return line;
        }

        // ── Acciones ──

        public void TogglePlay() => _session.TogglePlay();

        public void Select(ReviewCamera camera) => _session.Select(camera);

        public void SwitchCamera() => _session.Switch();

        public void CycleSpeed()
        {
            if (_session.Speed >= ReviewSession.Speeds[ReviewSession.Speeds.Length - 1]) _session.SetSpeed(ReviewSession.Speeds[0]);
            else _session.ChangeSpeed(1);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;

            Time.timeScale = _previousScale > 0f ? _previousScale : 1f;
            var system = EventSystem.current;
            if (system != null) system.sendNavigationEvents = _previousNavigation;
            if (_stage != null) _stage.End();
            _stage = null;
            if (_canvasObject != null) Destroy(_canvasObject);
            Closed?.Invoke();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Time.timeScale = _previousScale > 0f ? _previousScale : 1f;
            var system = EventSystem.current;
            if (system != null) system.sendNavigationEvents = _previousNavigation;
            if (_stage != null) _stage.End();
        }

        // ── Cada cuadro ──

        private void Update()
        {
            if (!IsOpen) return;
            _session.Advance(Time.unscaledDeltaTime);
            HandleKeys();
            if (IsOpen) RefreshNow();
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame && Time.frameCount != _openedFrame)
            {
                Close();
                return;
            }
            if (keyboard.spaceKey.wasPressedThisFrame) _session.TogglePlay();

            var big = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            var step = big ? ReviewSession.BigStep : ReviewSession.SmallStep;
            if (keyboard.rightArrowKey.wasPressedThisFrame) _session.Step(step);
            if (keyboard.leftArrowKey.wasPressedThisFrame) _session.Step(-step);
            if (keyboard.upArrowKey.wasPressedThisFrame) _session.ChangeSpeed(1);
            if (keyboard.downArrowKey.wasPressedThisFrame) _session.ChangeSpeed(-1);
            if (keyboard.tabKey.wasPressedThisFrame || keyboard.cKey.wasPressedThisFrame) _session.Switch();
            if (keyboard.pageUpKey.wasPressedThisFrame) _session.JumpToEvent(-1);
            if (keyboard.pageDownKey.wasPressedThisFrame) _session.JumpToEvent(1);
        }

        /// <summary>Redibuja todo según el instante y la cámara elegidos. También se llama desde las pruebas.</summary>
        public void RefreshNow()
        {
            if (!IsOpen || _session == null) return;

            _stage.Show(_session);
            var camera = _session.Camera;
            var clock = _session.Clock;
            var image = _session.ShowsImage;

            _image.enabled = image && _stage.Rendering;
            _noRecording.SetActive(!image);
            _osd.SetActive(image);
            _cameraTag.text = camera == ReviewCamera.Bodycam ? "BODYCAM" : "DASHCAM";

            if (image)
            {
                var agent = AgentIdentity.StampName(LocalSettingsStore.Current);
                _osdTime.text = CameraStamp.DateTimeLine(clock);
                if (camera == ReviewCamera.Bodycam) _osdId.text = CameraStamp.BodycamLine(agent);
                else
                {
                    var vehicle = _shift.PatrolVehicle;
                    _osdId.text = CameraStamp.DashcamLine(vehicle != null ? vehicle.Definition.callsign : AgentIdentity.Callsign, agent);
                }
                _osdRec.gameObject.SetActive(true); // si hay imagen es porque esa cámara estaba grabando
            }
            else
            {
                _osdRec.gameObject.SetActive(false);
                var name = ReviewSession.NameOf(camera).ToLowerInvariant();
                _noRecordingText.text = ReviewSession.NoRecordingText;
                _noRecordingSub.text = _session.HasFootage
                    ? $"La {name} estaba apagada a las {GameClock.Format(clock)}. Probá con la otra cámara en este mismo instante."
                    : "Todavía no hay nada grabado en este turno.";
            }

            _captions.text = CaptionsFor();

            var duration = _session.Duration;
            var fraction = duration > 0d ? (float)Math.Min(1d, _session.Axis / duration) : 0f;
            _cursor.anchorMin = new Vector2(fraction, 0f);
            _cursor.anchorMax = new Vector2(fraction, 1f);
            _cursor.anchoredPosition = Vector2.zero;

            _timeLabel.text = $"{GameClock.Format(clock)}  ·  {ReviewSession.DurationText(_session.Axis)} de {ReviewSession.DurationText(duration)}";
            _playText.text = _session.Playing ? "Pausa" : _session.AtEnd ? "Repetir" : "Reanudar";
            _speedText.text = $"Vel. {_session.Speed:0}×";
            _bodyText.text = $"Bodycam {Dot(_session.WasRecording(ReviewCamera.Bodycam, clock))}";
            _dashText.text = $"Dashcam {Dot(_session.WasRecording(ReviewCamera.Dashcam, clock))}";
            _bodyText.color = camera == ReviewCamera.Bodycam ? UiKit.Accent : UiKit.Text;
            _dashText.color = camera == ReviewCamera.Dashcam ? UiKit.Accent : UiKit.Text;
        }

        private static string Dot(bool recording) => recording ? "●" : "○";

        private string CaptionsFor()
        {
            var builder = new StringBuilder();
            foreach (var e in _session.Captions())
            {
                if (builder.Length > 0) builder.Append('\n');
                if (e.Kind == ReplayEventKind.Radio) builder.Append("Radio · ");
                builder.Append(e.Speaker.Length > 0 ? $"{e.Speaker}: {e.Text}" : e.Text);
            }
            return builder.ToString();
        }

        /// <summary>Un clic o arrastre sobre la línea de tiempo lleva el cursor a ese punto.</summary>
        private sealed class TimelineBar : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public Action<float> Picked;

            public void OnPointerDown(PointerEventData eventData) => Pick(eventData);

            public void OnDrag(PointerEventData eventData) => Pick(eventData);

            private void Pick(PointerEventData eventData)
            {
                var rect = (RectTransform)transform;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out var local)) return;
                Picked?.Invoke(Mathf.Clamp01((local.x - rect.rect.xMin) / Mathf.Max(1f, rect.rect.width)));
            }
        }
    }
}
