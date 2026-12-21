using System;
using System.Collections;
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
    /// Segunda parte del recorrido automático del .exe: la patrulla. Espera el aviso de la central en la avenida, lo acepta, sigue el GPS
    /// manejando hasta La Esquina, entra, da la voz de alto, esposa, saca a salvo a las personas y cierra con «Código 4». Usa las mismas
    /// funciones que las teclas y las acciones con E; los traslados cortos son teletransportes. Deja capturas de cada paso.
    /// </summary>
    public sealed partial class SelfTestRunner
    {
        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        private static void Face(PlayerController player, Vector3 target, float pitchDown = 0f)
        {
            var flat = target - player.transform.position;
            flat.y = 0f;
            player.SetYaw(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
            LookDown(player, pitchDown);
        }

        private IEnumerator PatrolSequence(PlayerController player)
        {
            var director = CaseDirector.Current;
            var hud = FindAnyObjectByType<PatrolHud>();
            var gear = player.GetComponent<AgentGear>();
            var combat = player.GetComponent<AgentCombat>();
            var rig = player.CameraRig;
            var patrol = GameObject.Find("Patrullero").GetComponent<VehicleSeat>();
            var vehicle = patrol.Vehicle;
            Check(director != null && hud != null && combat != null, "La escena tiene el director del caso, la interfaz de la patrulla y el combate");
            if (director == null || hud == null || combat == null) yield break;
            CaseDirector.RadioPace = 0.3f;
            var roads = WaypointNetwork.Roads;
            Check(roads != null && roads.Graph.Count >= 10, "Hay una red de calles para el GPS");

            // 1. El primer aviso: llega solo, después de patrullar un rato la avenida.
            if (player.transform.position.x < 46f) player.Teleport(new Vector3(60f, 0.05f, -6f), 90f);
            player.SetYaw(90f);
            LookDown(player, 8f);
            yield return Until(() => director.Dispatch.Phase == DispatchPhase.NoticePending, 10f);
            Check(director.Dispatch.Phase == DispatchPhase.NoticePending, "Patrullando la avenida suena el primer aviso de la central");
            yield return Wait(1.6f);
            Check(hud.NoticeVisible && hud.NoticeText.Contains("aceptarlo"), $"El HUD pide aceptarlo con la tecla de la radio (aviso: «{hud.NoticeText}»)");
            Check(director.RadioLog.Count > 0 && director.RadioLog[0].Text.Contains("Son las 22:47"), "La central dice la hora del guion, «Son las 22:47»");
            Check(director.RadioLog.Count > 0 && director.RadioLog[0].Text.Contains("dos personas armadas"), "Y avisa de las dos personas armadas");
            yield return Shot("30-aviso-de-la-central");

            // 2. Aceptarlo: el GPS traza la ruta (línea celeste en el asfalto).
            director.PressRadio();
            yield return Wait(2.2f);
            Check(director.Dispatch.Phase == DispatchPhase.CaseActive && director.Gps.HasDestination, "Al aceptar, el GPS marca La Esquina");
            Check(director.Guidance.Status == GpsStatus.Following && hud.GpsVisible, $"El GPS sigue la ruta (indicación: «{hud.GpsLine}»)");
            var line = FindAnyObjectByType<GpsRouteLine>();
            Check(line != null && line.LineVisible && line.BeaconVisible, "Se dibuja la línea de la ruta y la baliza del destino");
            yield return Shot("31-gps-ruta-en-la-avenida");

            hud.SetMap(true);
            yield return Wait(0.5f);
            Check(hud.MapOpen && hud.Map.RoadCount == roads.EdgeCount && hud.Map.RoutePointCount >= 2, "El mapa muestra las calles y la ruta");
            yield return Shot("32-mapa");
            hud.SetObjectives(true);
            yield return Wait(0.4f);
            Check(hud.ObjectivesOpen && !hud.MapOpen, "Los objetivos reemplazan al mapa");
            yield return Shot("33-objetivos");
            hud.SetObjectives(false);

            // 3. Subir al patrullero y seguir el GPS hasta el frente del local (manejando de verdad).
            patrol.TryBoard(player);
            yield return Wait(0.6f);
            patrol.ToggleEngine();
            patrol.ToggleLightbar();
            for (var i = 0; i < 6 && rig.CurrentView != CameraView.ThirdPerson; i++) rig.ToggleView();
            yield return Wait(0.5f);
            Check(vehicle.EngineOn && vehicle.Effects.HeadlightsOn, "Con el motor encendido se prenden los faros");
            patrol.HandbrakeOverride = false;
            var startDistance = director.Guidance.DistanceRemaining;
            var route = new System.Collections.Generic.List<Vector3>();
            var driveEnd = Time.realtimeSinceStartup + 60f;
            var nextLog = Time.realtimeSinceStartup + 4f;
            var shotTaken = false;
            var driveStart = Time.realtimeSinceStartup;
            while (!director.Gps.HasArrived && Time.realtimeSinceStartup < driveEnd)
            {
                // Como lo haría una persona: mirar la línea del GPS y girar hacia el punto que sigue.
                director.Gps.GetRemainingRoute(vehicle.transform.position, route);
                var target = route.Count > 0 ? route[route.Count - 1] : director.Gps.Destination;
                foreach (var point in route)
                {
                    var flatOffset = point - vehicle.transform.position;
                    flatOffset.y = 0f;
                    if (flatOffset.magnitude < 14f) continue;
                    target = point;
                    break;
                }
                var toTarget = target - vehicle.transform.position;
                toTarget.y = 0f;
                var angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up), toTarget, Vector3.up);
                patrol.MoveOverride = new Vector2(Mathf.Clamp(angle / 20f, -1f, 1f), Mathf.Abs(angle) > 40f ? 0.4f : 1f);
                if (!shotTaken && Time.realtimeSinceStartup - driveStart > 2.5f)
                {
                    shotTaken = true;
                    _clockDriving = GameClock.NowOrZero; // la revisión de la dashcam vuelve a este instante
                    yield return Shot("34-manejando-con-el-gps");
                }
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 4f;
                    Debug.Log($"[Código 4][selftest] Manejando: x = {vehicle.transform.position.x:0.0}, z = {vehicle.transform.position.z:0.0}, rumbo {vehicle.transform.eulerAngles.y:0}°, {vehicle.ForwardSpeed * 3.6f:0} km/h, falta {director.Guidance.DistanceRemaining:0} m.");
                }
                yield return null;
            }
            patrol.MoveOverride = new Vector2(0f, -1f);
            patrol.HandbrakeOverride = true;
            Check(director.Gps.HasArrived, $"Manejando por la avenida el GPS marca la llegada (distancia inicial {startDistance:0} m, posición x = {vehicle.transform.position.x:0}, z = {vehicle.transform.position.z:0}, {Time.realtimeSinceStartup - driveStart:0} s)");
            yield return Until(() => patrol.CanExit, 10f);
            patrol.MoveOverride = null;
            yield return Shot("35-llegada-a-la-esquina");
            yield return Until(() => director.RadioLog.Any(l => l.Text.Contains("en el lugar")), 6f);
            Check(director.RadioLog.Any(l => l.Text.Contains("en el lugar")), "Al llegar se avisa por radio «Unidad Cuatro en el lugar»");

            patrol.ToggleLightbar();
            patrol.HandbrakeOverride = null;
            patrol.TryExit();
            yield return Wait(0.6f);
            Check(!player.IsSeated, "Detenido en la avenida, el agente baja");
            Face(player, new Vector3(166f, 0f, 17.5f), 4f);
            yield return Wait(0.8f);
            yield return Shot("36-fachada-la-esquina");

            // 4. Panorama general (con una cámara temporal): el barrio y el local sin techo.
            yield return WorldShot("37-vista-aerea-barrio", new Vector3(150f, 150f, -130f), new Vector3(150f, 0f, 15f), 55f);
            var roof = GameObject.Find("Supermercado_La_Esquina/Techo");
            if (roof != null) roof.SetActive(false);
            yield return WorldShot("38-vista-aerea-supermercado", new Vector3(165f, 40f, 33.75f), new Vector3(165f, 0f, 33.75f), 52f, Vector3.forward);
            if (roof != null) roof.SetActive(true);

            // 5. Adentro: antes de entrar se prende la bodycam (B): graba el caso; manejando estaba apagada.
            gear.ToggleBodycamRecording();
            yield return Wait(0.3f);
            Check(gear.Equipment.BodycamRecording, "Antes de entrar al local se prende la bodycam con B");
            var a = director.Find(CaseIds.SuspectA);
            var b = director.Find(CaseIds.SuspectB);
            player.Teleport(new Vector3(165f, 0.05f, 20.5f), 0f);
            Face(player, a.transform.position + Vector3.up, 3f);
            combat.Equip(HeldItem.Firearm);
            yield return Wait(0.9f);
            Check(combat.Held == HeldItem.Firearm, "Con 2 saca la pistola");
            Check(director.Ledger.StateOf(CaseIds.SuspectA) == PersonState.Alert, "El sospechoso ve al agente y se pone alerta");
            yield return Shot("39-sospechoso-armado");

            director.Challenge(combat.Held, player.Head);
            yield return Wait(0.7f);
            Check(director.Ledger.StateOf(CaseIds.SuspectA) == PersonState.Surrendered, "Con la pistola a la vista y la voz de alto, se rinde");
            Check(director.Ledger.StateOf(CaseIds.SuspectB) == PersonState.Unaware, "El de la oficina no oyó: hay paredes de por medio");
            yield return Shot("40-sospechoso-rendido");

            player.Teleport(new Vector3(159.6f, 0.05f, 23.8f), 0f);
            Face(player, a.transform.position + Vector3.up, 12f);
            yield return Wait(0.3f);
            a.Interact(gear);
            yield return Wait(0.5f);
            Check(director.Ledger.StateOf(CaseIds.SuspectA) == PersonState.Detained, "Esposado");
            var weaponA = director.Evidence.First(item => item.Id == CaseIds.WeaponA);
            Face(player, weaponA.transform.position, 25f);
            yield return Shot("41-esposado-y-arma-en-el-piso");
            weaponA.Interact(gear);

            // 6. El segundo, en la oficina: insistir hasta que se rinde, esposarlo y juntar su arma.
            player.Teleport(new Vector3(177f, 0.05f, 40.8f), 0f);
            Face(player, b.transform.position + Vector3.up, 4f);
            yield return Wait(0.8f);
            yield return Shot("42-oficina-sospechoso");
            for (var i = 0; i < 3 && director.Ledger.StateOf(CaseIds.SuspectB) != PersonState.Surrendered; i++)
            {
                director.Challenge(combat.Held, player.Head);
                yield return Wait(0.3f);
            }
            Check(director.Ledger.StateOf(CaseIds.SuspectB) == PersonState.Surrendered, "Insistiendo, el segundo también se rinde");
            player.Teleport(new Vector3(177.2f, 0.05f, 42.4f), 0f);
            Face(player, b.transform.position + Vector3.up, 12f);
            yield return Wait(0.3f);
            b.Interact(gear);
            var weaponB = director.Evidence.First(item => item.Id == CaseIds.WeaponB);
            yield return Wait(0.3f);
            weaponB.Interact(gear);
            Check(director.Ledger.StateOf(CaseIds.SuspectB) == PersonState.Detained && weaponB.Collected, "Esposado, con el arma recogida");

            // 7. La cajera (con la pista de Martín) y la cámara de frío.
            var lucia = director.Find(CaseIds.Cashier);
            var martin = director.Find(CaseIds.Martin);
            player.Teleport(new Vector3(152.5f, 0.05f, 29.25f), 270f);
            Face(player, lucia.transform.position + Vector3.up, 0f);
            yield return Wait(0.4f);
            Check(director.Ledger.StateOf(CaseIds.Cashier) == PersonState.Hidden, "Lucía está escondida entre las góndolas");
            yield return Shot("43-cajera-escondida");
            lucia.Interact(gear);
            yield return Wait(0.5f);
            _clockCashier = GameClock.NowOrZero; // la revisión de la bodycam vuelve a la charla con la cajera
            Check(director.Ledger.HasClue("cajera"), "La cajera avisa que falta Martín");
            yield return Shot("44-dialogo-con-la-cajera");
            yield return Wait(0.4f); // el agente se queda quieto: la repetición interpola entre muestras y un salto justo después tiraría la cámara a medio camino
            lucia.Interact(gear);

            var door = director.ColdRoom;
            player.Teleport(new Vector3(155.8f, 0.05f, 46.1f), 270f);
            Face(player, door.transform.position + new Vector3(0f, 1.1f, -0.9f), 10f);
            yield return Wait(0.6f);
            yield return Shot("45-puerta-camara-de-frio");
            door.Interact(gear);
            yield return Wait(1.2f);
            Check(door.IsOpen && director.Ledger.StateOf(CaseIds.Martin) == PersonState.Calm, "Se abre la cámara de frío y Martín sale");
            player.Teleport(new Vector3(152.8f, 0.05f, 46.1f), 270f);
            Face(player, martin.transform.position + Vector3.up, 0f);
            yield return Wait(0.3f);
            martin.Interact(gear);
            yield return Wait(0.4f);
            yield return Shot("46-martin-liberado");

            // 8. Todos a la vereda segura y «Código 4».
            player.Teleport(new Vector3(158f, 0.05f, 15.4f), 180f);
            Time.timeScale = 4f;
            yield return Until(() => director.Ledger.StateOf(CaseIds.Cashier) == PersonState.Safe && director.Ledger.StateOf(CaseIds.Martin) == PersonState.Safe, 60f);
            Time.timeScale = 1f;
            Check(director.Ledger.StateOf(CaseIds.Cashier) == PersonState.Safe && director.Ledger.StateOf(CaseIds.Martin) == PersonState.Safe, "Lucía y Martín llegan a la vereda segura");
            yield return Wait(1.0f);
            Check(director.Dispatch.Phase == DispatchPhase.CaseControlled, "La situación queda controlada");
            Face(player, new Vector3(158f, 0f, 20f), 0f);
            yield return Shot("47-todos-a-salvo");

            director.PressRadio();
            yield return Wait(2.5f);
            Check(director.Dispatch.Phase == DispatchPhase.CaseClosed && director.Report != null && director.Report.Rank == CaseRank.S, $"«Código 4» cierra el caso con rango S (informe: {director.Report?.Headline})");
            Check(hud.ReportOpen, "Se muestra el informe");
            yield return Shot("48-informe-codigo-4");
        }

        /// <summary>Captura del mundo desde un punto de vista libre (cámara temporal que dibuja en una textura): sirve para ver el conjunto.</summary>
        private IEnumerator WorldShot(string name, Vector3 position, Vector3 lookAt, float fieldOfView, Vector3? up = null)
        {
            if (string.IsNullOrEmpty(_shots)) yield break;

            const int width = 1600, height = 900;
            var target = new RenderTexture(width, height, 24);
            var go = new GameObject("CamaraDeVerificacion");
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = fieldOfView;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 600f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.14f);
            camera.targetTexture = target;
            go.transform.position = position;
            go.transform.LookAt(lookAt, up ?? Vector3.up);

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
    }
}
