using System.IO;
using System.Linq;
using Codigo4.Core;
using Codigo4.Patrol;
using NUnit.Framework;
using UnityEngine;

namespace Codigo4.Tests
{
    /// <summary>
    /// La repetición local del turno, la revisión de las grabaciones y la lista de cierre: lógica pura, sin escena.
    /// Los tiempos son segundos del reloj del juego; 22:51:00 = 82 260.
    /// </summary>
    public class ShiftLogicTests
    {
        private const double T2215 = 22 * 3600 + 15 * 60;
        private const double T2247 = 22 * 3600 + 47 * 60;
        private const double T2251 = 22 * 3600 + 51 * 60;

        private static ReplayPose At(float x, int code = 0) => new(new Vector3(x, 0f, 0f), Quaternion.identity, code);

        /// <summary>Un turno corto: de 22:15:00 a 22:16:00, salto del reloj a 22:47:00 y otro minuto hasta 22:48:00.</summary>
        private static ReplayLog ShortShift()
        {
            var log = new ReplayLog();
            for (var t = T2215; t <= T2215 + 60; t += 0.5) log.Add("agente", t, At((float)(t - T2215)));
            log.AddCut(T2215 + 60, T2247);
            for (var t = T2247; t <= T2247 + 60; t += 0.5) log.Add("agente", t, At(100f + (float)(t - T2247)));
            return log;
        }

        // ── Pistas y registro ──

        [Test]
        public void ATrackInterpolatesBetweenSamples()
        {
            var track = new ReplayTrack();
            track.Add(10d, At(0f));
            track.Add(10.5d, At(5f));
            Assert.IsTrue(track.TrySample(10.25d, out var pose));
            Assert.AreEqual(2.5f, pose.Position.x, 1e-4f);
        }

        [Test]
        public void ATrackDoesNotInterpolateAcrossALongGap()
        {
            var track = new ReplayTrack();
            track.Add(10d, At(0f, 7));
            track.Add(20d, At(100f));
            Assert.IsTrue(track.TrySample(15d, out var pose));
            Assert.AreEqual(0f, pose.Position.x, 1e-4f, "Con un hueco largo se queda en la última muestra, no inventa movimiento.");
            Assert.AreEqual(7, pose.Code);
        }

        [Test]
        public void ATrackHasNothingBeforeItsFirstSampleNorLongAfterItsLast()
        {
            var track = new ReplayTrack();
            track.Add(10d, At(0f));
            track.Add(10.1d, At(1f));
            Assert.IsFalse(track.TrySample(9.5d, out _), "Antes de la primera muestra la cosa todavía no existía.");
            Assert.IsTrue(track.TrySample(10.6d, out _), "Un instante después de la última todavía se la ve.");
            Assert.IsFalse(track.TrySample(10.1d + ReplayTrack.HoldSeconds + 0.5d, out _), "Mucho después de la última ya no está.");
        }

        [Test]
        public void ATrackIgnoresSamplesThatGoBackInTime()
        {
            var track = new ReplayTrack();
            Assert.IsTrue(track.Add(10d, At(0f)));
            Assert.IsFalse(track.Add(10d, At(1f)));
            Assert.IsFalse(track.Add(9d, At(2f)));
            Assert.AreEqual(1, track.Count);
        }

        [Test]
        public void TheAxisSkipsTheJumpsOfTheClock()
        {
            var log = ShortShift();
            Assert.AreEqual(T2215, log.StartTime);
            Assert.AreEqual(T2247 + 60, log.EndTime);
            Assert.AreEqual(120d, log.AxisDuration, 1e-6, "Dos minutos de imagen: los 31 minutos del salto no cuentan.");
            Assert.AreEqual(0d, log.ToAxis(T2215), 1e-6);
            Assert.AreEqual(60d, log.ToAxis(T2215 + 60), 1e-6);
            Assert.AreEqual(60d, log.ToAxis(T2247), 1e-6, "Pasado el corte se sigue desde el mismo punto del eje.");
            Assert.AreEqual(90d, log.ToAxis(T2247 + 30), 1e-6);
            Assert.AreEqual(T2215 + 30, log.FromAxis(30d), 1e-6);
            Assert.AreEqual(T2247 + 30, log.FromAxis(90d), 1e-6, "Al volver del eje al reloj se cruza el corte.");
        }

