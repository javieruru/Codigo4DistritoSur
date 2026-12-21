using System;
using System.Collections.Generic;
using System.Linq;

namespace Codigo4.Core
{
    public enum PersonRole
    {
        Suspect,
        Cashier,
        Employee,
        Manager,
    }

    /// <summary>
    /// Estado de una persona en el caso. Los civiles usan Hidden…Injured y los sospechosos Unaware…Detained; es un solo
    /// tipo para que el mismo código cuente, informe y puntúe a todos.
    /// </summary>
    public enum PersonState
    {
        // Civiles
        Hidden,
        Trapped,
        Calm,
        Following,
        Safe,
        Injured,

        // Sospechosos
        Unaware,
        Alert,
        Hostile,
        Surrendered,
        Stunned,
        Wounded,
        Stabilized,
        Detained,
    }

    public enum ForceKind
    {
        LessLethal,
        Firearm,
    }

    /// <summary>Si usar la fuerza contra alguien en ese estado estaba justificado. Reglas del informe: se explican al jugador.</summary>
    public static class ForceRules
    {
        public static bool IsJustified(PersonRole role, PersonState state, ForceKind kind)
        {
            if (role != PersonRole.Suspect) return false;
            switch (state)
            {
                case PersonState.Hostile: return true; // disparando o resistiéndose con el arma en la mano
                case PersonState.Alert: return kind == ForceKind.LessLethal; // apuntando: se lo puede frenar, pero no a balazos
                default: return false; // no avisado, rendido, reducido, herido o esposado
            }
        }

        public static string Reason(PersonRole role, PersonState state, ForceKind kind)
        {
            var tool = kind == ForceKind.Firearm ? "el arma" : "la herramienta menos letal";
            if (role != PersonRole.Suspect) return $"usaste {tool} contra una persona que no era una amenaza";
            switch (state)
            {
                case PersonState.Unaware: return $"usaste {tool} sin dar la voz de alto";
                case PersonState.Alert: return "disparaste a alguien que todavía no te había atacado";
                case PersonState.Surrendered:
                case PersonState.Stunned:
                case PersonState.Stabilized:
                case PersonState.Wounded:
                case PersonState.Detained: return $"usaste {tool} contra alguien que ya estaba reducido";
                default: return $"usaste {tool} sin necesidad";
            }
        }
    }

    /// <summary>Decide si un sospechoso se rinde cuando el agente da la voz de alto. Sin azar: el informe puede explicar por qué.</summary>
    public static class SuspectDecision
    {
        public const float SurrenderThreshold = 1.0f;

        /// <summary>
        /// Puntaje de rendición: el carácter del sospechoso (<paramref name="bias"/>, de 0 a 1), más cada insistencia (diálogo),
        /// más lo que ve en la mano del agente.
        /// </summary>
        public static float Score(float bias, int attempts, HeldItem held)
        {
            var insistence = Math.Max(0, attempts - 1) * 0.25f;
            var intimidation = held == HeldItem.Firearm ? 0.35f : held == HeldItem.LessLethal ? 0.15f : 0f;
            return bias + insistence + intimidation;
        }

        public static bool Surrenders(float bias, int attempts, HeldItem held) => Score(bias, attempts, held) >= SurrenderThreshold - 0.0001f;
    }

    public enum CaseRank
    {
        C,
        B,
        A,
        S,
    }

    public sealed class ObjectiveLine
    {
        public ObjectiveLine(string text, bool done, bool optional = false)
        {
            Text = text;
            Done = done;
            Optional = optional;
        }

        public string Text { get; }
        public bool Done { get; }
        public bool Optional { get; }
    }

    /// <summary>Informe del caso: qué se logró, qué se descontó y por qué. Premia la rendición y proteger personas; no hay puntos por bajas.</summary>
    public sealed class CaseReport
    {
        public int CiviliansTotal, CiviliansRescued;
        public int SuspectsTotal, SuspectsDetained, Surrenders;
        public int InjuriesAttended, NewInjuries, UnjustifiedForce, JustifiedForce;
        public int EvidenceTotal, EvidenceRecovered;
        public bool AgentWounded;
        public double ElapsedSeconds;
        public int Score;
        public CaseRank Rank;

        /// <summary>Cada ítem con su resultado y su descuento o premio explicado.</summary>
        public List<string> Lines = new();

