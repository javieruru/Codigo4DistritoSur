using System;
using System.Linq;
using Codigo4.Distribution;
using Codigo4.Input;
using UnityEngine;

namespace Codigo4.UI
{
    /// <summary>
    /// Pantalla provisional de Bootstrap.unity: título y versión instalada en una esquina.
    /// Llegar hasta acá cuenta como «llegar al menú»: se confirma la versión para el iniciador.
    /// El menú real (Jugar → Solitario → Iniciar turno) reemplaza esta pantalla en la entrega A.
    /// </summary>
    public sealed class BootstrapScreen : MonoBehaviour
    {
        /// <summary>Para pruebas de humo del .exe: cierra solo a los pocos segundos.</summary>
        public const string AutoQuitArgument = "--c4-autoquit";

        private float _quitAt = -1f;
        private GUIStyle _title;
        private GUIStyle _subtitle;
        private GUIStyle _corner;

        private void Start()
        {
            var confirmed = InstallInfo.ConfirmReachedMenu();
            Debug.Log($"[Código 4] Menú alcanzado. Versión {InstallInfo.Version}. Instalación administrada: {InstallInfo.IsManagedInstall}. Confirmada: {confirmed}.");
            ReportControls();

            if (Array.IndexOf(Environment.GetCommandLineArgs(), AutoQuitArgument) >= 0)
                _quitAt = Time.realtimeSinceStartup + 2f;
        }

        /// <summary>Deja en el registro si los controles de fábrica y los guardados cargaron (verificable en la compilación).</summary>
        private static void ReportControls()
        {
            try
            {
                var asset = ControlsStore.LoadDefaultAsset();
                var saved = ControlsStore.Load(asset, ControlsStore.DefaultPath);
                Debug.Log($"[Código 4] Controles cargados: {asset.actionMaps.Count} mapas ({string.Join(", ", asset.actionMaps.Select(m => m.name))}). Teclas guardadas del jugador: {saved}.");
                Destroy(asset);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Código 4] Los controles no cargaron: {ex.Message}");
            }
        }

        private void Update()
        {
            if (_quitAt > 0f && Time.realtimeSinceStartup >= _quitAt) Application.Quit();
        }

        private void OnGUI()
        {
            _title ??= new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _subtitle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _corner ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.LowerRight };

            GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 70), "CÓDIGO 4 — DISTRITO SUR", _title);
            GUI.Label(new Rect(0, Screen.height * 0.35f + 70, Screen.width, 30), "Puerto Sur · «Código 4» significa que la situación está bajo control", _subtitle);
            GUI.Label(new Rect(Screen.width - 260, Screen.height - 36, 250, 28), $"v{InstallInfo.Version}", _corner);
        }
    }
}
