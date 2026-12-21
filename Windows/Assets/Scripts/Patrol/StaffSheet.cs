using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>La planilla de personal sobre el escritorio de la oficina: una de las tres pistas sobre la persona que falta.</summary>
    public sealed class StaffSheet : Interactable
    {
        public bool WasRead { get; private set; }

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            var director = CaseDirector.Current;
            return director != null && director.CaseLive ? new InteractionPrompt("Leer la planilla de personal", true) : InteractionPrompt.None;
        }

        public override void Interact(AgentGear agent)
        {
            WasRead = true;
            CaseDirector.Current?.ReadStaffSheet();
        }
    }
}
