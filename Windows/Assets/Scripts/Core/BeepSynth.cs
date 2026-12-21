using System;

namespace Codigo4.Core
{
    public enum BeepKind
    {
        /// <summary>Dos pitidos cortos y agudos: la bodycam empezó a grabar.</summary>
        Start,

        /// <summary>Un pitido largo y grave: la bodycam dejó de grabar.</summary>
        Stop,
    }

    /// <summary>
    /// Genera por cálculo las muestras de audio de los pitidos de la bodycam. No hay archivos de sonido de terceros:
    /// así no hay licencias que registrar y el pitido existe en cualquier compilación.
    /// </summary>
    public static class BeepSynth
    {
        public const int DefaultSampleRate = 44100;
        private const float Amplitude = 0.35f;
        private const float FadeSeconds = 0.008f; // entrada y salida suaves: sin «clic» al empezar y terminar

        public static float[] Samples(BeepKind kind, int sampleRate = DefaultSampleRate)
        {
            switch (kind)
            {
                case BeepKind.Start:
                    return Join(sampleRate, Tone(1000f, 0.09f, sampleRate), Silence(0.07f, sampleRate), Tone(1000f, 0.09f, sampleRate));
                case BeepKind.Stop:
                    return Tone(640f, 0.38f, sampleRate);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        public static float DurationSeconds(BeepKind kind, int sampleRate = DefaultSampleRate) => Samples(kind, sampleRate).Length / (float)sampleRate;

        private static float[] Tone(float frequency, float seconds, int sampleRate)
        {
            var count = (int)(seconds * sampleRate);
            var fade = Math.Max(1, (int)(FadeSeconds * sampleRate));
            var data = new float[count];
            for (var i = 0; i < count; i++)
            {
                var envelope = Math.Min(1f, Math.Min((i + 1f) / fade, (count - i) / (float)fade));
                data[i] = (float)Math.Sin(2d * Math.PI * frequency * i / sampleRate) * Amplitude * envelope;
            }
            return data;
        }

        private static float[] Silence(float seconds, int sampleRate) => new float[(int)(seconds * sampleRate)];

        private static float[] Join(int sampleRate, params float[][] parts)
        {
            var total = 0;
            foreach (var part in parts) total += part.Length;
            var all = new float[total];
            var offset = 0;
            foreach (var part in parts)
            {
                Array.Copy(part, 0, all, offset, part.Length);
                offset += part.Length;
            }
            return all;
        }
    }
}
