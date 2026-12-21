using System;

namespace Codigo4.Core
{
    public enum VehicleSoundKind
    {
        /// <summary>Zumbido grave de motor, en bucle. El tono sube con la velocidad.</summary>
        Engine,

        /// <summary>Sirena de «aullido»: barrido de tono hacia arriba y abajo, en bucle.</summary>
        Siren,

        /// <summary>Bocina de dos tonos, en bucle mientras se la mantiene apretada.</summary>
        Horn,
    }

    /// <summary>
    /// Sonidos del vehículo calculados en código, como los pitidos de la bodycam: sin archivos de audio de terceros, así que
    /// no hay licencias que registrar. Son provisorios; más adelante la sirena puede venir de un paquete de Addressables.
    /// Cada clip está hecho para repetirse sin «clic»: las muestras de inicio y fin coinciden.
    /// </summary>
    public static class VehicleSynth
    {
        public const int SampleRate = 22050;

        public static float DurationSeconds(VehicleSoundKind kind) => kind switch
        {
            VehicleSoundKind.Engine => 0.5f,
            VehicleSoundKind.Siren => 3.0f,
            VehicleSoundKind.Horn => 0.4f,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static float[] Samples(VehicleSoundKind kind)
        {
            var count = (int)(DurationSeconds(kind) * SampleRate);
            var data = new float[count];
            for (var i = 0; i < count; i++)
            {
                var t = i / (double)SampleRate;
                var phase = i / (double)count; // 0..1 a lo largo del bucle
                data[i] = kind switch
                {
                    VehicleSoundKind.Engine => Engine(phase),
                    VehicleSoundKind.Siren => Siren(phase, t),
                    _ => Horn(t),
                };
            }

            if (kind == VehicleSoundKind.Siren) PhaseCorrectSiren(data);
            return data;
        }

        // El motor: fundamental de 40 Hz con armónicos. 0,5 s contiene un número entero de ciclos de cada uno: el bucle cierra.
        private static float Engine(double phase)
        {
            var w = 2d * Math.PI * phase * 20d; // 20 ciclos en 0,5 s = 40 Hz
            var v = Math.Sin(w) * 0.55 + Math.Sin(2 * w) * 0.30 + Math.Sin(3 * w + 0.6) * 0.18 + Math.Sin(5 * w) * 0.08;
            return (float)(v * 0.38);
        }

        // La sirena sube de 650 a 1450 Hz y baja otra vez en 3 s. La frecuencia instantánea es continua en el empalme.
        private static float Siren(double phase, double t)
        {
            // Integral de la frecuencia: f(p) = 1050 − 400·cos(2π p). Fase = ∫ f dt.
            var cycle = DurationSeconds(VehicleSoundKind.Siren);
            var angle = 2d * Math.PI * (1050d * t - 400d * cycle / (2d * Math.PI) * Math.Sin(2d * Math.PI * phase));
            return (float)((Math.Sin(angle) + 0.25 * Math.Sin(2 * angle)) * 0.30);
        }

        private static float Horn(double t)
        {
            // Dos tonos juntos (una tercera mayor): 440 y 554 Hz. 0,4 s = 176 y 221,6 ciclos: el segundo no es entero y se corrige.
            var a = Math.Sin(2d * Math.PI * 440d * t);
            var b = Math.Sin(2d * Math.PI * 555d * t); // 222 ciclos en 0,4 s
            return (float)((a + b) * 0.5 * 0.34);
        }

        /// <summary>Deja la última muestra de la sirena igual de cerca de la primera que dos muestras vecinas: sin clic en el bucle.</summary>
        private static void PhaseCorrectSiren(float[] data)
        {
            var fade = Math.Min(200, data.Length / 4);
            for (var i = 0; i < fade; i++)
            {
                var k = i / (float)fade;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
        }
    }
}
