using System;

namespace Codigo4.Core
{
    /// <summary>Qué lleva en la mano el agente.</summary>
    public enum HeldItem
    {
        None,
        LessLethal,
        Firearm,
    }

    /// <summary>Resultado de usar la herramienta o el arma.</summary>
    public enum UseResult
    {
        Done,

        /// <summary>No tiene en la mano lo que hace falta (hay que equiparlo con 1 o 2).</summary>
        NotEquipped,

        /// <summary>El cargador está vacío: recargar.</summary>
        EmptyMagazine,

        /// <summary>No quedan balas, usos ni cargadores.</summary>
        NoAmmunition,

        /// <summary>Ya tiene el cargador lleno o no hay cargadores de repuesto.</summary>
        NothingToReload,

        /// <summary>No llevó ese ítem de la armería («sin arma de fuego»).</summary>
        NotCarried,
    }

    /// <summary>
    /// Munición y mano del agente: lo que sacó de la armería (<see cref="Loadout"/>) y lo que va gastando. Lógica pura:
    /// la escena decide a quién le pega cada disparo; acá solo se descuenta lo gastado.
    /// </summary>
    public sealed class WeaponState
    {
        private readonly int _roundsPerMagazine;

        public WeaponState(Loadout loadout)
        {
            if (loadout == null) throw new ArgumentNullException(nameof(loadout));
            Loadout = loadout;
            ChargesLeft = loadout.ChargesLeft;
            RoundsLoaded = loadout.RoundsLoaded;
            SpareMagazines = loadout.SpareMagazines;
            _roundsPerMagazine = loadout.Firearm.roundsPerMagazine;
            UnlimitedLessLethal = loadout.LessLethal.charges <= 0; // el bastón no se gasta
        }

        public Loadout Loadout { get; }
        public HeldItem Held { get; private set; }
        public int ChargesLeft { get; private set; }
        public int RoundsLoaded { get; private set; }
        public int SpareMagazines { get; private set; }
        public bool UnlimitedLessLethal { get; }
        public int ShotsFired { get; private set; }
        public int LessLethalUses { get; private set; }

        public bool HasFirearm => !Loadout.Firearm.isNone;
        public int TotalRounds => RoundsLoaded + SpareMagazines * _roundsPerMagazine;

        /// <summary>Lo que va a usar es un arma de fuego: hay que justificarlo más.</summary>
        public bool FirearmDrawn => Held == HeldItem.Firearm;

        /// <summary>Equipa la herramienta menos letal o el arma. Apretar de nuevo la misma tecla guarda lo que tiene en la mano.</summary>
        public UseResult Equip(HeldItem item)
        {
            if (item == HeldItem.None || Held == item)
            {
                Held = HeldItem.None;
                return UseResult.Done;
            }
            if (item == HeldItem.Firearm && !HasFirearm) return UseResult.NotCarried;
            Held = item;
            return UseResult.Done;
        }

        /// <summary>Un disparo o una descarga con lo que lleva en la mano.</summary>
        public UseResult Fire()
        {
            switch (Held)
            {
                case HeldItem.Firearm:
                    if (RoundsLoaded > 0)
                    {
                        RoundsLoaded--;
                        ShotsFired++;
                        return UseResult.Done;
                    }
                    return SpareMagazines > 0 ? UseResult.EmptyMagazine : UseResult.NoAmmunition;
                case HeldItem.LessLethal:
                    if (UnlimitedLessLethal || ChargesLeft > 0)
                    {
                        if (!UnlimitedLessLethal) ChargesLeft--;
                        LessLethalUses++;
                        return UseResult.Done;
                    }
                    return UseResult.NoAmmunition;
                default:
                    return UseResult.NotEquipped;
            }
        }

        /// <summary>Cambia el cargador por uno de repuesto (lo que quedaba en el arma se pierde, como en la realidad se guarda aparte).</summary>
        public UseResult Reload()
        {
            if (!HasFirearm) return UseResult.NotCarried;
            if (SpareMagazines <= 0 || RoundsLoaded >= _roundsPerMagazine) return UseResult.NothingToReload;
            SpareMagazines--;
            RoundsLoaded = _roundsPerMagazine;
            return UseResult.Done;
        }

        /// <summary>Texto corto para el HUD: «Pistola reglamentaria 15/30», «Electrochoque: 2 usos» o «Manos libres».</summary>
        public string HudText
        {
            get
            {
                switch (Held)
                {
                    case HeldItem.Firearm: return $"{Loadout.Firearm.displayName}  {RoundsLoaded}/{SpareMagazines * _roundsPerMagazine}";
                    case HeldItem.LessLethal:
                        return UnlimitedLessLethal ? Loadout.LessLethal.displayName : $"{Loadout.LessLethal.displayName}: {ChargesLeft} {(ChargesLeft == 1 ? "uso" : "usos")}";
                    default: return "Manos libres";
                }
            }
        }
    }

    /// <summary>Salud del agente. El chaleco puesto frena parte de cada impacto.</summary>
    public sealed class HealthModel
    {
        public const float MaxHealth = 100f;

        /// <summary>Con el chaleco puesto se recibe esta fracción del daño.</summary>
        public const float VestFactor = 0.55f;

        public float Health { get; private set; } = MaxHealth;
        public float LostTotal { get; private set; }
        public int HitsTaken { get; private set; }
        public bool IsDown => Health <= 0f;

        /// <summary>Fracción de 0 a 1 para barras.</summary>
        public float Fraction => Health / MaxHealth;

        /// <summary>El agente tiene una herida de cuidado (perdió más de la mitad).</summary>
        public bool SeverelyHurt => Health < MaxHealth * 0.5f;

        /// <summary>Recibe un impacto. Devuelve el daño real después del chaleco.</summary>
        public float Hit(float damage, bool vestWorn)
        {
            if (damage <= 0f || IsDown) return 0f;
            var real = vestWorn ? damage * VestFactor : damage;
            real = Math.Min(real, Health);
            Health -= real;
            LostTotal += real;
            HitsTaken++;
            return real;
        }

        public void Reset()
        {
            Health = MaxHealth;
            LostTotal = 0f;
            HitsTaken = 0;
        }
    }
}
