using System.IO;
using Codigo4.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Editor
{
    /// <summary>
    /// Genera Assets/Resources/Codigo4Controls.inputactions con los tres mapas (a pie, vehículo, interfaz)
    /// y las teclas iniciales de Windows del prompt. Solo escribe si el archivo no existe, para no cambiar
    /// los identificadores de las acciones en cada ejecución; para regenerarlo, borrá el archivo antes.
    /// </summary>
    public static class ControlsAssetBuilder
    {
        public const string AssetPath = "Assets/Resources/Codigo4Controls.inputactions";
        private const string Kbm = ControlNames.SchemeKeyboardMouse;

        [MenuItem("Código 4/Generar controles (si faltan)")]
        public static void EnsureAsset()
        {
            if (File.Exists(AssetPath)) return;
            Write();
        }

        /// <summary>Reescribe el archivo (conserva su .meta). Cambia los identificadores de las acciones: las teclas guardadas por el jugador se pierden.</summary>
        [MenuItem("Código 4/Regenerar controles (pisa el archivo)")]
        public static void Regenerate() => Write();

        private static void Write()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
            var asset = Create();
            File.WriteAllText(AssetPath, asset.ToJson());
            Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[Código 4] Controles generados en {AssetPath}.");
        }

        public static InputActionAsset Create()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "Codigo4Controls";

            // ── A pie ──
            var foot = asset.AddActionMap(ControlNames.Maps.OnFoot);
            Wasd(foot, ControlNames.OnFoot.Move);
            Look(foot, ControlNames.OnFoot.Look);
            Key(foot, ControlNames.OnFoot.Interact, "e");
            Key(foot, ControlNames.OnFoot.ToggleView, "v");
            Key(foot, ControlNames.OnFoot.ToggleBodycam, "b");
            Key(foot, ControlNames.OnFoot.Map, "m");
            Key(foot, ControlNames.OnFoot.Radio, "t");
            Key(foot, ControlNames.OnFoot.Objectives, "tab");
            Key(foot, ControlNames.OnFoot.OrderWheel, "q");
            Key(foot, ControlNames.OnFoot.Challenge, "f");
            Key(foot, ControlNames.OnFoot.Gps, "g");
            Key(foot, ControlNames.OnFoot.Reload, "r");
            Key(foot, ControlNames.OnFoot.EquipLessLethal, "1");
            Key(foot, ControlNames.OnFoot.EquipFirearm, "2");
            foot.AddAction(ControlNames.OnFoot.Fire, InputActionType.Button).AddBinding("<Mouse>/leftButton", groups: Kbm);
            Key(foot, ControlNames.OnFoot.Pause, "escape");

            // ── Vehículo ──
            var car = asset.AddActionMap(ControlNames.Maps.Vehicle);
            Wasd(car, ControlNames.Vehicle.Move);
            Look(car, ControlNames.Vehicle.Look);
            Key(car, ControlNames.Vehicle.Interact, "e");
            Key(car, ControlNames.Vehicle.EngineToggle, "i");
            Key(car, ControlNames.Vehicle.Handbrake, "space");
            Key(car, ControlNames.Vehicle.Lights, "l");
            Key(car, ControlNames.Vehicle.Siren, "k");
            Key(car, ControlNames.Vehicle.Horn, "h");
            Key(car, ControlNames.Vehicle.ToggleView, "v");
            Key(car, ControlNames.Vehicle.ToggleBodycam, "b");
            Key(car, ControlNames.Vehicle.ToggleDashcam, "j");
            Key(car, ControlNames.Vehicle.Map, "m");
            Key(car, ControlNames.Vehicle.Radio, "t");
            Key(car, ControlNames.Vehicle.Objectives, "tab");
            Key(car, ControlNames.Vehicle.OrderWheel, "q");
            Key(car, ControlNames.Vehicle.Gps, "g");
            Key(car, ControlNames.Vehicle.Pause, "escape");

            // ── Interfaz (nombres del InputSystemUIInputModule) ──
            var ui = asset.AddActionMap(ControlNames.Maps.UI);
            var nav = ui.AddAction(ControlNames.UI.Navigate, InputActionType.PassThrough, expectedControlLayout: "Vector2");
            nav.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", Kbm).With("Down", "<Keyboard>/downArrow", Kbm)
                .With("Left", "<Keyboard>/leftArrow", Kbm).With("Right", "<Keyboard>/rightArrow", Kbm);
            nav.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", Kbm).With("Down", "<Keyboard>/s", Kbm)
                .With("Left", "<Keyboard>/a", Kbm).With("Right", "<Keyboard>/d", Kbm);
            var submit = ui.AddAction(ControlNames.UI.Submit, InputActionType.Button);
            submit.AddBinding("<Keyboard>/enter", groups: Kbm);
            submit.AddBinding("<Keyboard>/numpadEnter", groups: Kbm);
            ui.AddAction(ControlNames.UI.Cancel, InputActionType.Button).AddBinding("<Keyboard>/escape", groups: Kbm);
            ui.AddAction(ControlNames.UI.Point, InputActionType.PassThrough, expectedControlLayout: "Vector2").AddBinding("<Mouse>/position", groups: Kbm);
            ui.AddAction(ControlNames.UI.Click, InputActionType.PassThrough, expectedControlLayout: "Button").AddBinding("<Mouse>/leftButton", groups: Kbm);
            ui.AddAction(ControlNames.UI.RightClick, InputActionType.PassThrough, expectedControlLayout: "Button").AddBinding("<Mouse>/rightButton", groups: Kbm);
            ui.AddAction(ControlNames.UI.MiddleClick, InputActionType.PassThrough, expectedControlLayout: "Button").AddBinding("<Mouse>/middleButton", groups: Kbm);
            ui.AddAction(ControlNames.UI.ScrollWheel, InputActionType.PassThrough, expectedControlLayout: "Vector2").AddBinding("<Mouse>/scroll", groups: Kbm);

            asset.AddControlScheme(Kbm).WithRequiredDevice("<Keyboard>").WithRequiredDevice("<Mouse>");
            return asset;
        }

        private static void Wasd(InputActionMap map, string name)
        {
            var action = map.AddAction(name, InputActionType.Value, expectedControlLayout: "Vector2");
            action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", Kbm).With("Down", "<Keyboard>/s", Kbm)
                .With("Left", "<Keyboard>/a", Kbm).With("Right", "<Keyboard>/d", Kbm);
        }

        private static void Look(InputActionMap map, string name) =>
            map.AddAction(name, InputActionType.Value, expectedControlLayout: "Vector2").AddBinding("<Mouse>/delta", groups: Kbm);

        private static void Key(InputActionMap map, string name, string key) =>
            map.AddAction(name, InputActionType.Button).AddBinding($"<Keyboard>/{key}", groups: Kbm);
    }
}
