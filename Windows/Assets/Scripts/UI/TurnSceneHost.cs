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
    /// Entrada de la escena del turno: pasa los controles al contexto «a pie», dibuja el HUD
    /// (lugar, vista actual y mira) y maneja la pausa con Esc.
    /// </summary>
    public sealed class TurnSceneHost : MonoBehaviour
    {
        [SerializeField] private PlayerController player;

        private Text _viewLabel;
        private GameObject _pausePanel;
        private GameObject _eventSystem;
        private InputAction _pause;
        private InputAction _cancel;
        private int _pausedFrame;

        public bool IsPaused { get; private set; }
        public PlayerController Player => player;

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            Time.timeScale = 1f;

            LocalControls.SetContext(InputContext.OnFoot);
            _pause = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Pause, true);
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            BuildHud();
            if (player != null && player.CameraRig != null)
            {
                player.CameraRig.ViewChanged += ShowView;
                ShowView(player.CameraRig.CurrentView);
            }
            Debug.Log($"[Código 4] Turno iniciado en la comisaría. Modo: {GameSession.Mode}. Desde el menú: {GameSession.StartedFromMenu}.");
        }

        private void OnDestroy()
        {
            if (player != null && player.CameraRig != null) player.CameraRig.ViewChanged -= ShowView;
            Time.timeScale = 1f; // nunca dejar el tiempo detenido al salir
        }

        private void Update()
        {
            if (!IsPaused)
            {
                if (LocalControls.Context == InputContext.OnFoot && _pause.WasPressedThisFrame()) OpenPause();
            }
            else if (Time.frameCount != _pausedFrame && _cancel.WasPressedThisFrame())
            {
                ClosePause();
            }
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

        private void BuildHud()
        {
            var canvas = UiKit.CreateCanvas("HUD", 10, transform);
            // El HUD no debe capturar clics.
            canvas.GetComponent<GraphicRaycaster>().enabled = false;

            var panel = UiKit.Fill("Panel", canvas.transform, new Color(0.03f, 0.05f, 0.09f, 0.62f));
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0, 1);
            panel.rectTransform.pivot = new Vector2(0, 1);
            panel.rectTransform.sizeDelta = new Vector2(900, 96);
            panel.rectTransform.anchoredPosition = new Vector2(24, -24);
            panel.raycastTarget = false;

            var place = UiKit.Label("Lugar", panel.transform, "Comisaría del Distrito Sur · Recepción", 26, UiKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            place.rectTransform.anchorMin = Vector2.zero;
            place.rectTransform.anchorMax = Vector2.one;
            place.rectTransform.offsetMin = new Vector2(16, 0);
            place.rectTransform.offsetMax = new Vector2(-16, -10);

            _viewLabel = UiKit.Label("Vista", panel.transform, string.Empty, 24, UiKit.Accent, TextAnchor.LowerLeft);
            _viewLabel.rectTransform.anchorMin = Vector2.zero;
            _viewLabel.rectTransform.anchorMax = Vector2.one;
            _viewLabel.rectTransform.offsetMin = new Vector2(16, 10);
            _viewLabel.rectTransform.offsetMax = new Vector2(-16, 0);

            var dot = UiKit.Fill("Mira", canvas.transform, new Color(1f, 1f, 1f, 0.8f));
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(6, 6);
            dot.rectTransform.anchoredPosition = Vector2.zero;
            dot.raycastTarget = false;

            var version = UiKit.Label("Version", canvas.transform, $"v{InstallInfo.Version}", 22, UiKit.Muted, TextAnchor.LowerRight);
            version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(1, 0);
            version.rectTransform.pivot = new Vector2(1, 0);
            version.rectTransform.sizeDelta = new Vector2(300, 36);
            version.rectTransform.anchoredPosition = new Vector2(-24, 16);
        }

        private void ShowView(CameraView view)
        {
            if (_viewLabel != null) _viewLabel.text = $"Vista: {ViewRules.SpanishName(view)}   ·   V para cambiar   ·   Esc: pausa";
        }
    }
}
