using System.Collections.Generic;
using System.Linq;
using Codigo4.Core;
using NUnit.Framework;
using UnityEngine;

namespace Codigo4.Tests
{
    /// <summary>GPS, grafo de calles, munición, salud, caso (libro, objetivos, informe) y central: lógica pura, sin escena.</summary>
    public class PatrolLogicTests
    {
        // Calles de prueba con la misma forma que el barrio de la escena: una avenida (z = 0) y dos calles que la cruzan,
        // unidas al norte por otra calle. Dos caminos hasta La Esquina.
        private sealed class Map
        {
            public readonly WaypointGraph Graph = new();
            public int Garage, Ceibo, Store, Jacaranda, Far, CeiboN, JacarandaN;

            public Map()
            {
                Garage = Graph.AddNode(new Vector3(36, 0, 0), "Portón");
                Ceibo = Graph.AddNode(new Vector3(110, 0, 0), "Costanera y Ceibo");
                Store = Graph.AddNode(new Vector3(166, 0, 0), "La Esquina");
                Jacaranda = Graph.AddNode(new Vector3(190, 0, 0), "Costanera y Jacarandá");
                Far = Graph.AddNode(new Vector3(250, 0, 0), "Fin de la avenida");
                CeiboN = Graph.AddNode(new Vector3(110, 0, 90), "Ceibo y Tala");
                JacarandaN = Graph.AddNode(new Vector3(190, 0, 90), "Jacarandá y Tala");
                Graph.Connect(Garage, Ceibo, "Av. Costanera");
                Graph.Connect(Ceibo, Store, "Av. Costanera");
                Graph.Connect(Store, Jacaranda, "Av. Costanera");
                Graph.Connect(Jacaranda, Far, "Av. Costanera");
                Graph.Connect(Ceibo, CeiboN, "Calle Ceibo");
                Graph.Connect(CeiboN, JacarandaN, "Calle Tala");
                Graph.Connect(JacarandaN, Jacaranda, "Calle Jacarandá");
            }
        }

        private static List<int> Path(WaypointGraph g, int from, int to)
        {
            var path = new List<int>();
            return g.TryFindPath(from, to, path) ? path : null;
        }

        // ── Grafo ──

        [Test]
        public void ShortestPathIsTheDirectOneAndCountsMeters()
        {
            var m = new Map();
            var path = Path(m.Graph, m.Garage, m.Store);
            CollectionAssert.AreEqual(new[] { m.Garage, m.Ceibo, m.Store }, path);
            Assert.AreEqual(130f, m.Graph.PathLength(path), 0.01f);
        }

        [Test]
        public void BlockedStreetMakesThePathGoAround()
        {
            var m = new Map();
            m.Graph.SetBlocked(m.Ceibo, m.Store, true);
            var path = Path(m.Graph, m.Garage, m.Store);
            CollectionAssert.AreEqual(new[] { m.Garage, m.Ceibo, m.CeiboN, m.JacarandaN, m.Jacaranda, m.Store }, path);

            m.Graph.SetBlocked(m.Ceibo, m.Store, false);
            Assert.AreEqual(3, Path(m.Graph, m.Garage, m.Store).Count, "Al reabrir la calle vuelve el camino corto.");
        }

        [Test]
        public void NoPathWhenEverythingIsCutOff()
        {
            var m = new Map();
            m.Graph.SetBlocked(m.Ceibo, m.Store, true);
            m.Graph.SetBlocked(m.Store, m.Jacaranda, true);
            Assert.IsNull(Path(m.Graph, m.Garage, m.Store));
            Assert.IsNull(Path(m.Graph, 0, 99), "Un punto que no existe no tiene camino.");
        }

        [Test]
        public void NearestIgnoresHeight()
        {
            var m = new Map();
            Assert.AreEqual(m.Store, m.Graph.Nearest(new Vector3(170, 50, 3)));
            Assert.AreEqual(m.Garage, m.Graph.Nearest(new Vector3(0, 0, 0)));
            Assert.AreEqual(-1, new WaypointGraph().Nearest(Vector3.zero));
        }

        [Test]
        public void StreetNamesComeFromTheEdges()
        {
            var m = new Map();
            Assert.AreEqual("Calle Ceibo", m.Graph.StreetBetween(m.Ceibo, m.CeiboN));
            Assert.AreEqual("Calle Ceibo", m.Graph.StreetBetween(m.CeiboN, m.Ceibo));
            Assert.AreEqual(string.Empty, m.Graph.StreetBetween(m.Garage, m.Far));
        }

        // ── GPS ──

