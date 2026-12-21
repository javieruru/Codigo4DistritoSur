using System;
using UnityEngine;

namespace Codigo4.Core
{
    public enum LoadoutSlot
    {
        /// <summary>Herramienta menos letal: electrochoque, gas pimienta o bastón.</summary>
        LessLethal,

        /// <summary>Arma de fuego reglamentaria (o ninguna).</summary>
        Firearm,
    }

    /// <summary>Lo que el agente retiró de la armería. Estado de la partida: no modifica las definiciones.</summary>
    public sealed class Loadout
    {
        public Loadout(EquipmentItemDefinition lessLethal, EquipmentItemDefinition firearm)
        {
            if (lessLethal == null || lessLethal.slot != LoadoutSlot.LessLethal) throw new ArgumentException("Falta la herramienta menos letal.", nameof(lessLethal));
            if (firearm == null || firearm.slot != LoadoutSlot.Firearm) throw new ArgumentException("Falta elegir el arma de fuego (o «sin arma»).", nameof(firearm));
            LessLethal = lessLethal;
            Firearm = firearm;
            ChargesLeft = lessLethal.charges;
            RoundsLoaded = firearm.isNone ? 0 : firearm.roundsPerMagazine;
            SpareMagazines = firearm.isNone ? 0 : firearm.magazines;
        }

        public EquipmentItemDefinition LessLethal { get; }
        public EquipmentItemDefinition Firearm { get; }
        public int ChargesLeft { get; }
        public int RoundsLoaded { get; }
        public int SpareMagazines { get; }

        /// <summary>Munición total que lleva: la del arma más los cargadores de repuesto.</summary>
        public int TotalRounds => RoundsLoaded + SpareMagazines * (Firearm.isNone ? 0 : Firearm.roundsPerMagazine);

        public string Summary
        {
            get
            {
                var firearm = Firearm.isNone ? "sin arma de fuego" : $"{Firearm.displayName} ({TotalRounds} balas)";
                return $"{LessLethal.displayName} · {firearm}";
            }
        }
    }

    /// <summary>Lo que se va eligiendo en la pantalla de la armería. Solo se puede confirmar con las dos ranuras elegidas.</summary>
    public sealed class LoadoutDraft
    {
        private EquipmentItemDefinition _lessLethal;
        private EquipmentItemDefinition _firearm;

        public LoadoutDraft(Loadout current = null)
        {
            _lessLethal = current?.LessLethal;
            _firearm = current?.Firearm;
        }

        public EquipmentItemDefinition Selected(LoadoutSlot slot) => slot == LoadoutSlot.LessLethal ? _lessLethal : _firearm;

        public void Select(EquipmentItemDefinition item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.slot == LoadoutSlot.LessLethal) _lessLethal = item;
            else _firearm = item;
        }

        public bool CanConfirm => _lessLethal != null && _firearm != null;

        public Loadout Build() => new Loadout(_lessLethal, _firearm);
    }
}
