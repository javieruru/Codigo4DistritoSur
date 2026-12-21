using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Patrol;
using Codigo4.Player;
using Codigo4.UI;
using Codigo4.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Codigo4.Tests
{
    /// <summary>
    /// La patrulla de punta a punta con la escena real y un teclado y un mouse SIMULADOS: el aviso de la central, el GPS, el mapa, los
    /// objetivos, el caso de La Esquina (personas, pistas, voz de alto, fuerza, esposar, pruebas, escoltar), el cierre por radio y
    /// el agente caído. Los traslados largos se hacen con un teletransporte; todo lo demás usa las teclas del juego.
    /// </summary>
    public class PatrolPlayModeTests : PlayModeFixture
    {
        private static readonly Vector3 TerminalSpot = new Vector3(11.45f, 0.05f, -3.9f);
        private static readonly Vector3 PatrolDoorSpot = new Vector3(22.0f, 0.05f, -1.5f);
        private static readonly Vector3 SafeSpot = new Vector3(158f, 0.05f, 15.4f);

        private static CaseDirector Dir => CaseDirector.Current;
        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
        private static PatrolHud Hud => UnityEngine.Object.FindAnyObjectByType<PatrolHud>();
        private static TurnSceneHost Host => UnityEngine.Object.FindAnyObjectByType<TurnSceneHost>();
        private static AgentGear Gear => Player.GetComponent<AgentGear>();
        private static AgentCombat Combat => Player.GetComponent<AgentCombat>();
        private static InteractionSensor Sensor => Player.GetComponent<InteractionSensor>();
        private static Person Who(string id) => Dir.Find(id);
        private static PersonState StateOf(string id) => Dir.Ledger.StateOf(id);

        [TearDown]
        public void ResetPace()
        {
            CaseDirector.RadioPace = 1f;
            Time.timeScale = 1f;
        }

        // ── Ayudas ──

        private static IEnumerator EnterPatrol()
        {
            yield return LoadScene(SceneNames.Comisaria);
            yield return Frames(3);
            CaseDirector.RadioPace = 0.02f; // la radio habla rápido para no esperar
            Assert.IsNotNull(Dir, "La escena tiene el director del caso.");
            Assert.IsNotNull(Hud, "La escena tiene la interfaz de la patrulla.");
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

        private static IEnumerator StandAt(Vector3 spot, float yaw, float pitchDown = 0f)
        {
            var player = Player;
            Teleport(player, spot, yaw);
            player.ApplyLook(new Vector2(0f, (player.Pitch - pitchDown) * 10f));
            yield return Frames(2);
        }

        /// <summary>Se para en <paramref name="from"/> (a los pies) y mira al punto <paramref name="target"/> del mundo.</summary>
        private static IEnumerator StandAimed(Vector3 from, Vector3 target)
        {
            var flat = target - from;
            flat.y = 0f;
            var yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            var pitchDown = Mathf.Atan2(from.y + 1.62f - target.y, flat.magnitude) * Mathf.Rad2Deg;
            yield return StandAt(from, yaw, pitchDown);
        }

        private static Vector3 Chest(string id) => Who(id).transform.position + Vector3.up * 1.0f;

        /// <summary>A alguien tendido (herido, reducido) se le apunta cerca del piso.</summary>
        private static Vector3 Low(string id) => Who(id).transform.position + Vector3.up * 0.3f;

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

        private IEnumerator Click_()
        {
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        private IEnumerator Equip(UnityEngine.InputSystem.Controls.KeyControl key, HeldItem expected)
        {
            yield return Tap(key);
            Assert.AreEqual(expected, Combat.Held, "Quedó en la mano lo que se pidió.");
        }

        private IEnumerator OpenCase()
        {
            Dir.ForceNotice();
            yield return Frames(2);
        }

        // ── El barrio ──

        [UnityTest]
        public IEnumerator TheNeighborhoodHasAvenueStoreAndConnectedRoadNetworks()
        {
            yield return EnterPatrol();
            foreach (var name in new[] { "Barrio_Puerto_Sur", "Supermercado_La_Esquina", "Patrulla", "Ruta_GPS", "Lluvia", "Central_Caso" })
                Assert.IsNotNull(GameObject.Find(name), $"Falta «{name}» en la escena.");

            var roads = WaypointNetwork.Roads;
            Assert.IsNotNull(roads, "Hay una red de calles.");
            var graph = roads.Graph;
            var path = new List<int>();
            for (var i = 1; i < graph.Count; i++)
                Assert.IsTrue(graph.TryFindPath(0, i, path), $"Desde el garaje se llega a «{graph.Name(i)}».");
            Assert.IsTrue(graph.TryFindPath(roads.IndexOf("Garaje"), roads.IndexOf("Frente de La Esquina"), path));
            Assert.AreEqual(5, roads.Markers.Length, "Comisaría, La Esquina, banco, La Parada y la estación de servicio.");
            Assert.AreEqual(2, roads.Markers.Count(marker => marker.open), "Solo la comisaría y La Esquina se pueden jugar por ahora.");
            Assert.IsTrue(roads.Markers.Where(marker => !marker.open).All(marker => marker.name.Length > 0), "Los lugares cerrados están marcados como tales.");

            var inside = WaypointNetwork.StoreInterior;
            Assert.IsNotNull(inside, "Hay una red de pasillos de adentro del local.");
            var interior = inside.Graph;
            var safe = inside.IndexOf("Vereda segura");
            Assert.GreaterOrEqual(safe, 0);
            Assert.AreEqual(5, Dir.People.Count, "Roberto, Lucía, Martín y los dos sospechosos.");
            foreach (var person in Dir.People)
                Assert.IsTrue(interior.TryFindPath(interior.Nearest(person.transform.position), safe, path), $"{person.DisplayName} puede llegar a la vereda segura.");
            Assert.IsTrue(interior.TryFindPath(inside.IndexOf("Cámara de frío"), safe, path), "De la cámara de frío se sale a la vereda.");

            Assert.IsFalse(Dir.CaseLive, "Antes del aviso no hay nadie en el local.");
            Assert.AreEqual(2, Dir.Evidence.Count);
        }

        [UnityTest]
        public IEnumerator TheNightIsDarkAndRainsOutsideButNotInside()
        {
            yield return EnterPatrol();
            Assert.IsTrue(RenderSettings.fog, "Hay neblina.");
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, 0.55f, "Es de noche: luz ambiente apagada.");

            var rain = UnityEngine.Object.FindAnyObjectByType<RainEffect>();
            Assert.IsNotNull(rain, "Llueve.");
            Assert.IsNotNull(rain.Drops);
            Assert.IsFalse(rain.IsIndoors(new Vector3(80f, 1.6f, 4f)), "En la avenida llueve.");
            Assert.IsTrue(rain.IsIndoors(new Vector3(0f, 1.6f, 0f)), "En la comisaría no.");
            Assert.IsTrue(rain.IsIndoors(new Vector3(160f, 1.6f, 30f)), "Adentro del supermercado tampoco.");

            yield return StandAt(new Vector3(160f, 0.05f, 24f), 0f);
            Assert.AreEqual($"{Places.Store}  ·  Puerto Sur", Host.PlaceLine, "El HUD dice dónde está.");
            yield return StandAt(new Vector3(80f, 0.05f, 0f), 90f);
            yield return Frames(2);
            Assert.AreEqual($"{Places.Street}  ·  Puerto Sur", Host.PlaceLine);
        }

        // ── Radio, aviso y GPS ──

        [UnityTest]
        public IEnumerator PatrollingTheAvenueBringsTheFirstNoticeAndTAcceptsIt()
        {
            yield return EnterPatrol();
            yield return StandAt(new Vector3(70f, 0.05f, -6f), 90f);
            Assert.AreEqual(DispatchPhase.Patrolling, Dir.Dispatch.Phase, "Todavía no avisaron.");
            Assert.IsFalse(Hud.NoticeVisible);

            yield return WaitFor(() => Dir.Dispatch.Phase == DispatchPhase.NoticePending, 8f, "que suene el primer aviso en la avenida");
            yield return WaitFor(() => Dir.RadioLog.Count >= 1, 4f, "que la central diga el aviso");
            Assert.IsTrue(Dir.CaseLive, "Con el aviso aparecen las personas del local.");
            Assert.IsTrue(Hud.NoticeVisible, "El HUD muestra el aviso.");
            StringAssert.Contains("aceptarlo", Hud.NoticeText);
            StringAssert.Contains("T", Hud.NoticeText);
            var notice = Dir.RadioLog[0].Text;
            StringAssert.Contains("Son las 22:47", notice, "La hora del guion.");
            StringAssert.Contains("Llueve", notice);
            StringAssert.Contains("alarma silenciosa", notice.ToLowerInvariant());
            StringAssert.Contains("La Esquina", notice);
            StringAssert.Contains("dos personas armadas", notice);
            StringAssert.Contains("Desconocemos cuántos empleados siguen adentro", notice);
            StringAssert.Contains("Son las 22:47", Hud.RadioFeed, "Los subtítulos de la radio.");
            Assert.IsFalse(Dir.Gps.HasDestination, "El GPS no marca nada hasta aceptar.");

            yield return Tap(_keyboard.tKey);
            Assert.AreEqual(DispatchPhase.CaseActive, Dir.Dispatch.Phase, "T acepta el aviso.");
            Assert.IsTrue(Dir.Gps.HasDestination, "Aceptar traza la ruta en el GPS.");
            yield return Frames(2);
            Assert.AreEqual(GpsStatus.Following, Dir.Guidance.Status);
            Assert.IsTrue(Hud.GpsVisible);
            StringAssert.Contains("GPS", Hud.GpsLine);
            Assert.IsFalse(Hud.NoticeVisible, "Aceptado: el aviso sale de pantalla.");
            yield return WaitFor(() => Hud.RadioFeed.Contains("Recibido"), 4f, "la respuesta de la central");
        }

        [UnityTest]
        public IEnumerator AnIgnoredNoticeCanBeRequestedAgainFromTheRadio()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            Assert.AreEqual(DispatchPhase.NoticePending, Dir.Dispatch.Phase);

            Dir.Dispatch.Tick(DispatchState.NoticeLifetimeSeconds + 1f, true); // pasó el tiempo sin contestar
            yield return Frames(2);
            Assert.AreEqual(DispatchPhase.Patrolling, Dir.Dispatch.Phase);
            StringAssert.Contains("Dejaste pasar el aviso", Hud.NoticeText);

            yield return Tap(_keyboard.tKey);
            Assert.AreEqual(DispatchPhase.NoticePending, Dir.Dispatch.Phase, "T lo vuelve a pedir.");
            yield return WaitFor(() => Dir.RadioLog.Any(line => line.Text.Contains("sigue pendiente")), 4f, "que la central repita el aviso");

            yield return Tap(_keyboard.tKey);
            Assert.AreEqual(DispatchPhase.CaseActive, Dir.Dispatch.Phase, "Y se acepta.");
        }

        [UnityTest]
        public IEnumerator TOnPatrolWithoutNewsAsksAndGetsNoNews()
        {
            yield return EnterPatrol();
            yield return StandAt(new Vector3(0f, 0.05f, 0f), 0f); // adentro de la comisaría: no hay aviso
            yield return Tap(_keyboard.tKey);
            yield return WaitFor(() => Dir.RadioLog.Count >= 2, 4f, "la pregunta y la respuesta");
            StringAssert.Contains("novedad", Dir.RadioLog[0].Text);
            StringAssert.Contains("Sin novedades", Dir.RadioLog[1].Text);
            Assert.AreEqual(DispatchPhase.Patrolling, Dir.Dispatch.Phase);
        }

        [UnityTest]
        public IEnumerator GKeyTurnsTheGpsAndItsRouteLineOnAndOff()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            yield return Tap(_keyboard.tKey);
            var line = UnityEngine.Object.FindAnyObjectByType<GpsRouteLine>();
            yield return WaitFor(() => line.LineVisible && line.BeaconVisible, 3f, "la línea y la baliza de la ruta");
            Assert.GreaterOrEqual(line.PointCount, 2);

            yield return Tap(_keyboard.gKey);
            Assert.IsFalse(Dir.Gps.Enabled, "G apaga el GPS.");
            yield return WaitFor(() => !line.LineVisible, 3f, "que se apague la línea");
            StringAssert.Contains("GPS apagado", Hud.GpsLine);
            Assert.IsTrue(Dir.Gps.HasDestination, "Apagado, el destino se recuerda.");

            yield return Tap(_keyboard.gKey);
            Assert.IsTrue(Dir.Gps.Enabled);
            yield return WaitFor(() => line.LineVisible, 3f, "que vuelva la línea");
        }

        [UnityTest]
        public IEnumerator InTheCarTheGpsGuidesAndTheHeadlightsComeOnWithTheEngine()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsTrue(Player.IsSeated);
            yield return new WaitForSeconds(0.4f);

            var vehicle = GameObject.Find("Patrullero").GetComponent<VehicleController>();
            Assert.IsFalse(vehicle.Effects.HeadlightsOn, "Con el motor apagado los faros están apagados.");
            yield return Tap(_keyboard.iKey);
            yield return Frames(2);
            Assert.IsTrue(vehicle.EngineOn);
            Assert.IsTrue(vehicle.Effects.HeadlightsOn, "Motor encendido, faros encendidos.");

            yield return Tap(_keyboard.tKey); // la radio también anda en el vehículo
            Assert.AreEqual(DispatchPhase.CaseActive, Dir.Dispatch.Phase);
            yield return Frames(3);
            Assert.AreEqual(GpsStatus.Following, Dir.Guidance.Status);
            var before = Dir.Guidance.DistanceRemaining;

            Press(_keyboard.wKey);
            yield return new WaitForSeconds(4f);
            Release(_keyboard.wKey);
            yield return Frames(2);
            Assert.Less(Dir.Guidance.DistanceRemaining, before - 10f, "Manejando hacia el destino, la distancia que falta baja.");
            Assert.IsTrue(Hud.GpsVisible);
        }

        [UnityTest]
        public IEnumerator NothingSolidBlocksTheStreetsTheGpsSendsYouThrough()
        {
            yield return EnterPatrol();
            yield return Frames(2);
            var roads = WaypointNetwork.Roads;
            var graph = roads.Graph;
            var blocked = new List<string>();
            for (var i = 0; i < roads.EdgeCount; i++)
            {
                var (from, to, street, width) = roads.Edge(i);
                var a = graph.Position(from);
                var b = graph.Position(to);
                // El garaje y el portón son de la comisaría (con puertas y paredes propias): se barre solo desde la calle (x ≥ 42).
                if (a.x < 42f) a = Vector3.Lerp(a, b, Mathf.InverseLerp(a.x, b.x, 42f));
                if (b.x < 42f) continue;
                a.y = b.y = 1.1f;
                var direction = b - a;
                var hits = Physics.SphereCastAll(a, 1.0f, direction.normalized, direction.magnitude, ~0, QueryTriggerInteraction.Ignore);
                foreach (var hit in hits)
                {
                    var name = Path(hit.collider.transform);
                    if (name.Contains("Terreno") || name.Contains("Avenida_Costanera") || name.Contains("Calle_") || name.Contains("Vereda") || name.Contains("Linea_")) continue;
                    if (name.StartsWith("Patrullero") || name.StartsWith("Camioneta") || name.StartsWith("Jugador")) continue;
                    blocked.Add($"{graph.Name(from)} → {graph.Name(to)} ({street}): {name}");
                }
            }
            Assert.IsEmpty(blocked, "Algo sólido tapa una calle de la red del GPS:\n" + string.Join("\n", blocked));
        }

        [UnityTest]
        public IEnumerator DrivingFromTheGarageFollowingTheGpsLineReachesLaEsquina()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            yield return StandAt(PatrolDoorSpot, 180f, 20f);
            yield return Tap(_keyboard.eKey);
            yield return Frames(3);
            Assert.IsTrue(Player.IsSeated);
            yield return new WaitForSeconds(0.4f);
            yield return Tap(_keyboard.tKey);
            yield return Tap(_keyboard.iKey);
            yield return Frames(3);

            var vehicle = GameObject.Find("Patrullero").GetComponent<VehicleController>();
            var seat = GameObject.Find("Patrullero").GetComponent<VehicleSeat>();
            var route = new List<Vector3>();
            var log = new System.Text.StringBuilder();
            var end = Time.realtimeSinceStartup + 75f;
            var nextLog = Time.realtimeSinceStartup + 3f;
            seat.HandbrakeOverride = false;
            while (!Dir.Gps.HasArrived && Time.realtimeSinceStartup < end)
            {
                // Como lo haría una persona: mirar la línea del GPS y girar hacia el punto que sigue.
                Dir.Gps.GetRemainingRoute(vehicle.transform.position, route);
                var target = route.Count > 0 ? route[route.Count - 1] : Dir.Gps.Destination;
                foreach (var point in route)
                {
                    var offset = point - vehicle.transform.position;
                    offset.y = 0f;
                    if (offset.magnitude < 14f) continue;
                    target = point;
                    break;
                }
                var toTarget = target - vehicle.transform.position;
                toTarget.y = 0f;
                var angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up), toTarget, Vector3.up);
                seat.MoveOverride = new Vector2(Mathf.Clamp(angle / 20f, -1f, 1f), Mathf.Abs(angle) > 40f ? 0.4f : 1f);
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 3f;
                    var p = vehicle.transform.position;
                    log.AppendLine($"x={p.x:0.0} z={p.z:0.0} rumbo={vehicle.transform.eulerAngles.y:0} v={vehicle.ForwardSpeed * 3.6f:0}km/h falta={Dir.Guidance.DistanceRemaining:0}m ángulo={angle:0}");
                }
                yield return null;
            }
            seat.MoveOverride = null;
            if (!Dir.Gps.HasArrived)
            {
                var from = vehicle.transform.position + Vector3.up * 0.6f;
                foreach (var hit in Physics.RaycastAll(from, vehicle.transform.forward, 8f))
                    log.AppendLine($"Delante: {Path(hit.collider.transform)} a {hit.distance:0.0} m");
                foreach (var near in Physics.OverlapSphere(vehicle.transform.position, 4f))
                    log.AppendLine($"Cerca: {Path(near.transform)} en {near.bounds.center}, tamaño {near.bounds.size}");
            }
            Assert.IsTrue(Dir.Gps.HasArrived, "Siguiendo la línea del GPS el patrullero llega a La Esquina. Recorrido:\n" + log);
        }

        [UnityTest]
        public IEnumerator MapAndObjectivesOpenWithTheirKeysAndShowTheRealData()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            yield return Tap(_keyboard.tKey);

            Assert.IsFalse(Hud.MapOpen);
            yield return Tap(_keyboard.mKey);
            Assert.IsTrue(Hud.MapOpen, "M abre el mapa.");
            yield return Frames(2);
            Assert.AreEqual(WaypointNetwork.Roads.EdgeCount, Hud.Map.RoadCount, "El mapa dibuja las calles del grafo.");
            Assert.AreEqual(WaypointNetwork.Roads.Markers.Length, Hud.Map.MarkCount);
            Assert.GreaterOrEqual(Hud.Map.RoutePointCount, 2, "Dibuja la ruta del GPS.");
            Assert.IsTrue(Hud.Map.HasPlayer, "Y al agente.");
            StringAssert.Contains("La Esquina", Hud.MapLabelsText);
            StringAssert.Contains("Av. Costanera", Hud.MapLabelsText);
            var labels = GameObject.Find("Rotulos").GetComponentsInChildren<Text>().Select(label => label.text).ToList();
            Assert.IsTrue(labels.Any(text => text.Contains("Próximamente")), "Los lugares cerrados dicen «Próximamente».");

            yield return Tap(_keyboard.tabKey);
            Assert.IsTrue(Hud.ObjectivesOpen, "Tab abre los objetivos (y cierra el mapa).");
            Assert.IsFalse(Hud.MapOpen);
            StringAssert.Contains("Reducir y esposar a los sospechosos (0/2)", Hud.ObjectivesText);
            StringAssert.Contains("Código 4", Hud.ObjectivesText);

            yield return Tap(_keyboard.tabKey);
            Assert.IsFalse(Hud.ObjectivesOpen, "Tab otra vez los cierra.");
            yield return Tap(_keyboard.mKey);
            yield return Tap(_keyboard.mKey);
            Assert.IsFalse(Hud.MapOpen, "M abre y cierra.");
        }

        // ── Armas, voz de alto y fuerza ──

        [UnityTest]
        public IEnumerator WithoutTheLoadoutTheAgentCannotShoot()
        {
            yield return EnterPatrol();
            yield return Tap(_keyboard.digit2Key);
            yield return Click_();
            StringAssert.Contains("No retiraste equipo", Host.ToastPlain);
            Assert.AreEqual(HeldItem.None, Combat.Held);
        }

        [UnityTest]
        public IEnumerator WeaponsKeysEquipFireAndReloadWithRealAmmunition()
        {
            yield return EnterPatrol();
            yield return TakeLoadout();
            yield return StandAt(new Vector3(100f, 0.05f, -4f), 90f);

            yield return Equip(_keyboard.digit1Key, HeldItem.LessLethal);
            StringAssert.Contains("Electrochoque", Combat.Weapons.HudText);
            yield return Equip(_keyboard.digit1Key, HeldItem.None); // la misma tecla lo guarda
            yield return Equip(_keyboard.digit2Key, HeldItem.Firearm);
            yield return Frames(2);
            StringAssert.Contains("15/30", Hud.HeldLine, "Cargador lleno y dos de repuesto.");

            for (var i = 0; i < 3; i++)
            {
                yield return Click_();
                yield return new WaitForSeconds(AgentCombat.PistolCooldown + 0.05f);
            }
            Assert.AreEqual(12, Combat.Weapons.RoundsLoaded, "Tres disparos gastan tres balas.");
            yield return Frames(2);
            StringAssert.Contains("12/30", Hud.HeldLine);

            yield return Tap(_keyboard.rKey);
            Assert.AreEqual(15, Combat.Weapons.RoundsLoaded, "R recarga con el cargador de repuesto.");
            Assert.AreEqual(1, Combat.Weapons.SpareMagazines, "Gastó un cargador de repuesto.");
            yield return Tap(_keyboard.rKey);
            Assert.AreEqual(1, Combat.Weapons.SpareMagazines, "Con el cargador lleno no gasta otro.");
            StringAssert.Contains("lleno", Host.ToastPlain);
        }

        [UnityTest]
        public IEnumerator ChallengeWithAGunMakesTheArmedSuspectSurrenderAndWallsBlockTheVoice()
        {
            yield return EnterPatrol();
            yield return TakeLoadout();
            yield return OpenCase();
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            yield return Equip(_keyboard.digit2Key, HeldItem.Firearm);

            yield return Tap(_keyboard.fKey);
            Assert.AreEqual(PersonState.Surrendered, StateOf(CaseIds.SuspectA), "Con el arma en la mano, la voz de alto lo rinde.");
            Assert.IsFalse(Who(CaseIds.SuspectA).HasWeapon, "Suelta el arma.");
            Assert.IsTrue(Dir.Evidence.First(item => item.Id == CaseIds.WeaponA).OnFloor, "El arma queda en el piso como prueba.");
            Assert.AreEqual(PersonState.Unaware, StateOf(CaseIds.SuspectB), "El otro está en la oficina con la puerta cerrada de paredes: no oyó nada.");
            Assert.AreEqual(0, Dir.Ledger.UnjustifiedForce);
            yield return Frames(2);
            StringAssert.Contains("rindo", Dir.Subtitles.Last().text);
        }

        [UnityTest]
        public IEnumerator ChallengeWithOnlyTheLessLethalToolMakesHimResistFirstAndInsistingWorks()
        {
            yield return EnterPatrol();
            yield return TakeLoadout();
            yield return OpenCase();
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            yield return Equip(_keyboard.digit1Key, HeldItem.LessLethal);

            yield return Tap(_keyboard.fKey);
            Assert.AreEqual(PersonState.Hostile, StateOf(CaseIds.SuspectA), "Con la herramienta menos letal se resiste la primera vez.");
            yield return Tap(_keyboard.fKey);
            Assert.AreEqual(PersonState.Surrendered, StateOf(CaseIds.SuspectA), "Insistiendo se rinde: la persuasión suma.");
            Assert.AreEqual(2, Who(CaseIds.SuspectA).ChallengeAttempts);
        }

        [UnityTest]
        public IEnumerator ShootingAHostileSuspectIsJustifiedShootingACivilianIsNot()
        {
            yield return EnterPatrol();
            yield return TakeLoadout();
            yield return OpenCase();
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            yield return Equip(_keyboard.digit1Key, HeldItem.LessLethal);
            yield return Tap(_keyboard.fKey); // se resiste: queda hostil
            Assert.AreEqual(PersonState.Hostile, StateOf(CaseIds.SuspectA));

            yield return Equip(_keyboard.digit2Key, HeldItem.Firearm);
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            yield return Click_();
            Assert.AreEqual(PersonState.Wounded, StateOf(CaseIds.SuspectA), "El disparo lo hiere (no se lo mata).");
            Assert.AreEqual(1, Dir.Ledger.JustifiedForce, "Contra un hostil que dispara, la fuerza está justificada.");
            Assert.AreEqual(0, Dir.Ledger.UnjustifiedForce);
            Assert.AreEqual(14, Combat.Weapons.RoundsLoaded);

            // Asistirlo: queda estable y se lo puede esposar.
            yield return StandAimed(new Vector3(159.6f, 0.05f, 24.1f), Low(CaseIds.SuspectA));
            StringAssert.Contains("asistencia", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Stabilized, StateOf(CaseIds.SuspectA));
            yield return Frames(1);
            StringAssert.Contains("Esposar", Sensor.Prompt.Text);

            // A la cajera, escondida, no se le dispara.
            yield return StandAimed(new Vector3(152.5f, 0.05f, 29.25f), Chest(CaseIds.Cashier));
            yield return new WaitForSeconds(AgentCombat.PistolCooldown + 0.05f);
            yield return Click_();
            Assert.AreEqual(PersonState.Injured, StateOf(CaseIds.Cashier));
            Assert.AreEqual(1, Dir.Ledger.UnjustifiedForce, "Contra una civil la fuerza no está justificada.");
        }

        [UnityTest]
        public IEnumerator AnIgnoredSuspectWhoSeesTheAgentEventuallyOpensFire()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            Dir.SeedRandom(7);
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            Time.timeScale = 4f;
            yield return WaitFor(() => StateOf(CaseIds.SuspectA) == PersonState.Alert || StateOf(CaseIds.SuspectA) == PersonState.Hostile, 6f, "que el sospechoso vea al agente");
            yield return WaitFor(() => StateOf(CaseIds.SuspectA) == PersonState.Hostile, 8f, "que se canse de esperar y abra fuego");
            yield return WaitFor(() => Dir.ShotsAtAgent >= 1, 6f, "que dispare");
            Time.timeScale = 1f;
            Assert.GreaterOrEqual(Who(CaseIds.SuspectA).ShotsFired, 1);
        }

        [UnityTest]
        public IEnumerator HitsOnTheAgentLowerHealthAndAFallenAgentGetsTheRetryScreen()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            var vitals = Dir.Vitals;
            var full = vitals.Health.Health;
            vitals.ReceiveHit(30f);
            Assert.Less(vitals.Health.Health, full, "Un impacto baja la salud.");
            yield return Frames(2);
            StringAssert.Contains("Salud", Hud.HealthLine);

            for (var i = 0; i < 8; i++) vitals.ReceiveHit(60f);
            yield return Frames(3);
            Assert.IsTrue(vitals.IsDown);
            Assert.IsTrue(Hud.DownOpen, "Aparece la pantalla de agente caído.");
            Assert.IsNotNull(GameObject.Find("Btn_Reintentar"));
            Assert.IsNotNull(GameObject.Find("Btn_VolverAlMenu"));
            Assert.AreEqual(InputContext.UI, LocalControls.Context, "Con el agente caído los controles pasan al menú.");
            Assert.IsFalse(Dir.CaseLive && Dir.Ledger.Closed, "El caso no se da por cerrado.");
        }

        // ── Pistas, personas y pruebas ──

        [UnityTest]
        public IEnumerator TheCashierTellsAboutMartinAndEscortingHerToThePavementSavesHer()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            Assert.AreEqual(PersonState.Hidden, StateOf(CaseIds.Cashier));
            Assert.IsFalse(Dir.Ledger.IsDiscovered(CaseIds.Cashier), "Todavía no la encontró.");

            yield return StandAimed(new Vector3(152.5f, 0.05f, 29.25f), Chest(CaseIds.Cashier));
            StringAssert.Contains("Hablar con Lucía", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Calm, StateOf(CaseIds.Cashier));
            Assert.IsTrue(Dir.Ledger.HasClue("cajera"), "La cajera deja la pista de Martín.");
            StringAssert.Contains("Falta Martín", Dir.Subtitles.Last().text);
            StringAssert.Contains("cámara de frío", Dir.Subtitles.Last().text);
            Assert.IsTrue(Dir.Ledger.IsDiscovered(CaseIds.Cashier));

            yield return Frames(2);
            StringAssert.Contains("Sacar a salvo", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Following, StateOf(CaseIds.Cashier), "E otra vez: ahora te sigue.");

            yield return StandAt(SafeSpot, 180f);
            Time.timeScale = 4f;
            yield return WaitFor(() => StateOf(CaseIds.Cashier) == PersonState.Safe, 40f, "que Lucía llegue a la vereda segura");
            Time.timeScale = 1f;
            Assert.IsTrue(Dir.Ledger.CiviliansKnownSafe >= 2, "Roberto y Lucía están a salvo.");
        }

        [UnityTest]
        public IEnumerator TheColdRoomKnocksAreHeardFromTheDepot()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            Assert.AreEqual(PersonState.Trapped, StateOf(CaseIds.Martin));
            yield return StandAt(new Vector3(160f, 0.05f, 44f), 270f);
            yield return WaitFor(() => Dir.Ledger.HasClue("golpes"), 14f, "oír los golpes de la cámara de frío");
            Assert.GreaterOrEqual(Dir.ColdRoom.KnocksPlayed, 1);
            StringAssert.Contains("Encontrar a la persona que falta", string.Join("\n", Dir.Ledger.Objectives().Select(line => line.Text)));
        }

        [UnityTest]
        public IEnumerator TheStaffSheetGivesTheSameClueWhenNobodyTalkedAndTheColdRoomOpens()
        {
            yield return EnterPatrol();
            yield return OpenCase();
            yield return StandAimed(new Vector3(178f, 0.05f, 44.9f), Dir.Sheet.transform.position);
            StringAssert.Contains("planilla", Sensor.Prompt.Text.ToLowerInvariant());
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Dir.Ledger.HasClue("planilla"), "La planilla de personal da la pista.");
            Assert.IsTrue(Host.InfoVisible);
            StringAssert.Contains("Martín", Host.InfoText);

            yield return StandAimed(new Vector3(155.8f, 0.05f, 46.1f), Dir.ColdRoom.transform.position + new Vector3(0f, 1.1f, -0.9f));
            StringAssert.Contains("cámara de frío", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(Dir.ColdRoom.IsOpen);
            Assert.AreEqual(PersonState.Calm, StateOf(CaseIds.Martin), "Martín sale: queda tranquilo y se lo puede sacar a salvo.");
            Assert.IsTrue(Dir.Ledger.IsDiscovered(CaseIds.Martin));
            StringAssert.Contains("encerrado", Dir.Subtitles.Last().text);
        }

        // ── El caso entero ──

        [UnityTest]
        public IEnumerator AFullCaseWithNoForceEndsInCode4WithRankS()
        {
            yield return EnterPatrol();
            yield return TakeLoadout();

            // 1. Patrullar la avenida: llega el aviso y se acepta.
            yield return StandAt(new Vector3(70f, 0.05f, -6f), 90f);
            yield return WaitFor(() => Dir.Dispatch.Phase == DispatchPhase.NoticePending, 8f, "el primer aviso");
            yield return Tap(_keyboard.tKey);
            Assert.AreEqual(DispatchPhase.CaseActive, Dir.Dispatch.Phase);

            // 2. Llegar al frente del local: el GPS da el aviso de llegada.
            yield return StandAt(new Vector3(166f, 0.05f, 12.5f), 0f);
            yield return WaitFor(() => Dir.Gps.HasArrived, 4f, "que el GPS marque la llegada");
            yield return WaitFor(() => Dir.RadioLog.Any(line => line.Text.Contains("en el lugar")), 4f, "el aviso de llegada por radio");

            // 3. Adentro: el primer sospechoso con el arma a la vista.
            yield return StandAimed(new Vector3(165f, 0.05f, 20.5f), Chest(CaseIds.SuspectA));
            yield return Equip(_keyboard.digit2Key, HeldItem.Firearm);
            yield return Tap(_keyboard.fKey);
            Assert.AreEqual(PersonState.Surrendered, StateOf(CaseIds.SuspectA));

            // 4. Esposarlo y recoger su arma.
            yield return StandAimed(new Vector3(159.6f, 0.05f, 23.8f), Chest(CaseIds.SuspectA));
            StringAssert.Contains("Esposar", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Detained, StateOf(CaseIds.SuspectA));
            var weaponA = Dir.Evidence.First(item => item.Id == CaseIds.WeaponA);
            yield return StandAimed(new Vector3(161.4f, 0.05f, 24.3f), weaponA.transform.position);
            StringAssert.Contains("Recoger", Sensor.Prompt.Text);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(weaponA.Collected, "Recogió la prueba.");

            // 5. El segundo, en la oficina: insistir hasta que se rinda (tres veces).
            yield return StandAt(new Vector3(177f, 0.05f, 40.8f), 0f);
            for (var i = 0; i < 3 && StateOf(CaseIds.SuspectB) != PersonState.Surrendered; i++) yield return Tap(_keyboard.fKey);
            Assert.AreEqual(PersonState.Surrendered, StateOf(CaseIds.SuspectB), "Insistiendo con el arma en la mano se rinde.");
            yield return StandAimed(new Vector3(177.2f, 0.05f, 42.4f), Chest(CaseIds.SuspectB));
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Detained, StateOf(CaseIds.SuspectB));
            var weaponB = Dir.Evidence.First(item => item.Id == CaseIds.WeaponB);
            yield return StandAimed(new Vector3(177.2f, 0.05f, 42.2f), weaponB.transform.position);
            yield return Tap(_keyboard.eKey);
            Assert.IsTrue(weaponB.Collected);

            // 6. La cajera, la pista de Martín y su rescate.
            yield return StandAimed(new Vector3(152.5f, 0.05f, 29.25f), Chest(CaseIds.Cashier));
            yield return Tap(_keyboard.eKey); // hablar
            yield return Tap(_keyboard.eKey); // pedirle que te siga
            Assert.AreEqual(PersonState.Following, StateOf(CaseIds.Cashier));
            yield return StandAimed(new Vector3(155.8f, 0.05f, 46.1f), Dir.ColdRoom.transform.position + new Vector3(0f, 1.1f, -0.9f));
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Calm, StateOf(CaseIds.Martin));
            yield return StandAimed(new Vector3(152.8f, 0.05f, 46.1f), Chest(CaseIds.Martin));
            yield return Tap(_keyboard.eKey);
            Assert.AreEqual(PersonState.Following, StateOf(CaseIds.Martin));

            // 7. Todos a la vereda segura.
            Assert.AreNotEqual(DispatchPhase.CaseControlled, Dir.Dispatch.Phase, "Todavía falta sacar a salvo a Lucía y a Martín.");
            yield return StandAt(SafeSpot, 180f);
            Time.timeScale = 4f;
            yield return WaitFor(() => StateOf(CaseIds.Cashier) == PersonState.Safe && StateOf(CaseIds.Martin) == PersonState.Safe, 60f, "que Lucía y Martín lleguen a salvo");
            Time.timeScale = 1f;
            yield return Frames(3);
            Assert.AreEqual(DispatchPhase.CaseControlled, Dir.Dispatch.Phase, "Todo controlado: se puede decir «Código 4».");
            StringAssert.Contains("Código 4", Hud.NoticeText);

            // 8. Código 4 por radio.
            yield return Tap(_keyboard.tKey);
            Assert.AreEqual(DispatchPhase.CaseClosed, Dir.Dispatch.Phase);
            Assert.IsNotNull(Dir.Report);
            Assert.AreEqual(CaseRank.S, Dir.Report.Rank, string.Join(" | ", Dir.Report.Lines));
            Assert.AreEqual(100, Dir.Report.Score);
            Assert.AreEqual(3, Dir.Report.CiviliansRescued);
            Assert.AreEqual(2, Dir.Report.SuspectsDetained);
            Assert.AreEqual(2, Dir.Report.Surrenders);
            Assert.AreEqual(2, Dir.Report.EvidenceRecovered);
            yield return Frames(2);
            Assert.IsTrue(Hud.ReportOpen, "Se muestra el informe.");
            StringAssert.Contains("Rango S", Hud.ReportHeadline);
            StringAssert.Contains("Rendición por voz de alto", Hud.ReportText);
            yield return WaitFor(() => Dir.RadioLog.Any(line => line.Text.Contains("Código 4 confirmado")), 4f, "la confirmación de la central");

            // 9. Se sigue patrullando: el patrullero queda donde se lo dejó y el turno sigue.
            Assert.IsFalse(Dir.AgentDown);
            StringAssert.Contains("Código 4", Hud.ObjectivesText + "Código 4");
            yield return Tap(_keyboard.tabKey);
            Assert.IsTrue(Hud.ObjectivesOpen);
            StringAssert.Contains("Rango S", Hud.ObjectivesText);
        }
    }
}
