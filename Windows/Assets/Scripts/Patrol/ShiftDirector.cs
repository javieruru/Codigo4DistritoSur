using System;
using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>
    /// El turno de punta a punta: va guardando la repetición local de la simulación (posiciones y estados de todo lo que se mueve, más
    /// lo que se dice y pasa) y, al volver a la comisaría, lleva la lista de cierre, la revisión de las grabaciones y el cierre del turno.
    /// No graba imagen ni usa la cámara ni el micrófono de la computadora: solo datos de la simulación.
    /// </summary>
    public sealed class ShiftDirector : MonoBehaviour
    {
        /// <summary>Un salto del reloj mayor que esto (por ejemplo el del aviso del guion) se marca como corte: no hay nada que ver ahí.</summary>
        public const double JumpThresholdSeconds = 2d;

        public const string AgentTrack = "agente";
        public const string BodycamTrack = "bodycam";
        public const string DashcamTrack = "dashcam";
        public const string VehiclePrefix = "vehiculo:";
        public const string PersonPrefix = "persona:";

        /// <summary>Código de la pista del agente cuando va sentado en un vehículo.</summary>
        public const int SeatedCode = 1;

        private sealed class Tracked
        {
            public VehicleSeat Seat;
            public string Name;
        }

        [SerializeField] private PlayerController player;

        private readonly List<Tracked> _vehicles = new();
        private CaseDirector _director;
        private AgentGear _gear;
        private VehicleSeat _patrolSeat;
        private double _lastSampleClock = double.NaN;
        private bool _subscribed;

        public static ShiftDirector Current { get; private set; }

        public ReplayLog Log { get; } = new();
        public ReviewSession Review { get; private set; }
        public bool ShiftClosed { get; private set; }
        public ShiftSummary Summary { get; private set; }
        public string SavedFile { get; private set; }

        public PlayerController Player => player;
        public CaseDirector Director => _director;
        public VehicleSeat PatrolSeat => _patrolSeat;
        public VehicleController PatrolVehicle => _patrolSeat != null ? _patrolSeat.Vehicle : null;
        public IReadOnlyList<VehicleSeatInfo> Vehicles { get; private set; } = Array.Empty<VehicleSeatInfo>();

        /// <summary>El agente usó la terminal de grabaciones (E): la interfaz abre su pantalla.</summary>
        public event Action TerminalRequested;

        public event Action<ShiftSummary> ShiftClosedEvent;

        public readonly struct VehicleSeatInfo
        {
            public VehicleSeatInfo(string trackName, VehicleController vehicle)
            {
                TrackName = trackName;
                Vehicle = vehicle;
            }

            public string TrackName { get; }
            public VehicleController Vehicle { get; }
        }

        private void Awake() => Current = this;

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Unsubscribe();
        }

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            _director = CaseDirector.Current != null ? CaseDirector.Current : FindAnyObjectByType<CaseDirector>();
            if (player != null) _gear = player.GetComponent<AgentGear>();

            var infos = new List<VehicleSeatInfo>();
            foreach (var seat in FindObjectsByType<VehicleSeat>(FindObjectsSortMode.InstanceID))
            {
                if (seat.Vehicle == null) continue;
                var name = VehiclePrefix + seat.Vehicle.name;
                _vehicles.Add(new Tracked { Seat = seat, Name = name });
                infos.Add(new VehicleSeatInfo(name, seat.Vehicle));
                if (_patrolSeat == null || seat.Vehicle.name.StartsWith("Patrullero", StringComparison.OrdinalIgnoreCase)) _patrolSeat = seat;
            }
            Vehicles = infos;

            var bodycam = _gear != null ? _gear.Equipment.BodycamTimeline : new RecordingTimeline();
            var dashcam = PatrolVehicle != null ? PatrolVehicle.State.DashcamTimeline : new RecordingTimeline();
            Review = new ReviewSession(Log, bodycam, dashcam);

            Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            if (_director != null)
            {
                _director.RadioSpoke += OnRadio;
                _director.Subtitle += OnSpeech;
            }
            if (_gear != null) _gear.Message += OnAction;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            if (_director != null)
            {
                _director.RadioSpoke -= OnRadio;
                _director.Subtitle -= OnSpeech;
            }
            if (_gear != null) _gear.Message -= OnAction;
        }

        // ── Eventos ──

        private void OnRadio(RadioLine line) =>
            Log.AddEvent(GameClock.NowOrZero, ReplayEventKind.Radio, line.Speaker == RadioSpeaker.Central ? "Central" : "Unidad Cuatro", line.Text);

        private void OnSpeech(string speaker, string text) => Log.AddEvent(GameClock.NowOrZero, ReplayEventKind.Speech, speaker, text);

        private void OnAction(string text) => Log.AddEvent(GameClock.NowOrZero, ReplayEventKind.Action, string.Empty, text);

        // ── Muestras ──

        private void Update()
        {
            if (ShiftClosed || Review == null) return;
            SampleIfDue(GameClock.NowOrZero);
        }

        /// <summary>Guarda una muestra si pasó el intervalo desde la última. Es público para las pruebas.</summary>
        public void SampleIfDue(double clock)
        {
            if (!double.IsNaN(_lastSampleClock))
            {
                if (clock <= _lastSampleClock) return;
                if (clock - _lastSampleClock < ReplayLog.SampleInterval) return;
                if (clock - _lastSampleClock > JumpThresholdSeconds) Log.AddCut(_lastSampleClock, clock);
            }
            Sample(clock);
            _lastSampleClock = clock;
        }

        private void Sample(double clock)
        {
            if (player != null)
            {
                var t = player.transform;
                Log.Add(AgentTrack, clock, new ReplayPose(t.position, t.rotation, player.IsSeated ? SeatedCode : 0));
                var rig = player.CameraRig;
                if (rig != null && rig.BodycamCamera != null)
                {
                    var b = rig.BodycamCamera.transform;
                    Log.Add(BodycamTrack, clock, new ReplayPose(b.position, b.rotation));
                }
            }

            foreach (var tracked in _vehicles)
            {
                var vehicle = tracked.Seat.Vehicle;
                var v = vehicle.transform;
                Log.Add(tracked.Name, clock, new ReplayPose(v.position, v.rotation, vehicle.EngineOn ? 1 : 0));
            }

            if (_patrolSeat != null && _patrolSeat.Cameras != null && _patrolSeat.Cameras.Dashcam != null)
            {
                var d = _patrolSeat.Cameras.Dashcam.transform;
                Log.Add(DashcamTrack, clock, new ReplayPose(d.position, d.rotation));
            }

            if (_director != null && _director.CaseLive)
            {
                foreach (var person in _director.People)
                {
                    if (person == null) continue;
                    var p = person.transform;
                    Log.Add(PersonPrefix + person.Id, clock, new ReplayPose(p.position, p.rotation, EncodePerson(person.State, person.HasWeapon)));
                }
            }
        }

        public static int EncodePerson(PersonState state, bool hasWeapon) => (int)state | (hasWeapon ? 1 << 8 : 0);

        public static PersonState DecodeState(int code) => (PersonState)(code & 0xFF);

        public static bool DecodeWeapon(int code) => (code & (1 << 8)) != 0;

        // ── Lista de cierre ──

        public ShiftFacts Facts()
        {
            var vehicle = PatrolVehicle;
            var inGarage = vehicle != null && Places.Name(vehicle.transform.position) == Places.Garage;
            var stopped = vehicle == null || (vehicle.Body != null ? vehicle.Body.linearVelocity.magnitude <= 0.3f : true);
            var engineOff = vehicle == null || !vehicle.EngineOn;
            var caseClosed = _director != null && _director.Report != null;
            var bodycamWorn = _gear != null && _gear.Equipment.BodycamWorn;
            return new ShiftFacts(caseClosed, bodycamWorn, inGarage, stopped, engineOff,
                Review != null && Review.Reviewed(ReviewCamera.Bodycam), Review != null && Review.Reviewed(ReviewCamera.Dashcam));
        }

        public List<ShiftItem> Checklist() => ShiftChecklist.Evaluate(Facts());

        public bool CanReview => ShiftChecklist.CanReview(Facts());

        public bool CanClose => !ShiftClosed && ShiftChecklist.CanClose(Checklist());

        public string WhatIsMissing => ShiftChecklist.WhatIsMissing(Checklist());

        /// <summary>El agente pidió la terminal: la interfaz la abre.</summary>
        public void RequestTerminal() => TerminalRequested?.Invoke();

        /// <summary>Cierra el turno si está todo hecho: apaga la dashcam, guarda la repetición y arma el resumen. Devuelve si se cerró.</summary>
        public bool CloseShift()
        {
            if (!CanClose) return false;

            var now = GameClock.NowOrZero;
            var vehicle = PatrolVehicle;
            if (vehicle != null && vehicle.State.DashcamRecording) vehicle.State.DashcamTimeline.Stop(now);
            if (_gear != null && _gear.Equipment.BodycamRecording) _gear.Equipment.BodycamTimeline.Stop(now);
            SampleIfDue(now);
            Log.AddEvent(now, ReplayEventKind.Action, string.Empty, "Turno cerrado en la comisaría.");

            ShiftClosed = true;
            Summary = ShiftSummary.Build(now, _director != null ? _director.Report : null, Log, Review.Timeline(ReviewCamera.Bodycam), Review.Timeline(ReviewCamera.Dashcam));
            var title = $"Turno {GameClock.DateText(now)} · {AgentIdentity.Callsign}";
            SavedFile = ReplayFile.Save(title, now, Log, Review.Timeline(ReviewCamera.Bodycam), Review.Timeline(ReviewCamera.Dashcam));
            Summary.Lines.Add(SavedFile != null
                ? $"Repetición local guardada: {ReplayFile.FolderName}/{System.IO.Path.GetFileName(SavedFile)}"
                : "No se pudo guardar la repetición del turno en el disco.");

            ShiftClosedEvent?.Invoke(Summary);
            return true;
        }
    }
}
