using System.Collections.Generic;

namespace Codigo4.Core
{
    public enum DispatchPhase
    {
        /// <summary>Recorriendo la ciudad sin un caso (puede haber un aviso que se dejó pasar).</summary>
        Patrolling,

        /// <summary>Sonó el aviso de la central y espera que el agente lo acepte.</summary>
        NoticePending,

        CaseActive,

        /// <summary>Todos a salvo y los sospechosos esposados: falta decir «Código 4».</summary>
        CaseControlled,

        CaseClosed,
    }

    /// <summary>Qué hizo la tecla de la radio (T) esta vez.</summary>
    public enum RadioOutcome
    {
        NoNews,
        NoticeAccepted,
        NoticeReissued,
        StatusGiven,
        CaseClosed,
    }

    public enum RadioSpeaker
    {
        Central,
        Unit,
    }

    public readonly struct RadioLine
    {
        public RadioLine(RadioSpeaker speaker, string text)
        {
            Speaker = speaker;
            Text = text;
        }

        public RadioSpeaker Speaker { get; }
        public string Text { get; }

        public string Display => Speaker == RadioSpeaker.Central ? $"Central: {Text}" : $"Unidad Cuatro: {Text}";
    }

    /// <summary>
    /// La central y el aviso: cuándo suena el primer aviso (al salir a la avenida), qué hace la tecla de la radio según el
    /// momento (aceptar, volver a pedir, pedir novedades, cerrar con «Código 4») y en qué fase está el caso.
    /// Lógica pura: no dibuja ni suena nada.
    /// </summary>
    public sealed class DispatchState
    {
        /// <summary>Segundos sobre la avenida antes de que llegue el primer aviso.</summary>
        public const float AvenueDwellSeconds = 2.5f;

        /// <summary>Segundos que el aviso espera una respuesta antes de dejarse pasar.</summary>
        public const float NoticeLifetimeSeconds = 30f;

        private float _dwell;
        private float _noticeAge;

        public DispatchPhase Phase { get; private set; } = DispatchPhase.Patrolling;

        /// <summary>Alguna vez sonó el aviso.</summary>
        public bool NoticeIssued { get; private set; }

        /// <summary>El aviso sonó, se dejó pasar y se puede volver a pedir.</summary>
        public bool NoticePassed { get; private set; }

        public int NoticesIssued { get; private set; }

        /// <summary>Segundos que le quedan al aviso pendiente para ser aceptado.</summary>
        public float NoticeSecondsLeft => Phase == DispatchPhase.NoticePending ? System.Math.Max(0f, NoticeLifetimeSeconds - _noticeAge) : 0f;

        /// <summary>Avanza el tiempo. Devuelve true el instante en que suena un aviso nuevo.</summary>
        public bool Tick(float seconds, bool onAvenue)
        {
            if (seconds <= 0f) return false;

            if (Phase == DispatchPhase.NoticePending)
            {
                _noticeAge += seconds;
                if (_noticeAge >= NoticeLifetimeSeconds)
                {
                    Phase = DispatchPhase.Patrolling;
                    NoticePassed = true;
                }
                return false;
            }

            if (Phase == DispatchPhase.Patrolling && !NoticeIssued)
            {
                _dwell = onAvenue ? _dwell + seconds : 0f;
                if (_dwell >= AvenueDwellSeconds)
                {
                    Issue();
                    return true;
                }
            }
            return false;
        }

        /// <summary>La tecla de la radio (T): hace lo que corresponde al momento.</summary>
        public RadioOutcome Press()
        {
            switch (Phase)
            {
                case DispatchPhase.NoticePending:
                    Phase = DispatchPhase.CaseActive;
                    NoticePassed = false;
                    return RadioOutcome.NoticeAccepted;
                case DispatchPhase.Patrolling when NoticePassed:
                    Issue();
                    return RadioOutcome.NoticeReissued;
                case DispatchPhase.CaseActive:
                    return RadioOutcome.StatusGiven;
                case DispatchPhase.CaseControlled:
                    Phase = DispatchPhase.CaseClosed;
                    return RadioOutcome.CaseClosed;
                default:
                    return RadioOutcome.NoNews;
            }
        }

