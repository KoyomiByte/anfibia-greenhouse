using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Invernadero
{
    internal enum PlantKind { None, Jitomate, Orquidea }
    internal enum SensorKind { Temp, Humidity, Light }
    internal enum ActuatorKind { Fan, Sprinkler, Uv }
    internal enum SnailMood { Feliz, Preocupado, Trabajando }

    // =====================================================
    // TEMA: paleta verde selva
    // =====================================================
    internal static class Theme
    {
        public static readonly Color BgTop     = Color.FromArgb(10, 40, 26);
        public static readonly Color BgBottom  = Color.FromArgb(5, 21, 14);
        public static readonly Color Card      = Color.FromArgb(15, 46, 31);
        public static readonly Color CardHi    = Color.FromArgb(22, 62, 42);
        public static readonly Color Lime      = Color.FromArgb(150, 232, 130);
        public static readonly Color Emerald   = Color.FromArgb(46, 190, 112);
        public static readonly Color Leaf      = Color.FromArgb(176, 238, 190);
        public static readonly Color Txt       = Color.FromArgb(232, 247, 236);
        public static readonly Color Muted     = Color.FromArgb(132, 176, 148);
        public static readonly Color Aqua      = Color.FromArgb(90, 214, 206);
        public static readonly Color Lilac     = Color.FromArgb(194, 156, 255);
        public static readonly Color Amber     = Color.FromArgb(246, 205, 98);
        public static readonly Color Alert     = Color.FromArgb(255, 138, 101);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font F(float size, FontStyle style = FontStyle.Regular)
        {
            string k = size.ToString(CultureInfo.InvariantCulture) + "|" + (int)style;
            Font f;
            if (!fonts.TryGetValue(k, out f))
            {
                f = new Font("Segoe UI", size, style);
                fonts[k] = f;
            }
            return f;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color WithA(Color c, float alpha01)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255f * alpha01))), c.R, c.G, c.B);
        }

        public static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        }

        public static void Str(Graphics g, string s, Font f, Color c, float x, float y,
                               StringAlignment h = StringAlignment.Near, float w = 0)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = h, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                if (w > 0) g.DrawString(s, f, b, new RectangleF(x, y, w, f.Height + 4), sf);
                else g.DrawString(s, f, b, x, y);
            }
        }

        // Texto con salto de línea dentro de un rectángulo
        public static void Wrap(Graphics g, string s, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Trimming = StringTrimming.Word })
                g.DrawString(s, f, b, r, sf);
        }
    }

    // =====================================================
    // DIBUJO MINIMALISTA DE PLANTAS (solo decorativo)
    // =====================================================
    internal static class PlantArt
    {
        // Hoja en forma de lente, apuntando hacia arriba en coordenadas unitarias
        public static GraphicsPath Lens(float ox, float oy, float deg, float sx, float sy)
        {
            var p = new GraphicsPath();
            p.AddBezier(0f, 0f, 0.5f, -0.25f, 0.35f, -0.75f, 0f, -1f);
            p.AddBezier(0f, -1f, -0.35f, -0.75f, -0.5f, -0.25f, 0f, 0f);
            p.CloseFigure();
            using (var m = new Matrix())
            {
                m.Translate(ox, oy);
                m.Rotate(deg);
                m.Scale(sx, sy);
                p.Transform(m);
            }
            return p;
        }

        // Hoja compuesta de jitomate: un par de foliolos a cada lado y uno en la punta
        public static void TomatoLeaf(Graphics g, float bx, float by, float deg, float len,
                                      Color stroke, Color fill, float penW)
        {
            using (var pen = new Pen(stroke, penW) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var br = new SolidBrush(fill))
            {
                double r = deg * Math.PI / 180.0;
                float dx = (float)Math.Sin(r), dy = -(float)Math.Cos(r);
                g.DrawLine(pen, bx, by, bx + dx * len * 0.55f, by + dy * len * 0.55f);
                float[] at  = { 0.30f, 0.30f, 0.55f };
                float[] ang = { -55f, 55f, 0f };
                float[] size = { 0.42f, 0.42f, 0.52f };
                for (int i = 0; i < at.Length; i++)
                {
                    float L = len * size[i];
                    using (var p = Lens(bx + dx * len * at[i], by + dy * len * at[i], deg + ang[i], 0.75f * L, L))
                    {
                        g.FillPath(br, p);
                        g.DrawPath(pen, p);
                    }
                }
            }
        }

        // Fruto de jitomate con su cáliz. (cx, cy) = centro del fruto
        public static void Tomato(Graphics g, float cx, float cy, float r, Color stroke, Color fill, float penW)
        {
            using (var pen = new Pen(stroke, penW) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var fb = new SolidBrush(fill))
            {
                var rc = new RectangleF(cx - r, cy - 0.92f * r, 2f * r, 1.84f * r);
                g.FillEllipse(fb, rc);
                g.DrawEllipse(pen, rc);
                float top = cy - 0.92f * r;
                for (int k = -2; k <= 2; k++)
                {
                    double a = (180 + k * 36) * Math.PI / 180.0;
                    g.DrawLine(pen, cx, top, cx + (float)Math.Sin(a) * 0.55f * r, top - (float)Math.Cos(a) * 0.55f * r);
                }
                g.DrawLine(pen, cx, top, cx, top - 0.35f * r);
            }
        }

        // Flor de orquídea: 3 sépalos, 2 pétalos anchos y labelo al centro
        public static void OrchidFlower(Graphics g, float cx, float cy, float r, Color stroke, Color fill, float penW)
        {
            using (var pen = new Pen(stroke, penW) { LineJoin = LineJoin.Round })
            using (var fb = new SolidBrush(fill))
            using (var cb = new SolidBrush(Theme.WithA(stroke, 0.55f)))
            {
                float[] ang = { 0f, 130f, -130f, 72f, -72f };
                float[] ancho = { 0.70f, 0.60f, 0.60f, 1.25f, 1.25f };
                for (int i = 0; i < ang.Length; i++)
                {
                    using (var p = Lens(cx, cy, ang[i], ancho[i] * r, r))
                    {
                        g.FillPath(fb, p);
                        g.DrawPath(pen, p);
                    }
                }
                using (var labelo = Lens(cx, cy, 180f, 0.55f * r, 0.62f * r))
                {
                    g.FillPath(cb, labelo);
                    g.DrawPath(pen, labelo);
                }
                g.FillEllipse(cb, cx - 0.14f * r, cy - 0.14f * r, 0.28f * r, 0.28f * r);
            }
        }

        // Planta completa. Origen (0,0) = base del tallo; u = altura total.
        public static void Jitomate(Graphics g, float u, float alpha, float time)
        {
            Color stroke = Color.FromArgb((int)(150 * alpha), Theme.Leaf);
            Color fill = Color.FromArgb((int)(32 * alpha), Theme.Leaf);
            float sway = (float)Math.Sin(time * 1.3) * 2f;
            using (var pen = new Pen(stroke, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (var sp = new GraphicsPath())
                {
                    sp.AddBezier(0f, 0f, 0.05f * u, -0.24f * u, -0.06f * u, -0.46f * u, 0f, -0.68f * u);
                    g.DrawPath(pen, sp);
                }
                // ramas de los frutos
                g.DrawBezier(pen, 0f, -0.38f * u, 0.09f * u, -0.45f * u, 0.17f * u, -0.42f * u, 0.18f * u, -0.34f * u);
                g.DrawBezier(pen, -0.005f * u, -0.22f * u, -0.08f * u, -0.29f * u, -0.15f * u, -0.26f * u, -0.16f * u, -0.20f * u);
            }
            TomatoLeaf(g, 0f, -0.68f * u, sway, 0.24f * u, stroke, fill, 2f);
            TomatoLeaf(g, -0.01f * u, -0.46f * u, -62f + sway, 0.33f * u, stroke, fill, 2f);
            TomatoLeaf(g, -0.005f * u, -0.55f * u, 58f - sway, 0.30f * u, stroke, fill, 2f);
            Tomato(g, 0.18f * u, -0.26f * u, 0.085f * u, stroke, fill, 2.2f);
            Tomato(g, -0.16f * u, -0.135f * u, 0.070f * u, stroke, fill, 2.2f);
        }

        public static void Orquidea(Graphics g, float u, float alpha, float time)
        {
            Color stroke = Color.FromArgb((int)(150 * alpha), Theme.Leaf);
            Color fill = Color.FromArgb((int)(34 * alpha), Theme.Leaf);
            float sway = (float)Math.Sin(time * 0.9) * 2f;
            using (var pen = new Pen(stroke, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var fb = new SolidBrush(fill))
            {
                // vara floral arqueada
                using (var sp = new GraphicsPath())
                {
                    sp.AddBezier(0f, 0f, -0.04f * u, -0.55f * u, 0.02f * u, -0.86f * u, 0.30f * u + sway, -0.60f * u);
                    g.DrawPath(pen, sp);
                }
                // hojas anchas en la base
                float[] ang = { -68f, 70f, -28f };
                float[] largo = { 0.34f, 0.36f, 0.24f };
                for (int i = 0; i < ang.Length; i++)
                {
                    using (var p = Lens(0f, 0f, ang[i], largo[i] * 0.55f * u, largo[i] * u))
                    {
                        g.FillPath(fb, p);
                        g.DrawPath(pen, p);
                    }
                }
            }
            OrchidFlower(g, -0.02f * u, -0.56f * u, 0.11f * u, stroke, fill, 2f);
            OrchidFlower(g, 0.11f * u, -0.71f * u, 0.11f * u, stroke, fill, 2f);
            OrchidFlower(g, 0.29f * u + sway, -0.58f * u, 0.095f * u, stroke, fill, 2f);
        }
    }
}