        private static GpsNavigator Gps(Map m, Vector3? destination = null)
        {
            var gps = new GpsNavigator(m.Graph);
            gps.SetDestination(destination ?? m.Graph.Position(m.Store), "La Esquina");
            return gps;
        }

        [Test]
        public void GpsWithoutDestinationSaysSo()
        {
            var gps = new GpsNavigator(new Map().Graph);
            var g = gps.Update(new Vector3(40, 0, 0));
            Assert.AreEqual(GpsStatus.NoDestination, g.Status);
            StringAssert.Contains("aviso", g.Text);
        }

        [Test]
        public void GpsFollowsAStraightRouteDownTheAvenue()
        {
            var m = new Map();
            var gps = Gps(m);
            var g = gps.Update(new Vector3(40, 0, 0), Vector3.right);
            Assert.AreEqual(GpsStatus.Following, g.Status);
            Assert.AreEqual(126f, g.DistanceRemaining, 1.5f);
            Assert.AreEqual(Maneuver.Arrive, g.Maneuver);
            Assert.AreEqual("Av. Costanera", g.CurrentStreet);
            StringAssert.Contains("La Esquina", g.Text);
            StringAssert.Contains("Costanera", g.Text);
            Assert.Greater(g.EtaSeconds, 5f);
            Assert.AreEqual(1, gps.RouteCount);
            Assert.GreaterOrEqual(gps.Route.Count, 3, "La ruta se puede dibujar.");
        }

        [Test]
        public void GpsDistanceShrinksWhileDriving()
        {
            var m = new Map();
            var gps = Gps(m);
            var before = gps.Update(new Vector3(40, 0, 0), Vector3.right).DistanceRemaining;
            var after = gps.Update(new Vector3(100, 0, 1), Vector3.right).DistanceRemaining;
            Assert.AreEqual(60f, before - after, 1f);
            Assert.AreEqual(1, gps.RouteCount, "Siguiendo la ruta no se traza de nuevo.");
        }

        [Test]
        public void GpsAnnouncesTheNextTurnWithItsStreet()
        {
            var m = new Map();
            var gps = Gps(m, m.Graph.Position(m.CeiboN)); // por la avenida hasta Ceibo y al norte (a la izquierda)
            var g = gps.Update(new Vector3(40, 0, 0), Vector3.right);
            Assert.AreEqual(Maneuver.Left, g.Maneuver);
            Assert.AreEqual("Calle Ceibo", g.NextStreet);
            Assert.AreEqual(70f, g.DistanceToManeuver, 2f);
            StringAssert.Contains("izquierda", g.Text);
            StringAssert.Contains("Calle Ceibo", g.Text);
            StringAssert.Contains("70 m", g.Text);

            var close = gps.Update(new Vector3(100, 0, 0), Vector3.right);
            StringAssert.Contains("ahora", close.Text, "Cerca del giro avisa «ahora».");
        }

        [Test]
        public void GpsTurnsRightWhenTheRoadBendsToTheRight()
        {
            var g = new WaypointGraph();
            var a = g.AddNode(new Vector3(0, 0, 0));
            var b = g.AddNode(new Vector3(100, 0, 0));
            var c = g.AddNode(new Vector3(100, 0, -80));
            g.Connect(a, b, "Calle Uno");
            g.Connect(b, c, "Calle Dos");
            var gps = new GpsNavigator(g);
            gps.SetDestination(g.Position(c), "Destino");
            Assert.AreEqual(Maneuver.Right, gps.Update(new Vector3(5, 0, 0), Vector3.right).Maneuver);
        }

        [Test]
        public void TakingAnotherStreetRecalculates()
        {
            var m = new Map();
            var gps = Gps(m);
            gps.Update(new Vector3(100, 0, 0), Vector3.right);
            Assert.AreEqual(1, gps.RouteCount);

            // El conductor dobla al norte por Ceibo y sigue: pasa los 22 m de la ruta y el GPS traza de nuevo.
            var g = gps.Update(new Vector3(110, 0, 60), Vector3.forward);
            Assert.AreEqual(2, gps.RouteCount);
            Assert.AreEqual(GpsStatus.Recalculating, g.Status);
            StringAssert.Contains("Recalculando", g.Text);

            // Ahora sigue hasta Tala y baja por Jacarandá: la ruta nueva lo lleva por ahí, sin mandarlo de vuelta.
            var next = gps.Update(new Vector3(110, 0, 70), Vector3.forward);
            Assert.AreEqual(GpsStatus.Following, next.Status);
            Assert.AreEqual(Maneuver.Right, next.Maneuver, "Al norte, Tala hacia el este es a la derecha.");
            Assert.AreEqual("Calle Tala", next.NextStreet);
        }