        [Test]
        public void TheAxisRoundTripsInsideEachStretch()
        {
            var log = ShortShift();
            foreach (var axis in new[] { 0d, 12.5d, 59.9d, 60.1d, 100d, 119d })
                Assert.AreEqual(axis, log.ToAxis(log.FromAxis(axis)), 1e-6, $"eje {axis}");
        }

        [Test]
        public void EventsUpToReturnsTheLatestOnesOldestFirst()
        {
            var b = T2251;
            var log = new ReplayLog();
            log.Add("agente", b, At(0f));
            log.AddEvent(b, ReplayEventKind.Radio, "Central", "uno");
            log.AddEvent(b + 3, ReplayEventKind.Speech, "Lucía", "dos");
            log.AddEvent(b + 7, ReplayEventKind.Action, string.Empty, "tres");
            log.AddEvent(b + 200, ReplayEventKind.Action, string.Empty, "lejano");

            var caption = log.EventsUpTo(b + 8, 9d, 4);
            CollectionAssert.AreEqual(new[] { "uno", "dos", "tres" }, caption.Select(e => e.Text).ToArray());
            CollectionAssert.AreEqual(new[] { "dos", "tres" }, log.EventsUpTo(b + 8, 9d, 2).Select(e => e.Text).ToArray(), "El máximo se queda con los más recientes.");
            Assert.AreEqual(0, log.EventsUpTo(b - 1, 9d, 4).Count, "Todavía no pasó nada.");
            Assert.AreEqual("22:51:03  Lucía: dos", ReplayEventLine(log, "dos"), "La línea lleva la hora y quién habla.");
        }

        private static string ReplayEventLine(ReplayLog log, string text) => log.Events.First(e => e.Text == text).Line;

        [Test]
        public void EmptyEventsAreNotRecorded()
        {
            var log = new ReplayLog();
            log.AddEvent(10d, ReplayEventKind.Action, string.Empty, "   ");
            Assert.AreEqual(0, log.Events.Count);
            Assert.IsFalse(log.HasData);
        }

        // ── Revisión: pausa, adelantar y cambio de cámara en el mismo instante ──

        private static ReviewSession Session(out RecordingTimeline body, out RecordingTimeline dash)
        {
            var log = ShortShift();
            body = new RecordingTimeline();
            dash = new RecordingTimeline();
            dash.Start(T2215);                         // la dashcam grabó todo el turno
            body.Start(T2215 + 20); body.Stop(T2215 + 40);   // la bodycam solo 20 s del primer tramo
            body.Start(T2247 + 10); body.Stop(T2247 + 50);   // y 40 s del segundo
            return new ReviewSession(log, body, dash);
        }

        [Test]
        public void PlayingAdvancesAtTheChosenSpeedAndStopsAtTheEnd()
        {
            var session = Session(out _, out _);
            session.Play();
            session.Advance(10d);
            Assert.AreEqual(10d, session.Axis, 1e-6);

            session.SetSpeed(4f);
            session.Advance(5d);
            Assert.AreEqual(30d, session.Axis, 1e-6, "A 4× cinco segundos reales son veinte de grabación.");

            session.Advance(1000d);
            Assert.AreEqual(session.Duration, session.Axis, 1e-6);
            Assert.IsFalse(session.Playing, "Al llegar al final queda en pausa.");
            Assert.IsTrue(session.AtEnd);

            session.Play();
            Assert.AreEqual(0d, session.Axis, 1e-6, "Reanudar desde el final vuelve a empezar.");
            Assert.IsTrue(session.Playing);
        }

