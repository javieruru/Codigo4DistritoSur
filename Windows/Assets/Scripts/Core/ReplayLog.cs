using System;
using System.Collections.Generic;
using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Una muestra de la repetición: dónde estaba algo y hacia dónde miraba, más un número libre (<see cref="Code"/>) con su estado
    /// (por ejemplo el <c>PersonState</c> de una persona). No guarda nada de la escena: solo datos.
    /// </summary>
    public readonly struct ReplayPose
    {
        public ReplayPose(Vector3 position, Quaternion rotation, int code = 0)
        {
            Position = position;
            Rotation = rotation;
            Code = code;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public int Code { get; }
    }

    /// <summary>Las poses de una sola cosa (el agente, un vehículo, una persona, una cámara) a lo largo del turno, en segundos del reloj del juego.</summary>
    public sealed class ReplayTrack
    {
        /// <summary>Si entre dos muestras pasa más que esto, no se interpola: se mantiene la anterior.</summary>
        public const double MaxInterpolationGap = 1.0;

        /// <summary>Cuánto se sigue mostrando la última muestra después de su momento (para que algo no «desaparezca» entre cuadros).</summary>
        public const double HoldSeconds = 1.0;

        private readonly List<double> _times = new();
        private readonly List<ReplayPose> _poses = new();

        public int Count => _times.Count;
        public double FirstTime => _times.Count > 0 ? _times[0] : 0d;
        public double LastTime => _times.Count > 0 ? _times[_times.Count - 1] : 0d;

        public double TimeAt(int index) => _times[index];
        public ReplayPose PoseAt(int index) => _poses[index];

        /// <summary>Agrega una muestra. Si es anterior o igual a la última se descarta: el tiempo solo avanza.</summary>
        public bool Add(double time, in ReplayPose pose)
        {
            if (_times.Count > 0 && time <= LastTime) return false;
            _times.Add(time);
            _poses.Add(pose);
            return true;
        }

        /// <summary>La pose en ese instante, interpolando entre muestras. Falso si todavía no existía o ya no se registra.</summary>
        public bool TrySample(double time, out ReplayPose pose)
        {
            pose = default;
            if (_times.Count == 0 || time < FirstTime - 1e-6) return false;
            if (time >= LastTime)
            {
                if (time - LastTime > HoldSeconds) return false;
                pose = _poses[_poses.Count - 1];
                return true;
            }

            var index = IndexAtOrBefore(time);
            var a = _poses[index];
            var gap = _times[index + 1] - _times[index];
            if (gap > MaxInterpolationGap)
            {
                pose = a;
                return true;
            }

            var b = _poses[index + 1];
            var t = (float)((time - _times[index]) / gap);
            pose = new ReplayPose(Vector3.Lerp(a.Position, b.Position, t), Quaternion.Slerp(a.Rotation, b.Rotation, t), a.Code);
            return true;
        }

        private int IndexAtOrBefore(double time)
        {
            var low = 0;
            var high = _times.Count - 1;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                if (_times[mid] <= time) low = mid;
                else high = mid - 1;
            }
            return low;
        }
    }

    public enum ReplayEventKind
    {
        /// <summary>Una frase de la radio.</summary>
        Radio,

        /// <summary>Alguien habló en la escena (el agente, un sospechoso, un civil).</summary>
        Speech,

        /// <summary>Algo que hizo o le pasó al agente (un aviso del juego).</summary>
        Action,
    }

    public readonly struct ReplayEvent
    {
        public ReplayEvent(double time, ReplayEventKind kind, string speaker, string text)
        {
            Time = time;
            Kind = kind;
            Speaker = speaker ?? string.Empty;
            Text = text ?? string.Empty;
        }

        public double Time { get; }
        public ReplayEventKind Kind { get; }
        public string Speaker { get; }
        public string Text { get; }

        /// <summary>«22:51:08  Lucía: …» o «22:51:08  …» si no hay quien hable.</summary>
        public string Line => Speaker.Length > 0 ? $"{GameClock.Format(Time)}  {Speaker}: {Text}" : $"{GameClock.Format(Time)}  {Text}";
    }

    /// <summary>
    /// La repetición local del turno: las pistas de poses de todo lo que se mueve y la lista de eventos, con la hora del reloj del juego.
    /// El reloj puede dar saltos (por ejemplo, el aviso del guion lo adelanta hasta las 22:47): esos «cortes» no tienen imagen,
    /// y la línea de tiempo de la revisión los saltea (<see cref="ToAxis"/> / <see cref="FromAxis"/>). Lógica pura.
    /// </summary>
    public sealed class ReplayLog
    {
        /// <summary>Muestras por segundo con las que se graba la repetición.</summary>
        public const double SampleInterval = 0.1;

        /// <summary>Tope de muestras por pista (una hora de turno). Pasado el tope se deja de registrar: no crece sin límite.</summary>
        public const int MaxTrackSamples = 36000;

        public const int MaxEvents = 4000;

        private readonly Dictionary<string, ReplayTrack> _tracks = new();
        private readonly List<ReplayEvent> _events = new();
        private readonly List<(double from, double to)> _cuts = new();

        public double StartTime { get; private set; } = double.NaN;
        public double EndTime { get; private set; } = double.NaN;
        public bool HasData => !double.IsNaN(StartTime);

        public IReadOnlyList<ReplayEvent> Events => _events;
        public IReadOnlyList<(double from, double to)> Cuts => _cuts;
        public IEnumerable<string> TrackNames => _tracks.Keys;

        public bool HasTrack(string name) => _tracks.ContainsKey(name);

        public ReplayTrack Track(string name) => _tracks.TryGetValue(name, out var track) ? track : null;

        private void Touch(double time)
        {
            if (double.IsNaN(StartTime) || time < StartTime) StartTime = time;
            if (double.IsNaN(EndTime) || time > EndTime) EndTime = time;
        }

        /// <summary>Marca que el reloj no corrió entre <paramref name="from"/> y <paramref name="to"/> (un salto): no hay nada que ver ahí.</summary>
        public void AddCut(double from, double to)
        {
            if (to <= from) return;
            if (_cuts.Count > 0 && from < _cuts[_cuts.Count - 1].to) return;
            _cuts.Add((from, to));
        }

        public bool Add(string track, double time, in ReplayPose pose)
        {
            if (!_tracks.TryGetValue(track, out var existing))
            {
                existing = new ReplayTrack();
                _tracks[track] = existing;
            }
            if (existing.Count >= MaxTrackSamples) return false;
            if (!existing.Add(time, pose)) return false;
            Touch(time);
            return true;
        }

        public void AddEvent(double time, ReplayEventKind kind, string speaker, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _events.Count >= MaxEvents) return;
            _events.Add(new ReplayEvent(time, kind, speaker, text));
            Touch(time);
        }

        // ── Eje de tiempo sin los cortes ──

        /// <summary>Segundos de repetición desde el comienzo, sin contar los saltos del reloj.</summary>
        public double ToAxis(double clock)
        {
            if (!HasData) return 0d;
            var skipped = 0d;
            foreach (var (from, to) in _cuts)
            {
                if (clock >= to) skipped += to - from;
                else if (clock > from) skipped += clock - from;
            }
            return Math.Max(0d, clock - StartTime - skipped);
        }

        /// <summary>La hora del reloj del juego a la que corresponde ese punto del eje.</summary>
        public double FromAxis(double axis)
        {
            if (!HasData) return 0d;
            var clock = StartTime + Math.Max(0d, axis);
            foreach (var (from, to) in _cuts)
                if (clock >= from) clock += to - from;
            return clock;
        }

        public double AxisDuration => HasData ? ToAxis(EndTime) : 0d;

        /// <summary>Los eventos de los últimos <paramref name="window"/> segundos hasta ese instante (el más viejo primero), con un máximo.</summary>
        public List<ReplayEvent> EventsUpTo(double clock, double window, int max)
        {
            var result = new List<ReplayEvent>();
            for (var i = _events.Count - 1; i >= 0 && result.Count < max; i--)
            {
                var e = _events[i];
                if (e.Time > clock) continue;
                if (clock - e.Time > window) break;
                result.Add(e);
            }
            result.Reverse();
            return result;
        }
    }
}
