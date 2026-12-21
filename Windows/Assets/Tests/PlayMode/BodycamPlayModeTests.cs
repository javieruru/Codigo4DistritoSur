using System.Collections;
using System.Text.RegularExpressions;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using Codigo4.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Codigo4.Tests
{
    /// <summary>
    /// Vestuario, casillero, base de carga y bodycam con la escena real y un teclado y un mouse SIMULADOS.
    /// El recorrido de la recepción al casillero se camina de verdad (W y colisiones); en el resto, para ir más rápido,
    /// se coloca al agente junto al objeto y se usan las teclas E, B y V.
    /// </summary>
    public class BodycamPlayModeTests : PlayModeFixture
    {
        // Junto al casillero 04 mirando al norte, y frente a la base de carga mirando al este.
        private static readonly Vector3 LockerSpot = new Vector3(11.76f, 0.05f, 6.9f);
        private static readonly Vector3 DockSpot = new Vector3(13.4f, 0.05f, 4.2f);

        // ── Ayudas ──

        private static IEnumerator EnterTurn()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
        }

        private static InteractionSensor Sensor => Player.GetComponent<InteractionSensor>();
        private static AgentGear Gear => Player.GetComponent<AgentGear>();
        private static PlayerCameraRig Rig => Player.CameraRig;
        private static TurnSceneHost Host => Object.FindAnyObjectByType<TurnSceneHost>();
        private static LockerInteractable Locker => Object.FindAnyObjectByType<LockerInteractable>();
        private static BodycamDock Dock => Object.FindAnyObjectByType<BodycamDock>();

        private static IEnumerator StandAt(Vector3 spot, float yaw)
        {
            Teleport(Player, spot, yaw);
            yield return Frames(2);
        }

        /// <summary>Camina de verdad con W hasta un punto del plano (x, z), girando hacia él en cada cuadro.</summary>
        private IEnumerator WalkTo(float x, float z, float timeout = 10f)
        {
            var player = Player;
            var end = Time.realtimeSinceStartup + timeout;
            Press(_keyboard.wKey);
            while (true)
            {
                var p = player.transform.position;
                var delta = new Vector2(x - p.x, z - p.z);
                if (delta.magnitude <= 0.15f) break;
                if (Time.realtimeSinceStartup > end)
                {
                    Release(_keyboard.wKey);
                    Assert.Fail($"No llegó a ({x:0.0}; {z:0.0}): quedó en ({p.x:0.00}; {p.z:0.00}). Algo lo frena en el camino.");
                }
                player.SetYaw(Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg);
                yield return null;
            }
            Release(_keyboard.wKey);
            yield return null;
        }

        /// <summary>Casillero → chaleco → base de carga → bodycam, todo con la tecla E.</summary>
        private IEnumerator Equip()
        {
            yield return StandAt(LockerSpot, 0f);
            yield return Tap(_keyboard.eKey); // abrir
            yield return Tap(_keyboard.eKey); // tomar el chaleco
            yield return Tap(_keyboard.eKey); // cerrar
            yield return StandAt(DockSpot, 90f);
            yield return Tap(_keyboard.eKey); // retirar la bodycam
            Assert.IsTrue(Gear.Equipment.VestWorn && Gear.Equipment.BodycamWorn, "La preparación no pudo equipar la bodycam.");
        }

        private IEnumerator ViewTo(CameraView target)
        {
            for (var i = 0; i < 4 && Rig.CurrentView != target; i++) yield return Tap(_keyboard.vKey);
            Assert.AreEqual(target, Rig.CurrentView);
        }

        // ── La escena ──

        [UnityTest]
        public IEnumerator La_comisaria_tiene_el_vestuario_el_casillero_de_la_Unidad_4_y_la_base_de_carga()
        {
            yield return EnterTurn();

            Assert.IsNotNull(GameObject.Find("Comisaria_Vestuario"));
            Assert.IsNotNull(GameObject.Find("Casillero_04_Unidad4"), "Falta el casillero 04.");
            for (var n = 1; n <= 6; n++)
                if (n != 4) Assert.IsNotNull(GameObject.Find($"Casillero_{n:00}"), $"Falta el casillero {n:00}.");
            Assert.IsNotNull(Locker);
            Assert.AreEqual(4, Dock.Dock.Slots);
            Assert.AreEqual(4, Dock.Dock.Available, "Empieza con las cuatro bodycams en la base.");
            Assert.IsFalse(Gear.Equipment.VestWorn);
            Assert.IsFalse(Gear.Equipment.BodycamWorn);
            Assert.IsFalse(Gear.BodycamVisible);
            Assert.IsFalse(Gear.VestVisible);
        }

        [UnityTest]
        public IEnumerator Se_camina_de_la_recepcion_al_casillero_por_la_puerta_del_vestuario()
        {
            yield return EnterTurn();

            // Recepción → puerta este → pasillo → puerta del vestuario → rodeando el banco → casillero 04.
            foreach (var (x, z) in new[] { (0f, 0f), (11f, 0f), (11f, 3f), (9.4f, 4.6f), (9.4f, 6.9f), (11.76f, 6.9f) })
                yield return WalkTo(x, z);

            Player.SetYaw(0f);
            yield return Frames(2);
            Assert.AreEqual("Abrir casillero", Sensor.Prompt.Text, "Al llegar al casillero 04 se ofrece abrirlo.");
        }

        // ── Casillero ──

        [UnityTest]
        public IEnumerator El_casillero_se_abre_se_toma_el_chaleco_y_se_cierra_con_E()
        {
            yield return EnterTurn();
            yield return StandAt(LockerSpot, 0f);
            var locker = Locker;

            Assert.AreEqual("Abrir casillero", Sensor.Prompt.Text);
            Assert.AreEqual("E — Abrir casillero", Host.PromptPlain, "El HUD muestra la tecla y la acción.");
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(locker.IsOpen);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(locker.OpenAngle, locker.DoorAngle, 1f, "La puerta terminó de abrirse.");

            Assert.AreEqual("Tomar el chaleco", Sensor.Prompt.Text);
            Assert.IsFalse(Gear.Equipment.VestWorn);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Gear.Equipment.VestWorn);
            Assert.IsTrue(Gear.VestVisible, "El chaleco se ve puesto.");
            Assert.IsFalse(locker.VestAvailable, "El chaleco ya no está en el casillero.");
            Assert.AreEqual("Cerrar casillero", Sensor.Prompt.Text);

            yield return Tap(_keyboard.eKey);
            Assert.IsFalse(locker.IsOpen);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(0f, locker.DoorAngle, 1f, "La puerta volvió a cerrarse.");
            Assert.AreEqual("Abrir casillero", Sensor.Prompt.Text);
        }

        [UnityTest]
        public IEnumerator Una_pared_en_medio_tapa_el_objeto_y_no_se_ofrece_la_accion()
        {
            yield return EnterTurn();

            // Control: del lado de adentro, a la misma distancia, el casillero sí se ofrece.
            yield return StandAt(new Vector3(11.76f, 0.05f, 7.0f), 0f);
            Assert.AreEqual("Abrir casillero", Sensor.Prompt.Text);

            // Del lado de afuera de la pared norte, mirando hacia el casillero: la pared lo tapa.
            yield return StandAt(new Vector3(11.76f, 0.05f, 9.5f), 180f);
            Assert.IsNull(Sensor.Current, "La pared norte tapa el casillero.");
            Assert.IsTrue(Sensor.Prompt.IsEmpty);
        }

        // ── Base de carga y bodycam ──

        [UnityTest]
        public IEnumerator La_base_de_carga_pide_el_chaleco_primero()
        {
            yield return EnterTurn();
            yield return StandAt(DockSpot, 90f);

            Assert.AreEqual("Retirar una bodycam", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);

            Assert.IsFalse(Gear.Equipment.BodycamWorn, "Sin chaleco no hay dónde engancharla.");
            Assert.AreEqual(4, Dock.Dock.Available);
            StringAssert.Contains("chaleco", Gear.LastMessage);
            StringAssert.Contains("chaleco", Host.ToastPlain, "El aviso también sale en pantalla.");
        }

        [UnityTest]
        public IEnumerator Flujo_completo_de_equipo_encender_ver_el_indicador_y_oir_el_pitido()
        {
            yield return EnterTurn();
            yield return Equip();
            var gear = Gear;
            var beeper = gear.Beeper;

            Assert.AreEqual(3, Dock.Dock.Available, "Una bodycam salió de la base.");
            Assert.IsTrue(gear.BodycamVisible, "La bodycam se ve enganchada en el chaleco.");
            Assert.AreEqual("Devolver la bodycam a la base", Sensor.Prompt.Text);
            Assert.IsFalse(gear.Equipment.BodycamRecording, "Sale apagada.");
            Assert.IsFalse(gear.RecLedLit);
            Assert.AreEqual(0, beeper.PlayedCount);

            // B enciende: pitido de inicio, luz roja, tramo abierto en la línea de tiempo.
            var before = GameClock.Current.TotalSeconds;
            yield return Tap(_keyboard.bKey);
            var after = GameClock.Current.TotalSeconds;
            Assert.IsTrue(gear.Equipment.BodycamRecording);
            Assert.IsTrue(gear.RecLedLit, "La luz REC del chasis se enciende.");
            Assert.AreEqual(1, beeper.PlayedCount);
            Assert.AreEqual(BeepKind.Start, beeper.LastKind);
            StringAssert.Contains("grabando", Host.GearLine);
            var span = gear.Equipment.BodycamTimeline.Spans[0];
            Assert.That(span.Start, Is.InRange(before, after), "El tramo empieza a la hora del juego en que se apretó B.");
            Debug.Log($"[Código 4][prueba] Fuente de audio sonando tras B: {beeper.IsPlaying} (depende de que la máquina tenga salida de audio).");

            // B apaga: pitido de parada y luz apagada.
            yield return Tap(_keyboard.bKey);
            Assert.IsFalse(gear.Equipment.BodycamRecording);
            Assert.IsFalse(gear.RecLedLit);
            Assert.AreEqual(2, beeper.PlayedCount);
            Assert.AreEqual(BeepKind.Stop, beeper.LastKind);
            Assert.IsNotNull(gear.Equipment.BodycamTimeline.Spans[0].End, "El tramo quedó cerrado.");
        }

        [UnityTest]
        public IEnumerator B_sin_bodycam_avisa_y_no_graba_ni_suena()
        {
            yield return EnterTurn();

            yield return Tap(_keyboard.bKey);

            Assert.IsFalse(Gear.Equipment.BodycamRecording);
            Assert.AreEqual(0, Gear.Beeper.PlayedCount);
            StringAssert.Contains("No llevás bodycam", Gear.LastMessage);
            Assert.AreEqual(0, Gear.Equipment.BodycamTimeline.Spans.Count);
        }

        [UnityTest]
        public IEnumerator El_pitido_es_audio_real_en_una_fuente_2D_del_propio_agente()
        {
            yield return EnterTurn();

            var source = Gear.Beeper.GetComponent<AudioSource>();
            Assert.IsFalse(source.playOnAwake);
            Assert.AreEqual(0f, source.spatialBlend, "El pitido sale de la cámara del propio agente: es 2D.");

            foreach (var kind in new[] { BeepKind.Start, BeepKind.Stop })
            {
                var clip = BodycamBeeper.ClipFor(kind);
                Assert.IsNotNull(clip);
                Assert.AreEqual(BeepSynth.DurationSeconds(kind), clip.length, 0.01f);
                var data = new float[clip.samples];
                Assert.IsTrue(clip.GetData(data, 0));
                var peak = 0f;
                foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
                Assert.Greater(peak, 0.3f, $"El pitido {kind} no es silencio.");
            }
            yield return null;
        }

        // ── Vista y grabación son cosas distintas ──

        [UnityTest]
        public IEnumerator Cambiar_de_vista_no_toca_la_grabacion_y_grabar_no_cambia_la_vista()
        {
            yield return EnterTurn();
            yield return Equip();
            var gear = Gear;

            yield return Tap(_keyboard.bKey);
            Assert.IsTrue(gear.Equipment.BodycamRecording);

            yield return ViewTo(CameraView.Bodycam);
            Assert.IsTrue(gear.Equipment.BodycamRecording, "Cambiar de vista no detiene la grabación.");
            Assert.AreEqual(1, gear.Equipment.BodycamTimeline.Spans.Count);

            yield return Tap(_keyboard.bKey);
            Assert.IsFalse(gear.Equipment.BodycamRecording);
            Assert.AreEqual(CameraView.Bodycam, Rig.CurrentView, "Apagar la bodycam no saca de su vista.");

            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView);
            yield return Tap(_keyboard.bKey);
            Assert.IsTrue(gear.Equipment.BodycamRecording, "Se puede grabar sin estar mirando por la bodycam.");
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView);
            Assert.AreEqual(2, gear.Equipment.BodycamTimeline.Spans.Count);
        }

        [UnityTest]
        public IEnumerator Sin_bodycam_puesta_V_no_ofrece_la_vista_de_bodycam_y_al_devolverla_se_vuelve_a_primera_persona()
        {
            yield return EnterTurn();

            // Sin bodycam: V alterna solo primera y tercera persona.
            for (var i = 0; i < 4; i++)
            {
                yield return Tap(_keyboard.vKey);
                Assert.AreNotEqual(CameraView.Bodycam, Rig.CurrentView);
            }

            yield return Equip();
            yield return ViewTo(CameraView.Bodycam);
            Assert.AreEqual(CameraView.Bodycam, Rig.CurrentView);

            // Devolverla a la base quita la vista de bodycam y lo recuerda.
            yield return Tap(_keyboard.eKey);
            Assert.IsFalse(Gear.Equipment.BodycamWorn);
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView);
            Assert.AreEqual(nameof(CameraView.FirstPerson), LocalSettingsStore.Load(LocalSettingsStore.Path).lastOnFootView);
            Assert.AreEqual(4, Dock.Dock.Available, "La bodycam volvió a la base.");
            Assert.IsFalse(Gear.BodycamVisible);
        }

        [UnityTest]
        public IEnumerator Al_ponerse_la_bodycam_la_vista_no_cambia_sola_aunque_la_ultima_haya_sido_bodycam()
        {
            LocalSettingsStore.Current.lastOnFootView = nameof(CameraView.Bodycam);
            LocalSettingsStore.SaveCurrent();
            LocalSettingsStore.ReloadFromDisk();

            yield return EnterTurn();
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView, "Sin bodycam, la última vista guardada no está disponible.");

            yield return Equip();
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView, "Ponerse la bodycam no cambia la cámara sola.");
            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.ThirdPerson, Rig.CurrentView, "V sigue avanzando en el ciclo.");
            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.Bodycam, Rig.CurrentView);
            Assert.AreEqual(nameof(CameraView.Bodycam), LocalSettingsStore.Load(LocalSettingsStore.Path).lastOnFootView);
        }

        // ── Cómo se ve ──

        [UnityTest]
        public IEnumerator El_equipo_se_ve_en_tercera_persona_y_no_tapa_la_primera_ni_la_bodycam()
        {
            yield return EnterTurn();
            yield return Equip();
            var vest = Player.transform.Find("Chaleco").GetComponent<Renderer>();
            var body = Player.transform.Find("Pecho/Bodycam_Equipo/Bodycam_Cuerpo").GetComponent<Renderer>();

            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, body.shadowCastingMode, "En primera persona la cámara del pecho no se dibuja.");

            yield return ViewTo(CameraView.ThirdPerson);
            Assert.AreEqual(ShadowCastingMode.On, body.shadowCastingMode, "En tercera persona se ve colocada en el pecho.");
            Assert.AreEqual(ShadowCastingMode.On, vest.shadowCastingMode, "Y el chaleco también.");

            yield return ViewTo(CameraView.Bodycam);
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, body.shadowCastingMode, "La bodycam no se ve a sí misma.");
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, vest.shadowCastingMode);
        }

        [UnityTest]
        public IEnumerator La_vista_de_bodycam_es_gran_angular_desde_el_pecho_con_una_sola_camara_y_un_solo_listener()
        {
            yield return EnterTurn();
            yield return Equip();
            yield return ViewTo(CameraView.Bodycam);
            yield return new WaitForSeconds(0.6f); // termina la mezcla de Cinemachine

            var rig = Rig;
            Assert.Greater(rig.BodycamCamera.Priority.Value, rig.FirstPersonCamera.Priority.Value);
            Assert.Greater(rig.BodycamCamera.Priority.Value, rig.ThirdPersonCamera.Priority.Value);
            Assert.Greater(rig.BodycamCamera.Lens.FieldOfView, rig.FirstPersonCamera.Lens.FieldOfView, "Gran angular: más abierta que los ojos.");

            var camera = Camera.main;
            Assert.AreEqual(rig.BodycamCamera.Lens.FieldOfView, camera.fieldOfView, 0.5f, "La cámara real muestra la lente de la bodycam.");
            var chestHeight = camera.transform.position.y - Player.transform.position.y;
            Assert.That(chestHeight, Is.InRange(1.2f, 1.5f), $"La bodycam está a la altura del pecho (está a {chestHeight:0.00} m); los ojos están a 1,62 m.");
            Assert.AreEqual(1, Camera.allCamerasCount, "Una sola cámara real por jugador local.");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length, "Un único AudioListener.");
        }

        [UnityTest]
        public IEnumerator La_bodycam_esta_estabilizada_sigue_solo_una_parte_del_cabeceo_y_suavizada()
        {
            yield return EnterTurn();
            yield return Equip();
            yield return ViewTo(CameraView.Bodycam);
            var rig = Rig;
            Assert.AreEqual(0f, rig.ChestPitch, 0.5f);

            // Mira 60° hacia abajo de golpe: el pecho no acompaña de golpe, y termina en una fracción del giro de la cabeza.
            Player.ApplyLook(new Vector2(0f, -600f));
            Assert.AreEqual(60f, Player.Pitch, 0.1f);
            yield return null;
            Assert.Less(rig.ChestPitch, 60f * PlayerCameraRig.ChestPitchFollow * 0.6f, "El pecho no salta de golpe: la imagen está suavizada.");

            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(60f * PlayerCameraRig.ChestPitchFollow, rig.ChestPitch, 0.5f, "Termina siguiendo solo una parte del giro de la cabeza.");
        }

        [UnityTest]
        public IEnumerator El_efecto_de_lente_solo_pesa_en_la_bodycam_y_se_puede_apagar()
        {
            yield return EnterTurn();
            yield return Equip();
            var lens = Rig.LensEffects;
            var cameraData = Camera.main.GetUniversalAdditionalCameraData();

            Assert.AreEqual(0f, lens.Weight, "En las demás vistas el volumen no pesa: la imagen es la de siempre.");
            Assert.IsFalse(cameraData.renderPostProcessing);

            yield return ViewTo(CameraView.Bodycam);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(1f, lens.Weight, 0.01f, "En la bodycam el volumen pesa por completo.");
            Assert.IsTrue(cameraData.renderPostProcessing);

            yield return Tap(_keyboard.vKey); // primera persona
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, lens.Weight, 0.01f);
            Assert.IsFalse(cameraData.renderPostProcessing, "El post-proceso se apaga cuando ya no hace falta.");

            // Opcional: con el ajuste apagado, la bodycam se ve sin efecto.
            LocalSettingsStore.Current.bodycamLensEffects = false;
            yield return ViewTo(CameraView.Bodycam);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, lens.Weight, 0.01f);
            Assert.AreEqual(CameraView.Bodycam, Rig.CurrentView);
        }

        [UnityTest]
        public IEnumerator El_estampado_de_la_bodycam_muestra_hora_y_agente_y_REC_solo_si_graba()
        {
            yield return EnterTurn();
            yield return Equip();
            var host = Host;

            Assert.IsFalse(host.BodycamOsdVisible, "Fuera de la bodycam no hay estampado.");

            yield return ViewTo(CameraView.Bodycam);
            yield return Frames(2);
            Assert.IsTrue(host.BodycamOsdVisible);
            StringAssert.IsMatch(@"^2026-03-14 22:\d\d:\d\d -0300$", host.BodycamOsdTime, "Fecha, hora del juego y huso.");
            Assert.AreEqual("AGENTE   CENTINELA BODY 1 U4-0412", host.BodycamOsdId, "Sin nombre cargado: «AGENTE», el equipo y la serie.");
            Assert.IsTrue(host.BodycamOsdLogoVisible, "El logo de la marca está siempre en la esquina.");
            Assert.IsFalse(host.BodycamOsdRecVisible, "REC solo aparece si esa cámara graba.");

            yield return Tap(_keyboard.bKey);
            yield return Frames(2);
            Assert.IsTrue(host.BodycamOsdRecVisible);

            yield return Tap(_keyboard.bKey);
            yield return Frames(2);
            Assert.IsFalse(host.BodycamOsdRecVisible);

            // Graba, pero mira por los ojos: el estampado de la bodycam no se muestra.
            yield return Tap(_keyboard.bKey);
            yield return Tap(_keyboard.vKey);
            yield return Frames(2);
            Assert.IsTrue(Gear.Equipment.BodycamRecording);
            Assert.IsFalse(host.BodycamOsdVisible);
        }

        // ── Reloj y pausa ──

        [UnityTest]
        public IEnumerator La_hora_del_juego_corre_y_se_detiene_con_la_pausa()
        {
            yield return EnterTurn();
            var clock = GameClock.Current;
            Assert.IsNotNull(clock);
            Assert.AreEqual(GameClock.DefaultStartSeconds, clock.TotalSeconds, 5d, "El turno empieza a las 22:15.");

            var t0 = clock.TotalSeconds;
            yield return new WaitForSeconds(0.5f);
            Assert.That(clock.TotalSeconds - t0, Is.InRange(0.3d, 1.0d));

            Host.OpenPause();
            yield return null;
            var paused = clock.TotalSeconds;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(paused, clock.TotalSeconds, 0.001d, "Con la pausa el reloj del juego se detiene.");
            Host.ClosePause();
        }

        [UnityTest]
        public IEnumerator Con_la_pausa_abierta_E_y_B_no_hacen_nada()
        {
            yield return EnterTurn();
            yield return Equip();

            Host.OpenPause();
            yield return Frames(2);
            yield return Tap(_keyboard.bKey);
            Assert.IsFalse(Gear.Equipment.BodycamRecording, "B no graba con la pausa abierta.");

            yield return StandAt(LockerSpot, 0f);
            yield return Tap(_keyboard.eKey);
            Assert.IsFalse(Locker.IsOpen, "E no abre el casillero con la pausa abierta.");
            Assert.IsTrue(Sensor.Prompt.IsEmpty, "Sin juego en marcha no hay acción para mostrar.");

            Host.ClosePause();
            yield return Frames(2);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Locker.IsOpen, "Al reanudar, E vuelve a funcionar.");
        }

        [UnityTest]
        public IEnumerator Con_el_nombre_cargado_el_estampado_muestra_inicial_y_apellido()
        {
            LocalSettingsStore.Current.agentFirstName = "Ana";
            LocalSettingsStore.Current.agentLastName = "Prueba";
            yield return EnterTurn();
            yield return Equip();

            yield return ViewTo(CameraView.Bodycam);
            yield return Frames(2);
            Assert.AreEqual("A. PRUEBA   CENTINELA BODY 1 U4-0412", Host.BodycamOsdId);

            // Cambiar el nombre en Configuración se nota en el estampado siguiente, sin reiniciar.
            LocalSettingsStore.Current.agentFirstName = "Zoe";
            yield return Frames(2);
            Assert.AreEqual("Z. PRUEBA   CENTINELA BODY 1 U4-0412", Host.BodycamOsdId);
        }

        [UnityTest]
        public IEnumerator La_fecha_del_estampado_avanza_al_dia_siguiente_pasada_la_medianoche()
        {
            yield return EnterTurn();
            yield return Equip();
            yield return ViewTo(CameraView.Bodycam);
            yield return Frames(2);
            StringAssert.StartsWith("2026-03-14 22:", Host.BodycamOsdTime);

            // Dos horas y media después: 00:45 del día siguiente.
            GameClock.Current.Advance(2.5d * 3600d);
            yield return Frames(2);
            StringAssert.StartsWith("2026-03-15 00:", Host.BodycamOsdTime);
        }

        // ── Configuración ──

        [UnityTest]
        public IEnumerator Configuracion_guarda_el_nombre_del_agente_y_muestra_como_se_vera_en_la_camara()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            Click("Btn_Configuracion");

            var first = GameObject.Find("Fld_Nombre").GetComponent<InputField>();
            var last = GameObject.Find("Fld_Apellido").GetComponent<InputField>();
            var preview = GameObject.Find("VistaPreviaAgente").GetComponent<Text>();
            StringAssert.EndsWith("AGENTE", preview.text, "Sin nombre cargado se ve «AGENTE».");
            Assert.AreEqual(UnityEngine.UI.Navigation.Mode.None, first.navigation.mode, "Escribir W A S D no mueve la selección.");
            Assert.AreEqual(AgentIdentity.MaxNameLength, first.characterLimit);

            first.text = "beatriz";
            last.text = "roldán  <x>";
            StringAssert.EndsWith("B. ROLDÁN X", preview.text);

            Click("Btn_Volver");
            yield return null;

            var saved = LocalSettingsStore.Load(LocalSettingsStore.Path);
            Assert.AreEqual("beatriz", saved.agentFirstName);
            Assert.AreEqual("roldán x", saved.agentLastName, "Lo que no es una letra se descarta.");
            Assert.AreEqual("B. ROLDÁN X", AgentIdentity.StampName(saved));

            // Al volver a abrir Configuración, los campos traen lo guardado.
            Click("Btn_Configuracion");
            Assert.AreEqual("beatriz", GameObject.Find("Fld_Nombre").GetComponent<InputField>().text);
        }

        [UnityTest]
        public IEnumerator Configuracion_permite_apagar_el_efecto_de_lente_y_lo_guarda()
        {
            yield return LoadScene(SceneNames.Bootstrap);
            Click("Btn_Configuracion");

            var toggle = GameObject.Find("Tgl_EfectoLenteBodycam").GetComponent<Toggle>();
            Assert.IsTrue(toggle.isOn, "Viene activado de fábrica.");
            toggle.isOn = false;
            Click("Btn_Volver");

            Assert.IsFalse(LocalSettingsStore.Load(LocalSettingsStore.Path).bodycamLensEffects);
            yield return null;
        }
    }
}
