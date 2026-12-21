using System;
using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Reloj del juego del turno en curso. Avanza con el tiempo de la escena (si se pausa el mundo, se detiene).
    /// Lo leen las cámaras para estampar la hora y las grabaciones para marcar de cuándo a cuándo se grabó.
    /// Los segundos son continuos: pasada la medianoche siguen creciendo y solo el texto vuelve a 00:00.
    /// </summary>
    public sealed class GameClock
    {
        public const double SecondsPerDay = 86400d;

        /// <summary>Hora a la que empieza el turno: 22:15 (la primera alarma llega pasadas las 22:45).</summary>
        public const double DefaultStartSeconds = 22 * 3600 + 15 * 60;

        public GameClock(double startSeconds) => TotalSeconds = startSeconds;

        /// <summary>Reloj del turno actual, o null si no hay turno.</summary>
        public static GameClock Current { get; private set; }

        public double TotalSeconds { get; private set; }

        /// <summary>Segundos de juego por segundo real. 1 = tiempo real.</summary>
        public double TimeScale { get; set; } = 1d;

        public string Text => Format(TotalSeconds);

        public void Advance(double realSeconds)
        {
            if (realSeconds > 0d && !double.IsNaN(realSeconds) && !double.IsInfinity(realSeconds)) TotalSeconds += realSeconds * TimeScale;
        }

        /// <summary>Adelanta el reloj hasta esa hora (nunca lo atrasa). Sirve para que un aviso del guion suene a la hora escrita.</summary>
        public void JumpForwardTo(double totalSeconds)
        {
            if (totalSeconds > TotalSeconds) TotalSeconds = totalSeconds;
        }

        public static GameClock StartNew(double startSeconds = DefaultStartSeconds)
        {
            Current = new GameClock(startSeconds);
            return Current;
        }

        public static void Clear() => Current = null;

        /// <summary>Segundos del turno, o 0 si todavía no empezó (por ejemplo, en pruebas sin escena).</summary>
        public static double NowOrZero => Current?.TotalSeconds ?? 0d;

        /// <summary>
        /// Día en que empieza el turno. Es una fecha **ficticia** del juego (no la del reloj de la computadora): así las capturas,
        /// las pruebas y las grabaciones son siempre iguales.
        /// </summary>
        public static readonly DateTime StartDate = new DateTime(2026, 3, 14);

        /// <summary>«aaaa-MM-dd» del día en que estamos: pasada la medianoche del juego, avanza al día siguiente.</summary>
        public static string DateText(double totalSeconds)
        {
            var days = (int)Math.Floor(totalSeconds / SecondsPerDay);
            return StartDate.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>«HH:mm:ss» de unos segundos continuos. Pasada la medianoche vuelve a 00:00:00.</summary>
        public static string Format(double totalSeconds)
        {
            var secondsOfDay = ((totalSeconds % SecondsPerDay) + SecondsPerDay) % SecondsPerDay;
            var whole = (int)Math.Floor(secondsOfDay);
            return $"{whole / 3600:00}:{whole / 60 % 60:00}:{whole % 60:00}";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;
    }
}
