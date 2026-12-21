using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Player
{
    /// <summary>
    /// La base de carga de bodycams del vestuario. E retira una (y se engancha en el chaleco, que hay que llevar puesto)
    /// o, con una puesta, la devuelve. Cada ranura ocupada muestra una cámara cargando.
    /// </summary>
    public sealed class BodycamDock : Interactable
    {
        [SerializeField] private GameObject[] slotDevices = System.Array.Empty<GameObject>();

        public ChargingDock Dock { get; private set; }

        private void Awake()
        {
            Dock = new ChargingDock(slotDevices.Length);
            RefreshSlots();
        }

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            if (agent.Equipment.BodycamWorn) return new InteractionPrompt("Devolver la bodycam a la base", Dock.Available < Dock.Slots);
            if (Dock.Available == 0) return new InteractionPrompt("Base de carga: no quedan bodycams", false);
            return new InteractionPrompt("Retirar una bodycam", true);
        }

        public override void Interact(AgentGear agent)
        {
            if (agent.Equipment.BodycamWorn) agent.ReturnBodycam(Dock);
            else agent.HookBodycam(Dock);
            RefreshSlots();
        }

        private void RefreshSlots()
        {
            for (var i = 0; i < slotDevices.Length; i++)
                if (slotDevices[i] != null) slotDevices[i].SetActive(i < Dock.Available);
        }
    }
}
