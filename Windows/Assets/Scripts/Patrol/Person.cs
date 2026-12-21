using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Codigo4.Patrol
{
    /// <summary>
    /// Una persona del caso (civil o sospechoso), con su cuerpo provisorio de bloques. Se mueve por los puntos de paso de adentro del local,
    /// cambia de pose según su estado y es lo que el agente mira para hablar, esposar, asistir o sacar a salvo con E.
    /// El estado verdadero está en el <see cref="CaseLedger"/> del <see cref="CaseDirector"/>; acá solo se muestra y se mueve.
    /// </summary>
    public sealed class Person : Interactable
    {
        public const float WalkSpeed = 1.9f;
        public const float RunSpeed = 3.6f;
        public const float FollowDistance = 1.7f;

        /// <summary>Segundos que un sospechoso apuntando espera antes de disparar si no le dan la voz de alto.</summary>
        public const float AlertFuse = 4.5f;

        public const float FireInterval = 1.7f;
        public const float StunSeconds = 14f;
        public const float SightRange = 14f;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        [SerializeField] private string id = "persona";
        [SerializeField] private string displayName = "Persona";
        [SerializeField] private PersonRole role;
        [SerializeField] private bool feminine;
        [SerializeField, Range(0f, 1f)] private float surrenderBias = 0.5f;
        [SerializeField] private PersonState initialState = PersonState.Calm;
        [SerializeField] private Transform visual;
        [SerializeField] private Transform armLeft;
        [SerializeField] private Transform armRight;
        [SerializeField] private GameObject weaponVisual;
        [SerializeField] private EvidenceItem weaponEvidence;
        [SerializeField] private Transform eye;
        [SerializeField] private Transform nameTag;
        [SerializeField] private Text nameTagText;
        [SerializeField] private CapsuleCollider body;

        private readonly List<Vector3> _path = new();
        private readonly List<int> _nodes = new();
        private float _groundY;
        private bool _run;
        private float _seenFor, _alertFor, _fireIn = 1.2f, _repath, _stunnedUntil;
        private Vector3? _faceTarget;
        private Vector3 _home;

        public string Id => id;
        public string DisplayName => displayName;
        public PersonRole Role => role;
        public float SurrenderBias => surrenderBias;
        public PersonState InitialState => initialState;
        public EvidenceItem WeaponEvidence => weaponEvidence;
        public Vector3 EyePosition => eye != null ? eye.position : transform.position + Vector3.up * 1.6f;
        public Vector3 ChestPosition => transform.position + Vector3.up * 1.2f;

        /// <summary>El estado que muestra ahora (lo fija el director).</summary>
        public PersonState State { get; private set; }

        /// <summary>Cuántas veces le dieron la voz de alto (cada insistencia lo acerca a rendirse).</summary>
        public int ChallengeAttempts { get; set; }

        public bool HasWeapon { get; private set; } = true;
        public bool IsMoving => _path.Count > 0;
        public int ShotsFired { get; private set; }
        public float StunnedSecondsLeft => State == PersonState.Stunned ? Mathf.Max(0f, _stunnedUntil - Time.time) : 0f;

        private void Awake()
        {
            _groundY = transform.position.y;
            _home = transform.position;
            State = initialState;
            if (weaponVisual != null) weaponVisual.SetActive(role == PersonRole.Suspect);
            HasWeapon = role == PersonRole.Suspect;
        }

        // ── Estado visible ──

        /// <summary>El director cambió el estado de esta persona: se actualiza la pose, el movimiento y la etiqueta.</summary>
        public void Apply(PersonState state)
        {
            State = state;
            if (state == PersonState.Stunned) _stunnedUntil = Time.time + StunSeconds;
            if (state == PersonState.Alert) _alertFor = 0f;
            if (state == PersonState.Hostile) _fireIn = 1.2f;
            if (state != PersonState.Following && state != PersonState.Safe) StopMoving();
            if (state == PersonState.Surrendered || state == PersonState.Stunned || state == PersonState.Wounded) DropWeapon();
            ApplyPose();
            RefreshTag();
        }

        public void DropWeapon()
        {
            if (!HasWeapon) return;
            HasWeapon = false;
            if (weaponVisual != null) weaponVisual.SetActive(false);
            if (weaponEvidence != null) weaponEvidence.Drop(transform.position + transform.forward * 0.5f);
        }

        private void ApplyPose()
        {
            var lying = State is PersonState.Stunned or PersonState.Wounded or PersonState.Stabilized or PersonState.Injured;
            var kneeling = State is PersonState.Surrendered or PersonState.Detained;
            var crouching = State == PersonState.Hidden;
            var aiming = role == PersonRole.Suspect && HasWeapon && (State is PersonState.Unaware or PersonState.Alert or PersonState.Hostile);

            if (visual != null)
            {
                visual.localPosition = lying ? new Vector3(0f, 0.22f, 0f) : kneeling ? new Vector3(0f, -0.32f, 0f) : crouching ? new Vector3(0f, -0.4f, 0f) : Vector3.zero;
                visual.localRotation = lying ? Quaternion.Euler(82f, 0f, 0f) : Quaternion.identity;
                visual.localScale = kneeling ? new Vector3(1f, 0.78f, 1f) : crouching ? new Vector3(1f, 0.62f, 1f) : Vector3.one;
            }
            if (armLeft != null && armRight != null)
            {
                if (kneeling && State == PersonState.Surrendered)
                {
                    armLeft.localRotation = Quaternion.Euler(0f, 0f, -165f);
                    armRight.localRotation = Quaternion.Euler(0f, 0f, 165f);
                }
                else if (State == PersonState.Detained)
                {
                    armLeft.localRotation = Quaternion.Euler(-35f, 0f, 8f);
                    armRight.localRotation = Quaternion.Euler(-35f, 0f, -8f);
                }
                else if (aiming)
                {
                    armLeft.localRotation = Quaternion.Euler(-70f, 0f, 14f);
                    armRight.localRotation = Quaternion.Euler(-88f, 0f, 0f);
                }
                else if (State == PersonState.Trapped)
                {
                    armLeft.localRotation = Quaternion.identity;
                    armRight.localRotation = Quaternion.Euler(-100f, 0f, 0f);
                }
                else
                {
                    armLeft.localRotation = Quaternion.identity;
                    armRight.localRotation = Quaternion.identity;
                }
            }
            if (body != null)
            {
                body.height = lying ? 0.7f : 1.8f;
                body.center = new Vector3(0f, lying ? 0.35f : 0.9f, 0f);
            }
        }

        private void RefreshTag()
        {
            if (nameTagText == null) return;
            nameTagText.text = $"{displayName} · {StateLabel(State, feminine)}";
        }

        public static string StateLabel(PersonState state, bool feminine)
        {
            string Gender(string f, string m) => feminine ? f : m;
            switch (state)
            {
                case PersonState.Hidden: return Gender("escondida", "escondido");
                case PersonState.Trapped: return Gender("encerrada", "encerrado");
                case PersonState.Calm: return Gender("tranquila", "tranquilo");
                case PersonState.Following: return "te sigue";
                case PersonState.Safe: return "a salvo";
                case PersonState.Injured: return Gender("herida", "herido");
                case PersonState.Unaware: return "armado";
                case PersonState.Alert: return "te vio";
                case PersonState.Hostile: return "hostil";
                case PersonState.Surrendered: return "rendido";
                case PersonState.Stunned: return "reducido";
                case PersonState.Wounded: return "herido";
                case PersonState.Stabilized: return "asistido";
                case PersonState.Detained: return "detenido";
                default: return string.Empty;
            }
        }

        // ── Repetición de grabaciones ──

        /// <summary>Cómo estaba la persona antes de que la revisión de grabaciones la use de títere (para devolverla igual).</summary>
        public readonly struct ReplaySnapshot
        {
            public ReplaySnapshot(Vector3 position, Quaternion rotation, PersonState state, bool hasWeapon, bool active, bool tagActive)
            {
                Position = position;
                Rotation = rotation;
                State = state;
                HasWeapon = hasWeapon;
                Active = active;
                TagActive = tagActive;
            }

            public Vector3 Position { get; }
            public Quaternion Rotation { get; }
            public PersonState State { get; }
            public bool HasWeapon { get; }
            public bool Active { get; }
            public bool TagActive { get; }
        }

        public ReplaySnapshot CaptureForReplay() =>
            new(transform.position, transform.rotation, State, HasWeapon, gameObject.activeSelf, nameTag != null && nameTag.gameObject.activeSelf);

        /// <summary>
        /// Pone a la persona como estaba en la grabación: lugar, estado visible (pose) y si tenía el arma. No toca el caso ni el libro:
        /// es solo lo que se ve. La etiqueta con el nombre se oculta (una cámara real no la muestra).
        /// </summary>
        public void ShowReplay(Vector3 position, Quaternion rotation, PersonState state, bool hasWeapon)
        {
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(position, rotation);
            State = state;
            HasWeapon = hasWeapon;
            if (weaponVisual != null) weaponVisual.SetActive(hasWeapon);
            ApplyPose();
            if (nameTag != null) nameTag.gameObject.SetActive(false);
        }

        public void HideForReplay() => gameObject.SetActive(false);

        public void RestoreAfterReplay(in ReplaySnapshot snapshot)
        {
            gameObject.SetActive(snapshot.Active);
            transform.SetPositionAndRotation(snapshot.Position, snapshot.Rotation);
            State = snapshot.State;
            HasWeapon = snapshot.HasWeapon;
            if (weaponVisual != null) weaponVisual.SetActive(snapshot.HasWeapon);
            ApplyPose();
            if (nameTag != null) nameTag.gameObject.SetActive(snapshot.TagActive);
        }

        // ── Interacción con E ──

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            var director = CaseDirector.Current;
            if (director == null || !director.CaseLive) return InteractionPrompt.None;

            switch (State)
            {
                case PersonState.Hidden: return new InteractionPrompt($"Hablar con {displayName}", true);
                case PersonState.Calm: return new InteractionPrompt($"Sacar a salvo a {displayName}", true);
                case PersonState.Following: return new InteractionPrompt($"Pedirle a {displayName} que espere acá", true);
                case PersonState.Safe: return role == PersonRole.Manager ? new InteractionPrompt($"Hablar con {displayName}", true) : new InteractionPrompt($"{displayName} está a salvo", false);
                case PersonState.Injured:
                case PersonState.Wounded: return new InteractionPrompt($"Prestar asistencia a {displayName}", true);
                case PersonState.Surrendered:
                case PersonState.Stunned:
                case PersonState.Stabilized: return new InteractionPrompt($"Esposar a {displayName}", true);
                case PersonState.Detained: return new InteractionPrompt($"{displayName} está esposado", false);
                case PersonState.Unaware:
                case PersonState.Alert:
                case PersonState.Hostile: return new InteractionPrompt($"Dale la voz de alto ({director.ChallengeKeyLabel})", false);
                default: return InteractionPrompt.None;
            }
        }

        public override void Interact(AgentGear agent)
        {
            var director = CaseDirector.Current;
            if (director == null) return;
            switch (State)
            {
                case PersonState.Hidden: director.Talk(this); break;
                case PersonState.Safe when role == PersonRole.Manager: director.Talk(this); break;
                case PersonState.Calm: director.Escort(this); break;
                case PersonState.Following: director.AskToWait(this); break;
                case PersonState.Injured:
                case PersonState.Wounded: director.Aid(this); break;
                case PersonState.Surrendered:
                case PersonState.Stunned:
                case PersonState.Stabilized: director.Cuff(this); break;
            }
        }

        // ── Comportamiento (lo llama el director cada cuadro) ──

        public void Tick(CaseDirector director, float dt)
        {
            if (director == null || dt <= 0f) return;

            switch (State)
            {
                case PersonState.Unaware:
                    if (CanSeeAgent(director, SightRange))
                    {
                        _seenFor += dt;
                        if (_seenFor >= 0.4f) director.SetState(this, PersonState.Alert);
                    }
                    else
                    {
                        _seenFor = 0f;
                    }
                    break;

                case PersonState.Alert:
                    FaceAgent(director, dt);
                    _alertFor += dt;
                    if (_alertFor >= AlertFuse) director.SetState(this, PersonState.Hostile);
                    break;

                case PersonState.Hostile:
                    FaceAgent(director, dt);
                    _fireIn -= dt;
                    if (_fireIn <= 0f)
                    {
                        _fireIn = FireInterval;
                        if (CanSeeAgent(director, 35f))
                        {
                            ShotsFired++;
                            director.SuspectFires(this);
                        }
                    }
                    break;

                case PersonState.Stunned:
                    if (Time.time >= _stunnedUntil) director.SetState(this, PersonState.Surrendered);
                    break;

                case PersonState.Following:
                    Follow(director, dt);
                    break;
            }

            MoveStep(dt);
            if (nameTag != null) Billboard();
        }

        public bool CanSeeAgent(CaseDirector director, float range)
        {
            if (director.AgentDown) return false;
            var target = director.AgentChest;
            var from = EyePosition;
            var to = target - from;
            var distance = to.magnitude;
            if (distance > range) return false;
            return !Blocked(from, to / Mathf.Max(distance, 0.001f), distance, director.Agent);
        }

        /// <summary>Hay algo en el medio (una pared, una góndola) entre dos puntos. Lo que sea del propio agente o de esta persona no cuenta.</summary>
        public bool Blocked(Vector3 from, Vector3 direction, float distance, Transform ignoreRoot)
        {
            var count = Physics.RaycastNonAlloc(new Ray(from, direction), Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var blocked = false;
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot)) continue;
                if (hit.collider.GetComponentInParent<Person>() != null) continue; // las personas no tapan la vista
                if (hit.distance < best)
                {
                    best = hit.distance;
                    blocked = true;
                }
            }
            return blocked;
        }

        private void FaceAgent(CaseDirector director, float dt)
        {
            var to = director.Agent.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * dt);
        }

        // ── Movimiento ──

        /// <summary>Camina hasta un punto por los pasillos del local (o en línea recta si no hay red).</summary>
        public void GoTo(Vector3 destination, bool run = false)
        {
            _path.Clear();
            _run = run;
            var network = WaypointNetwork.StoreInterior;
            if (network != null)
            {
                var graph = network.Graph;
                var a = graph.Nearest(transform.position);
                var b = graph.Nearest(destination);
                if (a >= 0 && b >= 0 && graph.TryFindPath(a, b, _nodes))
                    foreach (var node in _nodes) _path.Add(graph.Position(node));

                // Si ya pasó el primer punto camino al segundo, no vuelve atrás.
                while (_path.Count >= 2 && WaypointGraph.Flat(transform.position, _path[1]) < WaypointGraph.Flat(_path[0], _path[1])) _path.RemoveAt(0);
            }
            destination.y = _groundY;
            _path.Add(destination);
        }

        public void StopMoving() => _path.Clear();

        private void Follow(CaseDirector director, float dt)
        {
            _repath -= dt;
            var agent = director.Agent.position;
            var distance = WaypointGraph.Flat(transform.position, agent);
            if (distance <= FollowDistance + 0.3f)
            {
                StopMoving();
                var to = agent - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 240f * dt);
                return;
            }
            if (_repath > 0f && _path.Count > 0) return;
            _repath = 0.45f;
            GoTo(agent, run: distance > 7f);
        }

        private void MoveStep(float dt)
        {
            if (_path.Count == 0) return;
            var target = _path[0];
            var here = transform.position;
            var to = target - here;
            to.y = 0f;
            var distance = to.magnitude;
            if (distance < 0.25f)
            {
                _path.RemoveAt(0);
                return;
            }
            var step = Mathf.Min(distance, (_run ? RunSpeed : WalkSpeed) * dt);
            var direction = to / distance;
            transform.position = new Vector3(here.x + direction.x * step, _groundY, here.z + direction.z * step);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 420f * dt);
        }

        private void Billboard()
        {
            var camera = Camera.main;
            if (camera == null) return;
            var distance = Vector3.Distance(camera.transform.position, transform.position);
            var show = distance < 13f && State != PersonState.Hidden;
            if (nameTag.gameObject.activeSelf != show) nameTag.gameObject.SetActive(show);
            if (!show) return;
            var away = nameTag.position - camera.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) nameTag.rotation = Quaternion.LookRotation(away);
        }

        /// <summary>Destello del disparo en la mano (luz breve).</summary>
        public void MuzzleFlash()
        {
            var flash = new GameObject("Fogonazo");
            flash.transform.position = (weaponVisual != null ? weaponVisual.transform.position : transform.position + Vector3.up * 1.3f);
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.4f);
            light.intensity = 6f;
            light.range = 7f;
            Destroy(flash, 0.07f);
        }
    }
}
