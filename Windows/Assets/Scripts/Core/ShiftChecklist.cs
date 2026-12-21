using System.Collections.Generic;

namespace Codigo4.Core
{
    /// <summary>Lo que hay que saber de la escena para decidir si se puede cerrar el turno.</summary>
    public readonly struct ShiftFacts
    {
        public ShiftFacts(bool caseClosed, bool bodycamWorn, bool patrolInGarage, bool patrolStopped, bool patrolEngineOff, bool bodycamReviewed, bool dashcamReviewed)
        {
            CaseClosed = caseClosed;
            BodycamWorn = bodycamWorn;
            PatrolInGarage = patrolInGarage;
            PatrolStopped = patrolStopped;
            PatrolEngineOff = patrolEngineOff;
            BodycamReviewed = bodycamReviewed;
            DashcamReviewed = dashcamReviewed;
        }

        public bool CaseClosed { get; }
        public bool BodycamWorn { get; }
        public bool PatrolInGarage { get; }
        public bool PatrolStopped { get; }
        public bool PatrolEngineOff { get; }
        public bool BodycamReviewed { get; }
        public bool DashcamReviewed { get; }

        public bool PatrolParked => PatrolInGarage && PatrolStopped && PatrolEngineOff;
    }

    public readonly struct ShiftItem
    {
        public ShiftItem(string id, string text, bool done)
        {
            Id = id;
            Text = text;
            Done = done;
        }

        public string Id { get; }
        public string Text { get; }
        public bool Done { get; }

        public string Line => $"{(Done ? "[X]" : "[  ]")}  {Text}";
    }

    /// <summary>
    /// Lo que falta para cerrar el turno al volver a la comisaría: el caso cerrado por radio, el patrullero estacionado en el garaje
    /// con el motor apagado, la bodycam devuelta a su base y las dos grabaciones revisadas. Lógica pura.
    /// </summary>
    public static class ShiftChecklist
    {
        public const string CaseId = "caso";
        public const string PatrolId = "patrullero";
        public const string BodycamId = "bodycam";
        public const string ReviewBodycamId = "revisar-bodycam";
        public const string ReviewDashcamId = "revisar-dashcam";

        public static List<ShiftItem> Evaluate(in ShiftFacts facts) => new()
        {
            new ShiftItem(CaseId, "Atender el aviso de la central y cerrar el caso: «Código 4»", facts.CaseClosed),
            new ShiftItem(PatrolId, "Estacionar el patrullero en el garaje, detenido y con el motor apagado", facts.PatrolParked),
            new ShiftItem(BodycamId, "Devolver la bodycam a la base del vestuario", !facts.BodycamWorn),
            new ShiftItem(ReviewBodycamId, "Revisar la grabación de la bodycam", facts.BodycamReviewed),
            new ShiftItem(ReviewDashcamId, "Revisar la grabación de la dashcam", facts.DashcamReviewed),
        };

        /// <summary>Todo está hecho: se puede cerrar el turno.</summary>
        public static bool CanClose(IReadOnlyList<ShiftItem> items)
        {
            foreach (var item in items)
                if (!item.Done) return false;
            return items.Count > 0;
        }

        /// <summary>Se pueden mirar las grabaciones: la bodycam ya está en su base (de ahí se suben).</summary>
        public static bool CanReview(in ShiftFacts facts) => !facts.BodycamWorn;

        /// <summary>Lo que falta, en una frase, para el cartel de la terminal. Vacío si no falta nada.</summary>
        public static string WhatIsMissing(IReadOnlyList<ShiftItem> items)
        {
            var parts = new List<string>();
            foreach (var item in items)
                if (!item.Done) parts.Add(item.Text.Substring(0, 1).ToLowerInvariant() + item.Text.Substring(1));
            return parts.Count == 0 ? string.Empty : "Falta: " + string.Join("; ", parts) + ".";
        }
    }

    /// <summary>El resumen que se muestra al cerrar el turno.</summary>
    public sealed class ShiftSummary
    {
        public string Title { get; set; } = "Turno cerrado";
        public List<string> Lines { get; } = new();

        public string FullText => string.Join("\n", Lines);

        public static ShiftSummary Build(double closedAtClock, CaseReport report, ReplayLog log, RecordingTimeline bodycam, RecordingTimeline dashcam)
        {
            var summary = new ShiftSummary { Title = $"Turno cerrado · {GameClock.Format(closedAtClock).Substring(0, 5)}" };
            summary.Lines.Add($"{CameraStamp.DateTimeLine(closedAtClock)} · Comisaría del Distrito Sur");

            if (report != null)
            {
                summary.Lines.Add($"Caso La Esquina: {report.Headline}");
                summary.Lines.Add($"Personas a salvo: {report.CiviliansRescued} de {report.CiviliansTotal} · sospechosos detenidos: {report.SuspectsDetained} de {report.SuspectsTotal}");
            }
            else
            {
                summary.Lines.Add("Sin casos atendidos.");
            }

            var body = ReviewSession.RecordedAxisSeconds(log, bodycam);
            var dash = ReviewSession.RecordedAxisSeconds(log, dashcam);
            summary.Lines.Add($"Bodycam: {ReviewSession.DurationText(body)} grabados · Dashcam: {ReviewSession.DurationText(dash)} grabados");
            summary.Lines.Add($"Eventos guardados en la repetición: {(log != null ? log.Events.Count : 0)}");
            return summary;
        }
    }
}
