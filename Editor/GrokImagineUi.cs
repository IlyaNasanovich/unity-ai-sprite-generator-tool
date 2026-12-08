using UnityEngine;
using UnityEngine.UIElements;

namespace GrokImagine
{
    static class GrokImagineUi
    {
        public static void Fill(VisualElement element)
        {
            element.style.flexGrow = 1;
            element.style.flexShrink = 1;
            element.style.flexBasis = 0;
            element.style.minWidth = 0;
            element.style.minHeight = 0;
        }

        public static ScrollView VerticalScroll()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto,
            };
            Fill(scroll);
            return scroll;
        }

        public static VisualElement Row(string label, VisualElement field, bool alignTop = false)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 6;
            row.style.alignItems = alignTop ? Align.FlexStart : Align.Center;

            var name = new WrapLabel(label);
            name.style.width = 168;
            name.style.flexShrink = 0;
            name.style.marginRight = 8;
            if (alignTop)
            {
                name.style.marginTop = 4;
            }

            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;
            row.Add(name);
            row.Add(field);
            return row;
        }

        public static Label Header(string text)
        {
            var label = new Label(text);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = 10;
            label.style.marginBottom = 4;
            label.style.flexShrink = 0;
            return label;
        }

        public static WrapLabel Wrapping(string text)
        {
            var label = new WrapLabel(text);
            label.style.marginBottom = 6;
            return label;
        }

        public static TextField PromptBox(bool readOnly)
        {
            var field = new TextField
            {
                multiline = true,
                isReadOnly = readOnly,
            };
            field.style.height = readOnly ? 112 : 160;
            field.style.minHeight = readOnly ? 72 : 120;
            field.style.flexShrink = 0;
            field.style.marginBottom = 6;
            return field;
        }
    }

    sealed class WrapLabel : Label
    {
        public WrapLabel(string text)
            : base(text ?? "")
        {
            enableRichText = false;
            style.whiteSpace = WhiteSpace.Normal;
            RegisterCallback<GeometryChangedEvent>(evt => ApplyHeight(evt.newRect.width));
        }

        public void SetText(string value)
        {
            text = value ?? "";
            ApplyHeight(resolvedStyle.width);
        }

        void ApplyHeight(float width)
        {
            if (float.IsNaN(width) || width <= 1f)
            {
                return;
            }

            var size = MeasureTextSize(text ?? "", width, MeasureMode.Exactly, 0, MeasureMode.Undefined);
            var height = Mathf.Ceil(size.y);
            var current = style.height.keyword == StyleKeyword.Auto ? -1f : style.height.value.value;
            if (!Mathf.Approximately(current, height))
            {
                style.height = height;
            }
        }
    }
}
