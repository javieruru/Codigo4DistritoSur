using System;
using System.Collections.Generic;
using System.Linq;
using Codigo4.Core;
using Codigo4.Distribution;
using Codigo4.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Codigo4.UI
{
    public enum MenuScreen { Main, Play, Solo, Settings, Controls }

    /// <summary>
    /// Escena Bootstrap: confirma la versión instalada para el iniciador y muestra el menú principal
    /// (Jugar → Solitario → Iniciar turno, Configuración, Salir). Llegar acá cuenta como «llegar al menú».
    /// </summary>
    public sealed class BootstrapScreen : MonoBehaviour
    {
        /// <summary>Para pruebas de humo del .exe: cierra solo a los pocos segundos.</summary>
        public const string AutoQuitArgument = "--c4-autoquit";

        /// <summary>Para pruebas del .exe: recorre el menú, entra al turno y saca capturas (ver <see cref="SelfTestRunner"/>).</summary>
        public const string SelfTestArgument = "--c4-selftest";

        private readonly Dictionary<MenuScreen, RectTransform> _screens = new();
        private readonly Dictionary<MenuScreen, Selectable> _firstSelectable = new();
        private Text _status;
        private bool _settingsDirty;
        private float _quitAt = -1f;
        private InputAction _cancel;

        public MenuScreen Current { get; private set; } = MenuScreen.Main;
        public Text StatusLabel => _status;

        private void Start()
        {
            Time.timeScale = 1f; // por si se vuelve desde un turno pausado
            GameSession.Reset();

            var confirmed = InstallInfo.ConfirmReachedMenu();
            Debug.Log($"[Código 4] Menú alcanzado. Versión {InstallInfo.Version}. Instalación administrada: {InstallInfo.IsManagedInstall}. Confirmada: {confirmed}.");
            ReportControls();

            LocalControls.SetContext(InputContext.UI);
            UiKit.EnsureEventSystem();
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            Build();
            Show(MenuScreen.Main);

            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, AutoQuitArgument) >= 0) _quitAt = Time.realtimeSinceStartup + 2f;
            if (Array.IndexOf(args, SelfTestArgument) >= 0) new GameObject("SelfTest").AddComponent<SelfTestRunner>().Run(this);
        }

        private void Update()
        {
            if (_quitAt > 0f && Time.realtimeSinceStartup >= _quitAt) Application.Quit();
            if (_cancel != null && _cancel.WasPressedThisFrame()) Back();
        }

        private void OnDisable()
        {
            SaveSettingsIfChanged();
        }

        // ── Navegación ──

        public void Show(MenuScreen screen)
        {
            if (Current == MenuScreen.Settings && screen != MenuScreen.Settings) SaveSettingsIfChanged();
            foreach (var pair in _screens) pair.Value.gameObject.SetActive(pair.Key == screen);
            Current = screen;
            SetStatus(string.Empty);
            if (_firstSelectable.TryGetValue(screen, out var first)) UiKit.Select(first.gameObject);
        }

        public void Back()
        {
            switch (Current)
            {
                case MenuScreen.Play: Show(MenuScreen.Main); break;
                case MenuScreen.Solo: Show(MenuScreen.Play); break;
                case MenuScreen.Settings: Show(MenuScreen.Main); break;
                case MenuScreen.Controls: Show(MenuScreen.Settings); break;
            }
        }

        /// <summary>«Iniciar turno»: el turno empieza siempre dentro de la comisaría.</summary>
        public void StartTurn()
        {
            GameSession.Begin(GameMode.Solo);
            SceneManager.LoadScene(SceneNames.Comisaria);
        }

        private void ChooseMode(GameModeInfo info)
        {
            if (!info.Available)
            {
                SetStatus(info.UnavailableReason);
                return;
            }
            Show(MenuScreen.Solo);
        }

        private void SetStatus(string text)
        {
            if (_status != null) _status.text = text;
        }

        private void SaveSettingsIfChanged()
        {
            if (!_settingsDirty) return;
            LocalSettingsStore.SaveCurrent();
            _settingsDirty = false;
        }

        // ── Construcción de pantallas ──

        private void Build()
        {
            var canvas = UiKit.CreateCanvas("Menu", 0, transform);
            UiKit.Fill("Fondo", canvas.transform, UiKit.Backdrop);

            BuildMain(canvas.transform);
            BuildPlay(canvas.transform);
            BuildSolo(canvas.transform);
            BuildSettings(canvas.transform);
            BuildControls(canvas.transform);

            var footer = UiKit.Rect("Pie", canvas.transform);
            footer.anchorMin = new Vector2(0, 0);
            footer.anchorMax = new Vector2(1, 0);
            footer.pivot = new Vector2(0.5f, 0);
            footer.sizeDelta = new Vector2(0, 130);
            _status = UiKit.Label("Estado", footer, string.Empty, 26, UiKit.Accent);
            UiKit.Stretch(_status.rectTransform);
            _status.rectTransform.offsetMax = new Vector2(0, -50);

            var version = UiKit.Label("Version", canvas.transform, $"v{InstallInfo.Version}", 22, UiKit.Muted, TextAnchor.LowerRight);
            version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(1, 0);
            version.rectTransform.pivot = new Vector2(1, 0);
            version.rectTransform.sizeDelta = new Vector2(300, 36);
            version.rectTransform.anchoredPosition = new Vector2(-24, 16);
        }

        private RectTransform NewScreen(MenuScreen screen, Transform parent, float width, string title, string subtitle)
        {
            var column = UiKit.Column(screen.ToString(), parent, width);
            _screens[screen] = column;

            var big = screen == MenuScreen.Main;
            UiKit.Label("Titulo", column, title, big ? 76 : 52, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, big ? 100 : 72, wrap: false);
            var line = UiKit.Fill("Linea", column, UiKit.Accent);
            var lineElement = line.gameObject.AddComponent<LayoutElement>();
            lineElement.preferredHeight = lineElement.minHeight = 4;
            if (!string.IsNullOrEmpty(subtitle))
                UiKit.Label("Subtitulo", column, subtitle, big ? 26 : 24, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, big ? 70 : 64);
            UiKit.Label("Espacio", column, string.Empty, 10, UiKit.Muted, height: 14);
            return column;
        }

        private void AddButton(MenuScreen screen, RectTransform column, string name, string text, UnityEngine.Events.UnityAction onClick, bool soon = false)
        {
            var button = UiKit.Button(name, column, text, onClick, soon);
            if (!_firstSelectable.ContainsKey(screen)) _firstSelectable[screen] = button;
        }

        private void BuildMain(Transform parent)
        {
            var column = NewScreen(MenuScreen.Main, parent, 640, "CÓDIGO 4 — DISTRITO SUR",
                "Puerto Sur · «Código 4» significa que la situación está bajo control");
            AddButton(MenuScreen.Main, column, "Btn_Jugar", "Jugar", () => Show(MenuScreen.Play));
            AddButton(MenuScreen.Main, column, "Btn_Configuracion", "Configuración", () => Show(MenuScreen.Settings));
            AddButton(MenuScreen.Main, column, "Btn_Salir", "Salir", Quit);
        }

        private void BuildPlay(Transform parent)
        {
            var column = NewScreen(MenuScreen.Play, parent, 760, "Jugar", "Elegí el modo de juego");
            foreach (var info in GameModes.All)
            {
                var captured = info;
                var label = info.Available ? info.Name : info.Name + "  (Próximamente)";
                AddButton(MenuScreen.Play, column, "Btn_Modo_" + info.Mode, label, () => ChooseMode(captured), soon: !info.Available);
            }
            AddButton(MenuScreen.Play, column, "Btn_Volver", "Volver", () => Show(MenuScreen.Main));
        }

        private void BuildSolo(Transform parent)
        {
            var info = GameModes.Get(GameMode.Solo);
            var column = NewScreen(MenuScreen.Solo, parent, 760, info.Name, info.Description);
            AddButton(MenuScreen.Solo, column, "Btn_IniciarTurno", "Iniciar turno", StartTurn);
            AddButton(MenuScreen.Solo, column, "Btn_ContinuarTurno", "Continuar turno  (Próximamente)",
                () => SetStatus("Próximamente: todavía no se guardan partidas."), soon: true);
            AddButton(MenuScreen.Solo, column, "Btn_Volver", "Volver", () => Show(MenuScreen.Play));
        }

        private void BuildSettings(Transform parent)
        {
            var settings = LocalSettingsStore.Current;
            var column = NewScreen(MenuScreen.Settings, parent, 820, "Configuración", null);

            // Nombre del agente: sale en el estampado de la bodycam y de la dashcam. Queda solo en el archivo local del jugador.
            UiKit.Label("EtAgente", column, "Tu nombre de agente (aparece en la bodycam y la dashcam)", 24, UiKit.Muted, TextAnchor.MiddleLeft);
            var names = UiKit.Rect("Nombres", column);
            var namesLayout = names.gameObject.AddComponent<HorizontalLayoutGroup>();
            namesLayout.spacing = 20;
            namesLayout.childControlWidth = namesLayout.childControlHeight = true;
            namesLayout.childForceExpandWidth = true;
            namesLayout.childForceExpandHeight = false;
            var namesElement = names.gameObject.AddComponent<LayoutElement>();
            namesElement.preferredHeight = namesElement.minHeight = 56;
            var preview = UiKit.Label("VistaPreviaAgente", column, string.Empty, 24, UiKit.Accent, TextAnchor.MiddleLeft);
            void RefreshPreview() => preview.text = $"En la cámara se verá:  {AgentIdentity.StampName(LocalSettingsStore.Current)}";
            RefreshPreview();
            UiKit.TextField("Fld_Nombre", names, "Nombre", settings.agentFirstName, AgentIdentity.MaxNameLength,
                v => { LocalSettingsStore.Current.agentFirstName = AgentIdentity.Clean(v); _settingsDirty = true; RefreshPreview(); });
            UiKit.TextField("Fld_Apellido", names, "Apellido", settings.agentLastName, AgentIdentity.MaxNameLength,
                v => { LocalSettingsStore.Current.agentLastName = AgentIdentity.Clean(v); _settingsDirty = true; RefreshPreview(); });

            UiKit.Label("EtSens", column, "Sensibilidad del mouse", 24, UiKit.Muted, TextAnchor.MiddleLeft);
            var first = UiKit.Slider("Sld_Sensibilidad", column, LocalSettings.MinSensitivity, LocalSettings.MaxSensitivity,
                settings.mouseSensitivity, v => { LocalSettingsStore.Current.mouseSensitivity = v; _settingsDirty = true; });
            _firstSelectable[MenuScreen.Settings] = first;

            UiKit.Label("EtDist", column, "Distancia de la cámara en tercera persona", 24, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Slider("Sld_Distancia", column, LocalSettings.MinThirdPersonDistance, LocalSettings.MaxThirdPersonDistance,
                settings.thirdPersonDistance, v => { LocalSettingsStore.Current.thirdPersonDistance = v; _settingsDirty = true; });

            UiKit.Toggle("Tgl_InvertirY", column, "Invertir el eje vertical del mouse", settings.invertY,
                v => { LocalSettingsStore.Current.invertY = v; _settingsDirty = true; });

            UiKit.Toggle("Tgl_EfectoLenteBodycam", column, "Efecto de lente en la bodycam y la dashcam (viñeta y distorsión)", settings.bodycamLensEffects,
                v => { LocalSettingsStore.Current.bodycamLensEffects = v; _settingsDirty = true; });

            AddButton(MenuScreen.Settings, column, "Btn_VerControles", "Ver controles", () => Show(MenuScreen.Controls));
            AddButton(MenuScreen.Settings, column, "Btn_Actualizaciones", "Buscar actualizaciones  (Próximamente)",
                () => SetStatus("Próximamente: por ahora las actualizaciones las revisa el iniciador al abrir el juego."), soon: true);
            AddButton(MenuScreen.Settings, column, "Btn_Reparar", "Verificar y reparar archivos  (Próximamente)",
                () => SetStatus("Próximamente: por ahora se hace con el iniciador (opción --repair)."), soon: true);
            AddButton(MenuScreen.Settings, column, "Btn_Volver", "Volver", () => Show(MenuScreen.Main));
        }

        private void BuildControls(Transform parent)
        {
            var column = NewScreen(MenuScreen.Controls, parent, 1500, "Controles", "Teclas actuales. Reasignarlas desde acá: Próximamente.");

            var row = UiKit.Rect("Columnas", column);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 60;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().minHeight = 430;

            ControlsTable(row, "A pie", ControlNames.Maps.OnFoot, new[]
            {
                ControlNames.OnFoot.Move, ControlNames.OnFoot.Look, ControlNames.OnFoot.Interact, ControlNames.OnFoot.ToggleView,
                ControlNames.OnFoot.ToggleBodycam, ControlNames.OnFoot.Map, ControlNames.OnFoot.Radio, ControlNames.OnFoot.Objectives,
                ControlNames.OnFoot.OrderWheel, ControlNames.OnFoot.Challenge, ControlNames.OnFoot.Gps, ControlNames.OnFoot.Fire,
                ControlNames.OnFoot.Reload, ControlNames.OnFoot.EquipLessLethal, ControlNames.OnFoot.EquipFirearm, ControlNames.OnFoot.Pause,
            });
            ControlsTable(row, "En vehículo", ControlNames.Maps.Vehicle, new[]
            {
                ControlNames.Vehicle.Move, ControlNames.Vehicle.Look, ControlNames.Vehicle.Interact, ControlNames.Vehicle.EngineToggle,
                ControlNames.Vehicle.Handbrake, ControlNames.Vehicle.Lights, ControlNames.Vehicle.Siren, ControlNames.Vehicle.Horn,
                ControlNames.Vehicle.ToggleDashcam, ControlNames.Vehicle.Gps,
            });

            AddButton(MenuScreen.Controls, column, "Btn_Volver", "Volver", () => Show(MenuScreen.Settings));
        }

        private static void ControlsTable(Transform parent, string title, string mapName, string[] actions)
        {
            var box = UiKit.Rect("Tabla_" + mapName, parent);
            var vertical = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.spacing = 6;
            vertical.childControlWidth = vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true;
            vertical.childForceExpandHeight = false;
            UiKit.Label("Titulo", box, title, 30, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, 44);

            var map = LocalControls.Map(mapName);
            foreach (var name in actions)
            {
                var action = map.FindAction(name, true);
                var line = UiKit.Rect("Fila_" + name, box);
                var horizontal = line.gameObject.AddComponent<HorizontalLayoutGroup>();
                horizontal.childControlWidth = horizontal.childControlHeight = true;
                horizontal.childForceExpandWidth = true;
                line.gameObject.AddComponent<LayoutElement>().minHeight = 34;
                UiKit.Label("Accion", line, ControlLabels.ActionName(mapName, name), 26, UiKit.Text, TextAnchor.MiddleLeft, FontStyle.Normal, 34);
                UiKit.Label("Tecla", line, ControlLabels.Keys(action), 26, UiKit.Accent, TextAnchor.MiddleRight, FontStyle.Bold, 34);
            }
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Deja en el registro si los controles de fábrica y los guardados cargaron (verificable en la compilación).</summary>
        private static void ReportControls()
        {
            try
            {
                var asset = LocalControls.Asset;
                Debug.Log($"[Código 4] Controles cargados: {asset.actionMaps.Count} mapas ({string.Join(", ", asset.actionMaps.Select(m => m.name))}). Teclas guardadas del jugador: {System.IO.File.Exists(ControlsStore.DefaultPath)}.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Código 4] Los controles no cargaron: {ex.Message}");
            }
        }
    }
}