        [Test]
        public void GpsTellsYouToTurnAroundWhenYouAreHeadedAwayFromTheRoute()
        {
            var m = new Map();
            var gps = Gps(m);
            gps.Update(new Vector3(100, 0, 0), Vector3.right);
            // Va al norte pero todavía está cerca de la avenida: lo corto es volver.
            var first = gps.Update(new Vector3(110, 0, 26), Vector3.forward);
            Assert.AreEqual(Maneuver.UTurn, first.Maneuver);
            Assert.AreEqual(GpsStatus.Recalculating, first.Status);

            var g = gps.Update(new Vector3(110, 0, 27), Vector3.forward);
            Assert.AreEqual(GpsStatus.Following, g.Status);
            Assert.AreEqual(Maneuver.UTurn, g.Maneuver);
            StringAssert.Contains("cambio de sentido", g.Text);
        }

        [Test]
        public void TurningTheGpsOffKeepsTheDestination()
        {
            var m = new Map();
            var gps = Gps(m);
            gps.Update(new Vector3(40, 0, 0), Vector3.right);

            gps.SetEnabled(false);
            Assert.AreEqual(GpsStatus.Off, gps.Update(new Vector3(60, 0, 0)).Status);
            Assert.IsTrue(gps.HasDestination);
            Assert.AreEqual(0, gps.Route.Count, "Apagado no hay ruta para dibujar.");

            gps.SetEnabled(true);
            var g = gps.Update(new Vector3(60, 0, 0), Vector3.right);
            Assert.AreEqual(GpsStatus.Following, g.Status);
            Assert.AreEqual(106f, g.DistanceRemaining, 1.5f);
        }

        [Test]
        public void GpsArrivesNearTheDestinationAndStaysArrived()
        {
            var m = new Map();
            var gps = Gps(m);
            var g = gps.Update(new Vector3(150, 0, 0), Vector3.right);
            Assert.AreEqual(GpsStatus.Arrived, g.Status);
            Assert.IsTrue(gps.HasArrived);
            StringAssert.Contains("Llegaste", g.Text);
            Assert.AreEqual(GpsStatus.Arrived, gps.Update(new Vector3(100, 0, 0)).Status, "Una vez que llegó, no vuelve a guiar.");

            gps.SetDestination(m.Graph.Position(m.Far), "Fin de la avenida");
            Assert.IsFalse(gps.HasArrived);
            Assert.AreEqual(GpsStatus.Following, gps.Update(new Vector3(100, 0, 0), Vector3.right).Status);
        }

        [Test]
        public void GpsRoutesAroundACutStreet()
        {
            var m = new Map();
            m.Graph.SetBlocked(m.Ceibo, m.Store, true);
            var gps = Gps(m);
            var g = gps.Update(new Vector3(40, 0, 0), Vector3.right);
            Assert.AreEqual(GpsStatus.Following, g.Status);
            Assert.Greater(g.DistanceRemaining, 300f, "El rodeo es bastante más largo.");
            Assert.AreEqual(Maneuver.Left, g.Maneuver);
            Assert.AreEqual("Calle Ceibo", g.NextStreet);
        }

        [Test]
        public void GpsSaysThereIsNoRouteWhenTheDestinationIsCutOff()
        {
            var m = new Map();
            m.Graph.SetBlocked(m.Ceibo, m.Store, true);
            m.Graph.SetBlocked(m.Store, m.Jacaranda, true);
            var gps = Gps(m);
            var g = gps.Update(new Vector3(40, 0, 0), Vector3.right);
            Assert.AreEqual(GpsStatus.NoRoute, g.Status);
            StringAssert.Contains("No hay un camino", g.Text);
        }

        // ── Munición y salud ──

        private static EquipmentItemDefinition Item(string id, LoadoutSlot slot, int charges = 0, int magazines = 0, int rounds = 0, bool none = false)
        {
            var item = ScriptableObject.CreateInstance<EquipmentItemDefinition>();
            item.id = id;
            item.displayName = id;
            item.slot = slot;
            item.charges = charges;
            item.magazines = magazines;
            item.roundsPerMagazine = rounds;
            item.isNone = none;
            return item;
        }

        private static WeaponState Weapons(bool withPistol = true, int charges = 2)
        {
            var less = Item("Electrochoque", LoadoutSlot.LessLethal, charges: charges);
            var gun = withPistol ? Item("Pistola", LoadoutSlot.Firearm, magazines: 2, rounds: 15) : Item("Sin arma", LoadoutSlot.Firearm, none: true);
            return new WeaponState(new Loadout(less, gun));
        }

