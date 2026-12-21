using System.IO;
using Codigo4.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Codigo4.Editor
{
    /// <summary>
    /// Deja el proyecto listo para Windows x64: datos del producto, escena inicial Bootstrap.unity y lista de escenas.
    /// Es idempotente: se puede ejecutar las veces que haga falta (menú «Código 4 → Preparar proyecto»
    /// o desde la línea de comandos con -executeMethod Codigo4.Editor.ProjectSetup.Run).
    /// </summary>
    public static class ProjectSetup
    {
        public const string BootstrapScenePath = "Assets/Scenes/Bootstrap.unity";

        // ASCII a propósito: estos nombres forman parte de Application.persistentDataPath (LocalLow\<empresa>\<producto>).
        public const string CompanyName = "Codigo4DistritoSur";
        public const string ProductName = "Codigo4DistritoSur";

        /// <summary>Primera versión de desarrollo. La versión real de cada entrega la fija la publicación (una sola fuente).</summary>
        public const string InitialVersion = "0.1.0";

        [MenuItem("Código 4/Preparar proyecto")]
        public static void Run()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            if (!System.Text.RegularExpressions.Regex.IsMatch(PlayerSettings.bundleVersion, @"^\d+\.\d+\.\d+$"))
                PlayerSettings.bundleVersion = InitialVersion;

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            ControlsAssetBuilder.EnsureAsset();
            CreateBootstrapScene();
            ComisariaBuilder.EnsureAll();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootstrapScenePath, true),
                new EditorBuildSettingsScene(ComisariaBuilder.ScenePath, true),
            };

            AssetDatabase.SaveAssets();
            Debug.Log($"[Código 4] Proyecto preparado. Versión {PlayerSettings.bundleVersion}. Escena inicial: {BootstrapScenePath}.");
        }

        private static void CreateBootstrapScene()
        {
            // Solo si falta: regenerarla cambia los identificadores internos y ensucia cada commit.
            if (File.Exists(BootstrapScenePath)) return;

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath)!);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Una sola cámara y un único AudioListener, como pide el prompt (uno activo por jugador local).
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
            cameraObject.AddComponent<AudioListener>();

            new GameObject("Bootstrap").AddComponent<BootstrapScreen>();

            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
        }
    }
}
