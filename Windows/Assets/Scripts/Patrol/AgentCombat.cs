using System;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Patrol
{
    /// <summary>
    /// Lo que el agente hace con lo que sacó de la armería: 1 equipa (o guarda) la herramienta menos letal, 2 el arma de fuego, el clic
    /// izquierdo la usa, R recarga y F da la voz de alto. Descuenta munición y usos, y le pasa cada impacto al director del caso para que
    /// lo juzgue. A pie solamente: dentro de un vehículo se guarda lo que tenía en la mano.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(AgentGear))]
    public sealed class AgentCombat : MonoBehaviour
    {
        public const float PistolRange = 70f;
        public const float StunRange = 8f;
        public const float PistolCooldown = 0.28f;
        public const float StunCooldown = 1.1f;

        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        [SerializeField] private GameObject pistolVisual;
        [SerializeField] private GameObject stunGunVisual;
        [SerializeField] private Material tracerMaterial;

        private PlayerController _player;
        private AgentGear _gear;
        private PlayerVitals _vitals;
        private InputAction _fire, _reload, _lessLethal, _firearm, _challenge;
        private float _readyAt;

        public WeaponState Weapons { get; private set; }
        public HeldItem Held => Weapons != null ? Weapons.Held : HeldItem.None;

        /// <summary>Último aviso de uso (para pruebas).</summary>
        public UseResult LastResult { get; private set; }

        public event Action Changed;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _gear = GetComponent<AgentGear>();
            _vitals = GetComponent<PlayerVitals>();
        }

        private void OnEnable()
        {
            var map = LocalControls.Map(ControlNames.Maps.OnFoot);
            _fire = map.FindAction(ControlNames.OnFoot.Fire, true);
            _reload = map.FindAction(ControlNames.OnFoot.Reload, true);
            _lessLethal = map.FindAction(ControlNames.OnFoot.EquipLessLethal, true);
            _firearm = map.FindAction(ControlNames.OnFoot.EquipFirearm, true);
            _challenge = map.FindAction(ControlNames.OnFoot.Challenge, true);
        }

        private void Update()
        {
            if (!_player.IsLocal) return;

            // Sentado se guarda todo: no se dispara desde el asiento.
            if (_player.IsSeated)
            {
                if (Weapons != null && Weapons.Held != HeldItem.None) Equip(HeldItem.None);
                return;
            }
            if (LocalControls.Context != InputContext.OnFoot || (_vitals != null && _vitals.IsDown)) return;

            if (_lessLethal.WasPressedThisFrame()) Equip(HeldItem.LessLethal);
            if (_firearm.WasPressedThisFrame()) Equip(HeldItem.Firearm);
            if (_reload.WasPressedThisFrame()) Reload();
            if (_fire.WasPressedThisFrame()) Use();
            if (_challenge.WasPressedThisFrame()) GiveChallenge();
        }

        /// <summary>Etiqueta de las teclas de equipar según los controles actuales («1», «2»).</summary>
        public string EquipHint =>
            $"{(_lessLethal != null ? ControlLabels.Keys(_lessLethal) : "1")}: menos letal · {(_firearm != null ? ControlLabels.Keys(_firearm) : "2")}: arma";

        private bool EnsureWeapons()
        {
            var loadout = _gear.Loadout;
            if (loadout == null)
            {
                Weapons = null;
                return false;
            }
            if (Weapons == null || Weapons.Loadout != loadout) Weapons = new WeaponState(loadout); // retiró equipo nuevo: munición nueva
            return true;
        }

        public void Equip(HeldItem item)
        {
            if (!EnsureWeapons())
            {
                if (item != HeldItem.None) _gear.Say("No retiraste equipo: pasá por la armería.");
                return;
            }
            var result = Weapons.Equip(item);
            LastResult = result;
            if (result == UseResult.NotCarried) _gear.Say("Saliste sin arma de fuego: llevás solo la herramienta menos letal.");
            else if (item != HeldItem.None) _gear.Say(Weapons.Held == HeldItem.None ? "Guardaste lo que tenías en la mano." : $"Sacaste: {Weapons.HudText}.");
            ApplyVisuals();
            Changed?.Invoke();
        }

        public void Reload()
        {
            if (!EnsureWeapons()) return;
            var result = Weapons.Reload();
            LastResult = result;
            switch (result)
            {
                case UseResult.Done: _gear.Say($"Recargaste. {Weapons.HudText}."); break;
                case UseResult.NotCarried: _gear.Say("No llevás arma de fuego."); break;
                default: _gear.Say(Weapons.SpareMagazines <= 0 ? "No te quedan cargadores de repuesto." : "El cargador ya está lleno."); break;
            }
            Changed?.Invoke();
        }

        /// <summary>Clic izquierdo: dispara el arma o descarga el electrochoque hacia donde mira el agente.</summary>
        public UseResult Use()
        {
            if (!EnsureWeapons())
            {
                _gear.Say("No retiraste equipo: pasá por la armería.");
                return LastResult = UseResult.NotEquipped;
            }
            if (Time.time < _readyAt) return LastResult = UseResult.Done;

            var kind = Weapons.Held == HeldItem.Firearm ? ForceKind.Firearm : ForceKind.LessLethal;
            var result = Weapons.Fire();
            LastResult = result;
            switch (result)
            {
                case UseResult.NotEquipped: _gear.Say($"No tenés nada en la mano. {EquipHint}."); Changed?.Invoke(); return result;
                case UseResult.EmptyMagazine: _gear.Say("Cargador vacío: recargá con R."); Changed?.Invoke(); return result;
                case UseResult.NoAmmunition: _gear.Say(kind == ForceKind.Firearm ? "Sin munición." : "El electrochoque no tiene más usos."); Changed?.Invoke(); return result;
            }

            _readyAt = Time.time + (kind == ForceKind.Firearm ? PistolCooldown : StunCooldown);
            var head = _player.Head != null ? _player.Head : transform;
            var origin = head.position;
            var direction = head.forward;
            var range = kind == ForceKind.Firearm ? PistolRange : StunRange;
            var hitPoint = origin + direction * range;
            Person target = null;

            var count = Physics.RaycastNonAlloc(new Ray(origin, direction), Hits, range, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= best) continue;
                best = hit.distance;
                hitPoint = hit.point;
                target = hit.collider.GetComponentInParent<Person>();
            }

            var sound = kind == ForceKind.Firearm ? PatrolSoundKind.Shot : PatrolSoundKind.Taser;
            SoundBank.PlayAt(sound, origin, kind == ForceKind.Firearm ? 0.8f : 0.6f, 70f);
            Tracer(origin + direction * 0.5f + Vector3.down * 0.25f, hitPoint, kind);
            if (target != null) CaseDirector.Current?.ResolveShot(target, kind);
            Changed?.Invoke();
            return result;
        }

        private void GiveChallenge()
        {
            var director = CaseDirector.Current;
            if (director == null) return;
            var head = _player.Head != null ? _player.Head : transform;
            director.Challenge(Held, head);
        }

        private void ApplyVisuals()
        {
            if (pistolVisual != null) pistolVisual.SetActive(Held == HeldItem.Firearm);
            if (stunGunVisual != null) stunGunVisual.SetActive(Held == HeldItem.LessLethal);
        }

        private void Tracer(Vector3 from, Vector3 to, ForceKind kind)
        {
            var go = new GameObject("Trazador");
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = kind == ForceKind.Firearm ? 0.03f : 0.05f;
            line.numCapVertices = 2;
            if (tracerMaterial != null) line.sharedMaterial = tracerMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 0.07f);
        }
    }
}
