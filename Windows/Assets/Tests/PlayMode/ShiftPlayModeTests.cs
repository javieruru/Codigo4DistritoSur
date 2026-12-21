using System;
using System.Collections;
using System.IO;
using System.Linq;
using Codigo4.Core;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.UI;
using Codigo4.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Codigo4.Tests
{
    /// <summary>
    /// El regreso a la comisaría y el cierre del turno con la escena real y un teclado y un mouse SIMULADOS: devolver la bodycam, estacionar,
    /// la terminal de grabaciones, la revisión de la repetición (pausa, adelantar, bodycam y dashcam en el mismo instante, «Sin grabación»)
    /// y el cierre con su resumen y su archivo local.
    /// </summary>
    public class ShiftPlayModeTests : PlayModeFixture
    {
        private static readonly Vector3 LockerSpot = new Vector3(11.76f, 0.05f, 6.9f);
        private static readonly Vector3 DockSpot = new Vector3(13.4f, 0.05f, 4.2f);
        private static readonly Vector3 PatrolDoorSpot = new Vector3(22.0f, 0.05f, -1.5f);
        private static readonly Vector3 TerminalSpot = new Vector3(-2.5f, 0.05f, -3.9f);

        private string _replayFolder;

        private static CaseDirector Dir => CaseDirector.Current;
        private static ShiftDirector Shift => ShiftDirector.Current;
        private static TurnSceneHost Host => Object.FindAnyObjectByType<TurnSceneHost>();
        private static PatrolHud Hud => Object.FindAnyObjectByType<PatrolHud>();
        private static AgentGear Gear => Player.GetComponent<AgentGear>();
        private static InteractionSensor Sensor => Player.GetComponent<InteractionSensor>();
        private static VehicleSeat PatrolSeat => GameObject.Find("Patrullero").GetComponent<VehicleSeat>();

        [SetUp]
        public void UseATemporaryReplayFolder()
        {
            _replayFolder = Path.Combine(Path.GetTempPath(), "c4replay-" + Guid.NewGuid().ToString("N"));
            ReplayFile.FolderOverride = _replayFolder;
        }

        [TearDown]
        public void RestoreTheWorld()
        {
            ReplayFile.FolderOverride = null;
            CaseDirector.RadioPace = 1f;
            Time.timeScale = 1f;
            if (_replayFolder != null && Directory.Exists(_replayFolder)) Directory.Delete(_replayFolder, true);
        }

        // ── Ayudas ──

        private static IEnumerator EnterTurn()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            CaseDirector.RadioPace = 0.02f;
            Assert.IsNotNull(Shift, "La escena tiene el director del cierre de turno.");
            Assert.IsNotNull(Dir);
        }

        private static IEnumerator StandAt(Vector3 spot, float yaw, float pitchDown = 0f)
        {
            var player = Player;
            Teleport(player, spot, yaw);
            player.ApplyLook(new Vector2(0f, (player.Pitch - pitchDown) * 10f));
            yield return Frames(2);
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Se esperaba: {what}.");
                yield return null;
            }
        }

        /// <summary>Casillero → chaleco → base de carga → bodycam, todo con la tecla E.</summary>
        private IEnumerator Equip()
        {
            yield return StandAt(LockerSpot, 0f);
            yield return Tap(_keyboard.eKey);
            yield return Tap(_keyboard.eKey);
            yield return Tap(_keyboard.eKey);
            yield return StandAt(DockSpot, 90f);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Gear.Equipment.BodycamWorn, "La preparación no pudo equipar la bodycam.");
        }

        private IEnumerator ReturnBodycam()
        {
            yield return StandAt(DockSpot, 90f);
            Assert.AreEqual("Devolver la bodycam a la base", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.IsFalse(Gear.Equipment.BodycamWorn, "La bodycam volvió a la base.");
        }

        private IEnumerator BoardPatrol()
        {
            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            Assert.IsTrue(Sensor.Prompt.Available, "Mirando la puerta del conductor se ofrece subir.");
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsTrue(Player.IsSeated);
            yield return new WaitForSeconds(0.4f);
        }

        private IEnumerator OpenTerminal()
        {
            yield return StandAt(TerminalSpot, 180f);
            yield return Tap(_keyboard.eKey);
            Assert.IsNotNull(Host.Shift, "E abre la pantalla de la terminal.");
        }

        /// <summary>El caso de La Esquina resuelto sin salir de la escena: aviso, aceptarlo, todos a salvo y detenidos, y «Código 4».</summary>
        private IEnumerator CloseTheCase()
        {
            Dir.ForceNotice();
            yield return Frames(2);
            Dir.PressRadio();
            foreach (var person in Dir.People)
                Dir.SetState(person, person.Role == PersonRole.Suspect ? PersonState.Detained : PersonState.Safe);
            yield return WaitFor(() => Dir.Dispatch.Phase == DispatchPhase.CaseControlled, 5f, "que la situación quede controlada");
            Dir.PressRadio();
            Assert.AreEqual(DispatchPhase.CaseClosed, Dir.Dispatch.Phase);
        }

        // ── La terminal ──

        [UnityTest]
        public IEnumerator TheStationHasATerminalForRecordingsAndShiftClosing()
        {
            yield return EnterTurn();
            Assert.IsNotNull(GameObject.Find("Terminal_Grabaciones"), "Falta la terminal en la recepción.");
            Assert.IsNotNull(GameObject.Find("Turno_Cierre"));

            yield return StandAt(TerminalSpot, 180f);
            Assert.AreEqual("Terminal de grabaciones y cierre de turno", Sensor.Prompt.Text);
            Assert.IsTrue(Sensor.Prompt.Available);

            yield return Tap(_keyboard.eKey);
            var screen = Host.Shift;
            Assert.IsNotNull(screen);
            StringAssert.Contains("Atender el aviso de la central", screen.ChecklistText);
            StringAssert.Contains("Estacionar el patrullero en el garaje", screen.ChecklistText);
            StringAssert.Contains("Devolver la bodycam a la base", screen.ChecklistText);
            StringAssert.Contains("Revisar la grabación de la bodycam", screen.ChecklistText);
            StringAssert.Contains("Revisar la grabación de la dashcam", screen.ChecklistText);
            Assert.IsFalse(screen.CloseButtonEnabled, "Con el turno recién empezado no se puede cerrar.");
            StringAssert.StartsWith("Falta:", screen.HintText);

            yield return Tap(_keyboard.escapeKey);
            Assert.IsNull(Host.Shift, "Esc cierra la terminal.");
            Assert.AreEqual(Codigo4.Input.InputContext.OnFoot, Codigo4.Input.LocalControls.Context, "Vuelven los controles a pie.");
        }

        [UnityTest]
        public IEnumerator TheRecordingsCannotBeReviewedWhileTheBodycamIsStillWorn()
        {
            yield return EnterTurn();
            yield return Equip();
            yield return OpenTerminal();

            var screen = Host.Shift;
            Assert.IsFalse(screen.ReviewButtonEnabled, "Con la bodycam puesta no se revisa: las grabaciones se suben desde la base.");
            StringAssert.Contains("devolvé la bodycam", screen.HintText);
            screen.OpenReview();
            Assert.IsNull(screen.Review, "Tampoco se abre por otro camino.");
            StringAssert.Contains("[  ]  Devolver la bodycam", screen.ChecklistText);

            yield return Tap(_keyboard.escapeKey);
            yield return ReturnBodycam();
            yield return OpenTerminal();
            Assert.IsTrue(Host.Shift.ReviewButtonEnabled);
            StringAssert.Contains("[X]  Devolver la bodycam", Host.Shift.ChecklistText);
        }

        // ── La repetición ──

        [UnityTest]
        public IEnumerator TheSimulationIsRecordedWithEventsAndTheJumpOfTheClockIsMarked()
        {
            yield return EnterTurn();
            yield return new WaitForSeconds(1.2f);

            var log = Shift.Log;
            Assert.IsTrue(log.HasData);
            foreach (var track in new[] { ShiftDirector.AgentTrack, ShiftDirector.BodycamTrack, ShiftDirector.DashcamTrack, "vehiculo:Patrullero", "vehiculo:Camioneta" })
                Assert.IsTrue(log.HasTrack(track), $"Falta la pista «{track}».");
            Assert.GreaterOrEqual(log.Track(ShiftDirector.AgentTrack).Count, 6, "Unas diez muestras por segundo.");
            Assert.AreEqual(0, log.Cuts.Count, "Hasta acá el reloj corrió parejo.");
            Assert.IsFalse(log.HasTrack(ShiftDirector.PersonPrefix + CaseIds.Cashier), "Antes del aviso no hay personas en el local.");

            Dir.ForceNotice();
            yield return new WaitForSeconds(0.8f);

            Assert.AreEqual(1, log.Cuts.Count, "El aviso adelanta el reloj hasta las 22:47: ese salto queda marcado como corte.");
            Assert.IsTrue(log.HasTrack(ShiftDirector.PersonPrefix + CaseIds.Cashier), "Con el caso en marcha se graban las personas.");
            Assert.IsTrue(log.Events.Any(e => e.Kind == ReplayEventKind.Radio && e.Speaker == "Central" && e.Text.Contains("supermercado")), "La radio queda en la repetición.");
            Assert.IsTrue(log.Events.Any(e => e.Kind == ReplayEventKind.Action), "Y lo que le pasa o hace el agente.");
            Assert.Less(log.AxisDuration, 10d, "El salto de media hora no cuenta como imagen.");
        }

        /// <summary>
        /// La prueba de lo pedido: bodycam y dashcam en el mismo instante, y «Sin grabación» si una cámara estaba apagada. Primero solo graba la
        /// bodycam, después las dos, después solo la dashcam.
        /// </summary>
        [UnityTest]
        public IEnumerator TheReviewSwitchesBetweenBodycamAndDashcamAtTheSameInstantAndSaysNoRecordingWhenOneWasOff()
        {
            yield return EnterTurn();
            yield return Equip();

            // 1) Solo la bodycam graba (B).
            yield return Tap(_keyboard.bKey);
            Assert.IsTrue(Gear.Equipment.BodycamRecording);
            var bodyStarted = GameClock.NowOrZero;
            yield return new WaitForSeconds(2f);
            var onlyBodycam = bodyStarted + 1d;

            // 2) Sube al patrullero y arranca: la dashcam empieza sola y graban las dos.
            yield return BoardPatrol();
            yield return Tap(_keyboard.iKey);
            yield return Frames(2);
            Assert.IsTrue(PatrolSeat.Vehicle.State.DashcamRecording);
            yield return new WaitForSeconds(2f);
            var bothCameras = GameClock.NowOrZero - 1d;

            // 3) Baja y apaga la bodycam: sigue grabando solo la dashcam.
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsFalse(Player.IsSeated);
            yield return new WaitForSeconds(0.5f);
            yield return Tap(_keyboard.bKey);
            Assert.IsFalse(Gear.Equipment.BodycamRecording);
            var bodyStopped = GameClock.NowOrZero;
            yield return new WaitForSeconds(2f);
            var onlyDashcam = bodyStopped + 1d;
            Assert.IsTrue(PatrolSeat.Vehicle.State.DashcamRecording, "La dashcam sigue grabando aunque el agente bajó.");

            // 4) Devuelve la bodycam y abre la revisión.
            yield return ReturnBodycam();
            yield return OpenTerminal();
            Click("Btn_Revisar");
            var panel = Host.Shift.Review;
            Assert.IsNotNull(panel, "Se abre la revisión.");
            Assert.AreEqual(0f, Time.timeScale, "Mientras se revisa el mundo está quieto.");
            Assert.IsTrue(panel.Stage.ViewCamera.GetComponent<AudioListener>() == null, "La repetición no agrega un segundo AudioListener.");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);

            var session = panel.Session;

            // Solo la bodycam: con imagen y estampado; la dashcam, «Sin grabación».
            session.Select(ReviewCamera.Bodycam);
            session.SeekClock(onlyBodycam);
            var axisBefore = session.Axis;
            panel.RefreshNow();
            Assert.IsTrue(panel.StampVisible && panel.RecVisible && panel.LogoVisible, "La bodycam estaba grabando: estampado con REC.");
            StringAssert.StartsWith("2026-03-14 22:", panel.StampTime);
            StringAssert.Contains("CENTINELA BODY 1", panel.StampId);
            Assert.IsFalse(panel.NoRecordingVisible);
            Assert.IsTrue(panel.Stage.Rendering, "La cámara de la repetición dibuja.");
            Shift.Log.Track(ShiftDirector.BodycamTrack).TrySample(session.Clock, out var bodyPose);
            Assert.Less(Vector3.Distance(panel.Stage.ViewCamera.transform.position, bodyPose.Position), 0.01f, "La imagen sale de donde estaba la bodycam.");
            StringAssert.Contains("●", panel.BodycamButtonText);
            StringAssert.Contains("○", panel.DashcamButtonText);

            yield return Tap(_keyboard.tabKey); // cambiar a la dashcam en el mismo instante
            Assert.AreEqual(ReviewCamera.Dashcam, session.Camera);
            Assert.AreEqual(axisBefore, session.Axis, 1e-9, "El cambio no mueve el cursor.");
            panel.RefreshNow();
            Assert.IsTrue(panel.NoRecordingVisible, "La dashcam todavía no grababa.");
            Assert.AreEqual("Sin grabación", panel.NoRecordingLabel);
            StringAssert.Contains("dashcam estaba apagada", panel.NoRecordingDetail);
            Assert.IsFalse(panel.StampVisible || panel.RecVisible, "Una cámara apagada no estampa nada.");
            Assert.IsFalse(panel.Stage.Rendering);

            // Las dos.
            session.SeekClock(bothCameras);
            panel.RefreshNow();
            Assert.AreEqual(ReviewCamera.Dashcam, session.Camera);
            Assert.IsTrue(panel.StampVisible && panel.RecVisible);
            StringAssert.Contains("CENTINELA DASH 1", panel.StampId);
            Assert.IsFalse(panel.NoRecordingVisible);
            Shift.Log.Track(ShiftDirector.DashcamTrack).TrySample(session.Clock, out var dashPose);
            Assert.Less(Vector3.Distance(panel.Stage.ViewCamera.transform.position, dashPose.Position), 0.01f, "Ahora sale de donde estaba la dashcam.");
            yield return Tap(_keyboard.tabKey);
            panel.RefreshNow();
            Assert.AreEqual(ReviewCamera.Bodycam, session.Camera);
            StringAssert.Contains("CENTINELA BODY 1", panel.StampId, "En el mismo instante, la otra cámara también tiene imagen.");
            StringAssert.Contains("●", panel.BodycamButtonText);
            StringAssert.Contains("●", panel.DashcamButtonText);

            // Solo la dashcam: ahora la bodycam es la apagada.
            session.SeekClock(onlyDashcam);
            panel.RefreshNow();
            Assert.IsTrue(panel.NoRecordingVisible, "La bodycam ya se había apagado.");
            StringAssert.Contains("bodycam estaba apagada", panel.NoRecordingDetail);
            session.Select(ReviewCamera.Dashcam);
            panel.RefreshNow();
            Assert.IsFalse(panel.NoRecordingVisible);
            Assert.IsTrue(panel.RecVisible);

            // La revisión de las dos cámaras cuenta para el cierre.
            session.Advance(ReviewSession.SecondsToReview + 0.2d);
            session.Select(ReviewCamera.Bodycam);
            session.SeekClock(onlyBodycam);
            session.Advance(ReviewSession.SecondsToReview + 0.2d);
            Assert.IsTrue(session.Reviewed(ReviewCamera.Bodycam) && session.Reviewed(ReviewCamera.Dashcam));

            yield return Tap(_keyboard.escapeKey);
            Assert.IsNull(Host.Shift.Review, "Esc vuelve a la terminal.");
            Assert.AreEqual(1f, Time.timeScale, "El mundo vuelve a correr.");
            Assert.IsNotNull(Host.Shift, "Y la terminal sigue abierta, con la lista al día.");
            StringAssert.Contains("[X]  Revisar la grabación de la bodycam", Host.Shift.ChecklistText);
            StringAssert.Contains("[X]  Revisar la grabación de la dashcam", Host.Shift.ChecklistText);
        }

        [UnityTest]
        public IEnumerator TheReviewCanBePausedSeekedAndSpedUpWithTheKeyboard()
        {
            yield return EnterTurn();
            yield return new WaitForSeconds(2.2f);
            PatrolSeat.Vehicle.State.ToggleDashcam(GameClock.NowOrZero); // algo que ver: la dashcam graba desde ahora
            yield return new WaitForSeconds(2.2f);

            yield return OpenTerminal();
            Click("Btn_Revisar");
            var panel = Host.Shift.Review;
            var session = panel.Session;
            Assert.IsFalse(session.Playing, "Arranca en pausa.");
            Assert.AreEqual("Reanudar", panel.PlayButtonText);

            yield return Tap(_keyboard.spaceKey);
            Assert.IsTrue(session.Playing);
            Assert.AreEqual("Pausa", panel.PlayButtonText);
            yield return Tap(_keyboard.spaceKey);
            Assert.IsFalse(session.Playing, "Espacio pausa.");

            session.Seek(1d);
            yield return Tap(_keyboard.rightArrowKey);
            Assert.Greater(session.Axis, 1d, "→ adelanta.");
            var afterForward = session.Axis;
            yield return Tap(_keyboard.leftArrowKey);
            Assert.Less(session.Axis, afterForward, "← atrasa.");

            Assert.AreEqual(1f, session.Speed);
            yield return Tap(_keyboard.upArrowKey);
            Assert.AreEqual(2f, session.Speed);
            Assert.AreEqual("Vel. 2×", panel.SpeedButtonText);
            yield return Tap(_keyboard.downArrowKey);
            Assert.AreEqual(1f, session.Speed);

            var camera = session.Camera;
            yield return Tap(_keyboard.cKey);
            Assert.AreNotEqual(camera, session.Camera, "C también cambia de cámara.");

            session.Seek(0d);
            yield return Tap(_keyboard.spaceKey);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(session.Axis, 0.2d, "Reproduciendo, el cursor avanza con el tiempo real aunque el mundo esté quieto.");
            Assert.AreEqual(0f, Time.timeScale);

            Click("Btn_Volver");
            Assert.IsNull(Host.Shift.Review);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator TheReviewPutsPeopleAndVehiclesWhereTheyWereAndLeavesEverythingAsItWas()
        {
            yield return EnterTurn();
            Dir.ForceNotice();
            yield return Frames(2);
            PatrolSeat.Vehicle.State.ToggleDashcam(GameClock.NowOrZero); // la dashcam graba: hay imagen para revisar

            var lucia = Dir.Find(CaseIds.Cashier);
            var suspect = Dir.Find(CaseIds.SuspectA);
            var luciaThen = lucia.transform.position;
            var suspectStateThen = suspect.State;
            Assert.IsTrue(suspect.HasWeapon, "El sospechoso empieza con el arma.");
            yield return new WaitForSeconds(1.6f);
            var then = GameClock.NowOrZero - 0.8d;

            // Después de ese instante, todo cambia en el mundo real.
            lucia.transform.position = luciaThen + new Vector3(0f, 0f, -3f);
            Dir.SetState(suspect, PersonState.Surrendered); // se rinde y suelta el arma
            var vehicle = PatrolSeat.Vehicle;
            var vehicleNow = vehicle.transform.position;
            var evidenceBefore = Dir.Evidence.Select(item => item.gameObject.activeSelf).ToArray();
            vehicle.transform.position = vehicleNow + new Vector3(6f, 0f, 0f);
            yield return new WaitForSeconds(0.6f);
            var luciaNow = lucia.transform.position;
            var vehicleMoved = vehicle.transform.position;
            Assert.AreEqual(PersonState.Surrendered, suspect.State);
            Assert.IsFalse(suspect.HasWeapon);
            var wasKinematic = vehicle.Body.isKinematic;
            var interpolation = vehicle.Body.interpolation;

            yield return OpenTerminal();
            Click("Btn_Revisar");
            var panel = Host.Shift.Review;
            var session = panel.Session;
            session.Select(ReviewCamera.Dashcam);
            session.SeekClock(then);
            panel.RefreshNow();

            Assert.IsTrue(panel.Stage.Rendering);
            Assert.Greater(panel.Stage.PeopleShown, 0, "Las personas aparecen donde y como estaban.");
            Assert.Less(Vector3.Distance(lucia.transform.position, luciaThen), 0.25f, "Lucía, donde estaba entonces.");
            Assert.AreEqual(suspectStateThen, suspect.State, "El sospechoso, con el estado de entonces.");
            Assert.IsTrue(suspect.HasWeapon, "Y todavía con el arma.");
            Assert.Less(Vector3.Distance(vehicle.transform.position, vehicleNow), 0.5f, "El patrullero, donde estaba.");
            Assert.IsTrue(vehicle.Body.isKinematic, "Mientras se revisa el vehículo no se mueve solo.");

            panel.Close();
            yield return Frames(2);
            Assert.Less(Vector3.Distance(lucia.transform.position, luciaNow), 0.01f, "Al salir Lucía vuelve a donde está ahora.");
            Assert.AreEqual(PersonState.Surrendered, suspect.State, "El sospechoso vuelve a su estado verdadero.");
            Assert.IsFalse(suspect.HasWeapon);
            Assert.Less(Vector3.Distance(vehicle.transform.position, vehicleMoved), 0.01f);
            Assert.AreEqual(wasKinematic, vehicle.Body.isKinematic);
            Assert.AreEqual(interpolation, vehicle.Body.interpolation);
            Assert.IsNull(GameObject.Find("Escenario_Repeticion"), "La cámara y el escenario de la repetición desaparecen.");
            Assert.IsNull(RainEffect.ViewOverride, "La lluvia vuelve a seguir a la cámara del juego.");
            Assert.IsTrue(EventSystem.current.sendNavigationEvents, "La navegación con teclado de los botones vuelve.");
            Assert.AreEqual(1f, Time.timeScale);
            CollectionAssert.AreEqual(evidenceBefore, Dir.Evidence.Select(item => item.gameObject.activeSelf).ToArray(), "Las pruebas quedan como estaban.");
        }

        // ── Regreso y cierre ──

        [UnityTest]
        public IEnumerator AfterCode4TheGpsSendsTheUnitBackToTheStationGarage()
        {
            yield return EnterTurn();
            yield return CloseTheCase();
            yield return Frames(2);

            Assert.IsTrue(Dir.Gps.HasDestination, "El GPS marca el regreso.");
            Assert.AreEqual(RadioScript.BaseName, Dir.Gps.DestinationName);
            Assert.IsTrue(Dir.Gps.Enabled);
            Assert.Less(Vector3.Distance(Dir.Gps.Destination, WaypointNetwork.Roads.Position("Garaje")), 0.01f);
            yield return WaitFor(() => Dir.RadioLog.Any(line => line.Text.Contains("comisaría")), 4f, "que la central mande volver a la comisaría");

            yield return Tap(_keyboard.tabKey);
            StringAssert.Contains("Cierre del turno", Hud.ObjectivesText);
            StringAssert.Contains("Estacionar el patrullero en el garaje", Hud.ObjectivesText);
            StringAssert.Contains("Devolver la bodycam", Hud.ObjectivesText);
            StringAssert.Contains("Revisar la grabación de la dashcam", Hud.ObjectivesText);
        }

        [UnityTest]
        public IEnumerator TheShiftCannotBeClosedWithAnOpenCaseAnUnparkedPatrolOrUnreviewedCameras()
        {
            yield return EnterTurn();
            Assert.IsFalse(Shift.CanClose);
            Assert.IsFalse(Shift.CloseShift());

            yield return CloseTheCase();
            Assert.IsFalse(Shift.CanClose, "Con el caso cerrado todavía faltan las grabaciones.");

            // El patrullero afuera y con el motor encendido no cuenta como estacionado.
            var facts = Shift.Facts();
            Assert.IsTrue(facts.CaseClosed);
            Assert.IsTrue(facts.PatrolParked, "El patrullero está en el garaje, quieto y apagado.");
            yield return BoardPatrol();
            yield return Tap(_keyboard.iKey);
            yield return Frames(2);
            Assert.IsFalse(Shift.Facts().PatrolEngineOff);
            Assert.IsFalse(Shift.Facts().PatrolParked, "Con el motor andando no está estacionado.");
            var vehicle = PatrolSeat.Vehicle;
            var avenue = new Vector3(70f, 0.3f, -6f);
            vehicle.Body.position = avenue;
            vehicle.transform.position = avenue;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f); // pasa al menos un paso de física, ande rápido o lento la máquina
            Assert.IsFalse(Shift.Facts().PatrolInGarage, "En la avenida no está en el garaje.");
        }

        [UnityTest]
        public IEnumerator ClosingTheShiftShowsTheSummarySavesTheReplayAndOffersTheMainMenu()
        {
            yield return EnterTurn();
            yield return Equip();
            yield return Tap(_keyboard.bKey); // la bodycam graba durante el caso
            yield return CloseTheCase();
            yield return new WaitForSeconds(1.6f);

            // Volver: la bodycam a la base y la dashcam, que graba, queda en el patrullero estacionado.
            PatrolSeat.Vehicle.State.ToggleDashcam(GameClock.NowOrZero);
            yield return new WaitForSeconds(1.2f);
            yield return ReturnBodycam();
            Assert.IsFalse(Shift.CanClose, "Faltan revisar las cámaras.");

            yield return OpenTerminal();
            Assert.IsFalse(Host.Shift.CloseButtonEnabled);
            Click("Btn_Revisar");
            var session = Host.Shift.Review.Session;
            session.Select(ReviewCamera.Bodycam);
            session.SeekClock(Gear.Equipment.BodycamTimeline.Spans[0].Start + 1d);
            Assert.IsTrue(session.ShowsImage, "La bodycam grabó desde que se apretó B hasta que se la devolvió.");
            session.Advance(ReviewSession.SecondsToReview + 0.2d);
            session.Select(ReviewCamera.Dashcam);
            session.Seek(session.Duration - 0.5d);
            session.Advance(ReviewSession.SecondsToReview + 0.2d);
            yield return Tap(_keyboard.escapeKey);
            Assert.IsNull(Host.Shift.Review);
            Assert.IsTrue(Shift.Review.Reviewed(ReviewCamera.Dashcam), "La dashcam se revisó.");
            Assert.IsTrue(Shift.Review.Reviewed(ReviewCamera.Bodycam), "La bodycam se revisó.");

            Assert.IsTrue(Shift.CanClose, string.Join(" | ", Shift.Checklist().Select(i => i.Line)));
            Assert.IsTrue(Host.Shift.CloseButtonEnabled);
            StringAssert.Contains("Todo listo", Host.Shift.HintText);

            Click("Btn_Cerrar");
            Assert.IsTrue(Shift.ShiftClosed);
            Assert.IsTrue(Host.Shift.SummaryVisible);
            StringAssert.StartsWith("Turno cerrado ·", Host.Shift.SummaryTitle);
            StringAssert.Contains("Bodycam:", Host.Shift.SummaryText);
            StringAssert.Contains("Dashcam:", Host.Shift.SummaryText);
            StringAssert.Contains("Código 4", Host.Shift.SummaryText);
            StringAssert.Contains("Repetición local guardada: Grabaciones/turno-2026-03-14-", Host.Shift.SummaryText);
            Assert.IsNotNull(GameObject.Find("Btn_VolverAlMenu"), "Se ofrece volver al menú principal.");

            Assert.IsNotNull(Shift.SavedFile);
            Assert.IsTrue(File.Exists(Shift.SavedFile));
            StringAssert.StartsWith(Path.GetFullPath(_replayFolder), Path.GetFullPath(Shift.SavedFile));
            Assert.IsTrue(ReplayFile.TryLoad(Shift.SavedFile, out var loaded, out var body, out var dash));
            Assert.AreEqual(Shift.Log.AxisDuration, loaded.AxisDuration, 1e-6);
            Assert.Greater(loaded.Events.Count, 5, "Los eventos se guardaron.");
            Assert.AreEqual(1, loaded.Cuts.Count, "Y el corte del reloj.");
            Assert.Greater(body.Spans.Count, 0);
            Assert.Greater(dash.Spans.Count, 0);
            Assert.IsFalse(PatrolSeat.Vehicle.State.DashcamRecording, "Al cerrar el turno la dashcam queda apagada.");

            // Cerrado el turno, la terminal solo muestra el resumen.
            Assert.IsFalse(Shift.CloseShift(), "No se cierra dos veces.");
            yield return Tap(_keyboard.escapeKey);
            Assert.IsNull(Host.Shift);
            yield return StandAt(TerminalSpot, 180f);
            Assert.AreEqual("Terminal: el turno ya está cerrado", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Host.Shift.SummaryVisible, "Volver a la terminal muestra el resumen.");
        }
    }
}
