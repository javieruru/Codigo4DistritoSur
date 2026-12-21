using System;
using System.Collections;
using System.IO;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using Codigo4.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Codigo4.Tests
{
    /// <summary>
    /// Menú, comisaría, cámaras y movimiento con las escenas reales y un teclado y un mouse SIMULADOS
    /// (InputTestFixture). Prueban el camino acción de entrada → comportamiento; no prueban un teclado físico.
    /// </summary>
    public class MenuAndTurnPlayModeTests : InputTestFixture
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private string _tmp;

        public override void Setup()
        {
            base.Setup();
            _tmp = Path.Combine(Path.GetTempPath(), "c4play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);

            // Nunca leer ni pisar las preferencias ni las teclas del jugador real.
            LocalSettingsStore.PathOverride = Path.Combine(_tmp, "settings.json");
            LocalSettingsStore.ReloadFromDisk();
            ControlsStore.PathOverride = Path.Combine(_tmp, "controls.json");
            LocalControls.Reset();
            GameSession.Reset();
            Time.timeScale = 1f;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;
            LocalControls.Reset();
            GameSession.Reset();
            LocalSettingsStore.PathOverride = null;
            ControlsStore.PathOverride = null;
            base.TearDown();
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        // ── Ayudas ──

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static IEnumerator LoadScene(string name)
        {
            SceneManager.LoadScene(name);
            yield return null;
            yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
        }

        private static void Click(string buttonName)
        {
            var go = GameObject.Find(buttonName);
            Assert.IsNotNull(go, $"No hay un botón visible llamado {buttonName}.");
            go.GetComponent<Button>().onClick.Invoke();
        }

        private IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        private static PlayerController Player => UnityEngine.Object.FindAnyObjectByType<PlayerController>();

        private static void Teleport(PlayerController player, Vector3 position, float yaw = 0f)
        {
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            body.enabled = true;
        }

        // ── Menú ──

        [UnityTest]
        public IEnumerator Jugar_Solitario_Iniciar_turno_lleva_a_la_comisaria()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            var menu = UnityEngine.Object.FindAnyObjectByType<BootstrapScreen>();
            Assert.AreEqual(MenuScreen.Main, menu.Current);
            Assert.AreEqual(InputContext.UI, LocalControls.Context, "En el menú solo está activo el mapa de interfaz.");

            Click("Btn_Jugar");
            Assert.AreEqual(MenuScreen.Play, menu.Current);
            Click("Btn_Modo_Solo");
            Assert.AreEqual(MenuScreen.Solo, menu.Current);
            Click("Btn_IniciarTurno");

            var limit = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name != SceneNames.Comisaria && Time.realtimeSinceStartup < limit) yield return null;
            yield return Frames(3);

            Assert.AreEqual(SceneNames.Comisaria, SceneManager.GetActiveScene().name);
            Assert.AreEqual(GameMode.Solo, GameSession.Mode);
            Assert.IsTrue(GameSession.StartedFromMenu);
            Assert.IsNotNull(Player, "Hay un jugador en la comisaría.");
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context, "En el turno solo está activo el mapa «a pie».");
        }

        [UnityTest]
        public IEnumerator Los_modos_que_faltan_dicen_Proximamente_y_no_arrancan()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            var menu = UnityEngine.Object.FindAnyObjectByType<BootstrapScreen>();

            Click("Btn_Jugar");
            foreach (var mode in new[] { GameMode.SoloConBots, GameMode.CooperativoOnline, GameMode.CooperativoOnlineConBots })
            {
                Click("Btn_Modo_" + mode);
                StringAssert.StartsWith("Próximamente", menu.StatusLabel.text, mode.ToString());
                Assert.AreEqual(MenuScreen.Play, menu.Current, mode + " no debe avanzar.");
            }
            yield return Frames(2);
            Assert.AreEqual(SceneNames.Bootstrap, SceneManager.GetActiveScene().name);
            Assert.IsFalse(GameSession.StartedFromMenu);
        }

        [UnityTest]
        public IEnumerator Esc_vuelve_atras_en_el_menu_sin_salir_del_juego()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            var menu = UnityEngine.Object.FindAnyObjectByType<BootstrapScreen>();

            Click("Btn_Jugar");
            Click("Btn_Modo_Solo");
            Assert.AreEqual(MenuScreen.Solo, menu.Current);

            yield return Tap(_keyboard.escapeKey);
            Assert.AreEqual(MenuScreen.Play, menu.Current);
            yield return Tap(_keyboard.escapeKey);
            Assert.AreEqual(MenuScreen.Main, menu.Current);
            yield return Tap(_keyboard.escapeKey);
            Assert.AreEqual(MenuScreen.Main, menu.Current, "Esc en el menú principal no hace nada.");
        }

        [UnityTest]
        public IEnumerator La_configuracion_guarda_la_sensibilidad_y_la_muestra_al_volver()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            var menu = UnityEngine.Object.FindAnyObjectByType<BootstrapScreen>();

            Click("Btn_Configuracion");
            Assert.AreEqual(MenuScreen.Settings, menu.Current);
            var slider = GameObject.Find("Sld_Sensibilidad").GetComponent<Slider>();
            slider.value = 2.2f;
            Click("Btn_Volver");

            Assert.AreEqual(MenuScreen.Main, menu.Current);
            Assert.IsTrue(File.Exists(LocalSettingsStore.Path), "Las preferencias se guardan al salir de Configuración.");
            Assert.AreEqual(2.2f, LocalSettingsStore.Load(LocalSettingsStore.Path).mouseSensitivity, 1e-3f);
        }

        // ── Comisaría y cámaras ──

        [UnityTest]
        public IEnumerator La_comisaria_tiene_una_camara_un_AudioListener_y_arranca_en_primera_persona()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);

            Assert.AreEqual(1, Camera.allCamerasCount, "Una sola cámara real por jugador local.");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length, "Un único AudioListener.");
            Assert.AreEqual(CameraView.FirstPerson, Player.CameraRig.CurrentView);
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
        }

        [UnityTest]
        public IEnumerator V_alterna_primera_y_tercera_persona_y_la_ultima_vista_se_recuerda()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var rig = Player.CameraRig;

            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.ThirdPerson, rig.CurrentView);
            Assert.Greater(rig.ThirdPersonCamera.Priority.Value, rig.FirstPersonCamera.Priority.Value);

            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.FirstPerson, rig.CurrentView);

            yield return Tap(_keyboard.vKey); // queda en tercera persona
            Assert.AreEqual(CameraView.ThirdPerson, LocalSettingsStore.Load(LocalSettingsStore.Path).ToViewState().LastOnFoot,
                "La última vista a pie queda guardada en disco.");

            // «La cámara vuelve sola a mi última vista a pie»: al entrar de nuevo, arranca en tercera persona.
            yield return LoadScene(SceneNames.Bootstrap);
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            Assert.AreEqual(CameraView.ThirdPerson, Player.CameraRig.CurrentView);
        }

        [UnityTest]
        public IEnumerator En_tercera_persona_el_personaje_se_ve_y_en_primera_no()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var body = Player.transform.Find("Cuerpo").GetComponent<Renderer>();

            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly, body.shadowCastingMode, "En primera persona el cuerpo no se dibuja.");
            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, body.shadowCastingMode, "En tercera persona el cuerpo se ve.");
        }

        [UnityTest]
        public IEnumerator En_tercera_persona_la_camara_se_aleja_en_espacio_abierto()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(2);
            Teleport(Player, new Vector3(0f, 0.05f, 0.5f));
            yield return Tap(_keyboard.vKey);
            yield return new WaitForSeconds(1.2f);

            var distance = Vector3.Distance(Camera.main.transform.position, Player.Head.position);
            Assert.That(distance, Is.InRange(2.3f, 3.6f), $"Distancia de cámara en espacio abierto: {distance:0.00} m (configurada: 3).");
        }

        [UnityTest]
        public IEnumerator En_tercera_persona_la_camara_no_atraviesa_la_pared()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(2);

            // Contra la pared sur (cara interior en z = -6): sin colisión la cámara quedaría a z ≈ -8,5, fuera de la sala.
            Teleport(Player, new Vector3(0f, 0.05f, -5.5f));
            yield return Tap(_keyboard.vKey);
            yield return new WaitForSeconds(1.5f);

            var z = Camera.main.transform.position.z;
            Assert.Greater(z, -6.0f, $"La cámara quedó en z = {z:0.00}: atravesó la pared.");
        }

        [UnityTest]
        public IEnumerator Control_sin_colision_de_camara_la_misma_posicion_si_atraviesa_la_pared()
        {
            // Prueba de que la anterior mide algo real: apagando la colisión, la cámara sí queda detrás de la pared.
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(2);
            var follow = Player.CameraRig.ThirdPersonCamera.GetComponent<Unity.Cinemachine.CinemachineThirdPersonFollow>();
            var obstacles = follow.AvoidObstacles;
            obstacles.Enabled = false;
            follow.AvoidObstacles = obstacles;

            Teleport(Player, new Vector3(0f, 0.05f, -5.5f));
            yield return Tap(_keyboard.vKey);
            yield return new WaitForSeconds(1.5f);

            Assert.Less(Camera.main.transform.position.z, -6.0f, "Sin colisión la cámara debería quedar fuera de la sala.");
        }

        // ── Movimiento ──

        [UnityTest]
        public IEnumerator W_camina_hacia_adelante_y_soltar_la_tecla_frena()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var start = Player.transform.position;

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(0.6f);
            Release(_keyboard.wKey);
            yield return Frames(2);
            var moved = Player.transform.position - start;

            Assert.Greater(moved.z, 0.8f, $"Debería haber avanzado hacia adelante (z +{moved.z:0.00}).");
            Assert.Less(Mathf.Abs(moved.x), 0.1f);

            var stopped = Player.transform.position;
            yield return Frames(10);
            Assert.AreEqual(stopped.z, Player.transform.position.z, 0.01f, "Sin teclas, no se mueve.");
        }

        [UnityTest]
        public IEnumerator El_mouse_gira_el_cuerpo_y_la_cabeza_con_limite_vertical()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var player = Player;
            var yaw0 = player.Yaw;

            Set(_mouse.delta, new Vector2(100f, 0f));
            yield return Frames(2);
            Assert.Greater(Mathf.DeltaAngle(yaw0, player.Yaw), 5f, "Mover el mouse a la derecha gira hacia la derecha.");

            // En el Input System, mover el mouse hacia arriba da Y positivo: se mira hacia arriba (rotación X negativa).
            for (var i = 0; i < 30; i++)
            {
                Set(_mouse.delta, new Vector2(0f, 500f));
                yield return null;
            }
            Assert.GreaterOrEqual(player.Pitch, -PlayerController.MaxPitch - 0.01f);
            Assert.Less(player.Pitch, -PlayerController.MaxPitch + 1f, "Mirar hacia arriba topa en el límite y no da la vuelta.");

            for (var i = 0; i < 60; i++)
            {
                Set(_mouse.delta, new Vector2(0f, -500f));
                yield return null;
            }
            Assert.LessOrEqual(player.Pitch, PlayerController.MaxPitch + 0.01f);
            Assert.Greater(player.Pitch, PlayerController.MaxPitch - 1f, "Mirar hacia abajo también topa en el límite.");
        }

        [UnityTest]
        public IEnumerator Cambiar_de_vista_no_interrumpe_el_movimiento()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(0.3f);
            var before = Player.transform.position.z;

            Press(_keyboard.vKey);
            yield return null;
            Release(_keyboard.vKey);
            yield return new WaitForSeconds(0.3f);
            var after = Player.transform.position.z;
            Release(_keyboard.wKey);

            Assert.Greater(after - before, 0.5f, "Siguió caminando mientras se cambiaba de vista.");
        }

        [UnityTest]
        public IEnumerator Las_teclas_del_vehiculo_no_hacen_nada_a_pie()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var rig = Player.CameraRig;
            var view = rig.CurrentView;

            // J (dashcam), I (motor) y K (sirena) solo existen en el mapa del vehículo, que no está activo.
            yield return Tap(_keyboard.jKey);
            yield return Tap(_keyboard.iKey);
            yield return Tap(_keyboard.kKey);

            Assert.AreEqual(view, rig.CurrentView);
            Assert.IsFalse(LocalControls.Map(ControlNames.Maps.Vehicle).enabled);
        }

        // ── Pausa ──

        [UnityTest]
        public IEnumerator Esc_pausa_el_turno_libera_el_cursor_y_Esc_o_Continuar_lo_reanudan()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var host = UnityEngine.Object.FindAnyObjectByType<TurnSceneHost>();
            // El bloqueo real del cursor no se comprueba acá: el editor sin ventana con foco no lo respeta.

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(host.IsPaused);
            Assert.AreEqual(InputContext.UI, LocalControls.Context);
            Assert.AreEqual(0f, Time.timeScale, "En solitario la pausa detiene el mundo.");

            // Con la pausa abierta, W no mueve ni V cambia la vista.
            var z = Player.transform.position.z;
            var view = Player.CameraRig.CurrentView;
            Press(_keyboard.wKey);
            yield return Tap(_keyboard.vKey);
            Release(_keyboard.wKey);
            Assert.AreEqual(z, Player.transform.position.z, 0.001f);
            Assert.AreEqual(view, Player.CameraRig.CurrentView);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsFalse(host.IsPaused);
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
            Assert.AreEqual(1f, Time.timeScale);

            // Otra vez, ahora con el botón «Continuar».
            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(host.IsPaused);
            Click("Btn_Continuar");
            Assert.IsFalse(host.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator Volver_al_menu_desde_la_pausa_restablece_el_tiempo_y_la_interfaz()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            var host = UnityEngine.Object.FindAnyObjectByType<TurnSceneHost>();

            host.OpenPause();
            yield return Frames(2);
            Click("Btn_VolverAlMenu");

            var limit = Time.realtimeSinceStartup + 10f;
            while (SceneManager.GetActiveScene().name != SceneNames.Bootstrap && Time.realtimeSinceStartup < limit) yield return null;
            yield return Frames(3);

            Assert.AreEqual(SceneNames.Bootstrap, SceneManager.GetActiveScene().name);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(InputContext.UI, LocalControls.Context);
            Assert.AreEqual(MenuScreen.Main, UnityEngine.Object.FindAnyObjectByType<BootstrapScreen>().Current);
        }
    }
}