        public string Headline => $"Código 4 · Rango {Rank} · {Score} puntos";

        public string FullText => string.Join("\n", Lines);
    }

    /// <summary>
    /// Libro del caso: quién es cada persona, en qué estado está, qué fuerza se usó y qué se encontró. De acá salen los
    /// objetivos (Tab), si la situación está controlada (se puede decir «Código 4») y el informe final.
    /// Lógica pura, sin escena: la escena le avisa lo que pasa y lo lee para dibujar.
    /// </summary>
    public sealed class CaseLedger
    {
        private sealed class Entry
        {
            public string Id, Name;
            public PersonRole Role;
            public PersonState State;
            public bool Discovered;
            public bool SurrenderedOnce;
            public bool WasInjured, WasAided;
        }

        private readonly List<Entry> _people = new();
        private readonly List<(string id, string name)> _evidence = new();
        private readonly HashSet<string> _evidenceRecovered = new();
        private readonly HashSet<string> _clues = new();
        private readonly List<string> _forceLog = new();

        public string Title { get; }

        public CaseLedger(string title) => Title = title;

        public int Version { get; private set; }
        public bool HiddenPersonClue => _clues.Count > 0;
        public int UnjustifiedForce { get; private set; }
        public int JustifiedForce { get; private set; }
        public int NewInjuries { get; private set; }
        public bool Closed { get; private set; }

        public event Action Changed;

        public void Register(string id, string name, PersonRole role, PersonState initial, bool discovered = false)
        {
            if (_people.Any(p => p.Id == id)) throw new ArgumentException($"La persona {id} ya está registrada.");
            _people.Add(new Entry { Id = id, Name = name, Role = role, State = initial, Discovered = discovered });
            Touch();
        }

        public void RegisterEvidence(string id, string name)
        {
            _evidence.Add((id, name));
            Touch();
        }

        public PersonState StateOf(string id) => Find(id).State;

        public PersonRole RoleOf(string id) => Find(id).Role;

        public string NameOf(string id) => Find(id).Name;

        public bool IsDiscovered(string id) => Find(id).Discovered;

        public IEnumerable<string> Ids => _people.Select(p => p.Id);

        public void Discover(string id)
        {
            var e = Find(id);
            if (e.Discovered) return;
            e.Discovered = true;
            Touch();
        }

        public void SetState(string id, PersonState state)
        {
            var e = Find(id);
            if (e.State == state) return;
            if (state == PersonState.Surrendered) e.SurrenderedOnce = true;
            if (state == PersonState.Injured || state == PersonState.Wounded) e.WasInjured = true;
            e.State = state;
            Touch();
        }

        /// <summary>Se asistió a una persona herida (suma «atención a heridos»).</summary>
        public void RecordAid(string id)
        {
            var e = Find(id);
            e.WasAided = true;
            Touch();
        }

        /// <summary>Una pista sobre una persona que falta («cajera», «golpes», «planilla»). Marca a esa persona como conocida.</summary>
        public void RecordClue(string source, string hiddenPersonId)
        {
            if (!_clues.Add(source)) return;
            Discover(hiddenPersonId);
            Touch();
        }

        public bool HasClue(string source) => _clues.Contains(source);

        /// <summary>Se usó la fuerza contra alguien. Devuelve si estaba justificado (para avisarle al jugador).</summary>
        public bool RecordForce(string targetId, ForceKind kind)
        {
            var e = Find(targetId);
            var justified = ForceRules.IsJustified(e.Role, e.State, kind);
            if (justified)
            {
                JustifiedForce++;
            }
            else
            {
                UnjustifiedForce++;
                _forceLog.Add($"{e.Name}: {ForceRules.Reason(e.Role, e.State, kind)}");
            }

            // Herida nueva: un disparo siempre; la descarga solo a quien no es sospechoso.
            if (kind == ForceKind.Firearm || e.Role != PersonRole.Suspect) NewInjuries++;
            Touch();
            return justified;
        }

        public void RecordEvidence(string id)
        {
            if (_evidence.All(x => x.id != id)) throw new ArgumentException($"No hay una prueba {id}.");
            if (_evidenceRecovered.Add(id)) Touch();
        }

        public bool EvidenceRecovered(string id) => _evidenceRecovered.Contains(id);

        public int Count(PersonRole role, PersonState state) => _people.Count(p => p.Role == role && p.State == state);

