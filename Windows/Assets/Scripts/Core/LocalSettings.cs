using System;
using System.IO;
using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Preferencias del jugador local. Se guardan en Application.persistentDataPath (fuera de los archivos
    /// administrados por el actualizador) y nunca se comparten con otros jugadores: la cámara es local.
    /// </summary>
    [Serializable]
    public sealed class LocalSettings
    {
        public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;
        public const float MinThirdPersonDistance = 1.5f, MaxThirdPersonDistance = 6f;

        public int version = 1;
        public string lastOnFootView = nameof(CameraView.FirstPerson);
        public string lastVehicleView = nameof(CameraView.FirstPerson);
        public float mouseSensitivity = 1f;
        public bool invertY;
        public float thirdPersonDistance = 3f;

        /// <summary>Efecto de lente de la bodycam y la dashcam (viñeta y leve distorsión de gran angular). Opcional: se puede apagar.</summary>
        public bool bodycamLensEffects = true;

        /// <summary>
        /// Nombre y apellido del agente, para el estampado de las cámaras («B. ROLDÁN»). Los escribe el jugador y quedan solo en
        /// este archivo local: no se incluyen en el juego ni en el repositorio.
        /// </summary>
        public string agentFirstName = string.Empty;
        public string agentLastName = string.Empty;

        /// <summary>Deja todo en valores válidos (un archivo editado a mano o de otra versión no rompe el juego).</summary>
        public void Sanitize()
        {
            agentFirstName = AgentIdentity.Clean(agentFirstName);
            agentLastName = AgentIdentity.Clean(agentLastName);
            mouseSensitivity = Finite(mouseSensitivity, 1f, MinSensitivity, MaxSensitivity);
            thirdPersonDistance = Finite(thirdPersonDistance, 3f, MinThirdPersonDistance, MaxThirdPersonDistance);
            if (!Enum.TryParse(lastOnFootView, out CameraView _)) lastOnFootView = nameof(CameraView.FirstPerson);
            if (!Enum.TryParse(lastVehicleView, out CameraView _)) lastVehicleView = nameof(CameraView.FirstPerson);
        }

        private static float Finite(float value, float fallback, float min, float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);

        public ViewState ToViewState() => new ViewState
        {
            LastOnFoot = Enum.TryParse(lastOnFootView, out CameraView a) ? a : CameraView.FirstPerson,
            LastVehicle = Enum.TryParse(lastVehicleView, out CameraView b) ? b : CameraView.FirstPerson,
        };

        public void StoreViewState(ViewState state)
        {
            lastOnFootView = state.LastOnFoot.ToString();
            lastVehicleView = state.LastVehicle.ToString();
        }
    }

    public static class LocalSettingsStore
    {
        public const string FileName = "settings.json";

        /// <summary>Solo para pruebas: apunta el archivo a otra carpeta para no tocar el del jugador real.</summary>
        public static string PathOverride { get; set; }

        public static string Path => PathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, FileName);

        private static LocalSettings _current;

        public static LocalSettings Current => _current ??= Load(Path);

        public static void ReloadFromDisk() => _current = Load(Path);

        public static void SaveCurrent() => Save(Path, Current);

        public static LocalSettings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var loaded = JsonUtility.FromJson<LocalSettings>(File.ReadAllText(path));
                    if (loaded != null)
                    {
                        loaded.Sanitize();
                        return loaded;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"[Código 4] No se pudieron leer las preferencias ({ex.Message}). Se usan las de fábrica.");
            }
            return new LocalSettings();
        }

        public static void Save(string path, LocalSettings settings)
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(settings, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Perder una preferencia no debe interrumpir una partida.
                Debug.LogWarning($"[Código 4] No se pudieron guardar las preferencias ({ex.Message}).");
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _current = null;
            PathOverride = null;
        }
    }
}
