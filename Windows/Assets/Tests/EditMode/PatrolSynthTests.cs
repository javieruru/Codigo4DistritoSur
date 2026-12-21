using System;
using System.Linq;
using Codigo4.Core;
using NUnit.Framework;

namespace Codigo4.Tests
{
    /// <summary>Los sonidos de la patrulla se generan en código (sin archivos ni licencias): tienen que existir, durar lo previsto y ser repetibles.</summary>
    public class PatrolSynthTests
    {
        private static readonly PatrolSoundKind[] All = (PatrolSoundKind[])Enum.GetValues(typeof(PatrolSoundKind));

        [TestCaseSource(nameof(All))]
        public void EverySoundHasTheExpectedLengthAndIsNotSilent(PatrolSoundKind kind)
        {
            var samples = PatrolSynth.Samples(kind);
            Assert.AreEqual((int)(PatrolSynth.DurationSeconds(kind) * PatrolSynth.SampleRate), samples.Length, 2, "Dura lo que dice.");
            Assert.Greater(samples.Max(Math.Abs), 0.05f, "No está en silencio.");
            Assert.LessOrEqual(samples.Max(Math.Abs), 1.0001f, "No satura el audio.");
            Assert.IsFalse(samples.Any(float.IsNaN));
        }

        [TestCaseSource(nameof(All))]
        public void TheSoundsAreRepeatable(PatrolSoundKind kind) =>
            CollectionAssert.AreEqual(PatrolSynth.Samples(kind), PatrolSynth.Samples(kind), "Mismo sonido cada vez: nada depende del azar del sistema.");

        [Test]
        public void TheRainLoopsWithoutAClick()
        {
            var rain = PatrolSynth.Samples(PatrolSoundKind.Rain);
            var jump = Math.Abs(rain[0] - rain[rain.Length - 1]);
            var typical = rain.Zip(rain.Skip(1), (a, b) => Math.Abs(a - b)).Average();
            Assert.Less(jump, typical * 6f + 0.05f, "El final empalma con el principio.");
        }

        [Test]
        public void TheShotIsLoudAndShortAndTheRainIsLongAndQuiet()
        {
            Assert.Less(PatrolSynth.DurationSeconds(PatrolSoundKind.Shot), 1.0f);
            Assert.GreaterOrEqual(PatrolSynth.DurationSeconds(PatrolSoundKind.Rain), 3f);
            var shot = PatrolSynth.Samples(PatrolSoundKind.Shot).Max(Math.Abs);
            var rain = PatrolSynth.Samples(PatrolSoundKind.Rain).Max(Math.Abs);
            Assert.Greater(shot, rain);
        }
    }
}
