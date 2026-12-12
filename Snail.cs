using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Invernadero
{
    // =====================================================
    // LA MASCOTA: caracol minimalista de una sola línea gruesa.
    // La concha es una espiral que baja y se convierte en el cuerpo,
    // que sube al final como cuello con dos antenas.
    // Origen (0,0) = centro del dibujo; mide unos 100 x 60 unidades.
    // =====================================================
    internal static class SnailArt
    {
        static void Sparkle(Graphics g, float x, float y, float r, Color c)
        {
            using (var pen = new Pen(Theme.WithA(c, 0.9f), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, x - r, y, x + r, y);
                g.DrawLine(pen, x, y - r, x, y + r);
            }
        }

        public static void Draw(Graphics g, float ox, float oy, float s, float t, SnailMood mood)
        {
            var st = g.Save();
            g.TranslateTransform(ox, oy + (float)Math.Sin(t * 1.6f) * 1.0f);
            g.ScaleTransform(s, s);

            Color ink = mood == SnailMood.Preocupado ? Theme.Alert : Theme.Lime;

            using (var pen = new Pen(ink, 6.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                // Concha: espiral que termina abajo, avanzando hacia la derecha
                const float cx = -8f, cy = -4f, R = 30f, r0 = 2.5f;
                double total = 2.0 * Math.PI * 2.15;
                double end = -Math.PI / 2.0;
                double start = end - total;
                var pts = new List<PointF>();
                for (double a = start; a < end; a += 0.18)
                {
                    double k = (a - start) / total;
                    double r = r0 + (R - r0) * k;
                    pts.Add(new PointF(cx + (float)(r * Math.Cos(a)), cy - (float)(r * Math.Sin(a))));
                }
                pts.Add(new PointF(cx, cy + R));
                g.DrawCurve(pen, pts.ToArray());

                // Cuerpo: cola, suelo y cuello
                using (var body = new GraphicsPath())
                {
                    body.AddLine(-44f, 26f, 22f, 26f);
                    body.AddBezier(22f, 26f, 36f, 26f, 38f, 18f, 38f, 6f);
                    body.AddLine(38f, 6f, 38f, -14f);
                    g.DrawPath(pen, body);
                }

                // Antenas
                float w1 = (float)Math.Sin(t * 2.4f) * 2.5f;
                float w2 = (float)Math.Sin(t * 2.4f + 1.8f) * 2.5f;
                g.DrawLine(pen, 38f, -14f, 31f + w1, -28f);
                g.DrawLine(pen, 38f, -14f, 45f + w2, -28f);
            }

            if (mood == SnailMood.Preocupado)
            {
                float dy = (float)((t * 12.0) % 14.0) * 0.3f;
                using (var b = new SolidBrush(Color.FromArgb(210, Theme.Aqua)))
                    g.FillEllipse(b, 54f, -14f + dy, 5f, 7f);
            }
            else if (mood == SnailMood.Trabajando)
            {
                Sparkle(g, -36f, -34f, 5f + (float)Math.Sin(t * 5.0) * 1.5f, Theme.Lime);
                Sparkle(g, 14f, -36f, 4f + (float)Math.Cos(t * 4.4) * 1.5f, Color.White);
            }

            g.Restore(st);
        }
    }
}
