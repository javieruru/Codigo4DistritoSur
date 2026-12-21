using Codigo4.Core;
using Codigo4.Distribution;
using Codigo4.Input;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// Entrada de la escena del turno: pasa los controles al contexto «a pie», corre el reloj del juego, dibuja el HUD
    /// (lugar, vista, equipo, acción disponible, avisos y mira), el estampado de la bodycam (hora, agente y REC solo si graba)
    /// y maneja la pausa con Esc.
    /// </summary>
    public sealed class TurnSceneHost : MonoBehaviour
    {
        private const float ToastSeconds = 4f;
        private const string AccentHex = "#FBC22E";

        [SerializeField] private PlayerController player;

        private Text _placeLabel, _viewLabel, _gearLabel;
        private GameObject _promptPanel, _toastPanel, _osd;
        private Text _promptText, _toastText, _osdTime, _osdRec;
        private float _toastUntil;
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
        public bool BodycamOsdRecVisible => _osdRec != null && _osdRec.gameObject.activeSelf;

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            Time.timeScale = 1f;
            GameClock.StartNew();

            LocalControls.SetContext(InputContext.OnFoot);
            _pause = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Pause, true);
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            BuildHud();
            if (player != null)
            {
                _sensor = player.GetComponent<InteractionSensor>();
                _gear = player.GetComponent<AgentGear>();
                if (_gear != null) _gear.Message += ShowToast;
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
            if (player != null && player.CameraRig != null) player.CameraRig.ViewChanged -= ShowView;
            if (_gear != null) _gear.Message -= ShowToast;
            Time.timeScale = 1f; // nunca dejar el tiempo detenido al salir
            GameClock.Clear();
        }

        private void Update()
        {
            GameClock.Current?.Advance(Time.deltaTime);

            if (!IsPaused)
            {
                if (LocalControls.Context == InputContext.OnFoot && _pause.WasPressedThisFrame()) OpenPause();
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
            LocalControls.SetContext(InputContext.OnFoot);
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
            panel.rectTransform.sizeDelta = new Vector2(900, 138);
            panel.rectTransform.anchoredPosition = new Vector2(24, -24);
            panel.raycastTarget = false;

            _placeLabel = Row("Lugar", panel.transform, 26, UiKit.Text, 10, FontStyle.Bold);
            _placeLabel.text = "Comisaría del Distrito Sur";
            _viewLabel = Row("Vista", panel.transform, 24, UiKit.Accent, 54);
            _gearLabel = Row("Equipo", panel.transform, 24, UiKit.Muted, 94);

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

            // Estampado de la bodycam: hora del juego, agente y REC solo si esa cámara graba.
            var osd = UiKit.Rect("EstampadoBodycam", canvas.transform);
            osd.anchorMin = osd.anchorMax = new Vector2(1, 1);
            osd.pivot = new Vector2(1, 1);
            osd.sizeDelta = new Vector2(620, 100);
            osd.anchoredPosition = new Vector2(-32, -28);
            _osd = osd.gameObject;
            _osdTime = UiKit.Label("Hora", osd, string.Empty, 34, UiKit.Text, TextAnchor.UpperRight, FontStyle.Bold, wrap: false);
            _osdTime.rectTransform.anchorMin = new Vector2(0, 1);
            _osdTime.rectTransform.anchorMax = new Vector2(1, 1);
            _osdTime.rectTransform.pivot = new Vector2(1, 1);
            _osdTime.rectTransform.offsetMin = new Vector2(0, -48);
            _osdTime.rectTransform.offsetMax = Vector2.zero;
            _osdRec = UiKit.Label("REC", osd, "● REC", 34, new Color(0.95f, 0.18f, 0.18f, 1f), TextAnchor.UpperRight, FontStyle.Bold, wrap: false);
            _osdRec.rectTransform.anchorMin = new Vector2(0, 1);
            _osdRec.rectTransform.anchorMax = new Vector2(1, 1);
            _osdRec.rectTransform.pivot = new Vector2(1, 1);
            _osdRec.rectTransform.offsetMin = new Vector2(0, -96);
            _osdRec.rectTransform.offsetMax = new Vector2(0, -50);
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

            // Acción disponible: «E · Abrir casillero». Si no se puede hacer, solo se informa.
            var prompt = _sensor != null && !IsPaused ? _sensor.Prompt : InteractionPrompt.None;
            if (prompt.IsEmpty)
            {
                PromptPlain = string.Empty;
                _promptPanel.SetActive(false);
            }
            else
            {
                var key = _sensor.KeyLabel;
                PromptPlain = prompt.Available ? $"{key} — {prompt.Text}" : prompt.Text;
                _promptText.text = prompt.Available ? $"<color={AccentHex}><b>{key}</b></color>   {prompt.Text}" : prompt.Text;
                _promptText.color = prompt.Available ? UiKit.Text : UiKit.Muted;
                _promptPanel.SetActive(true);
            }

            // Avisos: duran unos segundos de tiempo real (también durante la pausa).
            if (_toastPanel.activeSelf && Time.unscaledTime >= _toastUntil) _toastPanel.SetActive(false);

            // Equipo.
            if (_gear != null) _gearLabel.text = GearText(_gear.Equipment);

            // Estampado de la bodycam.
            var inBodycam = player != null && player.CameraRig != null && player.CameraRig.CurrentView == CameraView.Bodycam;
            if (_osd.activeSelf != inBodycam) _osd.SetActive(inBodycam);
            if (inBodycam)
            {
                _osdTime.text = $"{GameClock.Current?.Text ?? "--:--:--"}   {AgentIdentity.BadgeId}";
                var recording = _gear != null && _gear.Equipment.BodycamRecording;
                if (_osdRec.gameObject.activeSelf != recording) _osdRec.gameObject.SetActive(recording);
            }
        }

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
