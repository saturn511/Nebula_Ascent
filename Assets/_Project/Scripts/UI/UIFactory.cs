using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SpaceAdventure
{
    /// <summary>Simple fill bar whose child image width is set from a 0..1 value.</summary>
    public class UIBar
    {
        public RectTransform fill;
        public float fullWidth;

        public void Set(float normalized)
        {
            if (fill == null) return;
            normalized = Mathf.Clamp01(normalized);
            fill.sizeDelta = new Vector2(fullWidth * normalized, fill.sizeDelta.y);
        }
    }

    /// <summary>
    /// Small helper that builds uGUI objects from code (Text, Image, Button, InputField, bars).
    /// Positions are given as "pixels right of centre, pixels down from the parent's top edge".
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color PanelColor = new Color(0.07f, 0.09f, 0.2f, 0.97f);
        public static readonly Color RowColor = new Color(0.1f, 0.13f, 0.26f, 0.97f);
        public static readonly Color ButtonColor = new Color(0.16f, 0.36f, 0.66f, 1f);
        public static readonly Color ButtonAccent = new Color(0.9f, 0.5f, 0.16f, 1f);
        public static readonly Color ButtonQuiet = new Color(0.22f, 0.25f, 0.36f, 1f);
        public static readonly Color ButtonDanger = new Color(0.55f, 0.18f, 0.22f, 1f);
        public static readonly Color TextColor = new Color(0.93f, 0.96f, 1f, 1f);
        public static readonly Color DimColor = new Color(0.6f, 0.7f, 0.9f, 1f);
        public static readonly Color GoldColor = new Color(1f, 0.84f, 0.35f, 1f);
        public static readonly Color GreenColor = new Color(0.45f, 0.95f, 0.6f, 1f);
        public static readonly Color TitleColor = new Color(0.4f, 0.9f, 1f, 1f);

        private static Font cachedFont;

        public static Font DefaultFont()
        {
            if (cachedFont == null) cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cachedFont;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            GameObject go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        public static Canvas CreateCanvas(string name)
        {
            EnsureEventSystem();
            GameObject go = new GameObject(name);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image CreateFullScreen(Transform parent, string name, Color color, bool blockClicks)
        {
            RectTransform rt = CreateRect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blockClicks;
            return image;
        }

        public static Image CreateImage(Transform parent, string name, Color color, Vector2 offsetFromTopCenter, Vector2 size)
        {
            RectTransform rt = CreateRect(parent, name);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(offsetFromTopCenter.x, -offsetFromTopCenter.y);
            rt.sizeDelta = size;
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Image CreateSpriteImage(Transform parent, string name, Sprite sprite, Color color, Vector2 offsetFromTopCenter, Vector2 size)
        {
            Image image = CreateImage(parent, name, color, offsetFromTopCenter, size);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public static Text CreateText(Transform parent, string name, string content, int fontSize, Color color,
            Vector2 offsetFromTopCenter, Vector2 boxSize, TextAnchor alignment = TextAnchor.MiddleCenter, FontStyle fontStyle = FontStyle.Normal)
        {
            RectTransform rt = CreateRect(parent, name);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(offsetFromTopCenter.x, -offsetFromTopCenter.y);
            rt.sizeDelta = boxSize;
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = DefaultFont();
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = fontStyle;
            text.text = content;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static Button CreateButton(Transform parent, string name, string label, Vector2 offsetFromTopCenter, Vector2 size,
            UnityAction onClick, Color? backgroundColor = null, int fontSize = 30, AudioId disabledSound = AudioId.UiLocked,
            System.Func<AudioId> disabledSoundResolver = null)
        {
            Image image = CreateImage(parent, name, backgroundColor ?? ButtonColor, offsetFromTopCenter, size);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.94f, 1f, 1f);
            colors.pressedColor = new Color(0.68f, 0.74f, 0.86f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.55f, 0.7f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;

            // Every button gets feedback, including ones built later at runtime. The click sound is
            // registered before the gameplay callback so it still plays if the callback disables
            // or destroys the button. Disabled buttons get a "locked / not enough coins" cue.
            button.onClick.AddListener(() => AudioManager.PlayUi(AudioId.UiClick));
            if (onClick != null) button.onClick.AddListener(onClick);

            EventTrigger trigger = image.gameObject.AddComponent<EventTrigger>();
            AddTriggerEntry(trigger, EventTriggerType.PointerEnter, () =>
            {
                if (button.IsInteractable()) AudioManager.PlayUi(AudioId.UiHover, 0.65f);
            });
            AddTriggerEntry(trigger, EventTriggerType.PointerClick, () =>
            {
                if (button.IsInteractable()) return;
                AudioId sound = disabledSoundResolver != null ? disabledSoundResolver() : disabledSound;
                AudioManager.PlayUi(sound, 0.9f);
            });

            Text text = CreateText(image.transform, "Label", label, fontSize, TextColor, Vector2.zero, new Vector2(size.x - 16f, size.y - 8f));
            RectTransform trt = text.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.5f);
            trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = Vector2.zero;
            return button;
        }

        public static Text LabelOf(Button button)
        {
            return button.GetComponentInChildren<Text>();
        }

        public static void SetLabel(Button button, string label)
        {
            Text text = LabelOf(button);
            if (text != null) text.text = label;
        }

        public static InputField CreateInputField(Transform parent, string name, Vector2 offsetFromTopCenter, Vector2 size, int fontSize = 26)
        {
            Image background = CreateImage(parent, name, new Color(0.12f, 0.15f, 0.28f, 1f), offsetFromTopCenter, size);
            InputField field = background.gameObject.AddComponent<InputField>();

            RectTransform textRect = CreateRect(background.transform, "Text");
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 4f);
            textRect.offsetMax = new Vector2(-14f, -4f);
            Text text = textRect.gameObject.AddComponent<Text>();
            text.font = DefaultFont();
            text.fontSize = fontSize;
            text.color = TextColor;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = true;

            field.textComponent = text;
            field.targetGraphic = background;
            field.characterLimit = 14;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        public static Slider CreateSlider(Transform parent, string name, Vector2 offsetFromTopCenter, Vector2 size,
            float minValue, float maxValue, float value)
        {
            Image background = CreateImage(parent, name, new Color(0.12f, 0.15f, 0.28f, 1f), offsetFromTopCenter, size);

            RectTransform fillArea = CreateRect(background.transform, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.offsetMin = new Vector2(10f, -7f);
            fillArea.offsetMax = new Vector2(-10f, 7f);

            RectTransform fillRect = CreateRect(fillArea, "Fill");
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = Vector2.zero;
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = new Color(0.36f, 0.82f, 1f, 1f);
            fill.raycastTarget = false;

            RectTransform handleArea = CreateRect(background.transform, "Handle Slide Area");
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(15f, 0f);
            handleArea.offsetMax = new Vector2(-15f, 0f);

            RectTransform handleRect = CreateRect(handleArea, "Handle");
            handleRect.sizeDelta = new Vector2(26f, size.y + 6f);
            Image handle = handleRect.gameObject.AddComponent<Image>();
            handle.color = new Color(0.95f, 0.97f, 1f, 1f);

            Slider slider = background.gameObject.AddComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.wholeNumbers = false;
            slider.SetValueWithoutNotify(Mathf.Clamp(value, minValue, maxValue));

            Navigation navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;
            return slider;
        }

        private static void AddTriggerEntry(EventTrigger trigger, EventTriggerType type, UnityAction callback)
        {
            EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => callback());
            trigger.triggers.Add(entry);
        }

        public static UIBar CreateBar(Transform parent, string name, Vector2 offsetFromTopCenter, Vector2 size, Color fillColor)
        {
            Image background = CreateImage(parent, name, new Color(0.13f, 0.16f, 0.3f, 1f), offsetFromTopCenter, size);
            background.raycastTarget = false;

            RectTransform fillRect = CreateRect(background.transform, "Fill");
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.anchoredPosition = new Vector2(4f, 0f);
            float fullWidth = size.x - 8f;
            fillRect.sizeDelta = new Vector2(fullWidth, -10f);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = fillColor;
            fill.raycastTarget = false;

            UIBar bar = new UIBar();
            bar.fill = fillRect;
            bar.fullWidth = fullWidth;
            return bar;
        }
    }
}