        [Test]
        public void WeaponFiresOnlyWhatIsInHand()
        {
            var w = Weapons();
            Assert.AreEqual(UseResult.NotEquipped, w.Fire());
            Assert.AreEqual(UseResult.Done, w.Equip(HeldItem.Firearm));
            Assert.IsTrue(w.FirearmDrawn);
            Assert.AreEqual(UseResult.Done, w.Fire());
            Assert.AreEqual(14, w.RoundsLoaded);
            Assert.AreEqual(1, w.ShotsFired);
        }

        [Test]
        public void PressingTheSameKeyHolstersTheWeapon()
        {
            var w = Weapons();
            w.Equip(HeldItem.Firearm);
            w.Equip(HeldItem.Firearm);
            Assert.AreEqual(HeldItem.None, w.Held);
            w.Equip(HeldItem.LessLethal);
            w.Equip(HeldItem.Firearm);
            Assert.AreEqual(HeldItem.Firearm, w.Held, "Pasar de uno al otro no pasa por guardar.");
        }

        [Test]
        public void EmptyMagazineNeedsReloadingAndSparesAreCounted()
        {
            var w = Weapons();
            w.Equip(HeldItem.Firearm);
            for (var i = 0; i < 15; i++) Assert.AreEqual(UseResult.Done, w.Fire());
            Assert.AreEqual(UseResult.EmptyMagazine, w.Fire());
            Assert.AreEqual(30, w.TotalRounds);

            Assert.AreEqual(UseResult.Done, w.Reload());
            Assert.AreEqual(15, w.RoundsLoaded);
            Assert.AreEqual(1, w.SpareMagazines);
            Assert.AreEqual(UseResult.NothingToReload, w.Reload(), "Con el cargador lleno no se recarga.");

            for (var i = 0; i < 15; i++) w.Fire();
            Assert.AreEqual(UseResult.Done, w.Reload());
            for (var i = 0; i < 15; i++) w.Fire();
            Assert.AreEqual(UseResult.NoAmmunition, w.Fire(), "Sin cargadores de repuesto se quedó sin balas.");
            Assert.AreEqual(UseResult.NothingToReload, w.Reload());
            Assert.AreEqual(45, w.ShotsFired);
        }

        [Test]
        public void StunGunHasLimitedUses()
        {
            var w = Weapons(charges: 2);
            w.Equip(HeldItem.LessLethal);
            Assert.AreEqual(UseResult.Done, w.Fire());
            Assert.AreEqual(UseResult.Done, w.Fire());
            Assert.AreEqual(UseResult.NoAmmunition, w.Fire());
            Assert.AreEqual(2, w.LessLethalUses);
            StringAssert.Contains("0 usos", w.HudText);
        }

        [Test]
        public void BatonNeverRunsOut()
        {
            var w = Weapons(charges: 0);
            w.Equip(HeldItem.LessLethal);
            for (var i = 0; i < 20; i++) Assert.AreEqual(UseResult.Done, w.Fire());
        }

        [Test]
        public void WithoutAFirearmItCannotBeEquipped()
        {
            var w = Weapons(withPistol: false);
            Assert.IsFalse(w.HasFirearm);
            Assert.AreEqual(UseResult.NotCarried, w.Equip(HeldItem.Firearm));
            Assert.AreEqual(HeldItem.None, w.Held);
            Assert.AreEqual(UseResult.NotCarried, w.Reload());
            Assert.AreEqual(0, w.TotalRounds);
        }

        [Test]
        public void HudTextShowsWhatIsInHand()
        {
            var w = Weapons();
            Assert.AreEqual("Manos libres", w.HudText);
            w.Equip(HeldItem.Firearm);
            Assert.AreEqual("Pistola  15/30", w.HudText);
            w.Equip(HeldItem.LessLethal);
            Assert.AreEqual("Electrochoque: 2 usos", w.HudText);
        }

        [Test]
        public void VestAbsorbsPartOfEveryHit()
        {
            var bare = new HealthModel();
            var vested = new HealthModel();
            Assert.AreEqual(20f, bare.Hit(20f, vestWorn: false), 0.001f);
            Assert.AreEqual(11f, vested.Hit(20f, vestWorn: true), 0.001f);
            Assert.AreEqual(80f, bare.Health, 0.001f);
            Assert.AreEqual(89f, vested.Health, 0.001f);
            Assert.AreEqual(1, bare.HitsTaken);
        }

        [Test]
        public void HealthRunsOutAndStopsAtZero()
        {
            var h = new HealthModel();
            h.Hit(60f, false);
            Assert.IsTrue(h.SeverelyHurt);
            h.Hit(60f, false);
            Assert.IsTrue(h.IsDown);
            Assert.AreEqual(0f, h.Health);
            Assert.AreEqual(100f, h.LostTotal, 0.001f, "No pierde más de lo que tenía.");
            Assert.AreEqual(0f, h.Hit(10f, false), "Caído, no recibe más daño.");
            h.Reset();
            Assert.AreEqual(100f, h.Health);
            Assert.AreEqual(0, h.HitsTaken);
        }

