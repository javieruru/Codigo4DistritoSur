using System;
using System.Collections.Generic;
using Codigo4.Core;
using Codigo4.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Codigo4.Player
{
    /// <summary>
    /// El equipo que lleva el agente: chaleco y bodycam. Une la lógica pura (<see cref="AgentEquipment"/>) con lo que se ve
    /// (chaleco, cámara en el pecho, luz REC) y lo que se oye (pitidos). La tecla B inicia o detiene la grabación;
    /// no cambia la vista ni la vista cambia la grabación.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class AgentGear : MonoBehaviour
    {
        [SerializeField] private GameObject vestVisual;
        [SerializeField] private GameObject bodycamVisual;
        [SerializeField] private Renderer recLed;
        [SerializeField] private Material ledRecording;
        [SerializeField] private Material ledStandby;
        [SerializeField] private BodycamBeeper beeper;

        private PlayerController _player;
        private InputAction _toggleBodycam, _toggleBodycamInVehicle;

        public AgentEquipment Equipment { get; } = new();

        /// <summary>Último aviso mostrado al jugador (también lo dibuja el HUD).</summary>
        public string LastMessage { get; private set; }

        public BodycamBeeper Beeper => beeper;

        /// <summary>La luz roja del chasis está encendida (la cámara graba).</summary>
        public bool RecLedLit => recLed != null && recLed.sharedMaterial == ledRecording;

        public bool VestVisible => vestVisual != null && vestVisual.activeSelf;
        public bool BodycamVisible => bodycamVisual != null && bodycamVisual.activeSelf;

        /// <summary>Lo que retiró de la armería (null hasta que lo retire).</summary>
        public Loadout Loadout { get; private set; }

        public event Action Changed;
        public event Action<string> Message;

        /// <summary>Un objeto pide mostrar un detalle (título y líneas), por ejemplo el contenido del baúl.</summary>
        public event Action<string, string> Info;

        public event Action InfoCleared;

        /// <summary>La terminal de la armería pide abrir la pantalla de selección con estas opciones.</summary>
        public event Action<IReadOnlyList<EquipmentItemDefinition>> LoadoutRequested;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        private void OnEnable()
        {
            _toggleBodycam = LocalControls.Map(ControlNames.Maps.OnFoot).FindAction(ControlNames.OnFoot.ToggleBodycam, true);
            _toggleBodycamInVehicle = LocalControls.Map(ControlNames.Maps.Vehicle).FindAction(ControlNames.Vehicle.ToggleBodycam, true);
        }

        private void Start() => Apply();

        private void Update()
        {
            if (!_player.IsLocal) return;
            // B vale igual a pie y dentro de un vehículo: la bodycam la lleva el agente, no el vehículo.
            var pressed = LocalControls.Context switch
            {
                InputContext.OnFoot => _toggleBodycam.WasPressedThisFrame(),
                InputContext.Vehicle => _toggleBodycamInVehicle.WasPressedThisFrame(),
                _ => false,
            };
            if (pressed) ToggleBodycamRecording();
        }

        /// <summary>Etiqueta de la tecla de la bodycam según los controles actuales (por ejemplo «B»).</summary>
        public string BodycamKeyLabel => _toggleBodycam != null ? ControlLabels.Keys(_toggleBodycam) : "B";

        public EquipmentOutcome PutOnVest()
        {
            var outcome = Equipment.PutOnVest();
            Say(outcome == EquipmentOutcome.Done ? "Te pusiste el chaleco." : "Ya tenés puesto el chaleco.");
            Apply();
            return outcome;
        }

        public EquipmentOutcome HookBodycam(ChargingDock dock)
        {
            var outcome = Equipment.HookBodycam(dock);
            Say(outcome switch
            {
                EquipmentOutcome.Done => $"Bodycam enganchada en el chaleco. Apretá {BodycamKeyLabel} para encenderla.",
                EquipmentOutcome.NeedsVest => "Primero ponete el chaleco: está en tu casillero (04).",
                EquipmentOutcome.DockEmpty => "No quedan bodycams en la base de carga.",
                _ => "Ya llevás una bodycam.",
            });
            Apply();
            return outcome;
        }

        public EquipmentOutcome ReturnBodycam(ChargingDock dock)
        {
            var wasRecording = Equipment.BodycamRecording;
            var outcome = Equipment.ReturnBodycam(dock, GameClock.NowOrZero);
            if (outcome == EquipmentOutcome.Done && wasRecording) beeper?.Play(BeepKind.Stop);
            Say(outcome switch
            {
                EquipmentOutcome.Done => wasRecording ? "Devolviste la bodycam a la base. Se cortó la grabación." : "Devolviste la bodycam a la base.",
                EquipmentOutcome.DockFull => "La base de carga está completa.",
                _ => "No llevás ninguna bodycam.",
            });
            Apply();
            return outcome;
        }

        /// <summary>Tecla B. Con la bodycam puesta: inicia o detiene la grabación y suena el pitido.</summary>
        public EquipmentOutcome ToggleBodycamRecording()
        {
            var outcome = Equipment.ToggleBodycamRecording(GameClock.NowOrZero);
            if (outcome == EquipmentOutcome.Done)
            {
                var recording = Equipment.BodycamRecording;
                beeper?.Play(recording ? BeepKind.Start : BeepKind.Stop);
                Say(recording ? "Bodycam encendida: grabando." : "Bodycam apagada.");
            }
            else
            {
                Say("No llevás bodycam. Retirá una de la base de carga del vestuario.");
            }
            Apply();
            return outcome;
        }

        /// <summary>Muestra un aviso corto al jugador (el HUD lo dibuja unos segundos).</summary>
        public void Say(string text)
        {
            LastMessage = text;
            Message?.Invoke(text);
        }

        public void ShowInfo(string title, string body) => Info?.Invoke(title, body);

        public void ClearInfo() => InfoCleared?.Invoke();

        /// <summary>La terminal de la armería pide la pantalla de selección de equipo.</summary>
        public void RequestLoadout(IReadOnlyList<EquipmentItemDefinition> options) => LoadoutRequested?.Invoke(options);

        /// <summary>Confirma lo que se retiró de la armería.</summary>
        public void SetLoadout(Loadout loadout)
        {
            Loadout = loadout;
            Say($"Retiraste: {loadout.Summary}.");
            Changed?.Invoke();
        }

        private void Apply()
        {
            if (vestVisual != null) vestVisual.SetActive(Equipment.VestWorn);
            if (bodycamVisual != null) bodycamVisual.SetActive(Equipment.BodycamWorn);
            if (recLed != null) recLed.sharedMaterial = Equipment.BodycamRecording ? ledRecording : ledStandby;
            Changed?.Invoke();
        }
    }
}
