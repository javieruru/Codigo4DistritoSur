using System.Collections.Generic;
using System.Text;
using Codigo4.Core;
using Codigo4.Input;
using Codigo4.Patrol;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// La pantalla de la terminal de la comisaría: la lista de lo que falta para cerrar el turno, el acceso a la revisión de las
    /// grabaciones (bodycam y dashcam) y el cierre del turno con su resumen. Esc vuelve. Mientras está abierta los controles pasan a la
    /// interfaz y el cursor queda libre.
    /// </summary>
    public sealed class ShiftScreen : MonoBehaviour
    {
        private ShiftDirector _shift;
        private TurnSceneHost _host;
        private InputAction _cancel;
        private InputContext _resumeContext;
        private int _openedFrame;
        private GameObject _eventSystem;
        private GameObject _canvasObject;
        private Text _checklist, _hint, _summaryBody, _summaryTitle, _title;
        private Button _review, _close;
        private GameObject _mainColumn, _summaryColumn;
        private ReviewPanel _panel;

        public bool IsOpen { get; private set; }
        public ReviewPanel Review => _panel != null && _panel.IsOpen ? _panel : null;
        public bool ReviewButtonEnabled => _review != null && _review.interactable;
        public bool CloseButtonEnabled => _close != null && _close.interactable;
        public string ChecklistText => _checklist != null ? _checklist.text : string.Empty;
        public string HintText => _hint != null ? _hint.text : string.Empty;
        public bool SummaryVisible => _summaryColumn != null && _summaryColumn.activeSelf;
        public string SummaryText => _summaryBody != null ? _summaryBody.text : string.Empty;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string SummaryTitle => _summaryTitle != null ? _summaryTitle.text : string.Empty;

        public static ShiftScreen Open(Transform parent, ShiftDirector shift, TurnSceneHost host)
        {
            var go = new GameObject("PantallaTurno");
            go.transform.SetParent(parent, false);
            var screen = go.AddComponent<ShiftScreen>();
            screen.Build(shift, host);
            return screen;
        }

        private void Build(ShiftDirector shift, TurnSceneHost host)
        {
            _shift = shift;
            _host = host;
            _resumeContext = LocalControls.Context;
            _openedFrame = Time.frameCount;
            IsOpen = true;

            LocalControls.SetContext(InputContext.UI);
            _eventSystem = UiKit.EnsureEventSystem().gameObject;
            _cancel = LocalControls.Map(ControlNames.Maps.UI).FindAction(ControlNames.UI.Cancel, true);

            var canvas = UiKit.CreateCanvas("Terminal_Turno", 90, transform);
            _canvasObject = canvas.gameObject;
            // Opaco: el cartel del kiosco y el HUD de atrás se transparentaban entre las líneas de la lista (se vio en una captura del .exe).
            UiKit.Fill("Velo", canvas.transform, new Color(0.02f, 0.03f, 0.06f, 1f));

            // Lista de pendientes y botones.
            _mainColumn = UiKit.Column("Terminal", canvas.transform, 1180, 12).gameObject;
            var main = _mainColumn.transform;
            _title = UiKit.Label("Titulo", main, "Comisaría · grabaciones y cierre de turno", 50, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, 72);
            var line = UiKit.Fill("Linea", main, UiKit.Accent).gameObject.AddComponent<LayoutElement>();
            line.preferredHeight = line.minHeight = 4;
            UiKit.Label("Ayuda", main, "Antes de cerrar el turno: devolvé la cámara, dejá el patrullero en el garaje y revisá lo que grabó cada cámara.", 26, UiKit.Muted, height: 70);
            _checklist = UiKit.Label("Pendientes", main, string.Empty, 30, UiKit.Text, TextAnchor.UpperLeft, height: 250);
            _checklist.supportRichText = true;
            _checklist.lineSpacing = 1.2f;
            _hint = UiKit.Label("Aviso", main, string.Empty, 26, UiKit.Accent, TextAnchor.MiddleCenter, height: 70);

            _review = UiKit.Button("Btn_Revisar", main, "Revisar las grabaciones", OpenReview);
            _close = UiKit.Button("Btn_Cerrar", main, "Cerrar el turno", CloseShift);
            UiKit.Button("Btn_Seguir", main, "Seguir en la comisaría", Close);

            // Resumen del cierre.
            var summary = UiKit.Column("Resumen", canvas.transform, 1180, 14);
            _summaryColumn = summary.gameObject;
            _summaryTitle = UiKit.Label("TituloResumen", summary, string.Empty, 52, UiKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold, 76);
            var line2 = UiKit.Fill("Linea", summary, UiKit.Accent).gameObject.AddComponent<LayoutElement>();
            line2.preferredHeight = line2.minHeight = 4;
            _summaryBody = UiKit.Label("Cuerpo", summary, string.Empty, 30, UiKit.Text, TextAnchor.UpperLeft, height: 380);
            _summaryBody.lineSpacing = 1.25f;
            UiKit.Button("Btn_VolverAlMenu", summary, "Volver al menú principal", () => _host.ReturnToMenu());
            UiKit.Button("Btn_SeguirResumen", summary, "Seguir en la comisaría", Close);
            _summaryColumn.SetActive(false);

            RefreshMain();
            if (_shift.ShiftClosed) ShowSummary();
            else UiKit.Select(_review.interactable ? _review.gameObject : _close.interactable ? _close.gameObject : _mainColumn.transform.Find("Btn_Seguir").gameObject);
        }

        /// <summary>Vuelve a leer lo que falta y actualiza la lista y los botones.</summary>
        public void RefreshMain()
        {
            if (!IsOpen) return;
            var items = _shift.Checklist();
            var builder = new StringBuilder();
            foreach (var item in items)
            {
                var color = item.Done ? "#7FE08A" : "#EEF2F8";
                builder.Append($"<color={color}>{item.Line}</color>\n");
            }
            _checklist.text = builder.ToString().TrimEnd('\n');

            var facts = _shift.Facts();
            var canReview = ShiftChecklist.CanReview(facts);
            var canClose = ShiftChecklist.CanClose(items);
            _review.interactable = canReview;
            _close.interactable = canClose;
            _hint.text = !canReview
                ? "Primero devolvé la bodycam a la base del vestuario: las grabaciones se suben desde ahí."
                : canClose ? "Todo listo: podés cerrar el turno." : ShiftChecklist.WhatIsMissing(items);
        }

        public void OpenReview()
        {
            if (!IsOpen || Review != null || !_shift.CanReview) return;
            _canvasObject.SetActive(false);
            _panel = ReviewPanel.Open(transform, _shift);
            _panel.Closed += OnReviewClosed;
        }

        private void OnReviewClosed()
        {
            if (!IsOpen) return;
            _canvasObject.SetActive(true);
            _openedFrame = Time.frameCount; // el Esc que cerró la revisión no debe cerrar también la terminal
            RefreshMain();
        }

        public void CloseShift()
        {
            if (!IsOpen || !_shift.CloseShift()) return;
            ShowSummary();
        }

        private void ShowSummary()
        {
            _mainColumn.SetActive(false);
            _summaryColumn.SetActive(true);
            var summary = _shift.Summary;
            _summaryTitle.text = summary.Title;
            _summaryBody.text = summary.FullText;
            UiKit.Select(_summaryColumn.transform.Find("Btn_VolverAlMenu").gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_panel != null && _panel.IsOpen) _panel.Close();
            IsOpen = false;
            if (_eventSystem != null) Destroy(_eventSystem);
            LocalControls.SetContext(_resumeContext);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (!IsOpen || Review != null) return;
            if (Time.frameCount != _openedFrame && _cancel.WasPressedThisFrame()) Close();
        }
    }
}
