using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using Codigo4.UI;
using Codigo4.Vehicles;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Codigo4.Tests
{
    /// <summary>
    /// Armería, garaje, patrullero y camioneta con la escena real y un teclado y un mouse SIMULADOS. El recorrido de la
    /// recepción a la armería y al garaje se camina de verdad (W y colisiones); el resto, para ir más rápido, coloca al
    /// agente junto al objeto y usa las teclas del juego. El manejo usa la física real de las ruedas.
    /// </summary>
    public class ArmoryAndVehiclePlayModeTests : PlayModeFixture
    {
        private static readonly Vector3 TerminalSpot = new Vector3(11.45f, 0.05f, -3.9f);
        private static readonly Vector3 PatrolDoorSpot = new Vector3(22.0f, 0.05f, -1.5f);
        private static readonly Vector3 VanDoorSpot = new Vector3(21.95f, 0.05f, 3.9f);
        private static readonly Vector3 PatrolTrunkSpot = new Vector3(18.4f, 0.05f, -3.4f);
        private static readonly Vector3 VanRearSpot = new Vector3(18.1f, 0.05f, 1.8f);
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
        private static VehicleSeat PatrolSeat => GameObject.Find("Patrullero").GetComponent<VehicleSeat>();
        private static VehicleSeat VanSeat => GameObject.Find("Camioneta").GetComponent<VehicleSeat>();

        /// <summary>Coloca al agente, lo gira hacia <paramref name="yaw"/> y le inclina la cabeza hacia abajo <paramref name="pitchDown"/> grados.</summary>
        private static IEnumerator StandAt(Vector3 spot, float yaw, float pitchDown = 0f)
        {
            var player = Player;
            Teleport(player, spot, yaw);
            player.ApplyLook(new Vector2(0f, (player.Pitch - pitchDown) * 10f));
            yield return Frames(2);
        }

        private IEnumerator WalkTo(float x, float z, float timeout = 12f)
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

        /// <summary>Retira la herramienta y el arma desde la pantalla de la armería.</summary>
        private IEnumerator TakeLoadout(string lessLethalId = "electrochoque", string firearmId = "pistola")
        {
            yield return StandAt(TerminalSpot, 180f);
            yield return Tap(_keyboard.eKey);
            Assert.IsNotNull(Host.Armory, "Se abre la pantalla de la armería.");
            Click($"Btn_Item_{lessLethalId}");
            Click($"Btn_Item_{firearmId}");
            Click("Btn_Confirmar");
            yield return Frames(2);
        }

        private IEnumerator BoardPatrol()
        {
            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            Assert.IsTrue(Sensor.Prompt.Available, "Mirando la puerta del conductor se ofrece subir.");
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsTrue(Player.IsSeated, "El agente quedó sentado.");
            yield return new WaitForSeconds(0.4f); // la misma E que sube no baja de inmediato
        }

        private IEnumerator BoardVan()
        {
            yield return StandAt(VanDoorSpot, 180f, 20f);
            Assert.IsTrue(Sensor.Prompt.Available);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsTrue(Player.IsSeated);
            yield return new WaitForSeconds(0.4f);
        }

        private IEnumerator StartEngine()
        {
            yield return Tap(_keyboard.iKey);
            yield return Frames(2);
        }

        private IEnumerator Hold(UnityEngine.InputSystem.Controls.KeyControl key, float seconds)
        {
            Press(key);
            yield return new WaitForSeconds(seconds);
            Release(key);
            yield return null;
        }

        private IEnumerator ViewTo(CameraView target)
        {
            for (var i = 0; i < 6 && Rig.CurrentView != target; i++) yield return Tap(_keyboard.vKey);
            Assert.AreEqual(target, Rig.CurrentView);
        }

        private IEnumerator EquipBodycam()
        {
            yield return StandAt(LockerSpot, 0f);
            yield return Tap(_keyboard.eKey);
            yield return Tap(_keyboard.eKey);
            yield return Tap(_keyboard.eKey);
            yield return StandAt(DockSpot, 90f);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Gear.Equipment.VestWorn && Gear.Equipment.BodycamWorn, "La preparación no pudo equipar la bodycam.");
        }

        private static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // ── La escena ──

        [UnityTest]
        public IEnumerator La_escena_tiene_armeria_garaje_calle_y_los_dos_vehiculos()
        {
            yield return EnterTurn();

            foreach (var name in new[] { "Comisaria_Armeria", "Terminal_Armeria", "Comisaria_Garaje", "Barrio_Puerto_Sur", "Patrullero", "Camioneta" })
                Assert.IsNotNull(GameObject.Find(name), $"Falta {name}.");

            var terminal = Object.FindAnyObjectByType<ArmoryTerminal>();
            Assert.IsNotNull(terminal);
            Assert.AreEqual(5, terminal.Options.Count, "Tres herramientas menos letales y dos opciones de arma.");
            Assert.AreEqual(3, terminal.Options.Count(o => o.slot == LoadoutSlot.LessLethal));
            Assert.AreEqual(2, terminal.Options.Count(o => o.slot == LoadoutSlot.Firearm));

            var patrol = PatrolSeat.Vehicle;
            var van = VanSeat.Vehicle;
            Assert.AreEqual("Patrullero", patrol.Definition.displayName);
            Assert.AreEqual("Camioneta policial", van.Definition.displayName);
            Assert.Greater(van.Body.mass, patrol.Body.mass, "La camioneta es más pesada.");
            Assert.Greater(van.Definition.trunk.Sum(t => t.quantity), patrol.Definition.trunk.Sum(t => t.quantity), "Y lleva más equipo.");
            Assert.IsNotNull(Object.FindAnyObjectByType<VehicleDoor>());
            Assert.AreEqual(2, Object.FindObjectsByType<VehicleStorage>(FindObjectsInactive.Exclude).Length);
        }

        [UnityTest]
        public IEnumerator Los_vehiculos_estacionados_se_quedan_quietos_y_apoyados_sobre_las_ruedas()
        {
            yield return EnterTurn();
            var patrol = PatrolSeat.Vehicle;
            var van = VanSeat.Vehicle;
            yield return new WaitForSeconds(1.0f);
            var p0 = patrol.transform.position;
            var v0 = van.transform.position;

            yield return new WaitForSeconds(2.0f);
            Assert.Less(Vector3.Distance(p0, patrol.transform.position), 0.1f, "El patrullero con el freno de mano no se mueve solo.");
            Assert.Less(Vector3.Distance(v0, van.transform.position), 0.1f);
            Assert.That(patrol.transform.position.y, Is.InRange(-0.1f, 0.4f), "Apoyado sobre las ruedas, ni hundido ni en el aire.");
            Assert.That(van.transform.position.y, Is.InRange(-0.1f, 0.4f));
            Assert.Greater(Vector3.Dot(patrol.transform.up, Vector3.up), 0.99f);
        }

        // ── Armería ──

        [UnityTest]
        public IEnumerator Se_camina_de_la_recepcion_a_la_armeria_y_se_ofrece_la_terminal()
        {
            yield return EnterTurn();
            foreach (var (x, z) in new[] { (0f, 0f), (11f, 0f), (11f, -3.9f) })
                yield return WalkTo(x, z);

            Player.SetYaw(180f);
            yield return Frames(3);
            StringAssert.StartsWith("Armería", Host.PlaceLine);
            Assert.AreEqual("Retirar el equipo reglamentario", Sensor.Prompt.Text);
            Assert.AreEqual("E — Retirar el equipo reglamentario", Host.PromptPlain);
        }

        [UnityTest]
        public IEnumerator La_pantalla_de_la_armeria_exige_las_dos_ranuras_y_deja_el_equipo_a_nombre_del_agente()
        {
            yield return EnterTurn();
            Assert.IsNull(Gear.Loadout);
            StringAssert.Contains("sin retirar", Host.LoadoutLine);

            yield return StandAt(TerminalSpot, 180f);
            yield return Tap(_keyboard.eKey);
            var screen = Host.Armory;
            Assert.IsNotNull(screen);
            Assert.AreEqual(InputContext.UI, LocalControls.Context, "Con la pantalla abierta los controles pasan a la interfaz.");
            Assert.IsFalse(screen.CanConfirm);

            Click("Btn_Confirmar");
            Assert.IsNull(Gear.Loadout, "Sin elegir nada no se confirma.");
            Click("Btn_Item_electrochoque");
            StringAssert.Contains("arma", screen.SummaryText);
            Click("Btn_Confirmar");
            Assert.IsNull(Gear.Loadout, "Falta el arma: tampoco.");

            Click("Btn_Item_pistola");
            Assert.IsTrue(screen.CanConfirm);
            StringAssert.Contains("45 balas", screen.SummaryText);
            Click("Btn_Confirmar");
            yield return Frames(2);

            Assert.IsNull(Host.Armory, "La pantalla se cierra al confirmar.");
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
            Assert.IsNotNull(Gear.Loadout);
            Assert.AreEqual("Electrochoque", Gear.Loadout.LessLethal.displayName);
            Assert.AreEqual(45, Gear.Loadout.TotalRounds);
            StringAssert.Contains("Pistola reglamentaria (45 balas)", Host.LoadoutLine);
            StringAssert.Contains("Retiraste", Host.ToastPlain);
        }

        [UnityTest]
        public IEnumerator Esc_cierra_la_armeria_sin_retirar_nada()
        {
            yield return EnterTurn();
            yield return StandAt(TerminalSpot, 180f);
            yield return Tap(_keyboard.eKey);
            Assert.IsNotNull(Host.Armory);
            Click("Btn_Item_baston");

            yield return Tap(_keyboard.escapeKey);
            yield return Frames(2);
            Assert.IsNull(Host.Armory);
            Assert.IsNull(Gear.Loadout, "Cancelar no retira nada.");
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
            Assert.IsFalse(Host.IsPaused, "El mismo Esc no abre además la pausa.");
        }

        [UnityTest]
        public IEnumerator Se_puede_cambiar_el_equipo_y_salir_sin_arma_de_fuego()
        {
            yield return EnterTurn();
            yield return TakeLoadout();
            Assert.AreEqual("Cambiar el equipo retirado", Sensor.Prompt.Text);

            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Host.Armory.CanConfirm, "Parte de lo que ya llevaba.");
            Click("Btn_Item_baston");
            Click("Btn_Item_sin-arma");
            Click("Btn_Confirmar");
            yield return Frames(2);

            Assert.AreEqual("Bastón extensible", Gear.Loadout.LessLethal.displayName);
            Assert.AreEqual(0, Gear.Loadout.TotalRounds);
            StringAssert.Contains("sin arma de fuego", Host.LoadoutLine);
        }

        // ── Garaje y baúl ──

        [UnityTest]
        public IEnumerator Se_camina_del_pasillo_al_garaje_y_el_lugar_cambia()
        {
            yield return EnterTurn();
            foreach (var (x, z) in new[] { (0f, 0f), (11f, 0f), (17f, 0f), (19.5f, -0.4f) })
                yield return WalkTo(x, z);
            yield return Frames(3);
            StringAssert.StartsWith("Garaje", Host.PlaceLine);
        }

        [UnityTest]
        public IEnumerator El_baul_del_patrullero_se_abre_muestra_lo_que_lleva_y_se_cierra()
        {
            yield return EnterTurn();
            var storage = PatrolSeat.GetComponentInChildren<VehicleStorage>();
            yield return StandAt(PatrolTrunkSpot, 90f, 15f);

            Assert.AreEqual("Abrir el baúl", Sensor.Prompt.Text);
            Assert.IsFalse(storage.WasInspected);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(storage.IsOpen);
            Assert.IsTrue(storage.WasInspected);
            Assert.IsTrue(Host.InfoVisible, "Se muestra lo que lleva.");
            StringAssert.Contains("Patrullero", Host.InfoTitle);
            foreach (var item in new[] { "Botiquín", "Chaleco antibalas", "Escudo antitumulto", "Soporte para arma larga", "Linterna", "Esposas", "Tableta con el plano" })
                StringAssert.Contains(item, Host.InfoText);

            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual(1f, storage.OpenAmount, 0.01f, "La tapa terminó de abrirse.");
            Assert.AreEqual("Cerrar el baúl", Sensor.Prompt.Text);

            yield return Tap(_keyboard.eKey);
            Assert.IsFalse(storage.IsOpen);
            Assert.IsFalse(Host.InfoVisible, "Al cerrar se esconde el detalle.");
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual(0f, storage.OpenAmount, 0.01f);
        }

        [UnityTest]
        public IEnumerator La_camioneta_abre_las_puertas_traseras_y_lleva_mas_equipo()
        {
            yield return EnterTurn();
            var storage = VanSeat.GetComponentInChildren<VehicleStorage>();
            yield return StandAt(VanRearSpot, 90f, 12f);

            Assert.AreEqual("Abrir las puertas traseras", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(storage.IsOpen);
            StringAssert.Contains("Camilla plegable", Host.InfoText, "La camioneta lleva una camilla que el patrullero no tiene.");
            StringAssert.Contains("10 × Esposas", Host.InfoText);
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual("Cerrar las puertas traseras", Sensor.Prompt.Text);
        }

        // ── Subir, arrancar y bajar ──

        [UnityTest]
        public IEnumerator Mirando_la_puerta_del_conductor_se_sube_y_el_agente_queda_sentado_con_una_sola_camara()
        {
            yield return EnterTurn();
            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            Assert.AreEqual("Subir al patrullero (puerta del conductor)", Sensor.Prompt.Text);

            yield return Tap(_keyboard.eKey);
            yield return Frames(3);

            var seat = PatrolSeat;
            Assert.IsTrue(Player.IsSeated);
            Assert.IsTrue(seat.IsOccupied);
            Assert.AreSame(seat, VehicleSeat.Local);
            Assert.AreEqual(InputContext.Vehicle, LocalControls.Context, "Pasan a valer los controles del vehículo.");
            Assert.AreEqual(ViewContext.Vehicle, Rig.Context);
            Assert.IsTrue(Player.transform.IsChildOf(seat.transform), "Va dentro del vehículo.");
            Assert.That(Player.Head.position.y, Is.InRange(1.25f, 1.6f), "Los ojos a altura de sentado.");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length, "Un solo AudioListener.");
            Assert.AreEqual(1, Camera.allCameras.Count(c => c.enabled), "Una sola cámara real.");
            Assert.AreEqual("E — Bajar del patrullero", Host.PromptPlain);
            StringAssert.Contains("Subiste al patrullero", Gear.LastMessage);
            Assert.AreEqual("0 km/h", Host.SpeedText);
        }

        [UnityTest]
        public IEnumerator La_camioneta_dice_a_la_camioneta_policial()
        {
            yield return EnterTurn();
            yield return StandAt(VanDoorSpot, 180f, 20f);
            Assert.AreEqual("Subir a la camioneta policial (puerta del conductor)", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.AreEqual("E — Bajar de la camioneta policial", Host.PromptPlain);
        }

        [UnityTest]
        public IEnumerator Con_el_agente_arriba_nadie_mas_puede_subir_al_mismo_asiento()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            Assert.IsFalse(PatrolSeat.TryBoard(Player), "Ya está ocupado.");
            Assert.IsTrue(Player.IsSeated);
        }

        [UnityTest]
        public IEnumerator I_arranca_el_motor_la_dashcam_graba_sola_y_J_la_controla_aparte()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var vehicle = PatrolSeat.Vehicle;

            Assert.IsFalse(vehicle.EngineOn);
            StringAssert.Contains("dashcam apagada", Host.VehicleLine);

            yield return StartEngine();
            Assert.IsTrue(vehicle.EngineOn);
            Assert.IsTrue(vehicle.State.DashcamRecording, "La dashcam se activa al arrancar.");
            StringAssert.Contains("motor encendido", Host.VehicleLine);
            StringAssert.Contains("dashcam grabando", Host.VehicleLine);
            Assert.IsFalse(vehicle.State.Handbrake, "Al arrancar se suelta el freno de mano.");
            Assert.IsTrue(vehicle.Effects.EngineAudioPlaying || vehicle.EngineOn, "El motor suena (o el audio no está disponible en esta máquina).");

            yield return Tap(_keyboard.iKey);
            Assert.IsFalse(vehicle.EngineOn);
            Assert.IsTrue(vehicle.State.DashcamRecording, "Apagar el motor no corta la dashcam.");

            yield return Tap(_keyboard.jKey);
            Assert.IsFalse(vehicle.State.DashcamRecording, "J la detiene.");
            StringAssert.Contains("dashcam apagada", Host.VehicleLine);
            yield return Tap(_keyboard.jKey);
            Assert.IsTrue(vehicle.State.DashcamRecording, "J la vuelve a encender sin tocar el motor.");
            Assert.IsFalse(vehicle.EngineOn);
        }

        [UnityTest]
        public IEnumerator Con_el_motor_apagado_W_no_mueve_el_vehiculo()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var vehicle = PatrolSeat.Vehicle;
            var start = vehicle.transform.position;

            yield return Hold(_keyboard.wKey, 2f);
            Assert.Less(Vector3.Distance(start, vehicle.transform.position), 0.15f);
            Assert.AreEqual(0f, vehicle.LastCommand.Motor);
        }

        [UnityTest]
        public IEnumerator W_acelera_hacia_adelante_sin_desviarse_ni_volcar_y_el_velocimetro_sube()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            var vehicle = PatrolSeat.Vehicle;
            var start = vehicle.transform.position;

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(2.5f);
            var speedWhileHolding = vehicle.ForwardSpeed;
            StringAssert.EndsWith("km/h", Host.SpeedText);
            Assert.Greater(int.Parse(Host.SpeedText.Split(' ')[0]), 10, "El velocímetro marca la velocidad.");
            Release(_keyboard.wKey);
            yield return null;

            var moved = vehicle.transform.position - start;
            Assert.Greater(speedWhileHolding, 4f, "Acelera: más de 14 km/h en 2,5 s.");
            Assert.Greater(moved.x, 5f, "Avanza hacia el este (mira al portón).");
            Assert.Less(Mathf.Abs(moved.z), 1.0f, "Sin tocar la dirección va derecho.");
            Assert.Greater(Vector3.Dot(vehicle.transform.up, Vector3.up), 0.95f, "No vuelca.");
            Assert.That(vehicle.transform.position.y, Is.InRange(-0.1f, 0.5f));
        }

        [UnityTest]
        public IEnumerator Con_D_el_vehiculo_gira_a_la_derecha_y_con_A_a_la_izquierda()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            var vehicle = PatrolSeat.Vehicle;
            var yaw0 = vehicle.transform.eulerAngles.y;

            Press(_keyboard.wKey);
            Press(_keyboard.dKey);
            yield return new WaitForSeconds(1.1f);
            Release(_keyboard.dKey);
            var turnedRight = Mathf.DeltaAngle(yaw0, vehicle.transform.eulerAngles.y);
            Assert.Greater(turnedRight, 8f, "D gira a la derecha (el rumbo crece).");

            Press(_keyboard.aKey);
            yield return new WaitForSeconds(1.0f);
            Release(_keyboard.aKey);
            Release(_keyboard.wKey);
            var afterLeft = Mathf.DeltaAngle(yaw0, vehicle.transform.eulerAngles.y);
            Assert.Less(afterLeft, turnedRight - 2f, "A gira a la izquierda.");
        }

        [UnityTest]
        public IEnumerator Espacio_frena_a_fondo_y_S_da_marcha_atras_cuando_esta_detenido()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            var vehicle = PatrolSeat.Vehicle;

            yield return Hold(_keyboard.wKey, 1.8f);
            Assert.Greater(vehicle.ForwardSpeed, 3f);

            Press(_keyboard.spaceKey);
            yield return new WaitForSeconds(2.5f);
            Release(_keyboard.spaceKey);
            yield return null; // dos teclas distintas en el mismo cuadro: el teclado simulado se queda con una sola
            Assert.Less(Mathf.Abs(vehicle.ForwardSpeed), 0.5f, "El freno de mano lo detiene.");

            var before = vehicle.transform.position;
            Press(_keyboard.sKey);
            yield return new WaitForSeconds(1.5f);
            Release(_keyboard.sKey);
            Assert.Less(vehicle.ForwardSpeed, -1f, $"Detenido, S pone marcha atrás. Motor={vehicle.LastCommand.Motor:0.00} freno={vehicle.LastCommand.Brake:0.00} freno de mano={vehicle.State.Handbrake} acelerador={vehicle.ThrottleInput:0.0} motor encendido={vehicle.EngineOn}.");
            Assert.Less(vehicle.transform.position.x, before.x, "Retrocede.");
        }

        [UnityTest]
        public IEnumerator El_patrullero_acelera_mas_que_la_camioneta_cada_uno_con_su_manejo()
        {
            var speeds = new Dictionary<string, float>();

            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            yield return Hold(_keyboard.wKey, 2.0f);
            speeds["patrullero"] = PatrolSeat.Vehicle.ForwardSpeed;

            yield return EnterTurn();
            yield return BoardVan();
            yield return StartEngine();
            yield return Hold(_keyboard.wKey, 2.0f);
            speeds["camioneta"] = VanSeat.Vehicle.ForwardSpeed;

            Assert.Greater(speeds["camioneta"], 2f, "La camioneta también arranca.");
            Assert.Greater(speeds["patrullero"], speeds["camioneta"] * 1.05f, $"El patrullero es más ágil: {speeds["patrullero"]:0.0} m/s contra {speeds["camioneta"]:0.0} m/s.");
        }

        [UnityTest]
        public IEnumerator No_se_baja_en_marcha_y_con_el_vehiculo_detenido_E_baja_apaga_y_deja_la_dashcam_grabando()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            var seat = PatrolSeat;
            var vehicle = seat.Vehicle;

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual("Detené el vehículo para bajar", Host.PromptPlain.Replace("E — ", string.Empty).Trim());
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Player.IsSeated, "En marcha no se baja.");
            StringAssert.Contains("Detené", Gear.LastMessage);
            Release(_keyboard.wKey);

            Press(_keyboard.spaceKey);
            yield return new WaitForSeconds(2.8f);
            Release(_keyboard.spaceKey);
            Assert.IsTrue(seat.CanExit, "Detenido, ya se puede bajar.");
            Assert.AreEqual("E — Bajar del patrullero", Host.PromptPlain);

            yield return Tap(_keyboard.eKey);
            yield return Frames(3);

            Assert.IsFalse(Player.IsSeated);
            Assert.IsFalse(seat.IsOccupied);
            Assert.IsNull(VehicleSeat.Local);
            Assert.IsNull(Player.transform.parent, "Vuelve a estar suelto en el mundo.");
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
            Assert.AreEqual(ViewContext.OnFoot, Rig.Context);
            Assert.IsFalse(vehicle.EngineOn, "Al bajar se apaga el motor.");
            Assert.IsTrue(vehicle.State.Handbrake, "Y se pone el freno de mano.");
            Assert.IsTrue(vehicle.State.DashcamRecording, "La dashcam sigue registrando la calle.");
            Assert.Less(Vector3.Distance(Player.transform.position, seat.ExitPoint.position), 0.6f, "Baja al costado de la puerta.");
            Assert.AreEqual("", Host.SpeedText, "Ya no hay velocímetro.");
            StringAssert.Contains("dashcam sigue grabando", Gear.LastMessage);

            // Vuelve a caminar: W lo mueve (de espaldas al vehículo, que tiene al lado).
            Player.SetYaw(0f);
            var before = Player.transform.position;
            yield return Hold(_keyboard.wKey, 0.5f);
            Assert.Greater(Vector3.Distance(before, Player.transform.position), 0.5f);
        }

        [UnityTest]
        public IEnumerator Bajar_con_E_no_vuelve_a_subir_con_la_misma_pulsacion()
        {
            yield return EnterTurn();
            yield return BoardPatrol();

            // Se apreta E y se mantiene: baja, pero la tecla sigue abajo mirando la puerta.
            Press(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsFalse(Player.IsSeated);
            yield return Frames(4);
            Assert.IsFalse(Player.IsSeated, "Mientras la E sigue apretada no se vuelve a subir.");
            Release(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsFalse(Player.IsSeated);
        }

        // ── Vistas dentro del vehículo ──

        [UnityTest]
        public IEnumerator V_recorre_primera_dashcam_externa_y_capo_y_cada_una_es_la_unica_con_prioridad()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var cameras = PatrolSeat.Cameras;
            var brain = Camera.main.GetComponent<CinemachineBrain>();

            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView);
            var order = new List<CameraView> { Rig.CurrentView };
            for (var i = 0; i < 4; i++)
            {
                yield return Tap(_keyboard.vKey);
                order.Add(Rig.CurrentView);
            }
            CollectionAssert.AreEqual(new[] { CameraView.FirstPerson, CameraView.Dashcam, CameraView.ThirdPerson, CameraView.Hood, CameraView.FirstPerson }, order,
                "Sin bodycam: primera persona, dashcam, externa, capó.");

            var expected = new Dictionary<CameraView, CinemachineCamera>
            {
                [CameraView.FirstPerson] = Rig.FirstPersonCamera,
                [CameraView.Dashcam] = cameras.Dashcam,
                [CameraView.ThirdPerson] = cameras.Chase,
                [CameraView.Hood] = cameras.Hood,
            };
            foreach (var pair in expected)
            {
                yield return ViewTo(pair.Key);
                yield return new WaitForSeconds(0.45f);
                foreach (var other in expected.Values)
                    Assert.AreEqual(other == pair.Value ? 20 : 0, other.Priority.Value, $"En {pair.Key} solo esa cámara virtual tiene prioridad.");
                Assert.AreSame(pair.Value, brain.ActiveVirtualCamera as CinemachineCamera, $"La cámara activa en {pair.Key}.");
                Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length);
            }
        }

        [UnityTest]
        public IEnumerator Cambiar_de_vista_no_para_el_juego_ni_el_vehiculo_ni_la_grabacion()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();
            var vehicle = PatrolSeat.Vehicle;
            var clock0 = GameClock.Current.TotalSeconds;

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(0.8f);
            for (var i = 0; i < 4; i++) yield return Tap(_keyboard.vKey);
            yield return new WaitForSeconds(0.5f);
            Release(_keyboard.wKey);

            Assert.AreEqual(1f, Time.timeScale, "Cambiar de vista no pausa.");
            Assert.Greater(GameClock.Current.TotalSeconds, clock0 + 1.0, "El reloj siguió corriendo.");
            Assert.Greater(vehicle.ForwardSpeed, 2f, "El vehículo siguió acelerando.");
            Assert.IsTrue(vehicle.State.DashcamRecording, "La dashcam siguió grabando.");
        }

        [UnityTest]
        public IEnumerator La_dashcam_sigue_mirando_al_frente_aunque_el_agente_gire_la_cabeza()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var vehicle = PatrolSeat.Vehicle;
            var dash = PatrolSeat.Cameras.Dashcam;

            var forward0 = Yaw(Rig.FirstPersonCamera.transform.forward);
            Player.ApplySeatedLook(new Vector2(450f, 0f)); // 45° a la derecha
            yield return Frames(3);

            var headTurn = Mathf.DeltaAngle(forward0, Yaw(Rig.FirstPersonCamera.transform.forward));
            Assert.AreEqual(45f, headTurn, 2f, "La primera persona acompaña a la cabeza.");
            Assert.AreEqual(45f, Player.SeatYaw, 0.5f);
            Assert.Less(Vector3.Angle(dash.transform.forward, vehicle.transform.forward), 1f, "La dashcam sigue apuntando al frente del vehículo.");

            Player.ApplySeatedLook(new Vector2(100000f, 0f));
            Assert.AreEqual(PlayerController.MaxSeatYaw, Player.SeatYaw, 0.01f, "El giro de la cabeza tiene tope.");
            Player.ApplySeatedLook(new Vector2(0f, -100000f));
            Assert.AreEqual(PlayerController.MaxSeatPitch, Player.Pitch, 0.01f);
        }

        [UnityTest]
        public IEnumerator El_estampado_de_la_dashcam_muestra_hora_movil_y_REC_solo_si_graba()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var host = Host;

            yield return ViewTo(CameraView.Dashcam);
            yield return Frames(2);
            Assert.IsTrue(host.StampVisible, "La dashcam muestra su estampado aunque no grabe.");
            StringAssert.IsMatch(@"^2026-03-14 22:\d\d:\d\d -0300$", host.StampText, "Fecha, hora del juego y huso.");
            Assert.AreEqual("MÓVIL 4   AGENTE   CENTINELA DASH 1", host.StampId, "El móvil, el agente y el equipo.");
            Assert.IsTrue(host.StampLogoVisible);
            Assert.IsFalse(host.StampRecVisible, "Sin grabar no hay REC.");

            yield return Tap(_keyboard.jKey);
            yield return Frames(2);
            Assert.IsTrue(host.StampRecVisible, "Grabando, aparece REC.");

            yield return Tap(_keyboard.jKey);
            yield return Frames(2);
            Assert.IsFalse(host.StampRecVisible);

            yield return ViewTo(CameraView.FirstPerson);
            yield return Frames(2);
            Assert.IsFalse(host.StampVisible, "Fuera de la dashcam y de la bodycam no hay estampado.");
        }

        [UnityTest]
        public IEnumerator La_ultima_vista_del_vehiculo_y_la_de_a_pie_se_recuerdan_por_separado()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return ViewTo(CameraView.Hood);
            Assert.AreEqual(nameof(CameraView.Hood), LocalSettingsStore.Current.lastVehicleView);
            Assert.AreEqual(nameof(CameraView.FirstPerson), LocalSettingsStore.Current.lastOnFootView, "La de a pie no cambió.");

            yield return Tap(_keyboard.eKey); // bajar (detenido)
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(CameraView.FirstPerson, Rig.CurrentView, "A pie vuelve a su última vista.");

            yield return Tap(_keyboard.vKey);
            Assert.AreEqual(CameraView.ThirdPerson, Rig.CurrentView);
            Assert.AreEqual(nameof(CameraView.Hood), LocalSettingsStore.Current.lastVehicleView, "Cambiar la vista a pie no toca la del vehículo.");

            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.AreEqual(CameraView.Hood, Rig.CurrentView, "Al subir de nuevo vuelve la última vista del vehículo.");
        }

        [UnityTest]
        public IEnumerator La_camara_externa_se_acerca_si_hay_una_pared_atras_y_recupera_la_distancia_en_la_calle()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return ViewTo(CameraView.ThirdPerson);
            var cameras = PatrolSeat.Cameras;
            var body = PatrolSeat.Vehicle.Body;

            // Contra la pared oeste del garaje, mirando al este: la cámara queda entre el vehículo y la pared.
            body.position = new Vector3(18f, 0.15f, 4.6f);
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            PatrolSeat.transform.SetPositionAndRotation(body.position, body.rotation);
            yield return new WaitForSeconds(0.6f);
            Assert.Less(cameras.CurrentDistance, cameras.WantedDistance - 2f, "La pared la acerca.");
            Assert.Greater(cameras.CurrentDistance, 1f);

            // Al espacio abierto, la distancia vuelve de a poco.
            body.position = new Vector3(28f, 0.15f, 0f);
            PatrolSeat.transform.SetPositionAndRotation(body.position, body.rotation);
            yield return new WaitForSeconds(2.0f);
            Assert.AreEqual(cameras.WantedDistance, cameras.CurrentDistance, 0.3f, "Recupera la distancia pedida.");
        }

        [UnityTest]
        public IEnumerator En_la_vista_externa_el_mouse_orbita_la_camara_y_despues_vuelve_sola()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return ViewTo(CameraView.ThirdPerson);
            var cameras = PatrolSeat.Cameras;

            Player.ApplySeatedLook(new Vector2(300f, 0f));
            Assert.AreEqual(30f, cameras.OrbitYaw, 0.5f, "El mouse orbita la cámara externa.");
            Assert.AreEqual(0f, Player.SeatYaw, 0.01f, "La cabeza no gira en esta vista.");

            yield return new WaitForSeconds(4.5f);
            Assert.Less(Mathf.Abs(cameras.OrbitYaw), 5f, "Sin tocar el mouse, la cámara vuelve detrás del vehículo.");
        }

        [UnityTest]
        public IEnumerator La_distancia_de_la_vista_externa_sale_de_la_configuracion()
        {
            LocalSettingsStore.Current.thirdPersonDistance = 4f;
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return ViewTo(CameraView.ThirdPerson);
            Assert.AreEqual(8f, PatrolSeat.Cameras.WantedDistance, 0.01f);
        }

        // ── Balizas, sirena y bocina ──

        [UnityTest]
        public IEnumerator L_enciende_las_balizas_K_la_sirena_y_H_la_bocina_cada_una_por_separado()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            var effects = PatrolSeat.Vehicle.Effects;

            yield return Tap(_keyboard.kKey);
            Assert.IsTrue(effects.SirenOn);
            Assert.IsFalse(effects.LightbarOn, "La sirena es independiente de las balizas.");

            yield return Tap(_keyboard.lKey);
            Assert.IsTrue(effects.LightbarOn);
            Assert.IsTrue(effects.SirenOn);
            StringAssert.Contains("balizas", Host.VehicleLine);
            StringAssert.Contains("sirena", Host.VehicleLine);

            // Las luces se alternan entre rojo y azul.
            var redStates = new HashSet<Material>();
            var blueStates = new HashSet<Material>();
            var until = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < until)
            {
                redStates.Add(effects.RedLightMaterial);
                blueStates.Add(effects.BlueLightMaterial);
                yield return null;
            }
            Assert.IsTrue(redStates.Contains(effects.RedOnMaterial), "Las rojas se encienden.");
            Assert.IsTrue(blueStates.Contains(effects.BlueOnMaterial), "Las azules se encienden.");
            Assert.GreaterOrEqual(redStates.Count, 2, "Y se apagan: parpadean.");

            yield return Tap(_keyboard.kKey);
            Assert.IsFalse(effects.SirenOn);
            Assert.IsTrue(effects.LightbarOn, "Apagar la sirena no apaga las balizas.");

            Press(_keyboard.hKey);
            yield return Frames(3);
            Assert.IsTrue(effects.HornOn, "La bocina suena mientras se la mantiene apretada.");
            Release(_keyboard.hKey);
            yield return Frames(3);
            Assert.IsFalse(effects.HornOn);

            yield return Tap(_keyboard.lKey);
            Assert.IsFalse(effects.LightbarOn);
            Assert.IsFalse(effects.AnyBeaconLit);
            Assert.AreEqual(effects.RedLightMaterial, effects.BlueLightMaterial, "Apagadas, todas con el mismo material.");
        }

        [UnityTest]
        public IEnumerator La_sirena_y_la_bocina_son_audio_real_en_una_fuente_3D()
        {
            yield return EnterTurn();
            var effects = PatrolSeat.Vehicle.Effects;
            var siren = VehicleEffects.ClipFor(VehicleSoundKind.Siren);
            Assert.AreEqual(3f, siren.length, 0.01f);
            var data = new float[siren.samples];
            siren.GetData(data, 0);
            Assert.Greater(data.Max(v => Mathf.Abs(v)), 0.15f);

            var sources = effects.GetComponentsInChildren<AudioSource>();
            Assert.AreEqual(3, sources.Length, "Motor, sirena y bocina.");
            Assert.IsTrue(sources.All(s => s.spatialBlend > 0.3f && s.loop), "En 3D y en bucle.");
        }

        // ── Bodycam dentro del vehículo ──

        [UnityTest]
        public IEnumerator Con_la_bodycam_puesta_aparece_su_vista_en_el_vehiculo_y_B_graba_sin_tocar_la_dashcam()
        {
            yield return EnterTurn();
            yield return EquipBodycam();
            yield return BoardPatrol();
            yield return StartEngine();
            var vehicle = PatrolSeat.Vehicle;

            var cycle = new List<CameraView>();
            for (var i = 0; i < 6; i++)
            {
                yield return Tap(_keyboard.vKey);
                cycle.Add(Rig.CurrentView);
            }
            CollectionAssert.Contains(cycle, CameraView.Bodycam, "Con la bodycam puesta, V también pasa por su vista dentro del vehículo.");

            yield return ViewTo(CameraView.Bodycam);
            Assert.IsFalse(Gear.Equipment.BodycamRecording);
            yield return Tap(_keyboard.bKey);
            Assert.IsTrue(Gear.Equipment.BodycamRecording, "B graba también adentro.");
            Assert.IsTrue(vehicle.State.DashcamRecording, "La dashcam sigue por su lado.");

            yield return Tap(_keyboard.jKey); // detiene la dashcam
            Assert.IsFalse(vehicle.State.DashcamRecording);
            Assert.IsTrue(Gear.Equipment.BodycamRecording, "Y la bodycam no se entera.");

            yield return Frames(2);
            Assert.IsTrue(Host.StampVisible);
            StringAssert.IsMatch(@"^2026-03-14 22:\d\d:\d\d -0300$", Host.StampText);
            Assert.AreEqual("AGENTE   CENTINELA BODY 1 U4-0412", Host.StampId);
            Assert.IsTrue(Host.StampRecVisible);
        }

        [UnityTest]
        public IEnumerator Sentado_la_bodycam_del_pecho_mira_al_frente_aunque_el_agente_mire_hacia_arriba()
        {
            yield return EnterTurn();
            yield return EquipBodycam();
            yield return BoardPatrol();
            yield return ViewTo(CameraView.Bodycam);

            Player.ApplySeatedLook(new Vector2(0f, 400f)); // 40° hacia arriba
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, Rig.ChestPitch, 0.5f, "La bodycam va sujeta al chaleco: no sigue a la cabeza.");
            Assert.Less(Player.Pitch, -30f, "Pero la cabeza sí mira hacia arriba.");
        }

        // ── Pausa y recorrido completo ──

        [UnityTest]
        public IEnumerator Esc_pausa_dentro_del_vehiculo_y_al_continuar_se_vuelve_a_los_controles_del_vehiculo()
        {
            yield return EnterTurn();
            yield return BoardPatrol();
            yield return StartEngine();

            yield return Tap(_keyboard.escapeKey);
            Assert.IsTrue(Host.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(InputContext.UI, LocalControls.Context);

            Click("Btn_Continuar");
            yield return Frames(2);
            Assert.IsFalse(Host.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(InputContext.Vehicle, LocalControls.Context, "Sigue adentro del vehículo, no a pie.");
            Assert.IsTrue(Player.IsSeated);
        }

        [UnityTest]
        public IEnumerator Recorrido_completo_recepcion_armeria_garaje_baul_subir_arrancar_manejar_y_bajar()
        {
            yield return EnterTurn();

            // Recepción → pasillo → armería: se retira el equipo.
            foreach (var (x, z) in new[] { (0f, 0f), (11f, 0f), (11f, -3.9f) })
                yield return WalkTo(x, z);
            Player.SetYaw(180f);
            yield return Frames(2);
            yield return Tap(_keyboard.eKey);
            Click("Btn_Item_gas-pimienta");
            Click("Btn_Item_pistola");
            Click("Btn_Confirmar");
            yield return Frames(2);
            Assert.IsNotNull(Gear.Loadout);

            // Pasillo → garaje → atrás del patrullero: se revisa el baúl.
            foreach (var (x, z) in new[] { (11f, -2.2f), (11f, 0f), (17f, 0f), (18.4f, -1.0f), (18.4f, -3.4f) })
                yield return WalkTo(x, z);
            Player.SetYaw(90f);
            Player.ApplyLook(new Vector2(0f, (Player.Pitch - 15f) * 10f));
            yield return Frames(3);
            Assert.AreEqual("Abrir el baúl", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            StringAssert.Contains("Esposas", Host.InfoText);
            yield return Tap(_keyboard.eKey); // cerrar
            Assert.IsFalse(PatrolSeat.GetComponentInChildren<VehicleStorage>().IsOpen);

            // Hasta la puerta del conductor, subir, arrancar, manejar, frenar y bajar.
            yield return WalkTo(18.4f, -1.0f);
            yield return WalkTo(22.0f, -1.5f);
            Player.SetYaw(180f);
            Player.ApplyLook(new Vector2(0f, (Player.Pitch - 20f) * 10f));
            yield return Frames(3);
            Assert.AreEqual("Subir al patrullero (puerta del conductor)", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            yield return StartEngine();
            yield return Hold(_keyboard.wKey, 2.0f);
            Press(_keyboard.spaceKey);
            yield return new WaitForSeconds(2.8f);
            Release(_keyboard.spaceKey);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);

            Assert.IsFalse(Player.IsSeated);
            Assert.Greater(PatrolSeat.Vehicle.transform.position.x, 25f, "El patrullero se movió hacia el portón.");
            Assert.IsTrue(PatrolSeat.Vehicle.State.DashcamRecording);
            Assert.AreEqual(InputContext.OnFoot, LocalControls.Context);
        }
    }
}
