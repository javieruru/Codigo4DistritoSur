using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Codigo4.Input
{
    /// <summary>Detecta teclas repetidas dentro de un mismo mapa (dos acciones del mismo contexto no deben compartir tecla).</summary>
    public static class RebindConflicts
    {
        public readonly struct Conflict
        {
            public Conflict(InputAction action, int bindingIndex) { Action = action; BindingIndex = bindingIndex; }
            public InputAction Action { get; }
            public int BindingIndex { get; }
        }

        /// <summary>Otras teclas del mismo mapa que hoy usan la misma ruta efectiva que la indicada.</summary>
        public static List<Conflict> Find(InputAction action, int bindingIndex)
        {
            var result = new List<Conflict>();
            var path = action.bindings[bindingIndex].effectivePath;
            if (string.IsNullOrEmpty(path)) return result;

            foreach (var other in action.actionMap.actions)
            {
                var bindings = other.bindings;
                for (var i = 0; i < bindings.Count; i++)
                {
                    if (other == action && i == bindingIndex) continue;
                    if (bindings[i].isComposite) continue; // el contenedor del compuesto no es una tecla
                    if (string.Equals(bindings[i].effectivePath, path, StringComparison.OrdinalIgnoreCase))
                        result.Add(new Conflict(other, i));
                }
            }
            return result;
        }
    }
}
