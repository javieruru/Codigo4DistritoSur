using System;
using System.Collections.Generic;
using System.Linq;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// La pantalla de la terminal de la armería: se elige una herramienta menos letal y un arma de fuego (o «sin arma»)
    /// y se confirma. No se puede confirmar con una ranura vacía. Esc cancela y deja lo que ya llevaba.
    /// Mientras está abierta los controles pasan a la interfaz y el cursor queda libre.
    /// </summary>
    public sealed class ArmoryScreen : MonoBehaviour
    {
        private AgentGear _gear;
        private LoadoutDraft _draft;
        private IReadOnlyList<EquipmentItemDefinition> _options;
        private InputAction _cancel;
        private InputContext _resumeContext;
        private int _openedFrame;
        private GameObject _eventSystem;
        private Button _confirm;
        private Text _summary;
        private readonly Dictionary<EquipmentItemDefinition, Text> _labels = new();

        public bool IsOpen { get; private set; }
        public bool CanConfirm => _draft != null && _draft.CanConfirm;
        public string SummaryText => _summary != null ? _summary.text : string.Empty;

        /// <summary>Abre la pantalla con estas opciones. Si ya hay una abierta no hace nada.</summary>
        public static ArmoryScreen Open(Transform parent, AgentGear gear, IReadOnlyList<EquipmentItemDefinition> options)
        {
            var go = new GameObject("PantallaArmeria");
            go.transform.SetParent(parent, false);
            var screen = go.AddComponent<ArmoryScreen>();
            screen.Build(gear, options);
            return screen;
        }

        private void Build(AgentGear gear, IReadOnlyList<EquipmentItemDefinition> options)
        {
            _gear = gear;
            _options = options;
            _draft = new LoadoutDraft(gear.Loadout);
            _resumeContext = LocalControls.Context;
            _openedFrame = Time.frameCount;
            IsOpen = true;

            LocalControls.SetContext(InputContext.UI);
            _eventSystem = UiKit.EnsureEventSystem().gameObject;
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            var canvas = UiKit.CreateCanvas("Armeria", 90, transform);
            UiKit.Fill("Velo", canvas.transform, new Color(0.02f, 0.03f, 0.06f, 0.95f));

            var column = UiKit.Column("Armeria", canvas.transform, 1000, 10);
            UiKit.Label("Titulo", column, "Armería · retiro de equipo", 52, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, 72);
            var line = UiKit.Fill("Linea", column, UiKit.Accent).gameObject.AddComponent<LayoutElement>();
            line.preferredHeight = line.minHeight = 4;
            UiKit.Label("Ayuda", column, "Elegí una herramienta menos letal y tu arma. Lo que retires queda a tu nombre.", 26, UiKit.Muted, height: 44);

            AddSection(column, "Herramienta menos letal", LoadoutSlot.LessLethal);
            AddSection(column, "Arma de fuego", LoadoutSlot.Firearm);

            _summary = UiKit.Label("Resumen", column, string.Empty, 28, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold, 56);
            _confirm = UiKit.Button("Btn_Confirmar", column, "Confirmar y retirar", Confirm);
            UiKit.Button("Btn_Cancelar", column, "Cancelar", Cancel);
            RefreshSelection();

            var first = _options.FirstOrDefault();
            if (first != null && _labels.ContainsKey(first)) UiKit.Select(_labels[first].transform.parent.gameObject);
        }

        private void AddSection(RectTransform column, string title, LoadoutSlot slot)
        {
            UiKit.Label($"Seccion_{slot}", column, title, 30, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, 48);
            foreach (var item in _options.Where(o => o != null && o.slot == slot))
            {
                var captured = item;
                var button = UiKit.Button($"Btn_Item_{item.id}", column, item.Summary, () => Select(captured));
                var label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(24, 0);
                _labels[item] = label;
            }
        }

        /// <summary>Elige un ítem para su ranura (reemplaza al que estaba elegido).</summary>
        public void Select(EquipmentItemDefinition item)
        {
            if (!IsOpen || item == null) return;
            _draft.Select(item);
            RefreshSelection();
        }

        private void RefreshSelection()
        {
            foreach (var pair in _labels)
            {
                var selected = _draft.Selected(pair.Key.slot) == pair.Key;
                pair.Value.text = $"{(selected ? "●" : "○")}  {pair.Key.Summary}";
                pair.Value.color = selected ? UiKit.Accent : UiKit.Text;
            }

            _confirm.interactable = _draft.CanConfirm;
            if (_draft.CanConfirm) _summary.text = _draft.Build().Summary;
            else if (_draft.Selected(LoadoutSlot.LessLethal) == null) _summary.text = "Falta elegir la herramienta menos letal.";
            else _summary.text = "Falta elegir el arma (o «sin arma de fuego»).";
        }

        /// <summary>Confirma lo elegido: queda registrado en el equipo del agente. Sin las dos ranuras elegidas no hace nada.</summary>
        public void Confirm()
        {
            if (!IsOpen || !_draft.CanConfirm) return;
            _gear.SetLoadout(_draft.Build());
            Close();
        }

        public void Cancel()
        {
            if (!IsOpen) return;
            Close();
        }

        private void Update()
        {
            if (IsOpen && Time.frameCount != _openedFrame && _cancel.WasPressedThisFrame()) Cancel();
        }

        private void Close()
        {
            IsOpen = false;
            if (_eventSystem != null) Destroy(_eventSystem);
            LocalControls.SetContext(_resumeContext);
            Destroy(gameObject);
        }
    }
}