        [Test]
        public void PausingStopsTheCursorAndStepsAndSeeksClamp()
        {
            var session = Session(out _, out _);
            session.Play();
            session.Advance(3d);
            session.Pause();
            session.Advance(10d);
            Assert.AreEqual(3d, session.Axis, 1e-6, "En pausa el cursor no se mueve.");

            session.Step(ReviewSession.SmallStep);
            Assert.AreEqual(8d, session.Axis, 1e-6);
            session.Step(-ReviewSession.BigStep);
            Assert.AreEqual(0d, session.Axis, 1e-6, "No se pasa del principio.");
            session.Seek(1e9);
            Assert.AreEqual(session.Duration, session.Axis, 1e-6, "Ni del final.");
        }

        [Test]
        public void SpeedStepsThroughTheListWithoutLeavingIt()
        {
            var session = Session(out _, out _);
            Assert.AreEqual(1f, session.Speed);
            session.ChangeSpeed(1); Assert.AreEqual(2f, session.Speed);
            session.ChangeSpeed(1); session.ChangeSpeed(1); session.ChangeSpeed(1); session.ChangeSpeed(1);
            Assert.AreEqual(8f, session.Speed, "Se queda en el máximo.");
            session.ChangeSpeed(-1); Assert.AreEqual(4f, session.Speed);
            session.SetSpeed(3f);
            Assert.IsTrue(session.Speed == 2f || session.Speed == 4f, "Un valor intermedio cae en el más cercano de la lista.");
        }

        [Test]
        public void SwitchingCameraKeepsTheSameInstant()
        {
            var session = Session(out _, out _);
            session.Seek(30d);
            var clock = session.Clock;
            Assert.AreEqual(ReviewCamera.Bodycam, session.Camera);

            Assert.AreEqual(ReviewCamera.Dashcam, session.Switch());
            Assert.AreEqual(30d, session.Axis, 1e-6, "Cambiar de cámara no mueve el cursor.");
            Assert.AreEqual(clock, session.Clock, 1e-6);
            Assert.AreEqual(ReviewCamera.Bodycam, session.Switch());
        }

        [Test]
        public void ACameraThatWasOffShowsNoRecordingAtThatInstant()
        {
            var session = Session(out _, out _);

            session.Seek(10d); // 22:15:10: la bodycam todavía estaba apagada, la dashcam grababa
            session.Select(ReviewCamera.Bodycam);
            Assert.IsFalse(session.ShowsImage, "Bodycam apagada: «Sin grabación».");
            session.Select(ReviewCamera.Dashcam);
            Assert.IsTrue(session.ShowsImage, "En el mismo instante la dashcam sí tiene imagen.");

            session.Seek(30d); // 22:15:30: las dos grababan
            Assert.IsTrue(session.WasRecording(ReviewCamera.Bodycam, session.Clock));
            Assert.IsTrue(session.WasRecording(ReviewCamera.Dashcam, session.Clock));

            session.Seek(50d); // 22:15:50: la bodycam se apagó otra vez
            Assert.IsFalse(session.WasRecording(ReviewCamera.Bodycam, session.Clock));
            Assert.IsTrue(session.WasRecording(ReviewCamera.Dashcam, session.Clock));
        }

        [Test]
        public void ASessionWithoutFootageHasNothingToShow()
        {
            var session = new ReviewSession(new ReplayLog(), new RecordingTimeline(), new RecordingTimeline());
            Assert.IsFalse(session.HasFootage);
            Assert.IsFalse(session.ShowsImage);
            session.Play();
            Assert.IsFalse(session.Playing, "Sin nada grabado no hay qué reproducir.");
        }

