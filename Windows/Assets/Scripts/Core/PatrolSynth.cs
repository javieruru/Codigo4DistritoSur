using System;

namespace Codigo4.Core
{
    public enum PatrolSoundKind
    {
        /// <summary>Lluvia fuerte sobre el asfalto, en bucle.</summary>
        Rain,

        /// <summary>Golpes metálicos desde adentro de la cámara de frío.</summary>
        Knock,

        /// <summary>Disparo de pistola.</summary>
        Shot,

        /// <summary>Descarga del electrochoque: chisporroteo.</summary>
        Taser,

        /// <summary>Chasquido de la radio al empezar y terminar de hablar.</summary>
        RadioBlip,

        /// <summary>Esposas que se cierran.</summary>
        Cuffs,
    }

    /// <summary>
    /// Los sonidos del caso, calculados en código como los del vehículo y la bodycam: sin archivos de audio de terceros, así que no
    /// hay licencias que registrar. Son provisorios y deterministas (el ruido sale de un generador fijo): dos corridas dan las mismas muestras.
    /// </summary>
    public static class PatrolSynth
    {
        public const int SampleRate = 22050;

        public static float DurationSeconds(PatrolSoundKind kind) => kind switch
        {
            PatrolSoundKind.Rain => 3.0f,
            PatrolSoundKind.Knock => 1.0f,
            PatrolSoundKind.Shot => 0.45f,
            PatrolSoundKind.Taser => 0.6f,
            PatrolSoundKind.RadioBlip => 0.16f,
            PatrolSoundKind.Cuffs => 0.35f,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static float[] Samples(PatrolSoundKind kind)
        {
            var count = (int)(DurationSeconds(kind) * SampleRate);
            var data = new float[count];
            var noise = new Noise(0x5EED + (int)kind * 977);
            var smooth = 0f;
            for (var i = 0; i < count; i++)
            {
                var t = i / (double)SampleRate;
                var n = noise.Next();
                switch (kind)
                {
                    case PatrolSoundKind.Rain:
                        smooth += (n - smooth) * 0.55f; // pasa-bajos suave: ruido de gotas, no silbido
                        data[i] = (smooth * 0.55f + n * 0.20f) * (0.85f + 0.15f * (float)Math.Sin(2d * Math.PI * t * 1.0 / 3.0 * 3.0));
                        break;
                    case PatrolSoundKind.Knock:
                        data[i] = Knock(t);
                        break;
                    case PatrolSoundKind.Shot:
                        data[i] = Shot(t, n);
                        break;
                    case PatrolSoundKind.Taser:
                        data[i] = Taser(t, n, i);
                        break;
                    case PatrolSoundKind.RadioBlip:
                        data[i] = Blip(t, n);
                        break;
                    default:
                        data[i] = Cuffs(t, n);
                        break;
                }
            }

            if (kind == PatrolSoundKind.Rain) CloseLoop(data);

            // Nada pasa de ±0,95: un valor más alto se recortaría al reproducirlo y sonaría sucio.
            var peak = 0f;
            foreach (var sample in data) peak = Math.Max(peak, Math.Abs(sample));
            if (peak > 0.95f)
                for (var i = 0; i < data.Length; i++) data[i] *= 0.95f / peak;
            return data;
        }

        private static float Knock(double t)
        {
            // Dos golpes secos sobre metal: parciales inarmónicos que se apagan rápido.
            var sum = 0d;
            foreach (var start in new[] { 0.0, 0.38 })
            {
                var local = t - start;
                if (local < 0d) continue;
                var envelope = Math.Exp(-local * 11d);
                sum += envelope * (Math.Sin(2d * Math.PI * 310d * local) * 0.55 + Math.Sin(2d * Math.PI * 742d * local) * 0.30 + Math.Sin(2d * Math.PI * 1190d * local) * 0.16);
            }
            return (float)(sum * 0.55);
        }

        private static float Shot(double t, float n)
        {
            var thump = Math.Sin(2d * Math.PI * (90d - 50d * Math.Min(1d, t * 6d)) * t) * Math.Exp(-t * 14d);
            var crack = n * Math.Exp(-t * 30d);
            return (float)((thump * 0.7 + crack * 0.8) * 0.9);
        }

        private static float Taser(double t, float n, int index)
        {
            var envelope = t < 0.5 ? 1d : Math.Max(0d, 1d - (t - 0.5) * 10d);
            var buzz = Math.Sin(2d * Math.PI * 2100d * t) * (0.5 + 0.5 * Math.Sin(2d * Math.PI * 60d * t));
            var snap = index % 550 < 12 ? n : 0f; // chasquidos a unos 40 por segundo
            return (float)((buzz * 0.22 + snap * 0.6) * envelope);
        }

        private static float Blip(double t, float n)
        {
            var envelope = Math.Sin(Math.PI * Math.Min(1d, t / DurationSeconds(PatrolSoundKind.RadioBlip)));
            return (float)((n * 0.35 + Math.Sin(2d * Math.PI * 1480d * t) * 0.18) * envelope * 0.8);
        }

        private static float Cuffs(double t, float n)
        {
            // Dos «clics» metálicos cortos.
            var sum = 0d;
            foreach (var start in new[] { 0.0, 0.14 })
            {
                var local = t - start;
                if (local < 0d) continue;
                sum += Math.Exp(-local * 55d) * (n * 0.5 + Math.Sin(2d * Math.PI * 2600d * local) * 0.5);
            }
            return (float)(sum * 0.5);
        }

        /// <summary>Funde el final con el principio para que el bucle no haga «clic».</summary>
        private static void CloseLoop(float[] data)
        {
            var fade = Math.Min(2000, data.Length / 4);
            for (var i = 0; i < fade; i++)
            {
                var k = i / (float)fade;
                var tail = data.Length - fade + i;
                data[tail] = data[tail] * (1f - k) + data[i] * k;
            }
        }

        private sealed class Noise
        {
            private uint _state;

            public Noise(int seed) => _state = (uint)seed * 2654435761u + 12345u;

            public float Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return (_state & 0xFFFFFF) / (float)0x800000 - 1f;
            }
        }
    }
}
