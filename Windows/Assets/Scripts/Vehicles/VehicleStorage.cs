using System;
using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Vehicles
{
    /// <summary>
    /// El baúl de un patrullero (la tapa sube) o las puertas traseras de una camioneta (se abren hacia los costados). E abre
    /// y cierra; al abrir se muestra lo que lleva el vehículo según su definición. Con el vehículo en movimiento no se abre.
    /// </summary>
    public sealed class VehicleStorage : Interactable
    {
        [Serializable]
        public struct Part
        {
            public Transform hinge;
            [Tooltip("Eje local de giro de la bisagra.")] public Vector3 axis;
            public float openDegrees;
        }

        [SerializeField] private VehicleController vehicle;
        [Tooltip("Cómo se llama en pantalla, con artículo: «el baúl» o «las puertas traseras».")]
        [SerializeField] private string label = "el baúl";
        [SerializeField] private Part[] parts = Array.Empty<Part>();
        [SerializeField] private float openSeconds = 0.6f;

        private Quaternion[] _closed;
        private float _amount; // 0 cerrado, 1 abierto

        public bool IsOpen { get; private set; }

        /// <summary>El agente lo abrió al menos una vez (para el recorrido del primer turno).</summary>
        public bool WasInspected { get; private set; }

        public float OpenAmount => _amount;
        public string Label => label;

        private void Awake()
        {
            _closed = new Quaternion[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                _closed[i] = parts[i].hinge != null ? parts[i].hinge.localRotation : Quaternion.identity;
        }

        private void Update()
        {
            var target = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(_amount, target)) return;
            _amount = Mathf.MoveTowards(_amount, target, Time.deltaTime / Mathf.Max(0.05f, openSeconds));
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].hinge == null) continue;
                parts[i].hinge.localRotation = _closed[i] * Quaternion.AngleAxis(parts[i].openDegrees * Smooth(_amount), parts[i].axis);
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private bool Moving => vehicle.Body != null && vehicle.Body.linearVelocity.magnitude > VehicleState.MaxExitSpeed;

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            if (Moving) return new InteractionPrompt($"Detené el vehículo para abrir {label}", false);
            return new InteractionPrompt(IsOpen ? $"Cerrar {label}" : $"Abrir {label}", true);
        }

        public override void Interact(AgentGear agent)
        {
            if (Moving) return;
            IsOpen = !IsOpen;
            if (IsOpen)
            {
                WasInspected = true;
                agent.ShowInfo($"{vehicle.Definition.displayName} · {label.Replace("el ", string.Empty).Replace("las ", string.Empty)}", vehicle.Definition.TrunkText);
            }
            else
            {
                agent.ClearInfo();
            }
        }
    }
}
