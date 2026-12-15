using System;
using System.Collections.Generic;
using Avalonia;
using SkiaSharp;

namespace Screenshoter
{
    // Геометрия в пикселях снимка
    static class Geo
    {
        public static PixelRect Span(int x1, int y1, int x2, int y2)
        {
            return new PixelRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1) + 1, Math.Abs(y2 - y1) + 1);
        }

        public static bool IsEmpty(PixelRect r) { return r.Width <= 0 || r.Height <= 0; }

        public static PixelRect Intersect(PixelRect a, PixelRect b)
        {
            int l = Math.Max(a.X, b.X), t = Math.Max(a.Y, b.Y), r = Math.Min(a.Right, b.Right), btm = Math.Min(a.Bottom, b.Bottom);
            return r > l && btm > t ? new PixelRect(l, t, r - l, btm - t) : default;
        }

        public static PixelRect Inflate(PixelRect r, int d) { return new PixelRect(r.X - d, r.Y - d, r.Width + 2 * d, r.Height + 2 * d); }

        public static bool Contains(PixelRect r, PixelPoint p) { return p.X >= r.X && p.Y >= r.Y && p.X < r.Right && p.Y < r.Bottom; }

        public static PixelPoint Center(PixelRect r) { return new PixelPoint(r.X + r.Width / 2, r.Y + r.Height / 2); }

        public static PixelRect Lerp(PixelRect a, PixelRect b, float t)
        {
            return new PixelRect((int)Math.Round(a.X + (b.X - a.X) * t), (int)Math.Round(a.Y + (b.Y - a.Y) * t),
                (int)Math.Round(a.Width + (b.Width - a.Width) * t), (int)Math.Round(a.Height + (b.Height - a.Height) * t));
        }

        // Shift: квадрат, круг или линия под углом, кратным 45°
        public static PixelPoint Straight(PixelPoint a, PixelPoint p, Act t)
        {
            int dx = p.X - a.X, dy = p.Y - a.Y;
            if (t == Act.Line || t == Act.Arrow)
            {
                double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4), len = Math.Sqrt(dx * dx + dy * dy);
                return new PixelPoint(a.X + (int)Math.Round(Math.Cos(ang) * len), a.Y + (int)Math.Round(Math.Sin(ang) * len));
            }
            int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new PixelPoint(a.X + (dx < 0 ? -d : d), a.Y + (dy < 0 ? -d : d));
        }

        public static SKRect Sk(PixelRect r) { return new SKRect(r.X, r.Y, r.Right, r.Bottom); }
    }

    // Одна правка на снимке
    class Shape
    {
        public Act Tool;
        public SKColor Color;
        public float Width;
        public List<PixelPoint> Points = new List<PixelPoint>();
        public string Text = "";

        PixelPoint A => Points[0];
        PixelPoint B => Points[Points.Count - 1];

        public bool IsFreehand => Tool == Act.Pen || Tool == Act.Marker;

        public PixelRect Box => Geo.Span(A.X, A.Y, B.X, B.Y);

        public bool IsEmpty
        {
            get
            {
                if (Tool == Act.Text) return Text.Trim().Length == 0;
                return !IsFreehand && Box.Width < 4 && Box.Height < 4;
            }
        }

        public static float FontSize(float width) { return 14 + width * 2.2f; }

        // Жирный шрифт, в котором есть буквы набранного текста (кириллица, иероглифы, арабский…)
        public static SKTypeface Typeface(string text)
        {
            SKTypeface def = SKTypeface.FromFamilyName(null, SKFontStyle.Bold) ?? SKTypeface.Default;
            if (string.IsNullOrEmpty(text)) return def;
            using (SKFont f = new SKFont(def))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    int cp = char.ConvertToUtf32(text, i);
                    if (char.IsHighSurrogate(text[i])) i++;
                    if (cp < 0x80 || char.IsWhiteSpace((char)Math.Min(cp, 0xFFFF))) continue;
                    if (f.ContainsGlyph(cp)) continue;
                    SKTypeface m = SKFontManager.Default.MatchCharacter(null, SKFontStyle.Bold, null, cp);
                    if (m != null) return m;
                }
            }
            return def;
        }

        public void Draw(SKCanvas g, SKBitmap under)
        {
            using (SKPaint p = new SKPaint { IsAntialias = true, Color = Color, StrokeWidth = Width, Style = SKPaintStyle.Stroke,
                StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round })
            {
                switch (Tool)
                {
                    case Act.Marker:
                        p.StrokeWidth = Width * 4;
                        p.Color = Color.WithAlpha(110);
                        Freehand(g, p);
                        break;
                    case Act.Pen: Freehand(g, p); break;
                    case Act.Line: g.DrawLine(A.X, A.Y, B.X, B.Y, p); break;
                    case Act.Arrow: Arrow(g, p); break;
                    case Act.Rect:
                        p.StrokeJoin = SKStrokeJoin.Miter;
                        g.DrawRect(Box.X, Box.Y, Box.Width - 1, Box.Height - 1, p);
                        break;
                    case Act.Ellipse: g.DrawOval(new SKRect(Box.X, Box.Y, Box.Right - 1, Box.Bottom - 1), p); break;
                    case Act.Text: DrawText(g, p); break;
                    case Act.Blur: Mosaic(g, under); break;
                }
            }
        }

        void Freehand(SKCanvas g, SKPaint p)
        {
            if (Points.Count < 2)
            {
                p.Style = SKPaintStyle.Fill;
                g.DrawCircle(A.X, A.Y, p.StrokeWidth / 2, p);
                return;
            }
            using (SKPath path = new SKPath())
            {
                path.MoveTo(A.X, A.Y);
                for (int i = 1; i < Points.Count; i++) path.LineTo(Points[i].X, Points[i].Y);
                g.DrawPath(path, p);
            }
        }

        void Arrow(SKCanvas g, SKPaint p)
        {
            float dx = B.X - A.X, dy = B.Y - A.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) return;
            dx /= len; dy /= len;
            float head = Math.Min(Width * 3.5f + 8, len), half = head * 0.48f;
            SKPoint neck = new SKPoint(B.X - dx * head, B.Y - dy * head);
            p.StrokeCap = SKStrokeCap.Butt;
            if (len > head)
            {
                // Начало круглое, а у наконечника линия обрывается ровно
                using (SKPaint cap = p.Clone()) { cap.Style = SKPaintStyle.Fill; g.DrawCircle(A.X, A.Y, Width / 2, cap); }
                g.DrawLine(A.X, A.Y, neck.X + dx * head * 0.2f, neck.Y + dy * head * 0.2f, p);
            }
            using (SKPath tri = new SKPath())
            {
                tri.MoveTo(B.X, B.Y);
                tri.LineTo(neck.X - dy * half, neck.Y + dx * half);
                tri.LineTo(neck.X + dy * half, neck.Y - dx * half);
                tri.Close();
                p.Style = SKPaintStyle.Fill;
                g.DrawPath(tri, p);
            }
        }

        void DrawText(SKCanvas g, SKPaint p)
        {
            p.Style = SKPaintStyle.Fill;
            using (SKTypeface tf = Typeface(Text))
            using (SKFont f = new SKFont(tf, FontSize(Width)) { Subpixel = true, Edging = SKFontEdging.Antialias })
            {
                SKFontMetrics m = f.Metrics;
                float y = A.Y - m.Ascent, line = f.Spacing;
                foreach (string s in Text.Split('\n'))
                {
                    using (SKTextBlob blob = SKTextBlob.Create(s.TrimEnd('\r'), f))
                        if (blob != null) g.DrawText(blob, A.X, y, p);
                    y += line;
                }
            }
        }

        void Mosaic(SKCanvas g, SKBitmap under)
        {
            PixelRect r = Geo.Intersect(Box, new PixelRect(0, 0, under.Width, under.Height));
            if (Geo.IsEmpty(r)) return;
            int block = 8 + (int)(Width * 2);
            int w = (r.Width + block - 1) / block, h = (r.Height + block - 1) / block;
            using (SKBitmap part = new SKBitmap())
            {
                if (!under.ExtractSubset(part, new SKRectI(r.X, r.Y, r.Right, r.Bottom))) return;
                using (SKBitmap small = part.Resize(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), SKFilterQuality.Medium))
                {
                    if (small == null) return;
                    using (SKPaint p = new SKPaint { FilterQuality = SKFilterQuality.None, IsAntialias = false })
                    {
                        // Клетки ровно по сетке, последний ряд обрезается краем выделения
                        g.Save();
                        g.ClipRect(Geo.Sk(r));
                        g.DrawBitmap(small, new SKRect(r.X, r.Y, r.X + w * block, r.Y + h * block), p);
                        g.Restore();
                    }
                }
            }
        }
    }
}