        public int SuspectsTotal => _people.Count(p => p.Role == PersonRole.Suspect);
        public int SuspectsDetained => _people.Count(p => p.Role == PersonRole.Suspect && p.State == PersonState.Detained);
        public int CiviliansTotal => _people.Count(p => p.Role != PersonRole.Suspect);
        public int CiviliansSafe => _people.Count(p => p.Role != PersonRole.Suspect && p.State == PersonState.Safe);
        public int CiviliansKnown => _people.Count(p => p.Role != PersonRole.Suspect && p.Discovered);
        public int CiviliansKnownSafe => _people.Count(p => p.Role != PersonRole.Suspect && p.Discovered && p.State == PersonState.Safe);
        public int EvidenceTotal => _evidence.Count;
        public int EvidenceRecoveredCount => _evidenceRecovered.Count;

        /// <summary>Hay alguien herido sin atender.</summary>
        public bool AnyoneNeedsAid => _people.Any(p => p.State == PersonState.Injured || p.State == PersonState.Wounded);

        /// <summary>Todos los sospechosos esposados y todos los civiles (también los que faltan encontrar) a salvo, y nadie herido sin atender.</summary>
        public bool IsControlled =>
            _people.Count > 0
            && _people.Where(p => p.Role == PersonRole.Suspect).All(p => p.State == PersonState.Detained)
            && _people.Where(p => p.Role != PersonRole.Suspect).All(p => p.State == PersonState.Safe);

        /// <summary>Lo que todavía impide decir «Código 4», en una frase (vacío si ya se puede).</summary>
        public string WhatIsMissing()
        {
            if (IsControlled) return string.Empty;
            var parts = new List<string>();
            var open = SuspectsTotal - SuspectsDetained;
            if (open > 0) parts.Add(open == 1 ? "falta reducir y esposar a un sospechoso" : $"faltan reducir y esposar a {open} sospechosos");
            if (AnyoneNeedsAid) parts.Add("hay heridos sin atender");
            var civiliansOpen = _people.Count(p => p.Role != PersonRole.Suspect && p.State != PersonState.Safe);
            if (civiliansOpen > 0)
            {
                var knownOpen = _people.Count(p => p.Role != PersonRole.Suspect && p.Discovered && p.State != PersonState.Safe);
                if (knownOpen > 0) parts.Add(knownOpen == 1 ? "falta sacar a salvo a una persona" : $"faltan sacar a salvo a {knownOpen} personas");
                if (civiliansOpen > knownOpen) parts.Add("puede que quede alguien sin encontrar adentro");
            }
            return string.Join("; ", parts);
        }

        /// <summary>Lista de objetivos para la tecla Tab.</summary>
        public IReadOnlyList<ObjectiveLine> Objectives()
        {
            var list = new List<ObjectiveLine>();
            list.Add(new ObjectiveLine($"Reducir y esposar a los sospechosos ({SuspectsDetained}/{SuspectsTotal})", SuspectsDetained == SuspectsTotal && SuspectsTotal > 0));

            var known = CiviliansKnown;
            var searching = known < CiviliansTotal;
            if (known > 0)
                list.Add(new ObjectiveLine($"Poner a salvo a las personas encontradas ({CiviliansKnownSafe}/{known})", CiviliansKnownSafe == known && !searching));
            else
                list.Add(new ObjectiveLine("Ubicar a los empleados que siguen adentro", false));

            if (searching && HiddenPersonClue)
            {
                var missing = _people.FirstOrDefault(p => p.Role != PersonRole.Suspect && !p.Discovered);
                list.Add(new ObjectiveLine(missing != null ? "Encontrar a la persona que falta adentro" : "Encontrar a la persona que falta", false));
            }
            else if (searching && known > 0)
            {
                list.Add(new ObjectiveLine("Revisar si queda alguien más adentro (el depósito, la oficina)", false));
            }

            if (AnyoneNeedsAid) list.Add(new ObjectiveLine("Prestar asistencia a los heridos", false));
            if (EvidenceTotal > 0) list.Add(new ObjectiveLine($"Recoger las pruebas ({EvidenceRecoveredCount}/{EvidenceTotal})", EvidenceRecoveredCount == EvidenceTotal, optional: true));
            list.Add(new ObjectiveLine("Cerrar el caso por radio: «Código 4»", Closed));
            return list;
        }

        public void Close()
        {
            Closed = true;
            Touch();
        }

