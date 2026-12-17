using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ServerPanel
{
    // The panel's artwork, all drawn in code and matching Calamity Launcher: a night sky with a red moon and a
    // falling star, and a serif wordmark. Nothing here comes from the game.
    internal static class Art
    {
        private static readonly string[] SerifFonts = { "Palatino Linotype", "Constantia", "Georgia", "Times New Roman" };
        private static FontFamily serif;

        public static FontFamily Serif()
        {
            if (serif != null) return serif;
            foreach (string name in SerifFonts)
            {
                try
                {
                    FontFamily family = new FontFamily(name);
                    if (family.IsStyleAvailable(FontStyle.Regular) && family.IsStyleAvailable(FontStyle.Bold)) return serif = family;
                }
                catch (ArgumentException)
                {
                    // Not installed: try the next.
                }
            }
            return serif = FontFamily.GenericSerif;
        }

        // Sky gradient and stars filling the rectangle; the same stars every time for the same size.
        public static void DrawSky(Graphics g, Rectangle area)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush sky = new LinearGradientBrush(area, Color.FromArgb(10, 13, 24), Color.FromArgb(24, 30, 50), LinearGradientMode.Vertical))
                g.FillRectangle(sky, area);

            Random random = new Random(1010);
            int count = Math.Max(30, area.Width * area.Height / 900);
            for (int i = 0; i < count; i++)
            {
                float x = area.Left + (float)random.NextDouble() * area.Width;
                float y = area.Top + (float)random.NextDouble() * area.Height;
                float size = 0.6f + (float)random.NextDouble() * (i % 9 == 0 ? 1.6f : 0.8f);
                int alpha = 60 + random.Next(160);
                using (SolidBrush star = new SolidBrush(Color.FromArgb(alpha, 230, 226, 214)))
                    g.FillEllipse(star, x, y, size, size);
            }
        }

        // A falling star from tail to head, brightest at its head.
        public static void DrawMeteor(Graphics g, PointF head, PointF tail, float scale)
        {
            using (LinearGradientBrush trail = new LinearGradientBrush(tail, head, Color.FromArgb(0, 255, 170, 90), Color.FromArgb(220, 255, 200, 140)))
            using (Pen pen = new Pen(trail, 2.2f * scale))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, tail, head);
            }
            FillGlow(g, head, 7 * scale, Color.FromArgb(200, 255, 210, 150));
            using (SolidBrush core = new SolidBrush(Color.FromArgb(255, 255, 240, 210)))
                g.FillEllipse(core, head.X - 1.6f * scale, head.Y - 1.6f * scale, 3.2f * scale, 3.2f * scale);
        }

        public static void DrawMoon(Graphics g, PointF centre, float radius)
        {
            FillGlow(g, centre, radius * 1.75f, Color.FromArgb(90, 200, 60, 30));

            RectangleF disc = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(disc);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterPoint = new PointF(centre.X - radius * 0.35f, centre.Y - radius * 0.35f);
                    brush.CenterColor = Color.FromArgb(232, 104, 60);
                    brush.SurroundColors = new[] { Color.FromArgb(110, 26, 18) };
                    g.FillPath(brush, path);
                }

                Region old = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                float[,] craters = { { -0.30f, -0.18f, 0.22f }, { 0.28f, 0.30f, 0.15f }, { 0.10f, -0.45f, 0.10f }, { -0.05f, 0.42f, 0.09f }, { 0.48f, -0.12f, 0.08f } };
                using (SolidBrush crater = new SolidBrush(Color.FromArgb(60, 70, 12, 8)))
                {
                    for (int i = 0; i < craters.GetLength(0); i++)
                    {
                        float r = craters[i, 2] * radius;
                        g.FillEllipse(crater, centre.X + craters[i, 0] * radius - r, centre.Y + craters[i, 1] * radius - r, r * 2, r * 2);
                    }
                }
                using (GraphicsPath shadowPath = new GraphicsPath())
                {
                    shadowPath.AddEllipse(centre.X - radius * 0.6f, centre.Y - radius * 0.6f, radius * 2.4f, radius * 2.4f);
                    using (PathGradientBrush shadow = new PathGradientBrush(shadowPath))
                    {
                        shadow.CenterColor = Color.FromArgb(150, 20, 6, 6);
                        shadow.SurroundColors = new[] { Color.FromArgb(0, 20, 6, 6) };
                        shadow.CenterPoint = new PointF(centre.X + radius * 1.1f, centre.Y + radius * 1.1f);
                        g.FillPath(shadow, shadowPath);
                    }
                }
                g.Clip = old;
            }
        }

        public static void FillGlow(Graphics g, PointF centre, float radius, Color colour)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = colour;
                    brush.SurroundColors = new[] { Color.FromArgb(0, colour) };
                    g.FillPath(brush, path);
                }
            }
        }

        // Draws text letter by letter with extra spacing, filled with a vertical gradient. Returns the width used.
        public static float DrawSpacedText(Graphics g, string text, FontFamily family, float emSize, PointF origin, float spacing, Color top, Color bottom)
        {
            float width;
            using (GraphicsPath path = SpacedTextPath(g, text, family, FontStyle.Regular, emSize, origin, spacing, out width))
            {
                RectangleF bounds = path.GetBounds();
                if (bounds.Height > 0)
                {
                    using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(bounds.X, bounds.Y - 1, bounds.Width + 1, bounds.Height + 2), top, bottom, LinearGradientMode.Vertical))
                        g.FillPath(brush, path);
                }
                return width;
            }
        }

        // The outline of text laid out letter by letter with extra spacing; width is the advance used.
        public static GraphicsPath SpacedTextPath(Graphics g, string text, FontFamily family, FontStyle style, float emSize, PointF origin, float spacing, out float width)
        {
            GraphicsPath path = new GraphicsPath();
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (Font font = new Font(family, emSize, style, GraphicsUnit.Pixel))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float x = origin.X;
                foreach (char c in text)
                {
                    string letter = c.ToString();
                    path.AddString(letter, family, (int)style, emSize, new PointF(x, origin.Y), format);
                    x += g.MeasureString(letter, font, PointF.Empty, format).Width + spacing;
                }
                width = text.Length == 0 ? 0 : x - spacing - origin.X;
            }
            return path;
        }

        public static GraphicsPath RoundedRectangle(RectangleF r, float radius)
        {
            float d = Math.Max(1f, radius * 2);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // The strip across the top of the main window: night sky, the "Server Panel" wordmark with a 1.0 badge,
    // a light for each server, and the red moon with a falling star at the right.
    internal sealed class Banner : Control
    {
        private readonly FontFamily serif = Art.Serif();
        private readonly List<KeyValuePair<string, Color>> lights = new List<KeyValuePair<string, Color>>();
        public string Caption = "";

        public Banner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Height = 66;
        }

        // Sets the light shown for one server; repaints only when it changed.
        public void SetLight(string name, Color colour)
        {
            for (int i = 0; i < lights.Count; i++)
            {
                if (lights[i].Key != name) continue;
                if (lights[i].Value == colour) return;
                lights[i] = new KeyValuePair<string, Color>(name, colour);
                Invalidate();
                return;
            }
            lights.Add(new KeyValuePair<string, Color>(name, colour));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle area = ClientRectangle;
            Art.DrawSky(g, area);
            float scale = area.Height / 66f;

            // Moon and falling star at the right.
            float radius = 19 * scale;
            PointF centre = new PointF(area.Right - 52 * scale, area.Top + 32 * scale);
            Art.DrawMoon(g, centre, radius);
            PointF head = new PointF(centre.X - 74 * scale, centre.Y + 14 * scale);
            Art.DrawMeteor(g, head, new PointF(head.X + 50 * scale, head.Y - 22 * scale), 0.75f * scale);

            // Wordmark, badge and caption at the left.
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Color light = Color.FromArgb(246, 234, 200);
            Color deep = Color.FromArgb(196, 160, 82);
            float left = 20 * scale;
            float width = Art.DrawSpacedText(g, "SERVER PANEL", serif, 25 * scale, new PointF(left, 9 * scale), 3.2f * scale, light, deep);

            RectangleF badge = new RectangleF(left + width + 12 * scale, 13 * scale, 34 * scale, 19 * scale);
            using (GraphicsPath frame = Art.RoundedRectangle(badge, 3 * scale))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(120, 10, 12, 20)))
            using (Pen pen = new Pen(Theme.Gold, 1.1f * scale))
            {
                g.FillPath(fill, frame);
                g.DrawPath(pen, frame);
            }
            using (Font badgeFont = new Font(serif, 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush text = new SolidBrush(light))
            using (StringFormat centred = new StringFormat())
            {
                centred.Alignment = StringAlignment.Center;
                centred.LineAlignment = StringAlignment.Center;
                g.DrawString("1.0", badgeFont, text, badge, centred);
            }

            using (Font small = new Font(Font.FontFamily, 11 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush muted = new SolidBrush(Theme.Caption))
                g.DrawString(Caption, small, muted, left + 1 * scale, 42 * scale);

            // A light per server, right of centre, ending before the falling star.
            if (lights.Count == 0) return;
            using (Font label = new Font(serif, 12 * scale, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                float gap = 22 * scale, dot = 9 * scale;
                float total = 0;
                foreach (KeyValuePair<string, Color> l in lights)
                    total += dot + 7 * scale + g.MeasureString(l.Key.ToUpperInvariant(), label).Width + gap;
                float x = head.X - 40 * scale - total;
                float minX = left + width + 70 * scale;
                if (x < minX) return; // too narrow: the cards show the same thing
                float y = area.Top + area.Height / 2f;
                foreach (KeyValuePair<string, Color> l in lights)
                {
                    Art.FillGlow(g, new PointF(x + dot / 2, y), dot * 1.3f, Color.FromArgb(110, l.Value));
                    using (SolidBrush b = new SolidBrush(l.Value))
                        g.FillEllipse(b, x, y - dot / 2, dot, dot);
                    x += dot + 7 * scale;
                    string name = l.Key.ToUpperInvariant();
                    SizeF size = g.MeasureString(name, label);
                    using (SolidBrush t = new SolidBrush(Theme.Text))
                        g.DrawString(name, label, t, x, y - size.Height / 2);
                    x += size.Width + gap;
                }
            }
        }
    }
}