        // ── Rendición y fuerza ──

        [TestCase(0.65f, 1, HeldItem.Firearm, true)]
        [TestCase(0.65f, 1, HeldItem.None, false)]
        [TestCase(0.65f, 3, HeldItem.None, true)]
        [TestCase(0.30f, 1, HeldItem.Firearm, false)]
        [TestCase(0.30f, 3, HeldItem.Firearm, true)]
        [TestCase(0.30f, 1, HeldItem.LessLethal, false)]
        [TestCase(0.30f, 4, HeldItem.None, true)]
        public void SurrenderDependsOnCharacterInsistenceAndWhatYouHold(float bias, int attempts, HeldItem held, bool expected)
        {
            Assert.AreEqual(expected, SuspectDecision.Surrenders(bias, attempts, held));
        }

        [TestCase(PersonState.Hostile, ForceKind.Firearm, true)]
        [TestCase(PersonState.Hostile, ForceKind.LessLethal, true)]
        [TestCase(PersonState.Alert, ForceKind.LessLethal, true)]
        [TestCase(PersonState.Alert, ForceKind.Firearm, false)]
        [TestCase(PersonState.Unaware, ForceKind.LessLethal, false)]
        [TestCase(PersonState.Surrendered, ForceKind.LessLethal, false)]
        [TestCase(PersonState.Detained, ForceKind.Firearm, false)]
        [TestCase(PersonState.Stunned, ForceKind.Firearm, false)]
        public void ForceAgainstSuspectsIsJudgedByTheirState(PersonState state, ForceKind kind, bool justified)
        {
            Assert.AreEqual(justified, ForceRules.IsJustified(PersonRole.Suspect, state, kind));
        }

        [Test]
        public void ForceAgainstACivilianIsNeverJustified()
        {
            foreach (var kind in new[] { ForceKind.Firearm, ForceKind.LessLethal })
                Assert.IsFalse(ForceRules.IsJustified(PersonRole.Cashier, PersonState.Calm, kind));
        }

        // ── Libro del caso ──

        private static CaseLedger Store()
        {
            var l = new CaseLedger("La Esquina");
            l.Register("encargado", "Roberto", PersonRole.Manager, PersonState.Safe, discovered: true);
            l.Register("cajera", "Lucía", PersonRole.Cashier, PersonState.Hidden);
            l.Register("martin", "Martín", PersonRole.Employee, PersonState.Trapped);
            l.Register("a", "Sospechoso A", PersonRole.Suspect, PersonState.Unaware, discovered: true);
            l.Register("b", "Sospechoso B", PersonRole.Suspect, PersonState.Unaware, discovered: true);
            l.RegisterEvidence("arma-a", "Arma de A");
            l.RegisterEvidence("arma-b", "Arma de B");
            return l;
        }

        private static void Resolve(CaseLedger l, bool recoverEvidence = true)
        {
            l.Discover("cajera");
            l.SetState("cajera", PersonState.Safe);
            l.RecordClue("cajera", "martin");
            l.SetState("martin", PersonState.Safe);
            l.SetState("a", PersonState.Surrendered);
            l.SetState("a", PersonState.Detained);
            l.SetState("b", PersonState.Surrendered);
            l.SetState("b", PersonState.Detained);
            if (!recoverEvidence) return;
            l.RecordEvidence("arma-a");
            l.RecordEvidence("arma-b");
        }

        [Test]
        public void LedgerStartsWithEverythingOpen()
        {
            var l = Store();
            Assert.AreEqual(2, l.SuspectsTotal);
            Assert.AreEqual(3, l.CiviliansTotal);
            Assert.AreEqual(1, l.CiviliansKnown, "Solo el encargado, que llamó, es conocido.");
            Assert.IsFalse(l.IsControlled);
            StringAssert.Contains("sospechosos", l.WhatIsMissing());
        }

        [Test]
        public void NotControlledUntilEveryoneIsSafeAndEverySuspectCuffed()
        {
            var l = Store();
            l.Discover("cajera");
            l.SetState("cajera", PersonState.Safe);
            l.SetState("a", PersonState.Detained);
            l.SetState("b", PersonState.Detained);
            Assert.IsFalse(l.IsControlled, "Falta Martín, que nadie encontró.");
            StringAssert.Contains("sin encontrar", l.WhatIsMissing());

            l.RecordClue("golpes", "martin");
            l.SetState("martin", PersonState.Safe);
            Assert.IsTrue(l.IsControlled);
            Assert.AreEqual(string.Empty, l.WhatIsMissing());
        }