        /// <summary>El libro del caso avisa si la situación está controlada (o dejó de estarlo).</summary>
        public void SetControlled(bool controlled)
        {
            if (controlled && Phase == DispatchPhase.CaseActive) Phase = DispatchPhase.CaseControlled;
            else if (!controlled && Phase == DispatchPhase.CaseControlled) Phase = DispatchPhase.CaseActive;
        }

        /// <summary>Vuelve a un turno sin avisos (por ejemplo, para reintentar).</summary>
        public void Reset()
        {
            Phase = DispatchPhase.Patrolling;
            NoticeIssued = false;
            NoticePassed = false;
            NoticesIssued = 0;
            _dwell = 0f;
            _noticeAge = 0f;
        }

        private void Issue()
        {
            Phase = DispatchPhase.NoticePending;
            NoticeIssued = true;
            NoticePassed = false;
            NoticesIssued++;
            _noticeAge = 0f;
        }
    }

    /// <summary>Lo que se dice por radio: español rioplatense, tal como lo oye y lo lee el jugador (subtítulos).</summary>
    public static class RadioScript
    {
        public const string CaseName = "La Esquina";
        public const string CaseAddress = "avenida Costanera y calle Jacarandá";

        /// <summary>Hora del primer aviso, tal como está escrita en el guion («Son las 22:47»).</summary>
        public const double FirstNoticeSeconds = 22 * 3600 + 47 * 60;

        public static string ClockWords(double clockSeconds) => $"Son las {GameClock.Format(clockSeconds).Substring(0, 5)}.";

        public static List<RadioLine> Notice(double clockSeconds, bool reissued)
        {
            var text = reissued
                ? $"Unidad Cuatro, el aviso de {CaseName} sigue pendiente. Repito: alarma silenciosa en el supermercado, {CaseAddress}. Dos personas armadas; no sabemos cuántos empleados quedan adentro."
                : $"Unidad Cuatro, Central. {ClockWords(clockSeconds)} Llueve fuerte. Alarma silenciosa en el supermercado {CaseName}, {CaseAddress}. El encargado vio a dos personas armadas. Desconocemos cuántos empleados siguen adentro.";
            return new List<RadioLine> { new(RadioSpeaker.Central, text) };
        }

        public static List<RadioLine> Accepted() => new()
        {
            new(RadioSpeaker.Unit, $"Central, acá Unidad Cuatro. Recibido, voy para {CaseName}."),
            new(RadioSpeaker.Central, "Recibido, Unidad Cuatro. Les marco la ruta en el GPS. Cuidado en la calle: está mojado."),
        };

        public static List<RadioLine> NoNews() => new()
        {
            new(RadioSpeaker.Unit, "Central, acá Unidad Cuatro. ¿Alguna novedad?"),
            new(RadioSpeaker.Central, "Negativo, Unidad Cuatro. Sin novedades por ahora. Sigan patrullando."),
        };

        public static List<RadioLine> Arrived() => new()
        {
            new(RadioSpeaker.Unit, "Central, Unidad Cuatro en el lugar."),
            new(RadioSpeaker.Central, "Recibido. Tengan cuidado: no hay otra unidad cerca."),
        };

        public static List<RadioLine> Status(string missing)
        {
            var reply = "Unidad Cuatro, sin cambios por acá. Cuando la situación esté controlada, cierren el caso por radio.";
            if (!string.IsNullOrEmpty(missing)) reply = $"Unidad Cuatro, la situación no está controlada todavía: {missing}.";
            return new List<RadioLine>
            {
                new(RadioSpeaker.Unit, $"Central, acá Unidad Cuatro. Pido novedades de {CaseName}."),
                new(RadioSpeaker.Central, reply),
            };
        }

        public static List<RadioLine> Closed(double clockSeconds, CaseReport report) => new()
        {
            new(RadioSpeaker.Unit, "Central, acá Unidad Cuatro. Código 4."),
            new(RadioSpeaker.Central,
                $"Recibido, Unidad Cuatro. Código 4 confirmado a las {GameClock.Format(clockSeconds).Substring(0, 5)}. " +
                $"Resumen: {report.CiviliansRescued} de {report.CiviliansTotal} personas a salvo y {report.SuspectsDetained} de {report.SuspectsTotal} detenidos. Vuelvan a la comisaría para cerrar el turno: les marco la ruta en el GPS."),
        };

        public const string BaseName = "Comisaría · garaje";
    }
}
