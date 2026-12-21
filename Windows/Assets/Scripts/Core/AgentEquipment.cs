using System.Collections.Generic;

namespace Codigo4.Core
{
    public enum EquipmentOutcome
    {
        Done,
        AlreadyDone,
        NeedsVest,
        DockEmpty,
        DockFull,
        NotWorn,
    }

    /// <summary>Un tramo de grabación en segundos de juego. <see cref="End"/> es null mientras la cámara sigue grabando.</summary>
    public readonly struct RecordedSpan
    {
        public RecordedSpan(double start, double? end)
        {
            Start = start;
            End = end;
        }

        public double Start { get; }
        public double? End { get; }

        public bool Contains(double time) => time >= Start && (End == null || time <= End.Value);
    }

    /// <summary>
    /// De cuándo a cuándo grabó una cámara. La revisión de grabaciones lo usa para saber si en un instante había imagen
    /// o hay que mostrar «Sin grabación». Lógica pura.
    /// </summary>
    public sealed class RecordingTimeline
    {
        private readonly List<RecordedSpan> _closed = new();
        private double? _openSince;

        public bool IsRecording => _openSince.HasValue;

        public IReadOnlyList<RecordedSpan> Spans
        {
            get
            {
                var all = new List<RecordedSpan>(_closed);
                if (_openSince.HasValue) all.Add(new RecordedSpan(_openSince.Value, null));
                return all;
            }
        }

        public void Start(double time)
        {
            if (!_openSince.HasValue) _openSince = time;
        }

        public void Stop(double time)
        {
            if (!_openSince.HasValue) return;
            _closed.Add(new RecordedSpan(_openSince.Value, System.Math.Max(time, _openSince.Value)));
            _openSince = null;
        }

        public bool WasRecordingAt(double time)
        {
            foreach (var span in _closed)
                if (span.Contains(time)) return true;
            return _openSince.HasValue && time >= _openSince.Value;
        }

        /// <summary>Segundos grabados hasta <paramref name="now"/>, contando el tramo abierto.</summary>
        public double TotalRecorded(double now)
        {
            var total = 0d;
            foreach (var span in _closed) total += span.End.Value - span.Start;
            if (_openSince.HasValue) total += System.Math.Max(0d, now - _openSince.Value);
            return total;
        }
    }

    /// <summary>La base de carga del vestuario: guarda un número fijo de bodycams.</summary>
    public sealed class ChargingDock
    {
        public ChargingDock(int slots)
        {
            Slots = slots;
            Available = slots;
        }

        public int Slots { get; }
        public int Available { get; private set; }

        public bool TryTake()
        {
            if (Available <= 0) return false;
            Available--;
            return true;
        }

        public bool TryReturn()
        {
            if (Available >= Slots) return false;
            Available++;
            return true;
        }
    }

    /// <summary>
    /// Lo que lleva puesto el agente: el chaleco y, enganchada en el pecho del chaleco, la bodycam.
    /// La bodycam no se engancha sin chaleco. Encenderla o apagarla (grabar) es independiente de la vista elegida.
    /// </summary>
    public sealed class AgentEquipment
    {
        public bool VestWorn { get; private set; }
        public bool BodycamWorn { get; private set; }
        public RecordingTimeline BodycamTimeline { get; } = new();
        public bool BodycamRecording => BodycamTimeline.IsRecording;

        public EquipmentOutcome PutOnVest()
        {
            if (VestWorn) return EquipmentOutcome.AlreadyDone;
            VestWorn = true;
            return EquipmentOutcome.Done;
        }

        /// <summary>Retira una bodycam de la base y la engancha en el chaleco. Sale apagada.</summary>
        public EquipmentOutcome HookBodycam(ChargingDock dock)
        {
            if (BodycamWorn) return EquipmentOutcome.AlreadyDone;
            if (!VestWorn) return EquipmentOutcome.NeedsVest;
            if (!dock.TryTake()) return EquipmentOutcome.DockEmpty;
            BodycamWorn = true;
            return EquipmentOutcome.Done;
        }

        /// <summary>Devuelve la bodycam a la base. Si estaba grabando, corta la grabación en ese instante.</summary>
        public EquipmentOutcome ReturnBodycam(ChargingDock dock, double now)
        {
            if (!BodycamWorn) return EquipmentOutcome.NotWorn;
            if (!dock.TryReturn()) return EquipmentOutcome.DockFull;
            BodycamTimeline.Stop(now);
            BodycamWorn = false;
            return EquipmentOutcome.Done;
        }

        /// <summary>Tecla B: inicia o detiene la grabación. Solo con la bodycam puesta.</summary>
        public EquipmentOutcome ToggleBodycamRecording(double now)
        {
            if (!BodycamWorn) return EquipmentOutcome.NotWorn;
            if (BodycamTimeline.IsRecording) BodycamTimeline.Stop(now);
            else BodycamTimeline.Start(now);
            return EquipmentOutcome.Done;
        }
    }
}
