using System;
using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using Codigo4.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Patrol
{
    /// <summary>Identificadores de las personas y pruebas del caso de La Esquina.</summary>
    public static class CaseIds
    {
        public const string Manager = "roberto";
        public const string Cashier = "lucia";
        public const string Martin = "martin";
        public const string SuspectA = "sospechoso-a";
        public const string SuspectB = "sospechoso-b";
        public const string WeaponA = "arma-a";
        public const string WeaponB = "arma-b";
    }

    /// <summary>
    /// Lleva el turno de patrulla: la central y su aviso (T), el GPS (G), el caso de La Esquina con sus personas y pruebas, la voz
    /// de alto, el uso de la fuerza, el cierre por radio con «Código 4» y el informe. La lógica verdadera está en
    /// <see cref="DispatchState"/>, <see cref="GpsNavigator"/> y <see cref="CaseLedger"/> (sin escena); esta clase las une con los objetos de la escena.
    /// </summary>
    public sealed class CaseDirector : MonoBehaviour
    {
        /// <summary>Qué tan rápido se oyen las frases de la radio (1 = normal). Las pruebas lo bajan para no esperar.</summary>
        public static float RadioPace = 1f;

        [SerializeField] private Person[] people = Array.Empty<Person>();
        [SerializeField] private EvidenceItem[] evidence = Array.Empty<EvidenceItem>();
        [SerializeField] private ColdRoomDoor coldRoom;
        [SerializeField] private StaffSheet staffSheet;
        [Tooltip("Vereda donde los civiles quedan a salvo.")]
        [SerializeField] private Transform safePoint;
        [Tooltip("Entrada del supermercado, del lado de la avenida: es el destino del GPS.")]
        [SerializeField] private Transform entrance;
        [Tooltip("Todo lo que aparece cuando suena el aviso (las personas del local).")]
        [SerializeField] private GameObject population;
        [SerializeField] private PlayerController player;
        [SerializeField] private AgentGear gear;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private Rect avenue = new(44f, -15f, 212f, 30f);

        private readonly List<RadioLine> _log = new();
        private readonly List<(string speaker, string text)> _subtitles = new();
        private readonly Queue<RadioLine> _queue = new();
        private System.Random _random = new(4);
        private InputAction _radioFoot, _radioCar, _gpsFoot, _gpsCar;
        private float _nextLineAt;
        private double _caseStartedClock;
        private bool _arrivedSpoken, _controlledAnnounced, _knocksAnnounced;
        private int _safeSlots;

        public static CaseDirector Current { get; private set; }

        public DispatchState Dispatch { get; } = new();
        public GpsNavigator Gps { get; private set; }
        public CaseLedger Ledger { get; private set; }
        public CaseReport Report { get; private set; }
        public GpsGuidance Guidance { get; private set; }

        /// <summary>Sonó el primer aviso: las personas del local ya están ahí.</summary>
        public bool CaseLive { get; private set; }

        public IReadOnlyList<RadioLine> RadioLog => _log;
        public IReadOnlyList<(string speaker, string text)> Subtitles => _subtitles;
        public IReadOnlyList<Person> People => people;
        public IReadOnlyList<EvidenceItem> Evidence => evidence;
        public ColdRoomDoor ColdRoom => coldRoom;
        public StaffSheet Sheet => staffSheet;
        public Transform SafePoint => safePoint;
        public Transform Entrance => entrance;
        public PlayerVitals Vitals => vitals;
        public int ShotsAtAgent { get; private set; }
        public int HitsOnAgent { get; private set; }

        public Transform Agent => player != null ? player.transform : transform;
        public Vector3 AgentPosition => Agent.position;
        public Vector3 AgentChest => Agent.position + Vector3.up * 1.2f;
        public bool AgentDown => vitals != null && vitals.IsDown;
        public double CaseElapsedSeconds => Math.Max(0d, GameClock.NowOrZero - _caseStartedClock);
        public bool MartinTrapped => CaseLive && Ledger != null && Ledger.StateOf(CaseIds.Martin) == PersonState.Trapped;

        /// <summary>Etiqueta de la tecla de la voz de alto («F»).</summary>
        public string ChallengeKeyLabel
        {
            get
            {
                var action = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Challenge, false);
                return action != null ? ControlLabels.Keys(action) : "F";
            }
        }

        public string RadioKeyLabel
        {
            get
            {
                var action = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Radio, false);
                return action != null ? ControlLabels.Keys(action) : "T";
            }
        }

        /// <summary>Una frase de la radio se escuchó (la central o la unidad).</summary>
        public event Action<RadioLine> RadioSpoke;

        /// <summary>Alguien dijo algo en la escena (el agente, un sospechoso, un civil).</summary>
        public event Action<string, string> Subtitle;

        public event Action NoticeRaised;
        public event Action<CaseReport> CaseClosed;
        public event Action AgentFell;

        private void Awake()
        {
            Current = this;
            if (population != null) population.SetActive(false);
            if (evidence != null)
                foreach (var item in evidence)
                    if (item != null) item.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (vitals != null) vitals.Down -= OnAgentDown;
        }

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (gear == null && player != null) gear = player.GetComponent<AgentGear>();
            if (vitals == null && player != null) vitals = player.GetComponent<PlayerVitals>();
            if (vitals != null) vitals.Down += OnAgentDown;

            var roads = WaypointNetwork.Roads;
            if (roads != null) Gps = new GpsNavigator(roads.Graph);

            var foot = LocalControls.Map(ControlNames.Maps.OnFoot);
            var car = LocalControls.Map(ControlNames.Maps.Vehicle);
            _radioFoot = foot.FindAction(ControlNames.OnFoot.Radio, true);
            _radioCar = car.FindAction(ControlNames.Vehicle.Radio, true);
            _gpsFoot = foot.FindAction(ControlNames.OnFoot.Gps, true);
            _gpsCar = car.FindAction(ControlNames.Vehicle.Gps, true);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            ReadKeys();
            PumpRadio();
            if (dt <= 0f || AgentDown) return;

            var position = AgentPosition;
            var onAvenue = avenue.Contains(new Vector2(position.x, position.z)) && position.y < 3f;
            if (Dispatch.Tick(dt, onAvenue)) RaiseNotice();

            if (CaseLive)
                foreach (var person in people)
                    if (person != null) person.Tick(this, dt);

            UpdateGps(position);

            if (Ledger != null)
            {
                var controlled = Ledger.IsControlled && Dispatch.Phase is DispatchPhase.CaseActive or DispatchPhase.CaseControlled;
                Dispatch.SetControlled(controlled);
                if (controlled && !_controlledAnnounced)
                {
                    _controlledAnnounced = true;
                    gear?.Say($"La situación está controlada. Cerrá el caso por radio ({RadioKeyLabel}).");
                }
                else if (!controlled) _controlledAnnounced = false;
            }
        }

        private void ReadKeys()
        {
            if (_radioFoot == null) return;
            var context = LocalControls.Context;
            if (context != InputContext.OnFoot && context != InputContext.Vehicle) return;
            var radio = context == InputContext.OnFoot ? _radioFoot : _radioCar;
            var gps = context == InputContext.OnFoot ? _gpsFoot : _gpsCar;
            if (radio.WasPressedThisFrame()) PressRadio();
            if (gps.WasPressedThisFrame()) ToggleGps();
        }

        // ── GPS ──

        private void UpdateGps(Vector3 position)
        {
            if (Gps == null) return;
            var heading = VehicleSeat.Local != null && VehicleSeat.Local.IsOccupied ? VehicleSeat.Local.Vehicle.transform.forward : Agent.forward;
            Guidance = Gps.Update(position, heading);

            if (Gps.HasArrived && !_arrivedSpoken && Dispatch.Phase == DispatchPhase.CaseActive)
            {
                _arrivedSpoken = true;
                Speak(RadioScript.Arrived());
            }
        }

        public void ToggleGps()
        {
            if (Gps == null) return;
            Gps.SetEnabled(!Gps.Enabled);
            gear?.Say(Gps.Enabled ? (Gps.HasDestination ? "GPS encendido." : "GPS encendido. Todavía no hay un destino: aceptá un aviso por radio.") : "GPS apagado. Elegí tu propia ruta.");
        }

        // ── Radio y aviso ──

        private void RaiseNotice()
        {
            if (!CaseLive)
            {
                StartCase();
                GameClock.Current?.JumpForwardTo(RadioScript.FirstNoticeSeconds); // el guion dice «Son las 22:47»
            }
            Speak(RadioScript.Notice(GameClock.NowOrZero, reissued: Dispatch.NoticesIssued > 1));
            NoticeRaised?.Invoke();
            gear?.Say($"Aviso de la central. {RadioKeyLabel}: aceptarlo.");
        }

        /// <summary>La tecla de la radio: acepta el aviso, lo vuelve a pedir, pide novedades o cierra el caso.</summary>
        public RadioOutcome PressRadio()
        {
            var outcome = Dispatch.Press();
            switch (outcome)
            {
                case RadioOutcome.NoticeAccepted:
                    _caseStartedClock = GameClock.NowOrZero;
                    _arrivedSpoken = false;
                    if (Gps != null && entrance != null)
                    {
                        Gps.SetDestination(entrance.position, RadioScript.CaseName);
                        Gps.SetEnabled(true);
                    }
                    Speak(RadioScript.Accepted());
                    gear?.Say("Aviso aceptado. El GPS marca la ruta hasta La Esquina.");
                    break;
                case RadioOutcome.NoticeReissued:
                    Speak(RadioScript.Notice(GameClock.NowOrZero, reissued: true));
                    NoticeRaised?.Invoke();
                    break;
                case RadioOutcome.StatusGiven:
                    Speak(RadioScript.Status(Ledger?.WhatIsMissing() ?? string.Empty));
                    break;
                case RadioOutcome.CaseClosed:
                    CloseCase();
                    break;
                default:
                    Speak(RadioScript.NoNews());
                    break;
            }
            return outcome;
        }

        private void CloseCase()
        {
            Ledger.Close();
            var wounded = vitals != null && vitals.Health.LostTotal >= 25f;
            Report = Ledger.BuildReport(CaseElapsedSeconds, wounded);
            Speak(RadioScript.Closed(GameClock.NowOrZero, Report));
            SendBackToBase();
            CaseClosed?.Invoke(Report);
        }

        /// <summary>Con el caso cerrado, el GPS marca el regreso al garaje de la comisaría: ahí se estaciona, se devuelve la cámara y se cierra el turno.</summary>
        private void SendBackToBase()
        {
            if (Gps == null) return;
            Gps.ClearDestination();
            var roads = WaypointNetwork.Roads;
            if (roads == null || roads.IndexOf("Garaje") < 0) return;
            Gps.SetDestination(roads.Position("Garaje"), RadioScript.BaseName);
            Gps.SetEnabled(true);
            gear?.Say("Caso cerrado. El GPS marca el regreso a la comisaría: estacioná en el garaje.");
        }

        /// <summary>Pone en cola frases de la radio: se oyen una tras otra.</summary>
        public void Speak(IEnumerable<RadioLine> lines)
        {
            foreach (var line in lines) _queue.Enqueue(line);
        }

        private void PumpRadio()
        {
            if (_queue.Count == 0 || Time.unscaledTime < _nextLineAt) return;
            var line = _queue.Dequeue();
            _log.Add(line);
            RadioSpoke?.Invoke(line);
            SoundBank.PlayFlat(PatrolSoundKind.RadioBlip, 0.35f);
            _nextLineAt = Time.unscaledTime + (1.4f + line.Text.Length * 0.05f) * RadioPace;
        }

        /// <summary>Hay frases de la radio todavía sin decir.</summary>
        public bool RadioBusy => _queue.Count > 0;

        public void Say(string speaker, string text)
        {
            _subtitles.Add((speaker, text));
            if (_subtitles.Count > 40) _subtitles.RemoveAt(0);
            Subtitle?.Invoke(speaker, text);
        }

        // ── El caso ──

        private void StartCase()
        {
            CaseLive = true;
            if (population != null) population.SetActive(true);

            Ledger = new CaseLedger("La Esquina");
            foreach (var person in people)
            {
                if (person == null) continue;
                var discovered = person.Role == PersonRole.Suspect || person.Role == PersonRole.Manager;
                Ledger.Register(person.Id, person.DisplayName, person.Role, person.InitialState, discovered);
            }
            foreach (var item in evidence)
                if (item != null) Ledger.RegisterEvidence(item.Id, item.Label);
            foreach (var person in people)
                if (person != null) person.Apply(person.InitialState);
        }

        /// <summary>Solo para pruebas y para el recorrido automático: hace sonar el aviso ya mismo.</summary>
        public void ForceNotice()
        {
            if (Dispatch.Phase != DispatchPhase.Patrolling || Dispatch.NoticeIssued) return;
            Dispatch.Tick(DispatchState.AvenueDwellSeconds + 0.1f, true);
            RaiseNotice();
        }

        public Person Find(string personId)
        {
            foreach (var person in people)
                if (person != null && person.Id == personId) return person;
            return null;
        }

        public void SetState(Person person, PersonState state)
        {
            if (Ledger == null || person == null) return;
            var previous = Ledger.StateOf(person.Id);
            if (previous == state) return;
            Ledger.SetState(person.Id, state);
            person.Apply(state);

            switch (state)
            {
                case PersonState.Alert:
                    gear?.Say($"¡{person.DisplayName} te vio! Dale la voz de alto ({ChallengeKeyLabel}).");
                    break;
                case PersonState.Hostile when previous == PersonState.Alert:
                    Say(person.DisplayName, "¡No me van a agarrar!");
                    gear?.Say($"¡{person.DisplayName} abrió fuego! Cubrite o reducilo.");
                    break;
                case PersonState.Detained:
                    SoundBank.PlayAt(PatrolSoundKind.Cuffs, person.transform.position, 0.8f, 20f);
                    gear?.Say($"Esposaste a {person.DisplayName}.");
                    break;
                case PersonState.Safe:
                    gear?.Say($"{person.DisplayName} está a salvo.");
                    GoToSafeSpot(person);
                    break;
            }
        }

        private void GoToSafeSpot(Person person)
        {
            if (safePoint == null) return;
            var slot = _safeSlots++;
            var offset = new Vector3(-1.6f + slot % 3 * 1.5f, 0f, -0.4f - slot / 3 * 1.1f);
            person.GoTo(safePoint.position + offset);
        }

        private void LateUpdate() => CheckEscorts();

        private void CheckEscorts()
        {
            if (!CaseLive || Ledger == null || safePoint == null) return;
            foreach (var person in people)
            {
                if (person == null || person.Role == PersonRole.Suspect) continue;
                if (Ledger.StateOf(person.Id) != PersonState.Following) continue;
                if (WaypointGraph.Flat(person.transform.position, safePoint.position) <= 4.5f) SetState(person, PersonState.Safe);
            }
        }

        // ── Acciones del agente ──

        public void Talk(Person person)
        {
            if (Ledger == null) return;
            Ledger.Discover(person.Id);
            switch (person.Role)
            {
                case PersonRole.Manager:
                    gear?.ShowInfo("Roberto, el encargado",
                        "Entraron hace diez minutos: dos hombres con armas. Alcancé a salir y apreté la alarma silenciosa.\n\n" +
                        "Adentro quedó Lucía, la cajera. No sé si hay alguien más: a esta hora trabajan dos o tres personas.\n\n" +
                        "Las cajas están sobre la izquierda, la oficina y el depósito al fondo.");
                    Ledger.Discover(CaseIds.Cashier);
                    break;
                case PersonRole.Cashier:
                    var martinKnown = Ledger.HasClue("golpes") || Ledger.HasClue("planilla") || Ledger.StateOf(CaseIds.Martin) != PersonState.Trapped;
                    Say(person.DisplayName, martinKnown
                        ? "¡Gracias! Son dos, están armados. Menos mal que encontraron a Martín…"
                        : "¡Están armados, son dos! Falta Martín. Fue a buscar mercadería a la cámara de frío.");
                    Ledger.RecordClue("cajera", CaseIds.Martin);
                    SetState(person, PersonState.Calm);
                    gear?.Say($"{person.DisplayName} está tranquila. Podés sacarla a salvo.");
                    break;
            }
        }

        public void Escort(Person person)
        {
            if (Ledger == null) return;
            Say(person.DisplayName, "Voy con usted.");
            Say("Vos", "Quedate cerca mío: vamos a la vereda.");
            SetState(person, PersonState.Following);
        }

        public void AskToWait(Person person)
        {
            if (Ledger == null) return;
            Say("Vos", "Esperá acá, ya vuelvo.");
            SetState(person, PersonState.Calm);
        }

        public void Aid(Person person)
        {
            if (Ledger == null) return;
            var state = Ledger.StateOf(person.Id);
            Ledger.RecordAid(person.Id);
            SetState(person, person.Role == PersonRole.Suspect ? PersonState.Stabilized : PersonState.Calm);
            gear?.Say($"Asististe a {person.DisplayName}: ya está estable.");
            if (state == PersonState.Wounded) Say(person.DisplayName, "Me duele… pero estoy bien.");
        }

        public void Cuff(Person person)
        {
            if (Ledger == null) return;
            SetState(person, PersonState.Detained);
        }

        public void Collect(EvidenceItem item)
        {
            if (Ledger == null || item == null || item.Collected) return;
            Ledger.RecordEvidence(item.Id);
            item.MarkCollected();
            gear?.Say($"Recogiste: {item.Label.ToLowerInvariant()} (prueba).");
        }

        public void ReadStaffSheet()
        {
            if (Ledger == null) return;
            gear?.ShowInfo("Planilla de personal · turno noche",
                "Lucía · caja\nMartín · reposición (depósito y cámara de frío)\nRoberto · encargado\n\nÚltimo fichaje de Martín: 22:31. No marcó la salida.");
            Ledger.RecordClue("planilla", CaseIds.Martin);
            gear?.Say("En la planilla figura Martín en el depósito: no marcó la salida.");
        }

        public void OnKnocksHeard()
        {
            if (Ledger == null) return;
            Ledger.RecordClue("golpes", CaseIds.Martin);
            if (_knocksAnnounced) return;
            _knocksAnnounced = true;
            gear?.Say("Se oyen golpes metálicos desde el fondo del local.");
        }

        public void OnColdRoomOpened()
        {
            if (Ledger == null) return;
            var martin = Find(CaseIds.Martin);
            if (martin == null) return;
            Ledger.Discover(CaseIds.Martin);
            if (Ledger.StateOf(CaseIds.Martin) == PersonState.Trapped)
            {
                SetState(martin, PersonState.Calm);
                Say(martin.DisplayName, "¡Gracias! Me quedé encerrado, desde adentro no se abre.");
                gear?.Say("Abriste la cámara de frío: Martín estaba adentro. Sacalo a salvo.");
            }
        }

        // ── Voz de alto y fuerza ──

        /// <summary>
        /// Voz de alto (F) a los sospechosos que oyen: cada uno se rinde o se resiste según su carácter, cuántas veces se lo dijeron y lo que
        /// ve en la mano del agente. Devuelve a cuántos se les habló.
        /// </summary>
        public int Challenge(HeldItem held, Transform view)
        {
            if (!CaseLive || Ledger == null)
            {
                Say("Vos", "¡Policía! …");
                gear?.Say("No hay nadie a quien darle la voz de alto.");
                return 0;
            }

            var heard = new List<Person>();
            foreach (var person in people)
            {
                if (person == null || person.Role != PersonRole.Suspect) continue;
                var state = Ledger.StateOf(person.Id);
                if (state != PersonState.Unaware && state != PersonState.Alert && state != PersonState.Hostile) continue;
                if (CanHear(person, view)) heard.Add(person);
            }

            if (heard.Count == 0)
            {
                Say("Vos", "¡Policía! ¿Hay alguien?");
                gear?.Say("Nadie te escuchó: acercate o ponete a la vista.");
                return 0;
            }

            var attempts = 0;
            foreach (var person in heard) attempts = Math.Max(attempts, ++person.ChallengeAttempts);
            Say("Vos", attempts <= 1
                ? "¡Policía! ¡Tiren las armas y las manos donde las vea!"
                : attempts == 2 ? "¡No tienen salida! ¡Bajen las armas y salgan con las manos arriba!"
                : "¡Escúchenme: nadie tiene que salir lastimado! ¡Bajen el arma ahora!");

            foreach (var person in heard)
            {
                if (SuspectDecision.Surrenders(person.SurrenderBias, person.ChallengeAttempts, held))
                {
                    SetState(person, PersonState.Surrendered);
                    Say(person.DisplayName, "¡No tiren! ¡Me rindo, me rindo!");
                }
                else if (Ledger.StateOf(person.Id) != PersonState.Hostile)
                {
                    SetState(person, PersonState.Hostile);
                    Say(person.DisplayName, "¡Atrás! ¡No me voy a entregar!");
                }
            }
            return heard.Count;
        }

        private bool CanHear(Person person, Transform view)
        {
            var origin = view != null ? view.position : AgentChest;
            var distance = Vector3.Distance(origin, person.EyePosition);
            if (distance > 30f) return false;
            if (distance <= 6f) return true;
            var direction = (person.EyePosition - origin) / Mathf.Max(distance, 0.001f);
            return !person.Blocked(origin, direction, distance, Agent);
        }

        /// <summary>
        /// El agente usó la fuerza contra alguien. Primero se juzga (con el estado de ese momento) y después cambia el estado.
        /// Devuelve si estaba justificado.
        /// </summary>
        public bool ResolveShot(Person person, ForceKind kind)
        {
            if (Ledger == null || person == null) return false;
            var before = Ledger.StateOf(person.Id);
            var justified = Ledger.RecordForce(person.Id, kind);

            if (person.Role == PersonRole.Suspect)
            {
                if (kind == ForceKind.LessLethal)
                {
                    if (before != PersonState.Detained && before != PersonState.Stunned) SetState(person, PersonState.Stunned);
                }
                else if (before != PersonState.Wounded)
                {
                    SetState(person, PersonState.Wounded);
                }
            }
            else
            {
                SetState(person, PersonState.Injured);
            }

            gear?.Say(justified ? "Impacto justificado: era una amenaza." : "Uso injustificado de la fuerza: se descuenta en el informe.");
            return justified;
        }

        /// <summary>Un sospechoso hostil dispara: puede acertar al agente (menos daño con el chaleco).</summary>
        public void SuspectFires(Person shooter)
        {
            ShotsAtAgent++;
            shooter.MuzzleFlash();
            SoundBank.PlayAt(PatrolSoundKind.Shot, shooter.transform.position, 0.9f, 80f);
            var distance = Vector3.Distance(shooter.transform.position, AgentPosition);
            var chance = Mathf.Clamp(0.62f - distance * 0.02f, 0.15f, 0.55f);
            if (_random.NextDouble() >= chance) return;
            HitsOnAgent++;
            var real = vitals != null ? vitals.ReceiveHit(14f) : 0f;
            gear?.Say(real > 0f ? $"¡Te dieron! Salud: {Mathf.CeilToInt(vitals.Health.Health)}." : "¡Te dieron!");
        }

        /// <summary>Solo para pruebas: cambia la semilla del azar de los disparos.</summary>
        public void SeedRandom(int seed) => _random = new System.Random(seed);

        private void OnAgentDown()
        {
            gear?.Say("Agente caído.");
            AgentFell?.Invoke();
        }
    }
}