        [Test]
        public void ACameraCountsAsReviewedAfterWatchingItsFootageNotItsEmptyParts()
        {
            var session = Session(out _, out _);

            session.Select(ReviewCamera.Bodycam);
            session.Seek(10d); // bodycam apagada
            session.Advance(10d);
            Assert.IsFalse(session.Reviewed(ReviewCamera.Bodycam), "Mirar «Sin grabación» no es revisar lo que grabó.");

            session.Seek(25d); // bodycam grabando
            session.Advance(ReviewSession.SecondsToReview + 0.1d);
            Assert.IsTrue(session.Reviewed(ReviewCamera.Bodycam));
            Assert.IsFalse(session.Reviewed(ReviewCamera.Dashcam), "La otra cámara todavía no se miró.");

            session.Select(ReviewCamera.Dashcam);
            session.Advance(ReviewSession.SecondsToReview + 0.1d);
            Assert.IsTrue(session.Reviewed(ReviewCamera.Dashcam));
        }

        [Test]
        public void ACameraThatNeverRecordedIsReviewedByLookingAtItsEmptyScreen()
        {
            var log = ShortShift();
            var dash = new RecordingTimeline();
            dash.Start(T2215);
            var session = new ReviewSession(log, new RecordingTimeline(), dash);

            session.Select(ReviewCamera.Bodycam);
            session.Advance(1d);
            Assert.IsFalse(session.Reviewed(ReviewCamera.Bodycam));
            session.Advance(ReviewSession.SecondsToReview);
            Assert.IsTrue(session.Reviewed(ReviewCamera.Bodycam), "Una cámara que no grabó nada se revisa viendo que está vacía.");
        }

        [Test]
        public void JumpingBetweenEventsGoesToTheNextAndThePreviousOne()
        {
            var log = ShortShift();
            log.AddEvent(T2215 + 10, ReplayEventKind.Action, string.Empty, "a");
            log.AddEvent(T2215 + 40, ReplayEventKind.Action, string.Empty, "b");
            log.AddEvent(T2247 + 20, ReplayEventKind.Radio, "Central", "c");
            var session = new ReviewSession(log, new RecordingTimeline(), new RecordingTimeline());

            Assert.IsTrue(session.JumpToEvent(1)); Assert.AreEqual(10d, session.Axis, 1e-6);
            Assert.IsTrue(session.JumpToEvent(1)); Assert.AreEqual(40d, session.Axis, 1e-6);
            Assert.IsTrue(session.JumpToEvent(1)); Assert.AreEqual(80d, session.Axis, 1e-6, "El evento de después del corte está en 60 + 20.");
            Assert.IsFalse(session.JumpToEvent(1), "No hay más.");
            Assert.IsTrue(session.JumpToEvent(-1)); Assert.AreEqual(40d, session.Axis, 1e-6);
        }

        [Test]
        public void TheTimelineSpansAreInTheAxisAndDoNotCountTheJump()
        {
            var session = Session(out _, out _);
            var bodySpans = session.SpansOnAxis(ReviewCamera.Bodycam);
            Assert.AreEqual(2, bodySpans.Count);
            Assert.AreEqual((20d, 40d), bodySpans[0]);
            Assert.AreEqual((70d, 110d), bodySpans[1]);
            Assert.AreEqual(60d, session.RecordedSeconds(ReviewCamera.Bodycam), 1e-6);

            var dashSpans = session.SpansOnAxis(ReviewCamera.Dashcam);
            Assert.AreEqual(1, dashSpans.Count);
            Assert.AreEqual(120d, session.RecordedSeconds(ReviewCamera.Dashcam), 1e-6, "La dashcam, abierta desde el principio, cubre los dos minutos de imagen y no el salto del reloj.");
        }

        [TestCase(0d, "0 s")]
        [TestCase(59.4d, "59 s")]
        [TestCase(60d, "1 min 00 s")]
        [TestCase(845.2d, "14 min 05 s")]
        public void DurationsAreWrittenInSpanish(double seconds, string expected) => Assert.AreEqual(expected, ReviewSession.DurationText(seconds));

        // ── Lista de cierre y resumen ──

