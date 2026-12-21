using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEngine;

namespace Codigo4.UI
{
    /// <summary>
    /// Tercera parte del recorrido automático del .exe: el regreso a la comisaría y el cierre del turno. Después de «Código 4» vuelve al
    /// patrullero, maneja de regreso con el GPS hasta el garaje, estaciona, apaga el motor, prueba la terminal con la bodycam todavía
    /// puesta, la devuelve a la base, revisa las dos grabaciones (bodycam y dashcam en el mismo instante, y «Sin grabación») y cierra el
    /// turno. Usa las mismas funciones que las teclas; los traslados cortos a pie son teletransportes. Deja capturas de cada paso.
    /// </summary>
    public sealed partial class SelfTestRunner
    {
        // Instantes del reloj del juego que anota el recorrido de la patrulla para volver a mirarlos en la revisión.
        private double _clockDriving = double.NaN;
        private double _clockCashier = double.NaN;

        private static readonly Vector3 DockSpot = new Vector3(13.4f, 0.05f, 4.2f);
        private static readonly Vector3 TerminalSpot = new Vector3(-2.5f, 0.05f, -3.9f);

        private IEnumerator ShiftSequence(PlayerController player)
        {
            var director = CaseDirector.Current;
            var shift = ShiftDirector.Current;
            var host = FindAnyObjectByType<TurnSceneHost>();
            var hud = FindAnyObjectByType<PatrolHud>();
            var gear = player.GetComponent<AgentGear>();
            var sensor = player.GetComponent<InteractionSensor>();
            var rig = player.CameraRig;
            var patrol = GameObject.Find("Patrullero").GetComponent<VehicleSeat>();
            var vehicle = patrol.Vehicle;
            Check(shift != null && host != null && sensor != null, "La escena tiene el director del cierre de turno y la interfaz del turno");
            if (shift == null || host == null || sensor == null || director.Report == null) yield break;

            // Que la repetición del recorrido no se guarde en la carpeta del jugador real.
            var replayFolder = Path.Combine(string.IsNullOrEmpty(_shots) ? Path.GetTempPath() : _shots, "Grabaciones");
            ReplayFile.FolderOverride = replayFolder;
            if (Directory.Exists(replayFolder)) Directory.Delete(replayFolder, true);

            // 1. Después de «Código 4» la central manda volver y el GPS marca el garaje.
            yield return Until(() => director.RadioLog.Any(l => l.Text.Contains("comisaría")), 10f);
            Check(director.RadioLog.Any(l => l.Text.Contains("comisaría")), "La central manda volver a la comisaría para cerrar el turno");
            Check(director.Gps.HasDestination && director.Gps.DestinationName == RadioScript.BaseName, $"El GPS marca el regreso (destino: «{director.Gps.DestinationName}»)");
            yield return Wait(1.0f);
            hud.SetObjectives(true);
            yield return Wait(0.5f);
            Check(hud.ObjectivesText.Contains("Cierre del turno") && hud.ObjectivesText.Contains("Revisar la grabación de la dashcam"), "Los objetivos muestran el «Cierre del turno»");
            yield return Shot("49-objetivos-cierre-del-turno");
            hud.SetObjectives(false);
            Check(!shift.CanClose, "Todavía no se puede cerrar el turno");

            // 2. Volver al patrullero y manejar de regreso: el GPS hasta el portón, después a mano hasta adentro del garaje.
            var carDoor = vehicle.transform.position + vehicle.transform.right * -2.4f;
            player.Teleport(new Vector3(carDoor.x, 0.05f, carDoor.z), vehicle.transform.eulerAngles.y + 90f);
            yield return Wait(0.3f);
            patrol.TryBoard(player);
            yield return Wait(0.6f);
            Check(player.IsSeated, "El agente vuelve a subir al patrullero");
            if (!vehicle.EngineOn) patrol.ToggleEngine();
            for (var i = 0; i < 6 && rig.CurrentView != CameraView.ThirdPerson; i++) rig.ToggleView();
            patrol.HandbrakeOverride = false;
            yield return Wait(0.5f);
            Check(vehicle.EngineOn && vehicle.State.DashcamRecording, "Con el motor andando, la dashcam sigue grabando");

            var roads = WaypointNetwork.Roads;
            var gate = roads.Position("Portón");
            var garage = roads.Position("Garaje");
            var route = new List<Vector3>();
            var end = Time.realtimeSinceStartup + 90f;
            var start = Time.realtimeSinceStartup;
            var nextLog = Time.realtimeSinceStartup + 5f;
            var shotTaken = false;
            while (!(shift.Facts().PatrolInGarage && vehicle.transform.position.x < 29f) && Time.realtimeSinceStartup < end)
            {
                var position = vehicle.transform.position;
                Vector3 target;
                if (!director.Gps.HasArrived)
                {
                    director.Gps.GetRemainingRoute(position, route);
                    target = route.Count > 0 ? route[route.Count - 1] : director.Gps.Destination;
                    foreach (var point in route)
                    {
                        var offset = point - position;
                        offset.y = 0f;
                        if (offset.magnitude < 14f) continue;
                        target = point;
                        break;
                    }
                }
                else
                {
                    target = position.x > gate.x + 4f ? gate : garage;
                }

                var toTarget = target - position;
                toTarget.y = 0f;
                var angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up), toTarget, Vector3.up);
                var throttle = Mathf.Abs(angle) > 40f ? 0.4f : 1f;
                if (position.x < 64f)
                {
                    // Las últimas decenas de metros, despacio (unos 18 km/h): se frena si va de más y se acelera suave si va de menos.
                    const float targetSpeed = 5f;
                    var speed = vehicle.ForwardSpeed;
                    throttle = speed > targetSpeed + 1f ? -0.6f : speed < targetSpeed ? 0.5f : 0f;
                }
                patrol.MoveOverride = new Vector2(Mathf.Clamp(angle / 20f, -1f, 1f), throttle);
                if (!shotTaken && Time.realtimeSinceStartup - start > 3f)
                {
                    shotTaken = true;
                    yield return Shot("50-volviendo-a-la-comisaria");
                }
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 5f;
                    Debug.Log($"[Código 4][selftest] Volviendo: x = {position.x:0.0}, z = {position.z:0.0}, {vehicle.ForwardSpeed * 3.6f:0} km/h, GPS: {(director.Gps.HasArrived ? "llegó" : $"falta {director.Guidance.DistanceRemaining:0} m")}.");
                }
                yield return null;
            }
            Check(shift.Facts().PatrolInGarage, $"El patrullero entra al garaje (x = {vehicle.transform.position.x:0.0}, z = {vehicle.transform.position.z:0.0}, {Time.realtimeSinceStartup - start:0} s)");

            // 3. Estacionar: frenar, motor apagado, bajar.
            patrol.MoveOverride = new Vector2(0f, -1f);
            patrol.HandbrakeOverride = true;
            yield return Until(() => shift.Facts().PatrolStopped && Mathf.Abs(vehicle.ForwardSpeed) < 0.2f, 8f);
            patrol.MoveOverride = null;
            patrol.ToggleEngine();
            yield return Wait(0.4f);
            Check(shift.Facts().PatrolParked, "Quieto, con el motor apagado y adentro del garaje, el patrullero cuenta como estacionado");
            Check(vehicle.State.DashcamRecording, "Y la dashcam sigue grabando hasta que se cierre el turno");
            yield return Shot("51-patrullero-estacionado");
            patrol.HandbrakeOverride = null;
            patrol.TryExit();
            yield return Wait(0.6f);
            Check(!player.IsSeated, "El agente baja en el garaje");

            // 4. La terminal con la bodycam todavía puesta: no deja revisar.
            player.Teleport(TerminalSpot, 180f);
            LookDown(player, 0f);
            yield return Wait(0.5f);
            Check(sensor.Prompt.Text == "Terminal de grabaciones y cierre de turno", $"En la recepción se ofrece la terminal (aviso: «{sensor.Prompt.Text}»)");
            yield return Shot("52-terminal-de-grabaciones");
            sensor.TryInteract();
            yield return Wait(0.6f);
            var screen = host.Shift;
            Check(screen != null && screen.IsOpen, "E abre la terminal de grabaciones y cierre de turno");
            if (screen == null) yield break;
            Check(gear.Equipment.BodycamWorn && !screen.ReviewButtonEnabled, "Con la bodycam puesta no se puede revisar");
            Check(!screen.CloseButtonEnabled, "Ni cerrar el turno");
            Check(screen.HintText.Contains("devolvé la bodycam"), $"Dice qué falta (aviso: «{screen.HintText}»)");
            yield return Shot("53-terminal-falta-devolver-la-bodycam");
            screen.Close();
            yield return Wait(0.4f);

            // 5. Devolver la bodycam a su base y volver a la terminal.
            player.Teleport(DockSpot, 90f);
            yield return Wait(0.5f);
            Check(sensor.Prompt.Text == "Devolver la bodycam a la base", $"Ante la base se ofrece devolver la bodycam (aviso: «{sensor.Prompt.Text}»)");
            sensor.TryInteract();
            yield return Wait(0.4f);
            Check(!gear.Equipment.BodycamWorn, "La bodycam vuelve a la base");

            player.Teleport(TerminalSpot, 180f);
            LookDown(player, 0f);
            yield return Wait(0.5f);
            sensor.TryInteract();
            yield return Wait(0.6f);
            screen = host.Shift;
            Check(screen != null && screen.ReviewButtonEnabled, "Con la bodycam devuelta se habilita «Revisar las grabaciones»");
            Check(!screen.CloseButtonEnabled && screen.HintText.Contains("revisar la grabación"), $"Todavía falta revisar (aviso: «{screen.HintText}»)");
            yield return Shot("54-terminal-lista-para-revisar");

            // 6. La revisión: bodycam y dashcam en el mismo instante, y «Sin grabación».
            screen.OpenReview();
            yield return Wait(0.8f);
            var panel = screen.Review;
            Check(panel != null && panel.IsOpen, "Se abre la revisión de las grabaciones");
            if (panel == null) yield break;
            var session = panel.Session;
            Check(Time.timeScale == 0f && !session.Playing, "El mundo queda quieto y la revisión arranca en pausa");
            Check(FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Length == 1 && panel.Stage.ViewCamera.GetComponent<AudioListener>() == null, "Un solo AudioListener: la cámara de la repetición no oye");

            // 6a. La bodycam en la charla con la cajera, y la dashcam en ese mismo instante.
            Check(!double.IsNaN(_clockCashier), "El recorrido anotó el instante de la charla con la cajera");
            session.Select(ReviewCamera.Bodycam);
            session.SeekClock(_clockCashier);
            yield return Wait(0.6f);
            var instant = session.Axis;
            Check(session.ShowsImage && panel.StampVisible && panel.RecVisible && !panel.NoRecordingVisible, "La bodycam grababa en la charla con la cajera: hay imagen, estampado y REC");
            Check(panel.Stage.PeopleShown >= 1, $"La repetición vuelve a poner a las personas donde estaban (personas a la vista: {panel.Stage.PeopleShown})");
            Check(panel.StampId.Contains("BODY"), $"El estampado nombra el equipo (línea: «{panel.StampId}»)");

            // La imagen tiene que mirar a Lucía: la cámara de la repetición está donde estaba la bodycam y apunta hacia ella.
            var cashier = director.Find(CaseIds.Cashier);
            var viewCamera = panel.Stage.ViewCamera.transform;
            var toCashier = cashier.transform.position + Vector3.up * 1.2f - viewCamera.position;
            var facing = Vector3.Dot(viewCamera.forward, toCashier.normalized);
            var agentAt = shift.Log.Track(ShiftDirector.AgentTrack).TrySample(session.Clock, out var agentPose) ? agentPose.Position : Vector3.zero;
            Debug.Log($"[Código 4][selftest] Repetición en la charla: cámara en {viewCamera.position}, mira {viewCamera.forward}; agente grabado en {agentAt}; Lucía en {cashier.transform.position} (activa: {cashier.gameObject.activeSelf}); a {toCashier.magnitude:0.0} m, cos = {facing:0.00}; máscara de cultura {panel.Stage.ViewCamera.cullingMask}.");
            Check(facing > 0.8f && toCashier.magnitude < 6f, $"La bodycam de la repetición mira a Lucía (a {toCashier.magnitude:0.0} m, coseno {facing:0.00})");
            yield return Shot("55-revision-bodycam-charla-con-la-cajera");

            panel.SwitchCamera();
            yield return Wait(0.6f);
            Check(session.Camera == ReviewCamera.Dashcam && System.Math.Abs(session.Axis - instant) < 1e-6, "Cambiar a la dashcam conserva el mismo instante");
            Check(session.ShowsImage && panel.StampVisible && panel.RecVisible && panel.StampId.Contains("DASH"), $"La dashcam también grababa en ese instante (línea: «{panel.StampId}»)");
            yield return Shot("56-revision-dashcam-mismo-instante");

            // 6b. Más atrás, manejando hacia La Esquina: la dashcam grababa y la bodycam estaba apagada.
            Check(!double.IsNaN(_clockDriving), "El recorrido anotó un instante manejando hacia el local");
            session.SeekClock(_clockDriving);
            yield return Wait(0.6f);
            Check(session.ShowsImage && panel.StampVisible && !panel.NoRecordingVisible, "Manejando, la dashcam tiene imagen");
            yield return Shot("57-revision-dashcam-manejando");

            panel.SwitchCamera();
            yield return Wait(0.6f);
            Check(session.Camera == ReviewCamera.Bodycam && panel.NoRecordingVisible && panel.NoRecordingLabel == "Sin grabación", $"La bodycam estaba apagada en ese instante: «{panel.NoRecordingLabel}»");
            Check(!panel.StampVisible && !panel.RecVisible, "Y sin grabación no hay estampado ni REC");
            yield return Shot("58-revision-bodycam-sin-grabacion");

            // 6c. Reproducir, subir la velocidad y avanzar: hay que mirar cada cámara para darla por revisada.
            panel.SwitchCamera(); // dashcam
            session.Seek(session.Axis);
            panel.TogglePlay();
            var before = session.Axis;
            yield return Wait(1.2f);
            Check(session.Playing && session.Axis > before + 0.8d, $"Reproduciendo, el cursor avanza con el tiempo real aunque el mundo esté quieto ({session.Axis - before:0.0} s en 1,2 s)");
            panel.CycleSpeed();
            yield return Wait(0.4f);
            Check(session.Speed > 1f && panel.SpeedButtonText.Contains("2"), $"La velocidad sube (botón: «{panel.SpeedButtonText}»)");
            yield return Shot("59-revision-reproduciendo-a-2x");
            yield return Wait(1.6f);
            panel.TogglePlay();
            Check(!session.Playing, "Pausa");
            Check(session.Reviewed(ReviewCamera.Dashcam), "Mirar la dashcam con imagen alcanza para darla por revisada");
            session.Select(ReviewCamera.Bodycam);
            session.SeekClock(_clockCashier - 4d);
            panel.TogglePlay();
            yield return Wait(3.6f);
            panel.TogglePlay();
            Check(session.Reviewed(ReviewCamera.Bodycam), "Y la bodycam también");
            panel.Close();
            yield return Wait(0.6f);
            Check(Time.timeScale == 1f && screen.Review == null, "Al volver, el mundo vuelve a correr");
            Check(RainEffect.ViewOverride == null && GameObject.Find("Escenario_Repeticion") == null, "Y la repetición no deja nada en la escena");

            // 7. Cerrar el turno.
            Check(screen.CloseButtonEnabled && screen.HintText.Contains("Todo listo"), $"Con todo hecho se habilita «Cerrar el turno» (aviso: «{screen.HintText}»)");
            yield return Shot("60-terminal-todo-listo");
            screen.CloseShift();
            yield return Wait(0.7f);
            Check(shift.ShiftClosed && screen.SummaryVisible, "Se cierra el turno y se muestra el resumen");
            Check(screen.SummaryTitle.StartsWith("Turno cerrado ·"), $"Título: «{screen.SummaryTitle}»");
            Check(screen.SummaryText.Contains("Bodycam:") && screen.SummaryText.Contains("Dashcam:") && screen.SummaryText.Contains("Código 4"), "El resumen cuenta el caso y cuánto grabó cada cámara");
            Check(!vehicle.State.DashcamRecording && !gear.Equipment.BodycamRecording, "Al cerrar el turno ninguna cámara sigue grabando");
            yield return Shot("61-resumen-del-turno");

            Check(!string.IsNullOrEmpty(shift.SavedFile) && File.Exists(shift.SavedFile), $"La repetición quedó guardada en el equipo: {(string.IsNullOrEmpty(shift.SavedFile) ? "(nada)" : Path.GetFileName(shift.SavedFile))}");
            if (!string.IsNullOrEmpty(shift.SavedFile) && File.Exists(shift.SavedFile))
            {
                var loaded = ReplayFile.TryLoad(shift.SavedFile, out var log, out var body, out var dash);
                Check(loaded && log.Events.Count > 5 && body.Spans.Count > 0 && dash.Spans.Count > 0, $"Y se vuelve a leer: {(loaded ? $"{log.Events.Count} eventos, {log.TrackNames.Count()} pistas, {new FileInfo(shift.SavedFile).Length / 1024} KB" : "no se pudo leer")}");
            }
            ReplayFile.FolderOverride = null;
        }
    }
}
