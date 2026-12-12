using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Invernadero
{
    // =====================================================
    // BASE: control con fondo transparente y animación por demanda
    // =====================================================
    internal abstract class GlassControl : Control
    {
        readonly Timer anim = new Timer { Interval = 33 };

        protected GlassControl()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            anim.Tick += (s, e) =>
            {
                bool keep = Step();
                Invalidate();
                if (!keep) anim.Stop();
            };
        }

        protected void Animate()
        {
            if (!anim.Enabled) anim.Start();
        }

        // Devuelve true mientras la animación deba seguir corriendo
        protected abstract bool Step();

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    // =====================================================
    // BOTON VERDE con hover, pulsación y efecto de onda
    // =====================================================
    internal class GreenButton : GlassControl
    {
        public bool Secondary { get; set; }
        float hv, rip = 1f;
        bool hover, down;
        Point ripPt;

        public GreenButton()
        {
            Cursor = Cursors.Hand;
            Size = new Size(160, 44);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Animate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; rip = 0f; ripPt = e.Location; Animate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { down = false; Animate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override bool Step()
        {
            float tg = hover ? 1f : 0f;
            hv += (tg - hv) * 0.22f;
            if (Math.Abs(tg - hv) < 0.01f) hv = tg;
            if (rip < 1f) rip = Math.Min(1f, rip + 0.05f);
            return hv != tg || rip < 1f;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            float inset = down ? 2f : 0f;
            var r = new RectangleF(0.5f + inset, 0.5f + inset, Width - 1.5f - 2 * inset, Height - 1.5f - 2 * inset);
            using (var path = Theme.Round(r, Math.Min(r.Height / 2f, 22f)))
            {
                if (Secondary)
                {
                    using (var b = new SolidBrush(Color.FromArgb((int)(26 + 36 * hv), 255, 255, 255))) g.FillPath(b, path);
                    using (var pen = new Pen(Color.FromArgb((int)(70 + 90 * hv), Theme.Leaf), 1.2f)) g.DrawPath(pen, path);
                }
                else
                {
                    Color c1 = Theme.Mix(Color.FromArgb(24, 122, 68), Color.White, 0.18f * hv);
                    Color c2 = Theme.Mix(Color.FromArgb(122, 222, 132), Color.White, 0.22f * hv);
                    using (var b = new LinearGradientBrush(r, c1, c2, 0f)) g.FillPath(b, path);
                }

                if (rip < 1f)
                {
                    var st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    float rad = rip * Width * 1.1f;
                    using (var b = new SolidBrush(Color.FromArgb((int)(90 * (1f - rip)), 255, 255, 255)))
                        g.FillEllipse(b, ripPt.X - rad, ripPt.Y - rad, rad * 2, rad * 2);
                    g.Restore(st);
                }

                if (!Enabled)
                    using (var b = new SolidBrush(Color.FromArgb(130, 8, 28, 18))) g.FillPath(b, path);
            }
            Color tc = Secondary ? Theme.Txt : Color.FromArgb(4, 36, 20);
            Font f = Theme.F(10f, FontStyle.Bold);
            Theme.Str(g, Text, f, tc, 0, (Height - f.Height) / 2f, StringAlignment.Center, Width);
        }
    }

    // =====================================================
    // SLIDER DE PARAMETRO con movimiento suavizado
    // =====================================================
    internal class ParamSlider : GlassControl
    {
        public string Title { get; set; } = "";
        public int Min { get; set; } = 0;
        public int Max { get; set; } = 100;
        public int Step_ { get; set; } = 1;
        public Func<int, string> Format { get; set; } = v => v.ToString();

        int val;
        float shown, hk;
        bool hover, drag;

        public ParamSlider()
        {
            Cursor = Cursors.Hand;
            Size = new Size(340, 48);
        }

        public int Value
        {
            get { return val; }
            set { Apply(value); shown = val; Invalidate(); }
        }

        public void AnimateTo(int v) { Apply(v); Animate(); }

        void Apply(int v)
        {
            int s = Math.Max(1, Step_);
            v = Min + (int)Math.Round((v - Min) / (double)s) * s;
            v = Math.Max(Min, Math.Min(Max, v));
            val = v;
        }

        float X0 { get { return 10f; } }
        float X1 { get { return Width - 10f; } }

        void FromMouse(int x)
        {
            float f = (x - X0) / Math.Max(1f, X1 - X0);
            f = Math.Max(0f, Math.Min(1f, f));
            Apply((int)Math.Round(Min + f * (Max - Min)));
            Animate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Animate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { drag = true; FromMouse(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) FromMouse(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; Animate(); base.OnMouseUp(e); }

        protected override bool Step()
        {
            shown += (val - shown) * 0.25f;
            if (Math.Abs(val - shown) < 0.02f) shown = val;
            float tg = (hover || drag) ? 1f : 0f;
            hk += (tg - hk) * 0.2f;
            if (Math.Abs(tg - hk) < 0.01f) hk = tg;
            return shown != val || hk != tg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);

            Theme.Str(g, Title, Theme.F(9.5f), Theme.Txt, 2, 1);
            Theme.Str(g, Format(val), Theme.F(10.5f, FontStyle.Bold), Theme.Lime, 0, 0, StringAlignment.Far, Width - 2);

            float ty = Height - 14f;
            float range = Math.Max(1, Max - Min);
            float f = (shown - Min) / range;
            float px = X0 + f * (X1 - X0);

            var track = new RectangleF(X0, ty - 3f, X1 - X0, 6f);
            using (var p = Theme.Round(track, 3f))
            using (var b = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
                g.FillPath(b, p);

            if (px - X0 > 2f)
            {
                var fillR = new RectangleF(X0, ty - 3f, px - X0, 6f);
                using (var p = Theme.Round(fillR, 3f))
                using (var b = new LinearGradientBrush(new RectangleF(X0, ty - 3f, Math.Max(2f, X1 - X0), 6f), Theme.Emerald, Theme.Lime, 0f))
                    g.FillPath(b, p);
            }

            float kr = 8f + 3f * hk;
            using (var glow = new SolidBrush(Color.FromArgb((int)(46 * hk), Theme.Lime)))
                g.FillEllipse(glow, px - kr - 5, ty - kr - 5, (kr + 5) * 2, (kr + 5) * 2);
            using (var kb = new SolidBrush(Color.FromArgb(234, 250, 238)))
                g.FillEllipse(kb, px - kr, ty - kr, kr * 2, kr * 2);
            using (var kp = new Pen(Theme.Emerald, 2f))
                g.DrawEllipse(kp, px - kr + 3, ty - kr + 3, (kr - 3) * 2, (kr - 3) * 2);
        }
    }

    // =====================================================
    // TARJETA CON TITULO (contenedor)
    // =====================================================
    internal class CardPanel : Panel
    {
        public string Title { get; set; } = "";

        public CardPanel()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected virtual void PaintCard(Graphics g, GraphicsPath path)
        {
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, path);
        }

        protected virtual void PaintOverlay(Graphics g) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 20f))
            {
                PaintCard(g, path);
                using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f)) g.DrawPath(pen, path);
            }
            if (Title.Length > 0)
                Theme.Str(g, Title.ToUpperInvariant(), Theme.F(9f, FontStyle.Bold), Theme.Muted, 20, 14);
            PaintOverlay(g);
        }
    }

    // =====================================================
    // ESCENARIO: tarjeta de parámetros con planta de fondo
    // =====================================================
    internal class PlantStage : CardPanel
    {
        PlantKind cur = PlantKind.None, prev = PlantKind.None;
        float fade = 1f, time;
        string toast = "";
        float toastT;
        readonly Timer timer = new Timer { Interval = 40 };

        public string ProfileName { get; set; } = "";

        public PlantKind Plant
        {
            get { return cur; }
            set
            {
                if (value == cur) return;
                prev = cur; cur = value; fade = 0f;
                Invalidate();
            }
        }

        public PlantStage()
        {
            Title = "Parámetros de cuidado";
            timer.Tick += (s, e) =>
            {
                time += 0.04f;
                if (fade < 1f) fade = Math.Min(1f, fade + 0.05f);
                if (toastT > 0f) toastT = Math.Max(0f, toastT - 0.012f);
                if (cur == PlantKind.None && fade >= 1f && toastT <= 0f) return;
                Invalidate();
            };
            timer.Start();
        }

        public void ShowToast(string text)
        {
            toast = text;
            toastT = 1f;
            Invalidate();
        }

        protected override void PaintCard(Graphics g, GraphicsPath path)
        {
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                       Theme.Card, Color.FromArgb(11, 36, 24), 90f))
                g.FillPath(b, path);

            var st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            if (prev != PlantKind.None && fade < 1f) DrawPlant(g, prev, 1f - fade);
            DrawPlant(g, cur, fade);
            g.Restore(st);
        }

        void DrawPlant(Graphics g, PlantKind k, float alpha)
        {
            if (k == PlantKind.None || alpha <= 0.01f) return;
            float u = Height * 0.80f;
            var st = g.Save();
            g.TranslateTransform(Width * 0.72f, Height - 6f);
            g.RotateTransform((float)Math.Sin(time) * 1.6f);
            using (var hb = new SolidBrush(Color.FromArgb((int)(20 * alpha), Theme.Leaf)))
                g.FillEllipse(hb, -0.42f * u, -0.86f * u, 0.84f * u, 0.84f * u);
            if (k == PlantKind.Jitomate) PlantArt.Jitomate(g, u, alpha, time);
            else PlantArt.Orquidea(g, u, alpha, time);
            g.Restore(st);
        }

        protected override void PaintOverlay(Graphics g)
        {
            float show = Math.Min(1f, toastT * 4f);
            if (ProfileName.Length > 0)
            {
                Theme.Str(g, "PERFIL · " + ProfileName.ToUpperInvariant(), Theme.F(9f, FontStyle.Bold),
                          Theme.WithA(Theme.Lime, 1f - show), 0, 14, StringAlignment.Far, Width - 20);
            }
            if (toastT > 0f)
            {
                var f = Theme.F(9.5f, FontStyle.Bold);
                float tw = g.MeasureString(toast, f).Width + 28f;
                float x = Width - 20f - tw;
                float y = 8f + (1f - show) * -10f;
                var r = new RectangleF(x, y, tw, 28f);
                using (var p = Theme.Round(r, 14f))
                using (var b = new SolidBrush(Theme.WithA(Theme.Emerald, 0.92f * show)))
                    g.FillPath(b, p);
                Theme.Str(g, toast, f, Theme.WithA(Color.FromArgb(4, 36, 20), show), x, y + 5, StringAlignment.Center, tw);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // =====================================================
    // TARJETA DE SENSOR (temperatura, humedad, luz)
    // =====================================================
    internal class SensorCard : GlassControl
    {
        public string Title { get; set; } = "";
        public string Unit { get; set; } = "";
        public double Min { get; set; }
        public double Max { get; set; } = 100;
        public int Decimals { get; set; } = 1;
        public SensorKind Kind { get; set; }
        public Color Accent { get; set; } = Theme.Lime;

        bool invalid;
        double target, shown;
        float t;
        readonly List<double> hist = new List<double>();

        public SensorCard()
        {
            Size = new Size(248, 124);
            Animate();
        }

        // Cuando el sensor no responde se muestra "--"
        public bool Invalid
        {
            get { return invalid; }
            set { invalid = value; Invalidate(); }
        }

        public void Seed(double v)
        {
            target = shown = v;
            hist.Clear();
            hist.Add(v);
        }

        public void SetValue(double v)
        {
            target = v;
            hist.Add(v);
            if (hist.Count > 40) hist.RemoveAt(0);
            Animate();
        }

        protected override bool Step()
        {
            shown += (target - shown) * 0.12;
            if (Math.Abs(target - shown) < 0.005) shown = target;
            t += 0.07f;
            return true;
        }

        static void DrawIcon(Graphics g, SensorKind kind, RectangleF r, Color c)
        {
            using (var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(c))
            {
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                if (kind == SensorKind.Temp)
                {
                    float tubeW = r.Width * 0.30f, d = r.Width * 0.62f;
                    var tube = new RectangleF(cx - tubeW / 2f, r.Y, tubeW, r.Height * 0.68f);
                    using (var p = Theme.Round(tube, tubeW / 2f)) g.DrawPath(pen, p);
                    g.FillEllipse(br, cx - d / 2f, r.Bottom - d, d, d);
                    using (var mp = new Pen(c, tubeW * 0.38f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(mp, cx, r.Bottom - d / 2f, cx, r.Y + r.Height * 0.32f);
                }
                else if (kind == SensorKind.Humidity)
                {
                    float w = r.Width * 0.9f, h = r.Height, x = cx, y = r.Y;
                    using (var p = new GraphicsPath())
                    {
                        p.AddBezier(x, y, x + w * 0.1f, y + h * 0.25f, x + w * 0.5f, y + h * 0.45f, x + w * 0.5f, y + h * 0.65f);
                        p.AddBezier(x + w * 0.5f, y + h * 0.65f, x + w * 0.5f, y + h * 0.9f, x + w * 0.25f, y + h, x, y + h);
                        p.AddBezier(x, y + h, x - w * 0.25f, y + h, x - w * 0.5f, y + h * 0.9f, x - w * 0.5f, y + h * 0.65f);
                        p.AddBezier(x - w * 0.5f, y + h * 0.65f, x - w * 0.5f, y + h * 0.45f, x - w * 0.1f, y + h * 0.25f, x, y);
                        p.CloseFigure();
                        using (var fb = new SolidBrush(Theme.WithA(c, 0.35f))) g.FillPath(fb, p);
                        g.DrawPath(pen, p);
                    }
                }
                else
                {
                    float rr = r.Width * 0.22f;
                    g.FillEllipse(br, cx - rr, cy - rr, rr * 2, rr * 2);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        float c0 = r.Width * 0.36f, c1 = r.Width * 0.5f;
                        g.DrawLine(pen, cx + (float)Math.Cos(a) * c0, cy + (float)Math.Sin(a) * c0,
                                        cx + (float)Math.Cos(a) * c1, cy + (float)Math.Sin(a) * c1);
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, 20f))
            {
                using (var b = new LinearGradientBrush(r, Theme.CardHi, Theme.Card, 90f)) g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f)) g.DrawPath(pen, path);
            }

            float pulse = 0.5f + 0.5f * (float)Math.Sin(t);
            var ic = new RectangleF(14, 14, 44, 44);
            using (var b = new SolidBrush(Theme.WithA(Accent, 0.16f))) g.FillEllipse(b, ic);
            using (var pen = new Pen(Theme.WithA(Accent, 0.25f + 0.35f * pulse), 1.5f)) g.DrawEllipse(pen, ic);
            DrawIcon(g, Kind, new RectangleF(14 + 11, 14 + 9, 22, 26), Accent);

            Theme.Str(g, Title.ToUpperInvariant(), Theme.F(8.5f, FontStyle.Bold), Theme.Muted, 66, 16);

            string v = invalid ? "--" : shown.ToString("F" + Decimals, CultureInfo.InvariantCulture);
            var vf = Theme.F(24f, FontStyle.Bold);
            Theme.Str(g, v, vf, invalid ? Theme.Muted : Theme.Txt, 62, 30);
            float vw = g.MeasureString(v, vf, PointF.Empty, StringFormat.GenericTypographic).Width;
            Theme.Str(g, Unit, Theme.F(11f, FontStyle.Bold), Accent, 68 + vw, 42);

            // Medidor circular
            var gr = new RectangleF(Width - 70, 12, 58, 58);
            using (var tp = new Pen(Color.FromArgb(32, 255, 255, 255), 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(tp, gr, 135, 270);
            float frac = (float)Math.Max(0.0, Math.Min(1.0, (shown - Min) / Math.Max(1e-9, Max - Min)));
            float sweep = invalid ? 0f : 270f * frac;
            if (sweep > 1f)
            {
                using (var gb = new LinearGradientBrush(gr, Accent, Theme.Lime, 45f))
                using (var fp = new Pen(gb, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(fp, gr, 135, sweep);
            }
            string pct = invalid ? "--" : ((int)Math.Round(frac * 100)).ToString() + "%";
            Theme.Str(g, pct, Theme.F(9f, FontStyle.Bold), Theme.Muted,
                      gr.X, gr.Y + gr.Height / 2f - 8, StringAlignment.Center, gr.Width);

            // Historial
            if (hist.Count >= 2 && !invalid)
            {
                float x0 = 16, x1 = Width - 16, y0 = 88, y1 = 108;
                double lo = double.MaxValue, hi = double.MinValue;
                foreach (double d in hist) { if (d < lo) lo = d; if (d > hi) hi = d; }
                if (hi - lo < 1e-6) { lo -= 1; hi += 1; }
                int n = hist.Count;
                var pts = new PointF[n];
                for (int i = 0; i < n; i++)
                    pts[i] = new PointF(x0 + (x1 - x0) * i / (n - 1), y1 - (float)((hist[i] - lo) / (hi - lo)) * (y1 - y0));
                var poly = new PointF[n + 2];
                Array.Copy(pts, poly, n);
                poly[n] = new PointF(x1, y1 + 2);
                poly[n + 1] = new PointF(x0, y1 + 2);
                using (var fb = new SolidBrush(Theme.WithA(Accent, 0.12f))) g.FillPolygon(fb, poly);
                using (var lp = new Pen(Theme.WithA(Accent, 0.9f), 2f) { LineJoin = LineJoin.Round })
                    g.DrawCurve(lp, pts, 0.4f);
            }
        }
    }

    // =====================================================
    // NIVEL DE AGUA: tanque animado (flotador)
    // =====================================================
    internal class LevelCard : GlassControl
    {
        public event EventHandler Clicked;

        bool critical;
        float fill = 0.78f, wave, pulse;

        public LevelCard()
        {
            Size = new Size(248, 124);
            Animate();
        }

        public bool Critical
        {
            get { return critical; }
            set { critical = value; }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Clicked != null)
                Clicked(this, EventArgs.Empty);
            base.OnMouseUp(e);
        }

        protected override bool Step()
        {
            float tg = critical ? 0.12f : 0.78f;
            fill += (tg - fill) * 0.08f;
            wave += 0.16f;
            pulse += 0.12f;
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color c = critical ? Theme.Alert : Theme.Aqua;

            using (var path = Theme.Round(r, 20f))
            {
                using (var b = new LinearGradientBrush(r, Theme.Mix(Theme.CardHi, c, critical ? 0.12f : 0f), Theme.Card, 90f))
                    g.FillPath(b, path);
                float bo = critical ? 0.25f + 0.45f * (0.5f + 0.5f * (float)Math.Sin(pulse)) : 0.12f;
                using (var pen = new Pen(Theme.WithA(c, bo), 1.2f)) g.DrawPath(pen, path);
            }

            // Tanque
            var tank = new RectangleF(18, 16, 46, 82);
            using (var p = Theme.Round(tank, 11f))
            {
                var st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                float level = tank.Bottom - fill * tank.Height;
                var pts = new List<PointF>();
                for (float x = tank.X; x <= tank.Right + 1f; x += 2f)
                    pts.Add(new PointF(x, level + (float)Math.Sin(wave + x * 0.25f) * 2.2f));
                pts.Add(new PointF(tank.Right + 1f, tank.Bottom + 1f));
                pts.Add(new PointF(tank.X, tank.Bottom + 1f));
                float a = 0.55f + (critical ? 0.2f * (float)Math.Sin(pulse) : 0f);
                using (var b = new SolidBrush(Theme.WithA(c, a))) g.FillPolygon(b, pts.ToArray());
                g.Restore(st);
                using (var pen = new Pen(Theme.WithA(c, 0.9f), 2f)) g.DrawPath(pen, p);
            }
            float markY = tank.Bottom - 0.2f * tank.Height;
            using (var dp = new Pen(Theme.WithA(Theme.Alert, 0.6f), 1.2f) { DashStyle = DashStyle.Dash })
                g.DrawLine(dp, tank.X + 4, markY, tank.Right - 4, markY);

            Theme.Str(g, "NIVEL DE AGUA", Theme.F(8.5f, FontStyle.Bold), Theme.Muted, 78, 16);
            Theme.Str(g, critical ? "¡Crítico!" : "Normal", Theme.F(17f, FontStyle.Bold), c, 77, 34);
            Theme.Wrap(g, critical ? "Rellena el tanque. La bomba está bloqueada." : "El tanque tiene agua suficiente.",
                       Theme.F(9f), Theme.Muted, new RectangleF(78, 66, 158, 44));
        }
    }

    // =====================================================
    // TARJETA DE PERFIL PREDETERMINADO
    // =====================================================
    internal class PresetCard : GlassControl
    {
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public PlantKind Kind { get; set; }
        public event EventHandler Chosen;

        bool selected, hover;
        float sel, hv;

        public PresetCard()
        {
            Cursor = Cursors.Hand;
            Size = new Size(228, 68);
        }

        public bool Selected
        {
            get { return selected; }
            set { selected = value; Animate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Animate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Chosen != null)
                Chosen(this, EventArgs.Empty);
            base.OnMouseUp(e);
        }

        protected override bool Step()
        {
            float s = selected ? 1f : 0f, h = hover ? 1f : 0f;
            sel += (s - sel) * 0.18f; if (Math.Abs(s - sel) < 0.01f) sel = s;
            hv += (h - hv) * 0.2f; if (Math.Abs(h - hv) < 0.01f) hv = h;
            return sel != s || hv != h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color baseC = Color.FromArgb(20, 58, 39);
            Color fillC = Theme.Mix(Theme.Mix(baseC, Theme.Emerald, 0.22f * sel), Color.White, 0.04f * hv);
            using (var path = Theme.Round(r, 16f))
            {
                using (var b = new SolidBrush(fillC)) g.FillPath(b, path);
                using (var pen = new Pen(Theme.WithA(Theme.Lime, 0.12f + 0.7f * sel), 1.2f)) g.DrawPath(pen, path);
            }

            // Icono
            var ic = new RectangleF(14, 12, 44, 44);
            using (var b = new SolidBrush(Theme.WithA(Theme.Lime, 0.10f + 0.10f * sel))) g.FillEllipse(b, ic);
            Color stroke = Theme.WithA(Theme.Leaf, 0.9f);
            Color fill = Theme.WithA(Theme.Leaf, 0.22f);
            float cx = 36, cy = 34;
            if (Kind == PlantKind.Jitomate)
            {
                PlantArt.Tomato(g, cx, cy + 3, 11f, stroke, fill, 1.6f);
            }
            else if (Kind == PlantKind.Orquidea)
            {
                PlantArt.OrchidFlower(g, cx, cy, 13f, stroke, fill, 1.3f);
            }
            else
            {
                using (var pen = new Pen(stroke, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (var kb = new SolidBrush(stroke))
                {
                    float[] ys = { cy - 8, cy, cy + 8 };
                    float[] ks = { cx - 4, cx + 5, cx - 1 };
                    for (int i = 0; i < 3; i++)
                    {
                        g.DrawLine(pen, cx - 11, ys[i], cx + 11, ys[i]);
                        g.FillEllipse(kb, ks[i] - 3, ys[i] - 3, 6, 6);
                    }
                }
            }

            Theme.Str(g, Title, Theme.F(12f, FontStyle.Bold), Theme.Txt, 70, 12);
            Theme.Str(g, Subtitle, Theme.F(8.5f), Theme.Muted, 70, 36, StringAlignment.Near, Width - 70 - 38);

            // Marca de selección
            if (sel > 0.02f)
            {
                float d = 22f * sel;
                float x = Width - 34f + (22f - d) / 2f, y = Height / 2f - d / 2f;
                using (var b = new SolidBrush(Theme.WithA(Theme.Lime, sel))) g.FillEllipse(b, x, y, d, d);
                if (sel > 0.6f)
                    using (var pen = new Pen(Color.FromArgb(4, 36, 20), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, new[] { new PointF(Width - 28f, Height / 2f), new PointF(Width - 24.5f, Height / 2f + 3.5f), new PointF(Width - 18f, Height / 2f - 4f) });
            }
        }
    }

    // =====================================================
    // ACTUADOR (ventilador, regadera, lámpara UV)
    // El tile no cambia solo al hacer clic: avisa con Clicked y el
    // formulario decide (envía la orden al PIC o simula en modo demo).
    // =====================================================
    internal class ActuatorTile : GlassControl
    {
        public ActuatorKind Kind { get; set; }
        public string Title { get; set; } = "";
        public Color Accent { get; set; } = Theme.Lime;
        public event EventHandler Clicked;

        bool on, manual, hover;
        float k, speed, angle, tt, hv;
        readonly float[] ph = new float[10];

        public ActuatorTile()
        {
            Cursor = Cursors.Hand;
            Size = new Size(212, 100);
            for (int i = 0; i < ph.Length; i++) ph[i] = i / 10f;
        }

        public bool On { get { return on; } }

        // true = el usuario lo controla; false = lo decide el PIC
        public bool Manual
        {
            get { return manual; }
            set { manual = value; Invalidate(); }
        }

        public void SetOn(bool value)
        {
            if (on == value) return;
            on = value;
            Animate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Animate(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location) && Clicked != null)
                Clicked(this, EventArgs.Empty);
            base.OnMouseUp(e);
        }

        protected override bool Step()
        {
            float tg = on ? 1f : 0f;
            k += (tg - k) * 0.14f; if (Math.Abs(tg - k) < 0.004f) k = tg;
            speed += (tg * 16f - speed) * 0.07f; if (speed < 0.05f && !on) speed = 0f;
            angle = (angle + speed) % 360f;
            tt += 0.06f;
            if (k > 0.02f)
                for (int i = 0; i < ph.Length; i++) ph[i] = (ph[i] + 0.025f + (i % 3) * 0.006f) % 1f;
            float hg = hover ? 1f : 0f;
            hv += (hg - hv) * 0.2f; if (Math.Abs(hg - hv) < 0.01f) hv = hg;
            return on || k > 0f || speed > 0f || hv != hg;
        }

        void DrawFan(Graphics g, float cx, float cy)
        {
            Color c = Theme.Mix(Color.FromArgb(70, 120, 96), Accent, 0.35f + 0.65f * k);
            using (var ring = new Pen(Theme.Mix(Theme.Muted, Accent, k), 2.5f)) g.DrawEllipse(ring, cx - 34, cy - 34, 68, 68);
            using (var br = new SolidBrush(Theme.WithA(c, 0.85f)))
            {
                for (int i = 0; i < 4; i++)
                {
                    using (var p = PlantArt.Lens(cx, cy, angle + 90f * i, 22f, 29f))
                        g.FillPath(br, p);
                }
                g.FillEllipse(br, cx - 5, cy - 5, 10, 10);
            }
        }

        void DrawSprinkler(Graphics g, float cx, float cy)
        {
            Color c = Theme.Mix(Theme.Muted, Accent, k);
            using (var pen = new Pen(c, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, cx, cy - 46, cx, cy - 28);
            using (var dome = new GraphicsPath())
            using (var br = new SolidBrush(c))
            {
                dome.AddArc(cx - 24, cy - 40, 48, 28, 180, 180);
                dome.CloseFigure();
                g.FillPath(br, dome);
            }
            using (var dp = new Pen(Theme.WithA(Accent, k), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = 0; i < ph.Length; i++)
                {
                    float spread = ((i % 5) - 2) / 2f;
                    float p = ph[i];
                    float x = cx + spread * (8f + p * 28f);
                    float y = cy - 24f + p * 66f;
                    dp.Color = Color.FromArgb((int)(255 * k * (1f - p)), Accent);
                    g.DrawLine(dp, x, y, x + spread * 1.6f, y + 7f);
                }
            }
        }

        void DrawUv(Graphics g, float cx, float cy)
        {
            float by = cy - 8f;
            float glow = k * (0.55f + 0.45f * (float)Math.Sin(tt * 3f));
            for (int i = 3; i >= 1; i--)
            {
                float rr = 16f + i * 8f;
                using (var b = new SolidBrush(Theme.WithA(Accent, 0.07f * glow)))
                    g.FillEllipse(b, cx - rr, by - rr, rr * 2, rr * 2);
            }
            using (var neck = new SolidBrush(Color.FromArgb(96, 112, 104)))
                g.FillRectangle(neck, cx - 7, by + 13, 14, 12);
            using (var bulb = new SolidBrush(Theme.Mix(Color.FromArgb(70, 100, 84), Accent, k)))
                g.FillEllipse(bulb, cx - 15, by - 15, 30, 30);
            using (var pen = new Pen(Theme.WithA(Accent, k), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float wob = 3f * (float)Math.Sin(tt * 3f) * k;
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0 + Math.PI / 8.0;
                    float r0 = 22f + wob, r1 = 29f + wob;
                    g.DrawLine(pen, cx + (float)Math.Cos(a) * r0, by + (float)Math.Sin(a) * r0,
                                    cx + (float)Math.Cos(a) * r1, by + (float)Math.Sin(a) * r1);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color baseC = Color.FromArgb(22, 62, 42);
            Color fillC = Theme.Mix(Theme.Mix(baseC, Accent, 0.16f * k), Color.White, 0.04f * hv);
            using (var path = Theme.Round(r, 18f))
            {
                using (var b = new SolidBrush(fillC)) g.FillPath(b, path);
                using (var pen = new Pen(Theme.WithA(Accent, 0.14f + 0.65f * k), 1.2f)) g.DrawPath(pen, path);
            }

            var st = g.Save();
            g.TranslateTransform(48f, 50f);
            g.ScaleTransform(0.82f, 0.82f);
            if (Kind == ActuatorKind.Fan) DrawFan(g, 0, 0);
            else if (Kind == ActuatorKind.Sprinkler) DrawSprinkler(g, 0, 0);
            else DrawUv(g, 0, 0);
            g.Restore(st);

            Theme.Str(g, Title, Theme.F(12f, FontStyle.Bold), Theme.Txt, 100, 12);
            Theme.Str(g, k > 0.5f ? "ENCENDIDO" : "APAGADO", Theme.F(8.5f, FontStyle.Bold),
                      Theme.Mix(Theme.Muted, Accent, k), 100, 34);

            // Interruptor
            var tr = new RectangleF(100, 58, 56, 26);
            using (var p = Theme.Round(tr, 13f))
            using (var b = new SolidBrush(Theme.Mix(Color.FromArgb(38, 84, 60), Accent, k)))
                g.FillPath(b, p);
            float kx = tr.X + 3f + k * 30f;
            using (var kb = new SolidBrush(Color.FromArgb(240, 252, 244)))
                g.FillEllipse(kb, kx, tr.Y + 3f, 20f, 20f);

            // Etiqueta AUTO / MANUAL
            var chip = new RectangleF(162, 62, 44, 18);
            Color cc = manual ? Theme.Amber : Theme.Lime;
            using (var p = Theme.Round(chip, 9f))
            using (var b = new SolidBrush(Theme.WithA(cc, manual ? 0.22f : 0.12f)))
                g.FillPath(b, p);
            Theme.Str(g, manual ? "MANUAL" : "AUTO", Theme.F(7f, FontStyle.Bold),
                      manual ? Theme.Amber : Theme.Muted, chip.X, chip.Y + 3, StringAlignment.Center, chip.Width);
        }
    }

    // =====================================================
    // FONDO ANIMADO + ENCABEZADO CON LA MASCOTA
    // =====================================================
    internal class BackdropPanel : Panel
    {
        public string NameBold { get; set; } = "";
        public string NameLight { get; set; } = "";
        public string StatusText { get; set; } = "";
        public Color StatusColor { get; set; } = Theme.Amber;
        public SnailMood Mood { get; set; } = SnailMood.Feliz;

        string message = "";
        int shown;

        // Lo que "dice" la mascota; se escribe letra por letra
        public string Message
        {
            get { return message; }
            set
            {
                string v = value ?? "";
                if (v == message) return;
                message = v;
                shown = 0;
            }
        }

        const int HeaderH = 96;
        readonly Timer timer = new Timer { Interval = 33 };
        float t;
        readonly float[] fx = new float[18], fy0 = new float[18], fv = new float[18], fp = new float[18];

        public BackdropPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            var rnd = new Random(7);
            for (int i = 0; i < fx.Length; i++)
            {
                fx[i] = rnd.Next(0, 1088);
                fy0[i] = rnd.Next(8, HeaderH - 8);
                fv[i] = 0.15f + (float)rnd.NextDouble() * 0.35f;
                fp[i] = (float)rnd.NextDouble() * 6.28f;
            }
            timer.Tick += (s, e) =>
            {
                t += 0.033f;
                for (int i = 0; i < fx.Length; i++)
                {
                    fx[i] += fv[i];
                    if (fx[i] > Width + 4) fx[i] = -4;
                }
                if (shown < message.Length) shown++;
                Invalidate(new Rectangle(0, 0, Width, HeaderH + 4));
            };
            timer.Start();
        }

        void Frond(Graphics g, float ox, float oy, float angleDeg, float len, float bend, float phase, int alpha)
        {
            int n = 14;
            var pts = new PointF[n + 1];
            double a = (angleDeg + (float)Math.Sin(t * 0.8f + phase) * 3f) * Math.PI / 180.0;
            float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
            float px = -dy, py = dx;
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                pts[i] = new PointF(ox + dx * len * u + px * bend * len * u * u,
                                    oy + dy * len * u + py * bend * len * u * u);
            }
            using (var pen = new Pen(Color.FromArgb(alpha, 40, 150, 88), 2f))
                g.DrawCurve(pen, pts);
            using (var br = new SolidBrush(Color.FromArgb(alpha, 34, 128, 76)))
            {
                for (int i = 2; i <= n; i++)
                {
                    float tx = pts[i].X - pts[i - 1].X, ty = pts[i].Y - pts[i - 1].Y;
                    float th = (float)(Math.Atan2(ty, tx) * 180.0 / Math.PI);
                    float u = i / (float)n;
                    float ll = len * 0.20f * (1f - 0.65f * u);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        using (var p = PlantArt.Lens(pts[i].X, pts[i].Y, th + s * 62f + 90f, ll * 0.45f, ll))
                            g.FillPath(br, p);
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            var g = e.Graphics;
            Theme.Quality(g);

            using (var br = new LinearGradientBrush(ClientRectangle, Theme.BgTop, Theme.BgBottom, 90f))
                g.FillRectangle(br, ClientRectangle);

            // Decoración animada (solo en el encabezado)
            var st = g.Save();
            g.SetClip(new Rectangle(0, 0, Width, HeaderH), CombineMode.Intersect);
            Frond(g, Width + 20, 26, 172f, 300, -0.08f, 3.1f, 60);
            Frond(g, Width + 20, 6, 152f, 220, -0.12f, 4.4f, 40);
            Frond(g, -20, 70, -8f, 260, 0.08f, 0f, 50);
            for (int i = 0; i < fx.Length; i++)
            {
                float y = fy0[i] + (float)Math.Sin(t * 1.4f + fp[i]) * 6f;
                float a = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(t * 2f + fp[i]));
                using (var gb = new SolidBrush(Theme.WithA(Theme.Lime, 0.10f * a)))
                    g.FillEllipse(gb, fx[i] - 6, y - 6, 12, 12);
                using (var cb = new SolidBrush(Theme.WithA(Theme.Lime, 0.75f * a)))
                    g.FillEllipse(cb, fx[i] - 1.5f, y - 1.5f, 3, 3);
            }
            g.Restore(st);

            // Mascota
            SnailArt.Draw(g, 70f, 60f, 1.0f, t, Mood);

            // Nombre
            var nf = Theme.F(17f, FontStyle.Bold);
            var nl = Theme.F(17f);
            Theme.Str(g, NameBold, nf, Theme.Txt, 148, 8);
            float nw = g.MeasureString(NameBold, nf, PointF.Empty, StringFormat.GenericTypographic).Width;
            Theme.Str(g, NameLight, nl, Theme.Lime, 154 + nw, 8);

            // Globo de diálogo
            float bw = Math.Min(560f, Width - 148f - 330f);
            var bubble = new RectangleF(148, 38, bw, 44);
            using (var p = Theme.Round(bubble, 14f))
            using (var b = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
            using (var pen = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            using (var b = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
                g.FillPolygon(b, new[] { new PointF(149, 52), new PointF(136, 60), new PointF(149, 68) });
            string txt = message.Substring(0, Math.Min(shown, message.Length));
            var mf = Theme.F(10.5f);
            Theme.Str(g, txt, mf, Theme.Txt, 164, 38 + (44 - mf.Height) / 2f, StringAlignment.Near, bw - 28);

            // Estado de conexión
            var sf = Theme.F(9.5f, FontStyle.Bold);
            float sw = g.MeasureString(StatusText, sf).Width + 40f;
            var pr = new RectangleF(Width - 24f - sw, 16f, sw, 28f);
            using (var p = Theme.Round(pr, 14f))
            using (var b = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                g.FillPath(b, p);
            float pulse = 0.5f + 0.5f * (float)Math.Sin(t * 3f);
            using (var db = new SolidBrush(Theme.WithA(StatusColor, 0.5f + 0.5f * pulse)))
                g.FillEllipse(db, pr.X + 12f, pr.Y + 10f, 8f, 8f);
            Theme.Str(g, StatusText, sf, StatusColor, pr.X + 26f, pr.Y + 5f);

            // Reloj
            var now = DateTime.Now;
            Theme.Str(g, now.ToString("HH:mm:ss"), Theme.F(16f, FontStyle.Bold), Theme.Txt, 0, 48, StringAlignment.Far, Width - 26);
            string date = now.ToString("dddd d 'de' MMMM", CultureInfo.GetCultureInfo("es-MX"));
            if (date.Length > 0) date = char.ToUpper(date[0]) + date.Substring(1);
            Theme.Str(g, date, Theme.F(9f), Theme.Muted, 0, 72, StringAlignment.Far, Width - 26);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // =====================================================
    // SELECTOR DE PUERTO: reemplaza al ComboBox de Windows (sin bordes blancos)
    // =====================================================
    internal class PortPicker : GlassControl
    {
        readonly List<string> items = new List<string>();
        int sel = -1;
        float hv;
        bool hover, open;
        ToolStripDropDown drop;

        public PortPicker()
        {
            Cursor = Cursors.Hand;
            Size = new Size(176, 32);
            TabStop = false;
        }

        public IList<string> Items { get { return items; } }
        public int SelectedIndex
        {
            get { return sel; }
            set { sel = (value >= 0 && value < items.Count) ? value : -1; Invalidate(); }
        }
        public string SelectedItem
        {
            get { return sel >= 0 && sel < items.Count ? items[sel] : null; }
            set { SelectedIndex = items.IndexOf(value); }
        }

        public void SetItems(IEnumerable<string> names)
        {
            items.Clear();
            items.AddRange(names);
            if (sel >= items.Count) sel = -1;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Animate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled || items.Count == 0) return;
            ShowList();
        }

        void ShowList()
        {
            drop = new ToolStripDropDown { AutoClose = true, BackColor = Color.FromArgb(18, 52, 36), Padding = Padding.Empty };
            drop.Renderer = new DarkRenderer();
            for (int i = 0; i < items.Count; i++)
            {
                int idx = i;
                var it = new ToolStripMenuItem(items[i])
                {
                    ForeColor = Color.White,
                    BackColor = Color.FromArgb(18, 52, 36),
                    Font = Theme.F(10f),
                    AutoSize = false,
                    Size = new Size(Width, 30),
                    Checked = false
                };
                it.Click += (s, e) => { SelectedIndex = idx; OnSelectedChanged(); };
                drop.Items.Add(it);
            }
            drop.Closed += (s, e) => { open = false; Invalidate(); };
            open = true;
            Invalidate();
            drop.Show(this, new Point(0, Height + 2));
        }

        public event EventHandler SelectedChanged;
        void OnSelectedChanged() { var h = SelectedChanged; if (h != null) h(this, EventArgs.Empty); }

        protected override bool Step()
        {
            float tg = hover ? 1f : 0f;
            hv += (tg - hv) * 0.22f;
            if (Math.Abs(tg - hv) < 0.01f) hv = tg;
            return hv != tg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, Height / 2f))
            {
                using (var b = new SolidBrush(Color.FromArgb((int)(34 + 30 * hv + (open ? 20 : 0)), 255, 255, 255))) g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb((int)(70 + 90 * hv), Theme.Leaf), 1.2f)) g.DrawPath(pen, path);
                if (!Enabled)
                    using (var b = new SolidBrush(Color.FromArgb(110, 8, 28, 18))) g.FillPath(b, path);
            }
            string txt = SelectedItem ?? "Sin puertos";
            Font f = Theme.F(10f, FontStyle.Bold);
            Theme.Str(g, txt, f, SelectedItem == null ? Theme.Muted : Theme.Txt, 16, (Height - f.Height) / 2f);

            // flecha
            float cx = Width - 20, cy = Height / 2f + (open ? -1.5f : 1f), d = open ? -1f : 1f;
            using (var pen = new Pen(Theme.Lime, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2 * d), new PointF(cx, cy + 2 * d), new PointF(cx + 4, cy - 2 * d) });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && drop != null) drop.Dispose();
            base.Dispose(disposing);
        }

        class DarkRenderer : ToolStripProfessionalRenderer
        {
            public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(Theme.Leaf)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Selected ? Color.FromArgb(4, 36, 20) : Color.White;
                base.OnRenderItemText(e);
            }
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Theme.Lime; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.Lime; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.Lime; } }
            public override Color MenuItemBorder { get { return Theme.Lime; } }
            public override Color ToolStripDropDownBackground { get { return Color.FromArgb(18, 52, 36); } }
            public override Color ImageMarginGradientBegin { get { return Color.FromArgb(18, 52, 36); } }
            public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(18, 52, 36); } }
            public override Color ImageMarginGradientEnd { get { return Color.FromArgb(18, 52, 36); } }
        }
    }
}
