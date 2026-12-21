using System;
using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>
    /// La salud del agente en la escena: recibe los disparos de los sospechosos, lo frena el chaleco si lo lleva puesto
    /// y avisa cuando cae. Los números están en <see cref="HealthModel"/>.
    /// </summary>
    [RequireComponent(typeof(AgentGear))]
    public sealed class PlayerVitals : MonoBehaviour
    {
        private AgentGear _gear;

        public HealthModel Health { get; } = new();
        public bool IsDown => Health.IsDown;

        /// <summary>Recibió un impacto: daño real y si quedó caído.</summary>
        public event Action<float, bool> Hurt;

        /// <summary>Cayó: no puede seguir.</summary>
        public event Action Down;

        private void Awake() => _gear = GetComponent<AgentGear>();

        /// <summary>Un impacto. Devuelve el daño real que recibió (con el chaleco, menos).</summary>
        public float ReceiveHit(float damage)
        {
            if (Health.IsDown) return 0f;
            var vest = _gear != null && _gear.Equipment.VestWorn;
            var real = Health.Hit(damage, vest);
            Hurt?.Invoke(real, Health.IsDown);
            if (Health.IsDown) Down?.Invoke();
            return real;
        }
    }
}
