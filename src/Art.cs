using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace ZodiarkManager
{
    // The panel's artwork, all drawn in code and matching Zodiark Launcher: a night sky with a red moon and a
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

        // ------------------------------------------------------------------ icon and installer pictures

        // The panel's own icon at one size: the red moon on a dark rounded square with a gold rim, like Zodiark
        // Launcher's, with three small gold lights below the moon for the three servers. Used where the game's
        // icon must not go: the installer and the copy of the panel it installs.
        public static Bitmap DrawIcon(int size)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float inset = size * 0.04f;
                RectangleF square = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);
                using (GraphicsPath rounded = RoundedRectangle(square, size * 0.2f))
                {
                    using (LinearGradientBrush back = new LinearGradientBrush(square, Color.FromArgb(14, 18, 32), Color.FromArgb(30, 38, 62), LinearGradientMode.Vertical))
                        g.FillPath(back, rounded);
                    Region old = g.Clip;
                    g.SetClip(rounded, CombineMode.Intersect);
                    DrawMoon(g, new PointF(size * 0.5f, size * 0.42f), size * 0.25f);
                    if (size >= 24)
                    {
                        float dot = size * 0.085f, gap = size * 0.07f;
                        float y = size * 0.78f;
                        float x = size * 0.5f - (3 * dot + 2 * gap) / 2f;
                        using (SolidBrush light = new SolidBrush(Theme.GoldLight))
                            for (int i = 0; i < 3; i++) g.FillEllipse(light, x + i * (dot + gap), y - dot / 2, dot, dot);
                    }
                    g.Clip = old;
                    using (Pen rim = new Pen(Theme.Gold, Math.Max(1f, size / 20f)))
                        g.DrawPath(rim, rounded);
                }
            }
            return bitmap;
        }

        // The icon as .ico file bytes (PNG images at 16 to 256 pixels).
        public static byte[] IconBytes()
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int size in sizes)
            {
                using (Bitmap bitmap = DrawIcon(size))
                using (MemoryStream png = new MemoryStream())
                {
                    bitmap.Save(png, ImageFormat.Png);
                    images.Add(png.ToArray());
                }
            }
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(images[i].Length);
                    writer.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) writer.Write(image);
                writer.Flush();
                return ms.ToArray();
            }
        }

        // The panel's own icon as an Icon, for the window when neither a built-in icon nor the game's is found.
        public static Icon PanelIcon()
        {
            try { return new Icon(new MemoryStream(IconBytes())); }
            catch (Exception) { return null; }
        }

        // Writes what the installer build needs into a folder: panel.ico, and the wizard's pictures
        // (wizard-NNN.bmp for the side panel, wizard-small-NNN.bmp for the corner) at 100% and 200%.
        // Used by build.bat, so no image file is kept in the repository.
        public static void WriteBuildArt(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "panel.ico"), IconBytes());
            foreach (int percent in new[] { 100, 200 })
            {
                float k = percent / 100f;
                using (Bitmap side = DrawWizardSide((int)(164 * k), (int)(314 * k)))
                    side.Save(Path.Combine(folder, "wizard-" + percent + ".bmp"), ImageFormat.Bmp);
                using (Bitmap small = DrawWizardSmall((int)(55 * k)))
                    small.Save(Path.Combine(folder, "wizard-small-" + percent + ".bmp"), ImageFormat.Bmp);
            }
        }

        // The tall picture on the installer's first and last pages: sky, moon and the wordmark.
        public static Bitmap DrawWizardSide(int width, int height)
        {
            Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            float k = width / 164f;
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Rectangle area = new Rectangle(0, 0, width, height);
                DrawSky(g, area);
                PointF centre = new PointF(width * 0.5f, height * 0.3f);
                DrawMoon(g, centre, 44 * k);
                PointF head = new PointF(width * 0.2f, height * 0.5f);
                DrawMeteor(g, head, new PointF(head.X + 46 * k, head.Y - 20 * k), 0.8f * k);

                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                FontFamily serif = Serif();
                Color light = Color.FromArgb(246, 234, 200);
                Color deep = Color.FromArgb(196, 160, 82);
                DrawCentred(g, "ZODIARK", serif, 22 * k, 2.5f * k, width, height * 0.62f + 2 * k, light, deep);
                DrawCentred(g, "MANAGER", serif, 12 * k, 6 * k, width, height * 0.62f + 32 * k, Theme.GoldLight, Theme.Gold);

                RectangleF badge = new RectangleF((width - 38 * k) / 2f, height * 0.62f + 56 * k, 38 * k, 22 * k);
                using (GraphicsPath frame = RoundedRectangle(badge, 3 * k))
                using (Pen pen = new Pen(Theme.Gold, 1.2f * k))
                    g.DrawPath(pen, frame);
                using (Font badgeFont = new Font(serif, 13 * k, FontStyle.Regular, GraphicsUnit.Pixel))
                using (SolidBrush text = new SolidBrush(light))
                using (StringFormat centred = new StringFormat())
                {
                    centred.Alignment = StringAlignment.Center;
                    centred.LineAlignment = StringAlignment.Center;
                    g.DrawString("1.0", badgeFont, text, badge, centred);
                }
            }
            return bitmap;
        }

        private static void DrawCentred(Graphics g, string text, FontFamily family, float emSize, float spacing, int width, float y, Color top, Color bottom)
        {
            float advance;
            using (GraphicsPath probe = SpacedTextPath(g, text, family, FontStyle.Regular, emSize, PointF.Empty, spacing, out advance))
            {
                RectangleF bounds = probe.GetBounds();
                DrawSpacedText(g, text, family, emSize, new PointF((width - bounds.Width) / 2f - bounds.X, y), spacing, top, bottom);
            }
        }

        // The small picture in the corner of the installer's inner pages: the icon on white.
        public static Bitmap DrawWizardSmall(int size)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (Bitmap icon = DrawIcon(size))
            {
                g.Clear(Color.White);
                g.DrawImage(icon, 0, 0, size, size);
            }
            return bitmap;
        }

        // The README's banner (docs\banner.png): the panel's own icon, the wordmark with its 1.0 badge,
        // a lit light for each server, and the sky with the moon and falling star, 1280 x 320 with
        // transparent rounded corners. Written by ZodiarkManager.exe --makebanner <file>; draw it again
        // after a change to the palette, the icon or the wordmark.
        public static void WriteReadmeBanner(string file)
        {
            using (Bitmap bitmap = DrawReadmeBanner())
                bitmap.Save(file, ImageFormat.Png);
        }

        public static Bitmap DrawReadmeBanner()
        {
            int W = 1280, H = 320;
            Bitmap bitmap = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);
                RectangleF frame = new RectangleF(1, 1, W - 2, H - 2);
                using (GraphicsPath rounded = RoundedRectangle(frame, 22))
                {
                    g.SetClip(rounded);
                    DrawSky(g, new Rectangle(0, 0, W, H));
                    PointF centre = new PointF(W - 150, 128);
                    DrawMoon(g, centre, 76);
                    PointF head = new PointF(centre.X - 205, centre.Y + 62);
                    DrawMeteor(g, head, new PointF(head.X + 165, head.Y - 72), 1.9f);

                    // The icon at the left, on a soft gold glow.
                    FillGlow(g, new PointF(150, 160), 150, Color.FromArgb(55, Theme.GoldLight));
                    using (Bitmap icon = DrawIcon(184))
                        g.DrawImage(icon, 58, 68, 184, 184);

                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    FontFamily serif = Serif();
                    Color light = Color.FromArgb(246, 234, 200);
                    Color deep = Color.FromArgb(196, 160, 82);
                    float left = 286;
                    float width = DrawSpacedText(g, "ZODIARK MANAGER", serif, 50, new PointF(left, 80), 5.5f, light, deep);

                    RectangleF badge = new RectangleF(left + width + 22, 96, 72, 40);
                    using (GraphicsPath box = RoundedRectangle(badge, 6))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(120, 10, 12, 20)))
                    using (Pen pen = new Pen(Theme.Gold, 2.2f))
                    {
                        g.FillPath(fill, box);
                        g.DrawPath(pen, box);
                    }
                    using (Font badgeFont = new Font(serif, 26, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush text = new SolidBrush(light))
                    using (StringFormat centred = new StringFormat())
                    {
                        centred.Alignment = StringAlignment.Center;
                        centred.LineAlignment = StringAlignment.Center;
                        g.DrawString("1.0", badgeFont, text, badge, centred);
                    }

                    // A lit light for each server, as in the window's banner.
                    using (Font label = new Font(serif, 21, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        float x = left + 4, y = 170, dot = 15;
                        foreach (string name in new[] { "LOBBY", "WORLD", "MAP" })
                        {
                            FillGlow(g, new PointF(x + dot / 2, y), dot * 1.4f, Color.FromArgb(110, Theme.Good));
                            using (SolidBrush b = new SolidBrush(Theme.Good))
                                g.FillEllipse(b, x, y - dot / 2, dot, dot);
                            x += dot + 11;
                            SizeF size = g.MeasureString(name, label);
                            using (SolidBrush t = new SolidBrush(Theme.Text))
                                g.DrawString(name, label, t, x, y - size.Height / 2);
                            x += size.Width + 30;
                        }
                    }

                    FadingRule(g, new RectangleF(left, 208, W - left - 120, 2));
                    using (Font small = new Font("Segoe UI", 21, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush muted = new SolidBrush(Theme.Caption))
                        g.DrawString("for Project Meteor \u00B7 FINAL FANTASY XIV 1.23b private servers", small, muted, left, 222);

                    g.ResetClip();
                    using (Pen rim = new Pen(Color.FromArgb(150, Theme.Gold), 2f))
                        g.DrawPath(rim, rounded);
                }
            }
            return bitmap;
        }

        // A gold rule that fades out at both ends.
        private static void FadingRule(Graphics g, RectangleF rule)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(rule, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] { Color.FromArgb(0, Theme.Gold), Theme.Gold, Theme.Gold, Color.FromArgb(0, Theme.Gold) };
                blend.Positions = new[] { 0f, 0.06f, 0.55f, 1f };
                brush.InterpolationColors = blend;
                g.FillRectangle(brush, rule);
            }
        }
    }

    // The strip across the top of the main window: night sky, the "Zodiark Manager" wordmark with a 1.0 badge,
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
            float width = Art.DrawSpacedText(g, "ZODIARK MANAGER", serif, 25 * scale, new PointF(left, 9 * scale), 3.2f * scale, light, deep);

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
