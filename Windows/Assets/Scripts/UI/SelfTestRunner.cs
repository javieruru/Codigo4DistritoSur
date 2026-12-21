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

            // El recorrido cambia de vista y de equipo: que no pise las preferencias del jugador real.
            LocalSettingsStore.PathOverride = Path.Combine(Path.GetTempPath(), "c4-selftest-" + Guid.NewGuid().ToString("N"), LocalSettingsStore.FileName);
            LocalSettingsStore.ReloadFromDisk();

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

            yield return VestuarioSequence(player);
            Finish();
        }

        /// <summary>De la recepción al vestuario caminando, casillero, chaleco, base de carga, bodycam, REC y las tres vistas a pie.</summary>
        private IEnumerator VestuarioSequence(PlayerController player)
        {
            var rig = player.CameraRig;
            var sensor = player.GetComponent<InteractionSensor>();
            var gear = player.GetComponent<AgentGear>();
            Check(sensor != null && gear != null, "El jugador tiene sensor de interacción y equipo");
            if (sensor == null || gear == null) yield break;

            // Recepción → puerta este → pasillo → puerta del vestuario → rodeando el banco → casillero 04.
            foreach (var (x, z) in new[] { (0f, 0f), (11f, 0f), (11f, 3f), (9.4f, 4.6f), (9.4f, 6.9f), (11.76f, 6.9f) })
            {
                var ok = false;
                yield return WalkTo(player, x, z, result => ok = result);
                Check(ok, $"Llega caminando a ({x:0.0}; {z:0.0})");
                if (!ok) yield break;
            }

            player.SetYaw(0f);
            yield return Wait(0.4f);
            Check(sensor.Prompt.Text == "Abrir casillero", $"Ante el casillero 04 se ofrece abrirlo (aviso: «{sensor.Prompt.Text}»)");
            yield return Shot("9-casillero-cerrado");

            sensor.TryInteract();
            yield return Wait(0.9f);
            Check(sensor.Prompt.Text == "Tomar el chaleco", $"Con la puerta abierta se ofrece el chaleco (aviso: «{sensor.Prompt.Text}»)");
            yield return Shot("10-casillero-abierto");

            sensor.TryInteract(); // tomar el chaleco
            Check(gear.Equipment.VestWorn, "El chaleco queda puesto");
            sensor.TryInteract(); // cerrar

            // Base de carga: por el costado este del banco.
            foreach (var (x, z) in new[] { (13.5f, 6.9f), (13.4f, 4.2f) })
            {
                var ok = false;
                yield return WalkTo(player, x, z, result => ok = result);
                Check(ok, $"Llega caminando a ({x:0.0}; {z:0.0})");
                if (!ok) yield break;
            }
            player.SetYaw(90f);
            yield return Wait(0.4f);
            Check(sensor.Prompt.Text == "Retirar una bodycam", $"Ante la base se ofrece retirar una bodycam (aviso: «{sensor.Prompt.Text}»)");
            yield return Shot("11-base-de-carga");

            sensor.TryInteract();
            yield return Wait(0.3f);
            Check(gear.Equipment.BodycamWorn && gear.BodycamVisible, "La bodycam queda enganchada en el chaleco");
            Check(!gear.Equipment.BodycamRecording, "Sale apagada");

            gear.ToggleBodycamRecording();
            var beepPlayingNow = gear.Beeper != null && gear.Beeper.IsPlaying; // el pitido dura 0,25 s: se mira al instante
            yield return Wait(0.3f);
            Check(gear.Equipment.BodycamRecording && gear.RecLedLit, "Con B graba y se enciende la luz REC");
            Check(gear.Beeper != null && gear.Beeper.PlayedCount == 1 && gear.Beeper.LastKind == BeepKind.Start, "Se pidió el pitido de inicio");
            Debug.Log($"[Código 4][selftest] Fuente de audio sonando justo después de B: {beepPlayingNow} (depende de que la máquina tenga salida de audio; no se puede oír desde acá).");

            player.SetYaw(0f); // mira hacia el vestuario abierto: la tercera persona deja ver el pecho desde atrás
            rig.ToggleView();
            yield return Wait(1.1f);
            Check(rig.CurrentView == CameraView.ThirdPerson, "V pasa a tercera persona con la bodycam puesta");
            yield return Shot("12-tercera-persona-con-bodycam");
            yield return FrontShot(player, "12b-frente-con-bodycam-grabando");

            rig.ToggleView();
            yield return Wait(1.0f);
            Check(rig.CurrentView == CameraView.Bodycam, $"V pasa a la vista de bodycam (vista actual: {rig.CurrentView})");
            Check(Camera.allCamerasCount == 1, $"Sigue habiendo una sola cámara real (hay {Camera.allCamerasCount})");
            Check(FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length == 1, "Sigue habiendo un solo AudioListener");
            yield return Shot("13-vista-bodycam-grabando");

            gear.ToggleBodycamRecording();
            yield return Wait(0.4f);
            Check(!gear.Equipment.BodycamRecording && !gear.RecLedLit, "Con B se apaga y la luz REC también");
            yield return Shot("14-vista-bodycam-sin-REC");

            rig.ToggleView();
            yield return Wait(0.6f);
            Check(rig.CurrentView == CameraView.FirstPerson, "V vuelve a primera persona");
        }

        /// <summary>
        /// Captura de verificación desde el frente del agente (la tercera persona lo muestra de espaldas), con una cámara
        /// temporal que dibuja en una textura y se destruye enseguida. Sirve para ver el chaleco, la bodycam y la luz REC.
        /// </summary>
        private IEnumerator FrontShot(PlayerController player, string name)
        {
            if (string.IsNullOrEmpty(_shots)) yield break;

            const int width = 1280, height = 720;
            var target = new RenderTexture(width, height, 24);
            var go = new GameObject("CamaraDeVerificacion");
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 45f;
            camera.nearClipPlane = 0.05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
            camera.targetTexture = target;

            var p = player.transform.position;
            go.transform.position = p + player.transform.forward * 1.8f + Vector3.up * 1.45f;
            go.transform.LookAt(p + Vector3.up * 1.25f);

            yield return null;
            yield return new WaitForEndOfFrame();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), texture.EncodeToPNG());

            camera.targetTexture = null;
            Destroy(texture);
            target.Release();
            Destroy(target);
            Destroy(go);
            yield return null;
        }

        private static IEnumerator WalkTo(PlayerController player, float x, float z, Action<bool> done)
        {
            var end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end)
            {
                var p = player.transform.position;
                var delta = new Vector2(x - p.x, z - p.z);
                if (delta.magnitude <= 0.15f)
                {
                    done(true);
                    yield break;
                }
                player.SetYaw(Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg);
                player.ApplyMove(Vector2.up, Time.deltaTime);
                yield return null;
            }
            done(false);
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
