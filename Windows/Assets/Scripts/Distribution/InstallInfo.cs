using System;
using System.IO;
using UnityEngine;

namespace Codigo4.Distribution
{
    /// <summary>
    /// Puente entre el juego y el iniciador externo (Windows/Tools/Updater). El juego NO actualiza nada:
    /// solo informa su versión y, al llegar al menú, deja la marca que el iniciador espera para dar por buena
    /// la versión nueva. Si no llega, el iniciador vuelve a la versión anterior.
    /// </summary>
    public static class InstallInfo
    {
        /// <summary>Carpeta interna del iniciador dentro de la instalación. Debe coincidir con SafePath.InternalDir del actualizador.</summary>
        public const string InternalDirName = ".c4";

        /// <summary>Misma versión que PlayerSettings.bundleVersion, la etiqueta de GitHub y el manifiesto.</summary>
        public static string Version => Application.version;

        /// <summary>En un jugador compilado: la carpeta que contiene el .exe (dataPath es «&lt;exe&gt;_Data»).</summary>
        public static string InstallRoot => RootFromDataPath(Application.dataPath);

        public static string RootFromDataPath(string dataPath) =>
            Path.GetDirectoryName(dataPath.TrimEnd('/', '\\')) ?? dataPath;

        /// <summary>Instalada por el iniciador (existe .c4). En el editor nunca: el actualizador no toca la carpeta de desarrollo.</summary>
        public static bool IsManagedInstall =>
            !Application.isEditor && Directory.Exists(Path.Combine(InstallRoot, InternalDirName));

        public static string ConfirmationFlagPath(string installRoot, string version) =>
            Path.Combine(installRoot, InternalDirName, "confirmed-" + version);

        /// <summary>Se llama al llegar al menú. Devuelve true si dejó la marca.</summary>
        public static bool ConfirmReachedMenu()
        {
            return IsManagedInstall && ConfirmReachedMenu(InstallRoot, Version);
        }

        /// <summary>Escribe la marca solo si la instalación está administrada (existe .c4). Pura: se prueba sin Unity en marcha.</summary>
        public static bool ConfirmReachedMenu(string installRoot, string version)
        {
            if (!Directory.Exists(Path.Combine(installRoot, InternalDirName))) return false;
            File.WriteAllText(ConfirmationFlagPath(installRoot, version), DateTime.UtcNow.ToString("O"));
            return true;
        }
    }
}