        [Test]
        public void AnInjuredPersonMustBeAidedBeforeBeingSafe()
        {
            var l = Store();
            l.SetState("cajera", PersonState.Injured);
            Assert.IsTrue(l.AnyoneNeedsAid);
            StringAssert.Contains("heridos", l.WhatIsMissing());
            l.RecordAid("cajera");
            l.SetState("cajera", PersonState.Calm);
            Assert.IsFalse(l.AnyoneNeedsAid);
        }

        [Test]
        public void ObjectivesGrowWhenYouFindTheClue()
        {
            var l = Store();
            var first = l.Objectives();
            StringAssert.Contains("(0/2)", first[0].Text);
            Assert.IsTrue(first.Any(o => o.Text.Contains("Revisar si queda alguien") || o.Text.Contains("Ubicar")));
            Assert.IsFalse(first.Any(o => o.Text.Contains("persona que falta")));

            l.Discover("cajera");
            l.RecordClue("cajera", "martin");
            var after = l.Objectives();
            Assert.IsTrue(l.IsDiscovered("martin"));
            Assert.AreEqual(3, l.CiviliansKnown);
            Assert.IsTrue(after.Any(o => o.Text.Contains("personas encontradas") && o.Text.Contains("(1/3)")), string.Join(" | ", after.Select(o => o.Text)));
            Assert.IsTrue(after.Last().Text.Contains("Código 4"));
            Assert.IsTrue(after.Single(o => o.Text.Contains("pruebas")).Optional);
        }

        [Test]
        public void ObjectivesMarkDoneThingsAsDone()
        {
            var l = Store();
            Resolve(l);
            var o = l.Objectives();
            Assert.IsTrue(o.Where(x => !x.Text.Contains("Código 4")).All(x => x.Done), string.Join(" | ", o.Select(x => $"{x.Done}:{x.Text}")));
            Assert.IsFalse(o.Last().Done);
            l.Close();
            Assert.IsTrue(l.Objectives().Last().Done);
        }

        [Test]
        public void CleanResolutionByRendicionIsRankS()
        {
            var l = Store();
            Resolve(l);
            var r = l.BuildReport(600, agentWounded: false);
            Assert.AreEqual(CaseRank.S, r.Rank);
            Assert.AreEqual(100, r.Score);
            Assert.AreEqual(2, r.Surrenders);
            Assert.AreEqual(3, r.CiviliansRescued);
            Assert.AreEqual(0, r.UnjustifiedForce);
            StringAssert.Contains("Rango S", r.FullText);
            StringAssert.Contains("10 min", r.FullText);
            Assert.AreEqual("Código 4 · Rango S · 100 puntos", r.Headline);
        }

        [Test]
        public void TimeDoesNotChangeTheRank()
        {
            var l = Store();
            Resolve(l);
            Assert.AreEqual(CaseRank.S, l.BuildReport(60, false).Rank);
            Assert.AreEqual(CaseRank.S, l.BuildReport(7200, false).Rank);
        }

        [Test]
        public void ShootingASurrenderedSuspectIsUnjustifiedAndCostsTheS()
        {
            var l = Store();
            l.SetState("a", PersonState.Surrendered);
            Assert.IsFalse(l.RecordForce("a", ForceKind.Firearm));
            l.SetState("a", PersonState.Wounded);
            l.RecordAid("a");
            l.SetState("a", PersonState.Stabilized);
            l.SetState("a", PersonState.Detained);
            Resolve(l);
            var r = l.BuildReport(500, false);
            Assert.AreEqual(1, r.UnjustifiedForce);
            Assert.AreEqual(1, r.NewInjuries);
            Assert.AreNotEqual(CaseRank.S, r.Rank);
            StringAssert.Contains("−30", r.FullText);
            StringAssert.Contains("ya estaba reducido", r.FullText);
            StringAssert.Contains("−10", r.FullText);
            Assert.AreEqual(1, r.InjuriesAttended);
        }

        [Test]
        public void JustifiedForceAgainstAHostileSuspectDoesNotCostPointsForForce()
        {
            var l = Store();
            l.SetState("b", PersonState.Hostile);
            Assert.IsTrue(l.RecordForce("b", ForceKind.LessLethal));
            Assert.AreEqual(1, l.JustifiedForce);
            Assert.AreEqual(0, l.NewInjuries, "Una descarga sobre un sospechoso no cuenta como herida.");
            l.SetState("b", PersonState.Stunned);
            Resolve(l);
            var r = l.BuildReport(500, false);
            Assert.AreEqual(0, r.UnjustifiedForce);
            Assert.AreEqual(CaseRank.S, r.Rank);
        }

