using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Input
{
    /// <summary>
    /// Carga el asset de acciones y guarda las teclas reasignadas en Application.persistentDataPath,
    /// fuera de los archivos administrados por el actualizador (un parche nunca pisa los controles del jugador).
    /// </summary>
    public static class ControlsStore
    {
        public const string FileName = "controls.json";

        /// <summary>Solo para pruebas: apunta a otro archivo para no leer ni pisar las teclas del jugador real.</summary>
        public static string PathOverride { get; set; }

        public static string DefaultPath => PathOverride ?? Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => PathOverride = null;

        /// <summary>Copia propia del asset: reasignar teclas nunca modifica el asset del proyecto.</summary>
        public static InputActionAsset LoadDefaultAsset()
        {
            var source = Resources.Load<InputActionAsset>(ControlNames.AssetResourcePath);
            if (source == null)
                throw new InvalidOperationException($"Falta Resources/{ControlNames.AssetResourcePath}.inputactions. Ejecutá «Código 4 → Preparar proyecto».");
            return UnityEngine.Object.Instantiate(source);
        }

        public static void Save(InputActionAsset asset, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, asset.SaveBindingOverridesAsJson());
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>Aplica las teclas guardadas. Si no hay archivo o está dañado, deja las teclas por defecto y devuelve false.</summary>
        public static bool Load(InputActionAsset asset, string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                asset.LoadBindingOverridesFromJson(File.ReadAllText(path));
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                asset.RemoveAllBindingOverrides();
                Debug.LogWarning($"[Código 4] No se pudieron leer los controles guardados ({ex.Message}). Se usan los de fábrica.");
                return false;
            }
        }

        public static void ResetToDefaults(InputActionAsset asset, string path)
        {
            asset.RemoveAllBindingOverrides();
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
