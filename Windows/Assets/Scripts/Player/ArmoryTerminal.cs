using System.Collections.Generic;
using Codigo4.Core;
using UnityEngine;

namespace Codigo4.Player
{
    /// <summary>
    /// La terminal de la armería. E abre la pantalla donde el agente elige su herramienta menos letal y su arma de fuego.
    /// Las opciones son datos (ScriptableObject): agregar un ítem no toca el código.
    /// </summary>
    public sealed class ArmoryTerminal : Interactable
    {
        [SerializeField] private EquipmentItemDefinition[] options = System.Array.Empty<EquipmentItemDefinition>();

        public IReadOnlyList<EquipmentItemDefinition> Options => options;

        public override InteractionPrompt GetPrompt(AgentGear agent) =>
            new(agent.Loadout == null ? "Retirar el equipo reglamentario" : "Cambiar el equipo retirado", true);

        public override void Interact(AgentGear agent) => agent.RequestLoadout(options);
    }
}