        private static ShiftFacts Facts(bool caseClosed = true, bool bodycamWorn = false, bool inGarage = true, bool stopped = true, bool engineOff = true, bool body = true, bool dash = true) =>
            new(caseClosed, bodycamWorn, inGarage, stopped, engineOff, body, dash);

        [Test]
        public void TheShiftClosesOnlyWhenEverythingIsDone()
        {
            Assert.IsTrue(ShiftChecklist.CanClose(ShiftChecklist.Evaluate(Facts())));
            Assert.IsFalse(ShiftChecklist.CanClose(ShiftChecklist.Evaluate(Facts(caseClosed: false))), "Con el caso abierto no se cierra el turno.");
            Assert.IsFalse(ShiftChecklist.CanClose(ShiftChecklist.Evaluate(Facts(bodycamWorn: true))), "Con la bodycam puesta tampoco.");
            Assert.IsFalse(ShiftChecklist.CanClose(ShiftChecklist.Evaluate(Facts(body: false))));
            Assert.IsFalse(ShiftChecklist.CanClose(ShiftChecklist.Evaluate(Facts(dash: false))));
        }

        [TestCase(false, true, true)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public void ThePatrolMustBeInTheGarageStoppedAndWithTheEngineOff(bool inGarage, bool stopped, bool engineOff)
        {
            var items = ShiftChecklist.Evaluate(Facts(inGarage: inGarage, stopped: stopped, engineOff: engineOff));
            Assert.IsFalse(items.First(i => i.Id == ShiftChecklist.PatrolId).Done);
            Assert.IsFalse(ShiftChecklist.CanClose(items));
        }

        [Test]
        public void TheCamerasCanBeReviewedOnlyAfterTheBodycamIsBackInItsBase()
        {
            Assert.IsFalse(ShiftChecklist.CanReview(Facts(bodycamWorn: true)));
            Assert.IsTrue(ShiftChecklist.CanReview(Facts(bodycamWorn: false)));
        }

        [Test]
        public void TheChecklistSaysWhatIsMissing()
        {
            var items = ShiftChecklist.Evaluate(Facts(inGarage: false, body: false));
            var missing = ShiftChecklist.WhatIsMissing(items);
            StringAssert.StartsWith("Falta: ", missing);
            StringAssert.Contains("patrullero", missing);
            StringAssert.Contains("bodycam", missing);
            StringAssert.DoesNotContain("dashcam", missing, "Lo que ya está hecho no se repite.");
            Assert.AreEqual(string.Empty, ShiftChecklist.WhatIsMissing(ShiftChecklist.Evaluate(Facts())));
        }

        [Test]
        public void TheSummaryTellsTheCaseAndHowMuchEachCameraRecorded()
        {
            var session = Session(out var body, out var dash);
            var report = new CaseReport { CiviliansTotal = 3, CiviliansRescued = 3, SuspectsTotal = 2, SuspectsDetained = 2, Score = 900, Rank = CaseRank.S };

            var summary = ShiftSummary.Build(T2251, report, session.Log, body, dash);

            StringAssert.StartsWith("Turno cerrado · 22:51", summary.Title);
            StringAssert.Contains("2026-03-14 22:51:00", summary.FullText);
            StringAssert.Contains("3 de 3", summary.FullText);
            StringAssert.Contains("2 de 2", summary.FullText);
            StringAssert.Contains("Bodycam: 1 min 00 s", summary.FullText);
            StringAssert.Contains("Dashcam: 2 min 00 s", summary.FullText);

            var without = ShiftSummary.Build(T2251, null, session.Log, body, dash);
            StringAssert.Contains("Sin casos atendidos", without.FullText);
        }

        [Test]
        public void TheClosingRadioCallSendsTheUnitBackToTheStation()
        {
            var lines = RadioScript.Closed(T2251, new CaseReport { CiviliansTotal = 3, CiviliansRescued = 3, SuspectsTotal = 2, SuspectsDetained = 2 });
            StringAssert.Contains("Código 4", lines[0].Text);
            StringAssert.Contains("comisaría", lines[1].Text);
        }

        // ── Archivo de la repetición ──

        [Test]
        public void TheReplayIsSavedToAndLoadedFromALocalFile()
        {
            var folder = Path.Combine(Path.GetTempPath(), "c4-replay-test-" + System.Guid.NewGuid().ToString("N"));
            ReplayFile.FolderOverride = folder;
            try
            {
                var log = ShortShift();
                log.Add("persona:lucia", T2247 + 1, At(3f, ShiftDirector.EncodePerson(PersonState.Calm, false)));
                log.AddEvent(T2251, ReplayEventKind.Speech, "Lucía", "¡Están armados, son dos!");
                var body = new RecordingTimeline();
                body.Start(T2247 + 5); body.Stop(T2247 + 50);
                var dash = new RecordingTimeline();
                dash.Start(T2215); // abierta: se guarda cerrada al final de lo registrado

                var path = ReplayFile.Save("Turno de prueba", T2251, log, body, dash);

                Assert.IsNotNull(path);
                Assert.IsTrue(File.Exists(path));
                StringAssert.StartsWith(Path.GetFullPath(folder), Path.GetFullPath(path), "Va a la carpeta de datos del juego, no al repositorio.");
                Assert.AreEqual("turno-2026-03-14-2251.c4replay.json", Path.GetFileName(path));

                Assert.IsTrue(ReplayFile.TryLoad(path, out var loaded, out var loadedBody, out var loadedDash));
                Assert.AreEqual(log.StartTime, loaded.StartTime);
                Assert.AreEqual(log.EndTime, loaded.EndTime);
                Assert.AreEqual(log.AxisDuration, loaded.AxisDuration, 1e-6);
                Assert.AreEqual(log.Cuts.Count, loaded.Cuts.Count);
                Assert.AreEqual("¡Están armados, son dos!", loaded.Events.Single().Text);
                Assert.AreEqual("Lucía", loaded.Events.Single().Speaker);

                Assert.IsTrue(loaded.Track("agente").TrySample(T2247 + 30, out var pose));
                Assert.IsTrue(log.Track("agente").TrySample(T2247 + 30, out var original));
                Assert.AreEqual(original.Position.x, pose.Position.x, 1e-4f);

                Assert.IsTrue(loaded.Track("persona:lucia").TrySample(T2247 + 1, out var person));
                Assert.AreEqual(PersonState.Calm, ShiftDirector.DecodeState(person.Code));
                Assert.IsFalse(ShiftDirector.DecodeWeapon(person.Code));

                Assert.IsTrue(loadedBody.WasRecordingAt(T2247 + 20));
                Assert.IsFalse(loadedBody.WasRecordingAt(T2247 + 60));
                Assert.IsTrue(loadedDash.WasRecordingAt(T2247 + 20), "La dashcam seguía grabando al cerrar.");
                Assert.IsFalse(loadedDash.WasRecordingAt(T2215 - 5));
            }
            finally
            {
                ReplayFile.FolderOverride = null;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ALoadFromAMissingOrBrokenFileFailsWithoutThrowing()
        {
            var folder = Path.Combine(Path.GetTempPath(), "c4-replay-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Assert.IsFalse(ReplayFile.TryLoad(Path.Combine(folder, "no-existe.json"), out _, out _, out _));
                var broken = Path.Combine(folder, "roto.json");
                File.WriteAllText(broken, "{ esto no es json");
                Assert.IsFalse(ReplayFile.TryLoad(broken, out _, out _, out _));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ThePersonCodeKeepsTheStateAndTheWeapon()
        {
            foreach (PersonState state in System.Enum.GetValues(typeof(PersonState)))
                foreach (var weapon in new[] { false, true })
                {
                    var code = ShiftDirector.EncodePerson(state, weapon);
                    Assert.AreEqual(state, ShiftDirector.DecodeState(code));
                    Assert.AreEqual(weapon, ShiftDirector.DecodeWeapon(code));
                }
        }
    }
}
