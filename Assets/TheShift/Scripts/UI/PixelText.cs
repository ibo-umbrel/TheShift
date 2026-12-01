using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheShift.UI
{
    public enum TextAlign
    {
        Left,
        Center,
        Right
    }

    /// <summary>Renders PixelFont text as crisp quads, with optional bold weight and a carved drop shadow.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PixelText : MaskableGraphic
    {
        [SerializeField] private string _text = "";
        public float PixelSize = 3f;
        public TextAlign Align = TextAlign.Left;
        public bool Bold;
        public int LetterSpacing = 1;
        public int LineSpacing = 3;
        public float WrapWidth;
        public Color ShadowColor = new Color(0f, 0f, 0f, 0.45f);
        public Vector2 ShadowOffset = new Vector2(1f, -1f);
        public bool Shadow = true;

        private readonly List<string> _lines = new List<string>();

        public string Text
        {
            get => _text;
            set
            {
                if (_text == value)
                {
                    return;
                }
                _text = value ?? "";
                SetVerticesDirty();
            }
        }

        public Vector2 PreferredSize
        {
            get
            {
                BuildLines();
                int w = 0;
                foreach (var l in _lines)
                {
                    w = Mathf.Max(w, PixelFont.Measure(l, LetterSpacing, Bold));
                }
                int h = _lines.Count * (PixelFont.Rows + LineSpacing) - LineSpacing;
                return new Vector2(w * PixelSize, h * PixelSize);
            }
        }

        private void BuildLines()
        {
            _lines.Clear();
            foreach (var paragraph in _text.Split('\n'))
            {
                if (WrapWidth <= 0f)
                {
                    _lines.Add(paragraph);
                    continue;
                }
                float maxPixels = WrapWidth / PixelSize;
                string current = "";
                foreach (var word in paragraph.Split(' '))
                {
                    string attempt = current.Length == 0 ? word : current + " " + word;
                    if (PixelFont.Measure(attempt, LetterSpacing, Bold) > maxPixels && current.Length > 0)
                    {
                        _lines.Add(current);
                        current = word;
                    }
                    else
                    {
                        current = attempt;
                    }
                }
                _lines.Add(current);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            BuildLines();
            Rect rect = rectTransform.rect;
            float lineHeight = (PixelFont.Rows + LineSpacing) * PixelSize;
            float totalHeight = _lines.Count * lineHeight - LineSpacing * PixelSize;
            // Vertically centre the block of text in the rect, measured on the cap height.
            float top = rect.center.y + totalHeight * 0.5f - PixelSize;

            if (Shadow)
            {
                Emit(vh, rect, top, lineHeight, ShadowColor * new Color(1, 1, 1, color.a), ShadowOffset * PixelSize);
            }
            Emit(vh, rect, top, lineHeight, color, Vector2.zero);
        }

        private void Emit(VertexHelper vh, Rect rect, float top, float lineHeight, Color32 c, Vector2 offset)
        {
            float y = top;
            int extra = Bold ? 1 : 0;
            foreach (var line in _lines)
            {
                float width = PixelFont.Measure(line, LetterSpacing, Bold) * PixelSize;
                float x;
                switch (Align)
                {
                    case TextAlign.Center:
                        x = rect.center.x - width * 0.5f;
                        break;
                    case TextAlign.Right:
                        x = rect.xMax - width;
                        break;
                    default:
                        x = rect.xMin;
                        break;
                }
                x = Mathf.Round(x);
                foreach (char ch in line)
                {
                    var g = PixelFont.Get(ch);
                    for (int row = 0; row < PixelFont.Rows; row++)
                    {
                        int col = 0;
                        while (col < g.Width + extra)
                        {
                            bool on = Bold ? PixelFont.BoldOn(g, row, col) : g.On(row, col);
                            if (!on)
                            {
                                col++;
                                continue;
                            }
                            int start = col;
                            while (col < g.Width + extra && (Bold ? PixelFont.BoldOn(g, row, col) : g.On(row, col)))
                            {
                                col++;
                            }
                            float x0 = x + start * PixelSize + offset.x;
                            float x1 = x + col * PixelSize + offset.x;
                            float y0 = y - row * PixelSize + offset.y;
                            float y1 = y0 - PixelSize;
                            Quad(vh, x0, y1, x1, y0, c);
                        }
                    }
                    x += (g.Width + LetterSpacing + extra) * PixelSize;
                }
                y -= lineHeight;
            }
        }

        private static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