        [Test]
        public void ShotsAtAHostileSuspectAreJustifiedButTheWoundStillCounts()
        {
            var l = Store();
            l.SetState("b", PersonState.Hostile);
            Assert.IsTrue(l.RecordForce("b", ForceKind.Firearm));
            l.SetState("b", PersonState.Wounded);
            Assert.AreEqual(1, l.NewInjuries);
            l.RecordAid("b");
            l.SetState("b", PersonState.Stabilized);
            l.SetState("b", PersonState.Detained);
            Resolve(l);
            var r = l.BuildReport(500, false);
            Assert.AreEqual(0, r.UnjustifiedForce);
            Assert.AreNotEqual(CaseRank.S, r.Rank, "El rango S es sin heridos nuevos.");
            Assert.AreEqual(CaseRank.A, r.Rank);
        }

        [Test]
        public void InjuringACivilianIsTheHeaviestDeduction()
        {
            var l = Store();
            Assert.IsFalse(l.RecordForce("cajera", ForceKind.LessLethal));
            l.SetState("cajera", PersonState.Injured);
            l.RecordAid("cajera");
            l.SetState("cajera", PersonState.Calm);
            Resolve(l);
            var r = l.BuildReport(500, false);
            StringAssert.Contains("−25", r.FullText);
            StringAssert.Contains("Lucía resultó herido/a", r.FullText);
            Assert.AreEqual(1, r.NewInjuries);
            Assert.Less(r.Score, 80, "Herir a una persona es grave: no queda en A.");
        }

        [Test]
        public void MissingEvidenceAndAnInjuredAgentAreExplained()
        {
            var l = Store();
            Resolve(l, recoverEvidence: false);
            var r = l.BuildReport(500, agentWounded: true);
            StringAssert.Contains("−16", r.FullText);
            StringAssert.Contains("2 pruebas sin recoger", r.FullText);
            StringAssert.Contains("El agente terminó herido", r.FullText);
            Assert.AreNotEqual(CaseRank.S, r.Rank);
            Assert.AreEqual(100 - 16 - 10 + 10, r.Score);
        }

        [Test]
        public void ThereAreNoPointsForTakingPeopleDown()
        {
            var l = Store();
            Resolve(l);
            Assert.IsFalse(l.BuildReport(500, false).FullText.ToLowerInvariant().Contains("baja"));
        }

        [Test]
        public void ReportCannotGoBelowZeroOrAbove100()
        {
            var l = Store();
            l.SetState("a", PersonState.Detained);
            for (var i = 0; i < 6; i++) l.RecordForce("a", ForceKind.Firearm);
            var r = l.BuildReport(30, true);
            Assert.AreEqual(0, r.Score);
            Assert.AreEqual(CaseRank.C, r.Rank);
        }

        [Test]
        public void DurationIsFormattedInMinutesAndSeconds()
        {
            Assert.AreEqual("0 min 05 s", CaseLedger.FormatDuration(5));
            Assert.AreEqual("12 min 34 s", CaseLedger.FormatDuration(754));
        }

        // ── Central ──

        [Test]
        public void FirstNoticeComesAfterDrivingOnTheAvenueAWhile()
        {
            var d = new DispatchState();
            Assert.IsFalse(d.Tick(1f, onAvenue: false));
            Assert.IsFalse(d.Tick(2f, onAvenue: true));
            Assert.AreEqual(DispatchPhase.Patrolling, d.Phase);
            Assert.IsTrue(d.Tick(1f, onAvenue: true), "A los 3 s sobre la avenida suena el aviso.");
            Assert.AreEqual(DispatchPhase.NoticePending, d.Phase);
            Assert.AreEqual(1, d.NoticesIssued);
        }

        [Test]
        public void LeavingTheAvenueResetsTheWait()
        {
            var d = new DispatchState();
            d.Tick(2f, true);
            d.Tick(0.1f, false);
            Assert.IsFalse(d.Tick(2f, true), "Tiene que ser seguido.");
            Assert.IsTrue(d.Tick(1f, true));
        }

        [Test]
        public void AcceptingTheNoticeStartsTheCase()
        {
            var d = new DispatchState();
            d.Tick(3f, true);
            Assert.AreEqual(RadioOutcome.NoticeAccepted, d.Press());
            Assert.AreEqual(DispatchPhase.CaseActive, d.Phase);
            Assert.AreEqual(RadioOutcome.StatusGiven, d.Press(), "Ya aceptado, T pide novedades.");
        }

