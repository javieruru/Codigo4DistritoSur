using Codigo4.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Player
{
    /// <summary>
    /// Busca con la mirada el objeto con el que se puede interactuar (la acción de la tecla E) y lo activa.
    /// El rayo sale de la cabeza hacia donde mira el agente, también en tercera persona. Una pared en medio lo tapa.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(AgentGear))]
    public sealed class InteractionSensor : MonoBehaviour
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        [SerializeField] private Transform origin;
        [SerializeField] private float range = 2.4f;
        [SerializeField] private float radius = 0.08f;

        private PlayerController _player;
        private AgentGear _gear;
        private InputAction _interact;
        private bool _armed;
        private float _suppressUntil;

        public Interactable Current { get; private set; }
        public InteractionPrompt Prompt { get; private set; }
        public float Range => range;

        /// <summary>Ignora la tecla de interactuar durante unos segundos (por ejemplo, justo después de bajar de un vehículo con esa misma tecla).</summary>
        public void Suppress(float seconds) => _suppressUntil = Mathf.Max(_suppressUntil, Time.unscaledTime + seconds);

        /// <summary>Etiqueta de la tecla de interactuar según los controles actuales (por ejemplo «E»).</summary>
        public string KeyLabel => _interact != null ? ControlLabels.Keys(_interact) : "E";

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _gear = GetComponent<AgentGear>();
            if (origin == null) origin = _player.Head;
        }

        private void OnEnable()
        {
            _interact = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.Interact, true);
        }

        private void Update()
        {
            if (!_player.IsLocal || LocalControls.Context != InputContext.OnFoot)
            {
                SetCurrent(null);
                _armed = false;
                return;
            }

            Scan();

            // Al volver a pie (por ejemplo, al bajar de un vehículo con E) la tecla sigue apretada unos cuadros: no debe
            // contar como una acción nueva sobre lo que se está mirando.
            if (!_armed)
            {
                _armed = !_interact.IsPressed();
                return;
            }
            if (Time.unscaledTime < _suppressUntil) return;
            if (_interact.WasPressedThisFrame()) TryInteract();
        }

        /// <summary>Recalcula qué objeto hay a la vista.</summary>
        public void Scan()
        {
            Interactable found = null;
            if (origin != null)
            {
                var ray = new Ray(origin.position, origin.forward);
                var count = Physics.SphereCastNonAlloc(ray, radius, Hits, range, ~0, QueryTriggerInteraction.Ignore);
                var best = float.MaxValue;
                for (var i = 0; i < count; i++)
                {
                    var hit = Hits[i];
                    if (hit.collider.transform.IsChildOf(transform)) continue; // el propio cuerpo no cuenta
                    if (hit.distance >= best) continue;
                    best = hit.distance;
                    found = hit.collider.GetComponentInParent<Interactable>(); // lo más cercano manda: si es una pared, tapa lo de atrás
                }
            }
            SetCurrent(found);
        }

        /// <summary>Hace la acción disponible. Es lo mismo que apretar E. Devuelve true si había algo para hacer.</summary>
        public bool TryInteract()
        {
            if (Current == null) return false;
            var prompt = Current.GetPrompt(_gear);
            if (!prompt.Available) return false;
            Current.Interact(_gear);
            SetCurrent(Current); // el texto cambia con la acción (abrir → cerrar)
            return true;
        }

        private void SetCurrent(Interactable target)
        {
            Current = target;
            Prompt = target != null ? target.GetPrompt(_gear) : InteractionPrompt.None;
        }
    }
}
