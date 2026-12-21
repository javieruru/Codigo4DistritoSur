using Codigo4.Player;

namespace Codigo4.Patrol
{
    /// <summary>
    /// La terminal de la comisaría donde se revisan las grabaciones de la bodycam y de la dashcam y se cierra el turno.
    /// E abre su pantalla (la lista de lo que falta, la revisión y el cierre).
    /// </summary>
    public sealed class ShiftTerminal : Interactable
    {
        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            var shift = ShiftDirector.Current;
            if (shift == null) return InteractionPrompt.None;
            return new InteractionPrompt(shift.ShiftClosed ? "Terminal: el turno ya está cerrado" : "Terminal de grabaciones y cierre de turno", true);
        }

        public override void Interact(AgentGear agent) => ShiftDirector.Current?.RequestTerminal();
    }
}