        [Test]
        public void ANoticeLeftAloneExpiresAndCanBeAskedAgainFromTheRadio()
        {
            var d = new DispatchState();
            d.Tick(3f, true);
            d.Tick(DispatchState.NoticeLifetimeSeconds - 1f, true);
            Assert.AreEqual(DispatchPhase.NoticePending, d.Phase);
            Assert.AreEqual(1f, d.NoticeSecondsLeft, 0.01f);
            d.Tick(2f, true);
            Assert.AreEqual(DispatchPhase.Patrolling, d.Phase);
            Assert.IsTrue(d.NoticePassed);
            Assert.IsFalse(d.Tick(10f, true), "No suena solo otra vez.");

            Assert.AreEqual(RadioOutcome.NoticeReissued, d.Press());
            Assert.AreEqual(DispatchPhase.NoticePending, d.Phase);
            Assert.AreEqual(RadioOutcome.NoticeAccepted, d.Press());
            Assert.AreEqual(2, d.NoticesIssued);
        }

        [Test]
        public void AskingForNewsBeforeAnyNoticeHasNothing()
        {
            var d = new DispatchState();
            Assert.AreEqual(RadioOutcome.NoNews, d.Press());
            Assert.AreEqual(DispatchPhase.Patrolling, d.Phase);
            Assert.AreEqual(0, d.NoticesIssued);
        }

        [Test]
        public void CodeFourOnlyWorksOnceTheSituationIsControlled()
        {
            var d = new DispatchState();
            d.Tick(3f, true);
            d.Press();
            Assert.AreEqual(RadioOutcome.StatusGiven, d.Press());
            d.SetControlled(true);
            Assert.AreEqual(DispatchPhase.CaseControlled, d.Phase);
            d.SetControlled(false);
            Assert.AreEqual(DispatchPhase.CaseActive, d.Phase, "Si alguien vuelve a estar en peligro, deja de estar controlado.");
            d.SetControlled(true);
            Assert.AreEqual(RadioOutcome.CaseClosed, d.Press());
            Assert.AreEqual(DispatchPhase.CaseClosed, d.Phase);
            Assert.AreEqual(RadioOutcome.NoNews, d.Press());
            Assert.IsFalse(d.Tick(60f, true), "Cerrado el caso, no hay un aviso nuevo por ahora.");
        }

        [Test]
        public void ResetStartsAFreshShift()
        {
            var d = new DispatchState();
            d.Tick(3f, true);
            d.Press();
            d.Reset();
            Assert.AreEqual(DispatchPhase.Patrolling, d.Phase);
            Assert.IsFalse(d.NoticeIssued);
            Assert.IsTrue(d.Tick(3f, true));
        }

        [Test]
        public void RadioScriptSpeaksRioplatenseAndUsesTheGameClock()
        {
            var notice = RadioScript.Notice(22 * 3600 + 47 * 60, reissued: false);
            Assert.AreEqual(1, notice.Count);
            Assert.AreEqual(RadioSpeaker.Central, notice[0].Speaker);
            StringAssert.Contains("Son las 22:47", notice[0].Text);
            StringAssert.Contains("La Esquina", notice[0].Text);
            StringAssert.Contains("dos personas armadas", notice[0].Text);
            StringAssert.Contains("Desconocemos cuántos empleados", notice[0].Text);
            StringAssert.Contains("Llueve", notice[0].Text);
            StringAssert.Contains("pendiente", RadioScript.Notice(0, true)[0].Text);

            var accepted = RadioScript.Accepted();
            Assert.AreEqual(RadioSpeaker.Unit, accepted[0].Speaker);
            StringAssert.StartsWith("Unidad Cuatro: ", accepted[0].Display);
            StringAssert.Contains("GPS", accepted[1].Text);
        }

        [Test]
        public void StatusReplyNamesWhatIsMissing()
        {
            StringAssert.Contains("no está controlada", RadioScript.Status("falta reducir y esposar a 2 sospechosos")[1].Text);
            StringAssert.Contains("cierren el caso", RadioScript.Status(string.Empty)[1].Text);
        }

        [Test]
        public void ClosingTheCaseReadsASummaryWithTheClockTime()
        {
            var l = Store();
            Resolve(l);
            var lines = RadioScript.Closed(23 * 3600 + 12 * 60, l.BuildReport(500, false));
            StringAssert.Contains("Código 4", lines[0].Text);
            StringAssert.Contains("23:12", lines[1].Text);
            StringAssert.Contains("3 de 3 personas a salvo", lines[1].Text);
            StringAssert.Contains("2 de 2 detenidos", lines[1].Text);
        }
    }
}
