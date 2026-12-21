using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

namespace Codigo4.Input
{
    /// <summary>Textos en español para mostrar los controles en pantalla, tomados de las teclas efectivas (incluye las reasignadas).</summary>
    public static class ControlLabels
    {
        private static readonly Dictionary<string, string> ActionNames = new()
        {
            [ControlNames.OnFoot.Move] = "Caminar",
            [ControlNames.OnFoot.Look] = "Mirar",
            [ControlNames.OnFoot.Interact] = "Interactuar",
            [ControlNames.OnFoot.ToggleView] = "Cambiar de vista",
            [ControlNames.OnFoot.ToggleBodycam] = "Bodycam",
            [ControlNames.OnFoot.Map] = "Mapa",
            [ControlNames.OnFoot.Radio] = "Radio y avisos",
            [ControlNames.OnFoot.Objectives] = "Objetivos",
            [ControlNames.OnFoot.OrderWheel] = "Órdenes",
            [ControlNames.OnFoot.Challenge] = "Voz de alto",
            [ControlNames.OnFoot.Gps] = "GPS",
            [ControlNames.OnFoot.Fire] = "Usar lo que llevás en la mano",
            [ControlNames.OnFoot.Reload] = "Recargar",
            [ControlNames.OnFoot.EquipLessLethal] = "Herramienta menos letal",
            [ControlNames.OnFoot.EquipFirearm] = "Arma de fuego",
            [ControlNames.OnFoot.Pause] = "Pausa",
            [ControlNames.Vehicle.EngineToggle] = "Motor",
            [ControlNames.Vehicle.Handbrake] = "Freno de mano",
            [ControlNames.Vehicle.Lights] = "Balizas",
            [ControlNames.Vehicle.Siren] = "Sirena",
            [ControlNames.Vehicle.Horn] = "Bocina",
            [ControlNames.Vehicle.ToggleDashcam] = "Dashcam",
        };

        private static readonly Dictionary<string, string> KeyNames = new()
        {
            ["Space"] = "Espacio",
            ["Escape"] = "Esc",
            ["Left Button"] = "Clic izquierdo",
            ["Right Button"] = "Clic derecho",
        };

        public static string ActionName(string action) => ActionNames.TryGetValue(action, out var name) ? name : action;

        /// <summary>Igual, pero sabiendo en qué mapa está: «Move» es caminar a pie y conducir en el vehículo.</summary>
        public static string ActionName(string map, string action) =>
            map == ControlNames.Maps.Vehicle && action == ControlNames.Vehicle.Move ? "Conducir"
            : map == ControlNames.Maps.Vehicle && action == ControlNames.Vehicle.Interact ? "Bajar del vehículo"
            : ActionName(action);

        /// <summary>Tecla(s) de una acción: «E», «Espacio», «W A S D» para el movimiento, «Mouse» para mirar.</summary>
        public static string Keys(InputAction action)
        {
            var bindings = action.bindings;

            if (bindings.Any(b => b.isComposite))
            {
                // Orden fijo arriba, izquierda, abajo, derecha: W A S D.
                var parts = bindings.Where(b => b.isPartOfComposite).ToDictionary(b => b.name.ToLowerInvariant(), b => Key(b.effectivePath));
                return string.Join(" ", new[] { "up", "left", "down", "right" }.Where(parts.ContainsKey).Select(n => parts[n]));
            }

            var first = bindings.FirstOrDefault(b => !string.IsNullOrEmpty(b.effectivePath));
            if (string.IsNullOrEmpty(first.effectivePath)) return "—";
            return first.effectivePath.StartsWith("<Mouse>/delta") ? "Mouse" : Key(first.effectivePath);
        }

        private static string Key(string path)
        {
            var text = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return KeyNames.TryGetValue(text, out var spanish) ? spanish : text;
        }
    }
}
