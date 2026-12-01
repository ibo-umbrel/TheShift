using UnityEngine;
using UnityEngine.UI;

namespace Dawnreach.UI
{
    /// <summary>uGUI text drawn with the game's own pixel font. Supports alignment, wrapping and a drop shadow.</summary>
    public class PixelText : MaskableGraphic
    {
        public enum Align { Left, Centre, Right }

        [SerializeField] private string text = "";
        [SerializeField] private int pixelSize = 3;
        [SerializeField] private Align alignment = Align.Left;
        [SerializeField] private bool shadow = true;
        [SerializeField] private Color shadowColor = new Color(0.12f, 0.08f, 0.05f, 0.85f);
        [SerializeField] private bool wrap;

        public override Texture mainTexture => PixelFont.Atlas;

        public string Text
        {
            get => text;
            set
            {
                if (text == value) return;
                text = value ?? "";
                SetVerticesDirty();
            }
        }

        public int PixelSize
        {
            get => pixelSize;
            set { pixelSize = Mathf.Max(1, value); SetVerticesDirty(); }
        }

        public Align Alignment
        {
            get => alignment;
            set { alignment = value; SetVerticesDirty(); }
        }

        public bool Shadow
        {
            get => shadow;
            set { shadow = value; SetVerticesDirty(); }
        }

        public Color ShadowColor
        {
            get => shadowColor;
            set { shadowColor = value; SetVerticesDirty(); }
        }

        public bool Wrap
        {
            get => wrap;
            set { wrap = value; SetVerticesDirty(); }
        }

        public float LineHeight => (PixelFont.CellHeight + 2) * pixelSize;

        public float PreferredWidth => PixelFont.MeasureWidth(text) * pixelSize;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (string.IsNullOrEmpty(text)) return;
            Rect rect = rectTransform.rect;
            string[] lines = BuildLines(rect.width);
            float lineHeight = LineHeight;
            float totalHeight = lines.Length * lineHeight;
            // Vertically centred in the rect.
            float top = rect.center.y + totalHeight * 0.5f;
            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                float width = PixelFont.MeasureWidth(line) * pixelSize;
                float x = alignment == Align.Left ? rect.xMin : (alignment == Align.Right ? rect.xMax - width : rect.center.x - width * 0.5f);
                x = Mathf.Round(x / pixelSize) * pixelSize;
                float y = Mathf.Round((top - (l + 1) * lineHeight) / pixelSize) * pixelSize;
                if (shadow) DrawLine(vh, line, x + pixelSize, y - pixelSize, shadowColor);
                DrawLine(vh, line, x, y, color);
            }
        }

        private string[] BuildLines(float maxWidth)
        {
            string[] paragraphs = text.Split('\n');
            if (!wrap) return paragraphs;
            var result = new System.Collections.Generic.List<string>();
            float limit = maxWidth / pixelSize;
            foreach (string paragraph in paragraphs)
            {
                string[] words = paragraph.Split(' ');
                string current = "";
                foreach (string word in words)
                {
                    string attempt = current.Length == 0 ? word : current + " " + word;
                    if (PixelFont.MeasureWidth(attempt) > limit && current.Length > 0)
                    {
                        result.Add(current);
                        current = word;
                    }
                    else
                    {
                        current = attempt;
                    }
                }
                result.Add(current);
            }
            return result.ToArray();
        }

        private void DrawLine(VertexHelper vh, string line, float x, float y, Color32 tint)
        {
            float cursor = x;
            foreach (char c in line)
            {
                if (PixelFont.TryGetGlyph(c, out Rect uv, out int glyphWidth))
                {
                    float w = glyphWidth * pixelSize;
                    float h = PixelFont.CellHeight * pixelSize;
                    int start = vh.currentVertCount;
                    vh.AddVert(new Vector3(cursor, y), tint, new Vector2(uv.xMin, uv.yMin));
                    vh.AddVert(new Vector3(cursor, y + h), tint, new Vector2(uv.xMin, uv.yMax));
                    vh.AddVert(new Vector3(cursor + w, y + h), tint, new Vector2(uv.xMax, uv.yMax));
                    vh.AddVert(new Vector3(cursor + w, y), tint, new Vector2(uv.xMax, uv.yMin));
                    vh.AddTriangle(start, start + 1, start + 2);
                    vh.AddTriangle(start, start + 2, start + 3);
                }
                cursor += (glyphWidth + 1) * pixelSize;
            }
        }
    }
}
