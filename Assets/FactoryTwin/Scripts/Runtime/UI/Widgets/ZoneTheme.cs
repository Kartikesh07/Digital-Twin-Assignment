using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FactoryZones
{
    /// <summary>
    /// Colours and the few building blocks every zone UI element is made from. One dark surface, hairlines
    /// instead of nested boxes, and colour kept for selection, data and machine state.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class ZoneTheme
    {
        public static readonly Color Panel = Hex(0x121418, 0.97f);
        public static readonly Color Surface = Hex(0x1A1D23);
        public static readonly Color Raised = Hex(0x252932);
        public static readonly Color Edge = Hex(0x292D35);
        public static readonly Color Ink = Hex(0xECEEF1);
        public static readonly Color Muted = Hex(0x8B929C);
        public static readonly Color Green = Hex(0x4CC38A);
        public static readonly Color Amber = Hex(0xE5A54B);
        public static readonly Color Red = Hex(0xF0635C);
        public static readonly Color Grey = Hex(0x6B727D);
        public static readonly Color Blue = Hex(0x5B9DFF);
        public static readonly Color Teal = Hex(0x9CC4FF);
        /// <summary>Marks everything that is a scenario rather than the live factory.</summary>
        public static readonly Color Violet = Hex(0xA78BFA);
        /// <summary>The lines drawn round each zone on the factory floor.</summary>
        public static readonly Color FloorLine = Hex(0x8E9BB0);

        private static TMP_FontAsset regular;
        private static TMP_FontAsset strong;

        private static TMP_FontAsset Font(bool bold)
        {
            if (bold) return strong != null ? strong : strong = Load("Inter-SemiBold SDF");
            return regular != null ? regular : regular = Load("Inter-Regular SDF");
        }

        private static TMP_FontAsset Load(string name)
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/" + name);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static Color Hex(int rgb, float alpha = 1f) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);

        /// <summary>Creates a rect positioned from its parent's top-left corner.</summary>
        public static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RoundedBox Box(Transform parent, string name, float x, float y, float width, float height,
            Color color, float radius = 8f, bool border = false)
        {
            var box = Rect(parent, name, x, y, width, height).gameObject.AddComponent<RoundedBox>();
            box.color = color;
            box.Radius = radius;
            box.raycastTarget = false;
            if (border)
            {
                box.BorderWidth = 1f;
                box.BorderColor = Edge;
            }

            return box;
        }

        public static RoundedBox Divider(Transform parent, float x, float y, float width) =>
            Box(parent, "Divider", x, y, width, 1f, Edge, 0f);

        public static RoundedBox Dot(Transform parent, float x, float y, float size, Color color) =>
            Box(parent, "Dot", x, y, size, size, color, size * 0.5f);

        public static ZoneIcon Icon(Transform parent, IconKind kind, float x, float y, float size, Color color)
        {
            var icon = Rect(parent, "Icon", x, y, size, size).gameObject.AddComponent<ZoneIcon>();
            icon.Kind = kind;
            icon.color = color;
            icon.raycastTarget = false;
            return icon;
        }

        public static TMP_Text Label(Transform parent, string value, float x, float y, float width, float height,
            int size, Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = Rect(parent, "Text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font(bold);
            label.text = value;
            label.fontSize = size;
            label.alignment = align == TextAnchor.MiddleCenter ? TextAlignmentOptions.Center
                : align == TextAnchor.MiddleRight ? TextAlignmentOptions.Right
                : TextAlignmentOptions.Left;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        public static Button MakeButton(RoundedBox box, UnityAction action)
        {
            box.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return button;
        }

        /// <summary>A button with no background until the pointer is over it.</summary>
        public static RoundedBox Ghost(Transform parent, string name, float x, float y, float width, float height,
            UnityAction action)
        {
            RoundedBox box = Box(parent, name, x, y, width, height, Color.white, 7f);
            Button button = MakeButton(box, action);
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.07f);
            // A clicked button stays "selected", which should not look any different here.
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color(1f, 1f, 1f, 0.12f);
            colors.fadeDuration = 0f;
            button.colors = colors;
            box.canvasRenderer.cullTransparentMesh = false;
            return box;
        }

        /// <summary>A thin track and its fill.</summary>
        public static RoundedBox Bar(Transform parent, float x, float y, float width, Color color)
        {
            Box(parent, "Track", x, y, width, 4f, Edge, 2f);
            return Box(parent, "Fill", x, y, width, 4f, color, 2f);
        }

        public static void SetBar(RoundedBox bar, float width, float amount)
        {
            bar.rectTransform.sizeDelta = new Vector2(width * Mathf.Clamp01(amount), bar.rectTransform.sizeDelta.y);
            bar.SetVerticesDirty();
        }
    }

    /// <summary>A text tab, underlined while it is the one shown.</summary>
    internal sealed class TextTab
    {
        private readonly TMP_Text label;
        private readonly RoundedBox underline;

        public readonly RectTransform Root;

        public TextTab(Transform parent, string text, float x, float y, float width, float height, int size,
            UnityAction action)
        {
            RoundedBox box = ZoneTheme.Ghost(parent, text == "" ? "Tab" : text, x, y, width, height, action);
            Root = box.rectTransform;
            label = ZoneTheme.Label(Root, text, 0, 0, width, height - 2f, size, ZoneTheme.Muted, true,
                TextAnchor.MiddleCenter);
            underline = ZoneTheme.Box(Root, "Underline", 8, height - 2f, width - 16f, 2f, ZoneTheme.Ink, 1f);
        }

        public string Text
        {
            set => label.text = value;
        }

        public bool Active
        {
            set
            {
                label.color = value ? ZoneTheme.Ink : ZoneTheme.Muted;
                underline.gameObject.SetActive(value);
            }
        }
    }
}
