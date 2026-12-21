using UnityEngine;

namespace Codigo4.Player
{
    /// <summary>
    /// El casillero del agente. E abre la puerta; con la puerta abierta, E toma el chaleco (una sola vez);
    /// después, E cierra. La puerta gira sobre su bisagra.
    /// </summary>
    public sealed class LockerInteractable : Interactable
    {
        [SerializeField] private Transform door;
        [SerializeField] private GameObject vestInside;
        [SerializeField] private float openAngle = 105f;
        [SerializeField] private float openSeconds = 0.45f;

        private float _angle;

        public bool IsOpen { get; private set; }
        public bool VestAvailable { get; private set; } = true;
        public float DoorAngle => _angle;
        public float OpenAngle => openAngle;

        private void Update()
        {
            if (door == null) return;
            var target = IsOpen ? openAngle : 0f;
            _angle = Mathf.MoveTowards(_angle, target, openAngle / Mathf.Max(0.05f, openSeconds) * Time.deltaTime);
            door.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            if (!IsOpen) return new InteractionPrompt("Abrir casillero", true);
            if (VestAvailable && !agent.Equipment.VestWorn) return new InteractionPrompt("Tomar el chaleco", true);
            return new InteractionPrompt("Cerrar casillero", true);
        }

        public override void Interact(AgentGear agent)
        {
            if (!IsOpen)
            {
                IsOpen = true;
            }
            else if (VestAvailable && !agent.Equipment.VestWorn)
            {
                agent.PutOnVest();
                VestAvailable = false;
                if (vestInside != null) vestInside.SetActive(false);
            }
            else
            {
                IsOpen = false;
            }
        }
    }
}
