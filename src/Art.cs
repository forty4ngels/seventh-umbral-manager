using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using Zodiark;

namespace ZodiarkManager
{
    // Where the program uses the Zodiark art (ZodiarkArt.cs, shared with Zodiark Launcher), and the drawing helpers
    // of its own controls. Everything is drawn in code; nothing comes from the game.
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

        // The program's icon, for the window and the tray.
        public static Icon PanelIcon()
        {
            try { return new Icon(new MemoryStream(ZodiarkArt.IconBytes(true))); }
            catch (Exception) { return null; }
        }

        // Writes what the build needs into a folder: panel.ico, and the installer's pictures
        // (wizard-NNN.bmp for the side panel, wizard-small-NNN.bmp for the corner) at 100% and 200%.
        // Used by build.bat and release.ps1, so none of these files is kept in the repository.
        public static void WriteBuildArt(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "panel.ico"), ZodiarkArt.IconBytes(true));
            foreach (int percent in new[] { 100, 200 })
            {
                using (Bitmap side = ZodiarkArt.DrawWizardSide(164 * percent / 100, 314 * percent / 100, "Manager"))
                    side.Save(Path.Combine(folder, "wizard-" + percent + ".bmp"), ImageFormat.Bmp);
                using (Bitmap small = ZodiarkArt.DrawWizardSmall(55 * percent / 100, true))
                    small.Save(Path.Combine(folder, "wizard-small-" + percent + ".bmp"), ImageFormat.Bmp);
            }
        }

        // Writes the README's two banners into a folder: banner-light.png for GitHub's light pages and
        // banner-dark.png for its dark ones. Run ZodiarkManager.exe --makebanner docs again when the art changes.
        public static void WriteReadmeBanners(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (bool dark in new[] { false, true })
                using (Bitmap banner = ZodiarkArt.DrawBanner("Manager", dark))
                    banner.Save(Path.Combine(folder, dark ? "banner-dark.png" : "banner-light.png"), ImageFormat.Png);
        }
    }

    // The strip across the top of the main window: the "Zodiark Manager" wordmark, a light for
    // each server, and the emblem before the dark moon at the right.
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
            float scale = area.Height / 66f;
            float moonLeft = ZodiarkArt.DrawHeadGround(g, area, true);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Wordmark and caption at the left.
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float left = 20 * scale;
            float width = Art.DrawSpacedText(g, "ZODIARK MANAGER", serif, 25 * scale, new PointF(left, 9 * scale), 3.2f * scale, ZodiarkArt.NameTop, ZodiarkArt.NameBottom);

            using (Font small = new Font(Font.FontFamily, 11 * scale, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush muted = new SolidBrush(Theme.Caption))
                g.DrawString(Caption, small, muted, left + 1 * scale, 42 * scale);

            // A light per server, right of centre, ending before the light of the moon.
            if (lights.Count == 0) return;
            using (Font label = new Font(serif, 12 * scale, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                float gap = 22 * scale, dot = 9 * scale;
                float total = 0;
                foreach (KeyValuePair<string, Color> l in lights)
                    total += dot + 7 * scale + g.MeasureString(l.Key.ToUpperInvariant(), label).Width + gap;
                float x = moonLeft - total;
                float minX = left + width + 30 * scale;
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