        public CaseReport BuildReport(double elapsedSeconds, bool agentWounded)
        {
            var report = new CaseReport
            {
                CiviliansTotal = CiviliansTotal,
                CiviliansRescued = CiviliansSafe,
                SuspectsTotal = SuspectsTotal,
                SuspectsDetained = SuspectsDetained,
                Surrenders = _people.Count(p => p.SurrenderedOnce),
                InjuriesAttended = _people.Count(p => p.WasInjured && p.WasAided),
                NewInjuries = NewInjuries,
                UnjustifiedForce = UnjustifiedForce,
                JustifiedForce = JustifiedForce,
                EvidenceTotal = EvidenceTotal,
                EvidenceRecovered = EvidenceRecoveredCount,
                AgentWounded = agentWounded,
                ElapsedSeconds = elapsedSeconds,
            };

            var score = 100;
            var lines = report.Lines;
            lines.Add($"Civiles a salvo: {report.CiviliansRescued} de {report.CiviliansTotal}");
            lines.Add($"Sospechosos detenidos: {report.SuspectsDetained} de {report.SuspectsTotal}" + (report.Surrenders > 0 ? $" ({report.Surrenders} se {(report.Surrenders == 1 ? "rindió" : "rindieron")})" : string.Empty));
            lines.Add($"Heridos atendidos: {report.InjuriesAttended}");
            lines.Add($"Pruebas recuperadas: {report.EvidenceRecovered} de {report.EvidenceTotal}");

            // Descuentos (cada uno explicado) y premios. No se suma nada por bajas.
            foreach (var p in _people.Where(p => p.Role != PersonRole.Suspect && p.WasInjured))
            {
                score -= 25;
                lines.Add($"−25  {p.Name} resultó herido/a durante el operativo.");
            }
            foreach (var p in _people.Where(p => p.Role == PersonRole.Suspect && p.WasInjured))
            {
                score -= 10;
                lines.Add($"−10  {p.Name} terminó herido (disparo).");
            }
            foreach (var reason in _forceLog)
            {
                score -= 30;
                lines.Add($"−30  Uso injustificado de la fuerza — {reason}.");
            }
            var missingEvidence = report.EvidenceTotal - report.EvidenceRecovered;
            if (missingEvidence > 0)
            {
                score -= 8 * missingEvidence;
                lines.Add($"−{8 * missingEvidence}  Quedaron {missingEvidence} {(missingEvidence == 1 ? "prueba" : "pruebas")} sin recoger.");
            }
            if (agentWounded)
            {
                score -= 10;
                lines.Add("−10  El agente terminó herido.");
            }
            if (report.Surrenders > 0)
            {
                score += 5 * report.Surrenders;
                lines.Add($"+{5 * report.Surrenders}  Rendición por voz de alto ({report.Surrenders}).");
            }
            if (report.CiviliansRescued == report.CiviliansTotal && report.CiviliansTotal > 0 && !_people.Any(p => p.Role != PersonRole.Suspect && p.WasInjured))
                lines.Add("Todas las personas salieron ilesas.");

            report.Score = Math.Max(0, Math.Min(100, score));
            var clean = report.NewInjuries == 0 && report.UnjustifiedForce == 0 && !agentWounded
                        && report.EvidenceRecovered == report.EvidenceTotal && report.CiviliansRescued == report.CiviliansTotal && report.SuspectsDetained == report.SuspectsTotal;
            report.Rank = clean && report.Score >= 95 ? CaseRank.S : report.Score >= 80 ? CaseRank.A : report.Score >= 60 ? CaseRank.B : CaseRank.C;
            if (report.Rank == CaseRank.S) lines.Add("Rango S: todos los objetivos resueltos, sin heridos nuevos ni uso injustificado de la fuerza.");
            else if (report.Score >= 95) lines.Add("No llegó al rango S: para eso hay que resolver todos los objetivos sin heridos nuevos ni uso injustificado de la fuerza.");
            lines.Add($"Tiempo: {FormatDuration(elapsedSeconds)} (informativo: no cambia el rango).");
            return report;
        }

        public static string FormatDuration(double seconds)
        {
            var total = (int)Math.Max(0, Math.Round(seconds));
            return $"{total / 60} min {total % 60:00} s";
        }

        private Entry Find(string id) => _people.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException($"No hay una persona {id} en el caso.");

        private void Touch()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
