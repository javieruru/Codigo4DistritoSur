using System;
using UnityEngine.InputSystem;

namespace Codigo4.Input
{
    /// <summary>
    /// Reasignación interactiva de una tecla («pulsá la nueva tecla»). Esc cancela. Al terminar guarda en disco.
    /// La pantalla de Configuración la usará; todavía no hay pantalla ni prueba automática de esta clase
    /// (la captura de una tecla real necesita una sesión interactiva).
    /// </summary>
    public static class InteractiveRebinder
    {
        public static InputActionRebindingExtensions.RebindingOperation Start(
            InputActionAsset asset, InputAction action, int bindingIndex, string savePath, Action<bool> onFinished)
        {
            var wasEnabled = action.enabled;
            action.Disable(); // no se puede reasignar una acción habilitada

            return action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op =>
                {
                    op.Dispose();
                    if (wasEnabled) action.Enable();
                    ControlsStore.Save(asset, savePath);
                    onFinished?.Invoke(true);
                })
                .OnCancel(op =>
                {
                    op.Dispose();
                    if (wasEnabled) action.Enable();
                    onFinished?.Invoke(false);
                })
                .Start();
        }
    }
}
