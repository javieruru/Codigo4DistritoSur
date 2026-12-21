using System;
using System.Collections;
using System.IO;
using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Codigo4.UI
{
    /// <summary>
    /// Recorrido automático para probar el .exe real (solo con <c>--c4-selftest</c>): pasa por el menú con las mismas
    /// funciones que usan los botones, entra al turno, cambia de vista, saca capturas y cierra. Registra cada paso.
    /// NO prueba el teclado físico: eso se cubre con las pruebas de PlayMode con un teclado simulado.
    /// <c>--c4-shots=&lt;carpeta&gt;</c> elige dónde dejar las capturas.
    /// </summary>
    public sealed class SelfTestRunner : MonoBehaviour
    {
        private string _shots;
        private bool _failed;

        public void Run(BootstrapScreen menu)
        {
            DontDestroyOnLoad(gameObject);
            foreach (var arg in Environment.GetCommandLineArgs())
                if (arg.StartsWith("--c4-shots=", StringComparison.Ordinal)) _shots = arg.Substring("--c4-shots=".Length).Trim('"');
            if (!string.IsNullOrEmpty(_shots)) Directory.CreateDirectory(_shots);
            StartCoroutine(Sequence(menu));
        }

        private IEnumerator Sequence(BootstrapScreen menu)
        {
            yield return Wait(1.0f);
            yield return Shot("1-menu-principal");

            menu.Show(MenuScreen.Play);
            yield return Wait(0.4f);
            yield return Shot("2-jugar");

            menu.Show(MenuScreen.Solo);
            yield return Wait(0.4f);
            yield return Shot("3-solitario");

            menu.Show(MenuScreen.Settings);
            yield return Wait(0.4f);
            yield return Shot("4-configuracion");

            menu.Show(MenuScreen.Controls);
            yield return Wait(0.4f);
            yield return Shot("5-controles");

            menu.Show(MenuScreen.Solo);
            menu.StartTurn();
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == SceneNames.Comisaria);
            yield return Wait(1.5f);

            var player = FindAnyObjectByType<PlayerController>();
            Check(player != null, "Hay un jugador en la comisaría");
            if (player == null) { Finish(); yield break; }

            var rig = player.CameraRig;
            Check(rig.CurrentView == CameraView.FirstPerson, $"Empieza en primera persona (vista actual: {rig.CurrentView})");
            Check(Camera.allCamerasCount == 1, $"Una sola cámara real activa (hay {Camera.allCamerasCount})");
            Check(FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length == 1, "Un solo AudioListener");
            yield return Shot("6-primera-persona");

            player.ApplyLook(new Vector2(160f, 40f));
            player.ApplyMove(Vector2.up, 1.0f); // ~3 m hacia adelante: deja espacio libre detrás para la tercera persona
            yield return Wait(0.4f);
            yield return Shot("7-mirando-a-la-derecha");

            rig.ToggleView();
            yield return Wait(1.0f);
            Check(rig.CurrentView == CameraView.ThirdPerson, $"V pasa a tercera persona (vista actual: {rig.CurrentView})");
            yield return Shot("8-tercera-persona");

            rig.ToggleView();
            yield return Wait(0.6f);
            Check(rig.CurrentView == CameraView.FirstPerson, "V vuelve a primera persona");

            Finish();
        }

        private static IEnumerator Wait(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(_shots)) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(_shots, name + ".png"));
            yield return new WaitForEndOfFrame();
            yield return null;
            yield return null;
        }

        private void Check(bool ok, string what)
        {
            if (!ok) _failed = true;
            Debug.Log($"[Código 4][selftest] {(ok ? "OK " : "FALLA")} {what}");
        }

        private void Finish()
        {
            Debug.Log($"[Código 4][selftest] Terminado: {(_failed ? "CON FALLAS" : "todo en orden")}.");
            Application.Quit(_failed ? 1 : 0);
        }
    }
}
