using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Vehicles
{
    /// <summary>La puerta del conductor: E sube al agente al asiento. Va en una zona al costado del vehículo, a la altura de la puerta.</summary>
    public sealed class VehicleDoor : Interactable
    {
        [SerializeField] private VehicleSeat seat;

        public VehicleSeat Seat => seat;

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            var definition = seat.Vehicle.Definition;
            return seat.IsOccupied
                ? new InteractionPrompt($"Alguien ya va al volante de {definition.WithArticle}", false)
                : new InteractionPrompt($"Subir {definition.ToPhrase} (puerta del conductor)", true);
        }

        public override void Interact(AgentGear agent) => seat.TryBoard(agent.GetComponent<PlayerController>());
    }
}
