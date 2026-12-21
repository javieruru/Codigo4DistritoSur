using Codigo4.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Codigo4.UI
{
    /// <summary>
    /// Piezas mínimas de interfaz con uGUI, armadas por código (sin prefabs): tema azul policial con acento ámbar.
    /// Los botones se pueden usar con mouse o con teclado (flechas / W A S D, Enter, Esc).
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Backdrop = new Color(0.04f, 0.06f, 0.11f, 1f);
        public static readonly Color Panel = new Color(0.07f, 0.10f, 0.17f, 0.94f);
        public static readonly Color Accent = new Color(0.98f, 0.76f, 0.18f, 1f);
        public static readonly Color Text = new Color(0.93f, 0.95f, 0.98f, 1f);
        public static readonly Color Muted = new Color(0.62f, 0.68f, 0.78f, 1f);

        private static readonly Color ButtonNormal = new Color(0.12f, 0.20f, 0.33f, 1f);
        private static readonly Color ButtonSelected = new Color(0.20f, 0.34f, 0.55f, 1f);
        private static readonly Color ButtonSoon = new Color(0.13f, 0.15f, 0.20f, 1f);

        private static Font _font;
        public static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Canvas CreateCanvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>Un único EventSystem con el módulo del Input System, atado al mapa «UI» de los controles del jugador.</summary>
        public static EventSystem EnsureEventSystem()
        {
            var existing = EventSystem.current != null ? EventSystem.current : Object.FindAnyObjectByType<EventSystem>();
            if (existing != null) return existing;

            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            var ui = LocalControls.Map(ControlNames.Maps.UI);
            module.actionsAsset = LocalControls.Asset;
            module.point = InputActionReference.Create(ui.FindAction(ControlNames.UI.Point, true));
            module.leftClick = InputActionReference.Create(ui.FindAction(ControlNames.UI.Click, true));
            module.rightClick = InputActionReference.Create(ui.FindAction(ControlNames.UI.RightClick, true));
            module.middleClick = InputActionReference.Create(ui.FindAction(ControlNames.UI.MiddleClick, true));
            module.scrollWheel = InputActionReference.Create(ui.FindAction(ControlNames.UI.ScrollWheel, true));
            module.move = InputActionReference.Create(ui.FindAction(ControlNames.UI.Navigate, true));
            module.submit = InputActionReference.Create(ui.FindAction(ControlNames.UI.Submit, true));
            module.cancel = InputActionReference.Create(ui.FindAction(ControlNames.UI.Cancel, true));
            return go.GetComponent<EventSystem>();
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Image Fill(string name, Transform parent, Color color)
        {
            var rect = Rect(name, parent);
            Stretch(rect);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>Columna centrada que apila hijos de arriba hacia abajo.</summary>
        public static RectTransform Column(string name, Transform parent, float width, int spacing = 14)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0);
            rect.anchoredPosition = Vector2.zero;
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, float height = -1, bool wrap = true)
        {
            var rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height > 0 ? height : size * 1.5f;
            if (height > 0) element.preferredHeight = height;
            return label;
        }

        /// <param name="soon">Se ve atenuado, pero se puede elegir: el menú explica por qué todavía no está.</param>
        public static Button Button(string name, Transform parent, string text, UnityEngine.Events.UnityAction onClick, bool soon = false)
        {
            var rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var baseColor = soon ? ButtonSoon : ButtonNormal;
            button.colors = new ColorBlock
            {
                normalColor = baseColor,
                highlightedColor = ButtonSelected,
                selectedColor = ButtonSelected,
                pressedColor = Accent,
                disabledColor = ButtonSoon,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            // La imagen queda en blanco: el Button multiplica su color por el de cada estado.
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 62;
            element.minHeight = 62;
            if (onClick != null) button.onClick.AddListener(onClick);

            var label = Label("Texto", rect, text, 28, soon ? Muted : Text);
            Stretch(label.rectTransform);
            Object.Destroy(label.GetComponent<LayoutElement>());
            return button;
        }

        public static Slider Slider(string name, Transform parent, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var rect = Rect(name, parent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            var slider = rect.gameObject.AddComponent<Slider>();

            var background = Fill("Fondo", rect, ButtonNormal);
            background.rectTransform.anchorMin = new Vector2(0, 0.35f);
            background.rectTransform.anchorMax = new Vector2(1, 0.65f);

            var fillArea = Rect("Zona", rect);
            fillArea.anchorMin = new Vector2(0, 0.35f);
            fillArea.anchorMax = new Vector2(1, 0.65f);
            fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            var fill = Fill("Relleno", fillArea, Accent);
            slider.fillRect = fill.rectTransform;

            var handleArea = Rect("ZonaDelAgarre", rect);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10, 0);
            handleArea.offsetMax = new Vector2(-10, 0);
            var handle = Fill("Agarre", handleArea, Text);
            handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(20, 34);
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;

            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        /// <summary>
        /// Campo de texto de una línea. Sin navegación por teclado desde adentro: W A S D son letras, no flechas. Enter termina
        /// de escribir; Esc, como en cualquier pantalla, vuelve atrás.
        /// </summary>
        public static InputField TextField(string name, Transform parent, string placeholder, string value, int maxLength,
            UnityEngine.Events.UnityAction<string> onChanged, UnityEngine.Events.UnityAction<string> onEnd = null)
        {
            var rect = Rect(name, parent);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = element.minHeight = 56;
            element.flexibleWidth = 1;
            var background = rect.gameObject.AddComponent<Image>();
            background.color = Color.white;

            var field = rect.gameObject.AddComponent<InputField>();
            field.targetGraphic = background;
            field.colors = new ColorBlock
            {
                normalColor = ButtonNormal,
                highlightedColor = ButtonSelected,
                selectedColor = ButtonSelected,
                pressedColor = ButtonSelected,
                disabledColor = ButtonSoon,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.caretColor = Accent;
            field.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f);

            var text = Label("Texto", rect, string.Empty, 28, Color.white, TextAnchor.MiddleLeft, wrap: false);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(16, 4);
            text.rectTransform.offsetMax = new Vector2(-16, -4);
            Object.Destroy(text.GetComponent<LayoutElement>());
            text.color = UiKit.Text;

            var hint = Label("Marcador", rect, placeholder, 28, Muted, TextAnchor.MiddleLeft, FontStyle.Italic, wrap: false);
            Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(16, 4);
            hint.rectTransform.offsetMax = new Vector2(-16, -4);
            Object.Destroy(hint.GetComponent<LayoutElement>());

            field.textComponent = text;
            field.placeholder = hint;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = maxLength;
            field.SetTextWithoutNotify(value ?? string.Empty);
            if (onChanged != null) field.onValueChanged.AddListener(onChanged);
            if (onEnd != null) field.onEndEdit.AddListener(onEnd);
            return field;
        }

        public static Toggle Toggle(string name, Transform parent, string text, bool value, UnityEngine.Events.UnityAction<bool> onChanged)
        {
            var rect = Rect(name, parent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            var toggle = rect.gameObject.AddComponent<Toggle>();

            var box = Fill("Casilla", rect, Color.white);
            toggle.colors = new ColorBlock
            {
                normalColor = ButtonNormal,
                highlightedColor = ButtonSelected,
                selectedColor = ButtonSelected,
                pressedColor = Accent,
                disabledColor = ButtonSoon,
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0, 0.5f);
            box.rectTransform.pivot = new Vector2(0, 0.5f);
            box.rectTransform.sizeDelta = new Vector2(34, 34);
            box.rectTransform.anchoredPosition = Vector2.zero;
            var check = Fill("Marca", box.transform, Accent);
            check.rectTransform.offsetMin = new Vector2(6, 6);
            check.rectTransform.offsetMax = new Vector2(-6, -6);

            var label = Label("Texto", rect, text, 26, Text, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(50, 0);
            Object.Destroy(label.GetComponent<LayoutElement>());

            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.SetIsOnWithoutNotify(value);
            if (onChanged != null) toggle.onValueChanged.AddListener(onChanged);
            return toggle;
        }

        public static void Select(GameObject target)
        {
            var system = EventSystem.current;
            if (system != null) system.SetSelectedGameObject(target);
        }
    }
}
