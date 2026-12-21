using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Codigo4.Editor
{
    /// <summary>
    /// Compilación reproducible de Windows x86-64.
    /// Línea de comandos (Unity cerrado):
    ///   Unity.exe -batchmode -nographics -quit -projectPath Windows -executeMethod Codigo4.Editor.BuildScript.BuildWindowsX64 [-c4Version 1.2.3]
    /// Salida: Windows/Builds/x64/Codigo4DistritoSur.exe (carpeta local, excluida de Git).
    /// </summary>
    public static class BuildScript
    {
        public const string ExecutableName = "Codigo4DistritoSur.exe";

        public static string OutputDirectory =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "x64"));

        [MenuItem("Código 4/Compilar Windows x64")]
        public static void BuildFromMenu() => Build();

        /// <summary>Punto de entrada para la línea de comandos: sale con código 0 si compiló y 1 si no.</summary>
        public static void BuildWindowsX64()
        {
            var ok = false;
            try
            {
                ok = Build();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Código 4] La compilación falló con una excepción: {ex}");
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build()
        {
            var version = ArgValue("-c4Version");
            if (!string.IsNullOrEmpty(version))
            {
                PlayerSettings.bundleVersion = version; // única fuente: la misma versión va a la etiqueta y al manifiesto
                AssetDatabase.SaveAssets();
            }

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[Código 4] No hay escenas habilitadas. Ejecutá «Código 4 → Preparar proyecto».");
                return false;
            }

            Directory.CreateDirectory(OutputDirectory);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputDirectory, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[Código 4] Compilación {summary.result}: versión {PlayerSettings.bundleVersion}, {summary.totalSize / 1048576.0:F1} MB, " +
                      $"{summary.totalErrors} errores, {summary.totalWarnings} avisos, {summary.totalTime.TotalSeconds:F0} s -> {summary.outputPath}");
            return summary.result == BuildResult.Succeeded;
        }

        private static string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
