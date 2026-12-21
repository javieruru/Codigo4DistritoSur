using UnityEngine;

namespace Codigo4.Core
{
    /// <summary>
    /// Definición de un ítem del equipo, que se configura como dato (ScriptableObject) y nunca cambia durante la partida.
    /// Lo que el agente retira y cuánta munición le queda es estado de la partida: ver <see cref="Loadout"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Código 4/Equipo/Ítem", fileName = "Item")]
    public sealed class EquipmentItemDefinition : ScriptableObject
    {
        public string id = "item";
        public string displayName = "Ítem";
        [TextArea] public string description = string.Empty;
        public LoadoutSlot slot;

        [Tooltip("Es la opción «no llevar nada» de su ranura.")]
        public bool isNone;

        [Tooltip("Cargadores completos que se entregan (sin contar el que ya está en el arma).")]
        public int magazines;
        public int roundsPerMagazine;

        [Tooltip("Usos o cartuchos del ítem (electrochoque, gas pimienta).")]
        public int charges;

        /// <summary>Línea corta para listas: nombre y lo que trae.</summary>
        public string Summary
        {
            get
            {
                if (isNone) return displayName;
                if (roundsPerMagazine > 0) return $"{displayName} ({roundsPerMagazine} balas + {magazines} cargadores de repuesto)";
                if (charges > 0) return $"{displayName} ({charges} {(charges == 1 ? "uso" : "usos")})";
                return displayName;
            }
        }
    }
}
