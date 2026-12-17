using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ServerPanel
{
    // The panel's dark look, matching Calamity Launcher: the same colours, plus helpers that style the stock controls.
    internal static class Theme
    {
        // Shared with Calamity Launcher.
        public static readonly Color Window = Color.FromArgb(18, 20, 28);
        public static readonly Color Footer = Color.FromArgb(13, 15, 21);
        public static readonly Color FieldBack = Color.FromArgb(27, 31, 43);
        public static readonly Color FieldBorder = Color.FromArgb(52, 58, 76);
        public static readonly Color Divider = Color.FromArgb(38, 42, 56);
        public static readonly Color Text = Color.FromArgb(216, 212, 200);
        public static readonly Color Caption = Color.FromArgb(154, 150, 140);
        public static readonly Color Muted = Color.FromArgb(128, 126, 120);
        public static readonly Color Gold = Color.FromArgb(184, 150, 62);
        public static readonly Color GoldLight = Color.FromArgb(214, 180, 92);
        public static readonly Color GoldText = Color.FromArgb(201, 168, 90);
        public static readonly Color OnGold = Color.FromArgb(26, 20, 8);
        public static readonly Color Good = Color.FromArgb(127, 174, 122);
        public static readonly Color Bad = Color.FromArgb(224, 112, 90);
        public static readonly Color ButtonBack = Color.FromArgb(32, 36, 50);
        public static readonly Color ButtonHover = Color.FromArgb(44, 50, 68);

        // The panel's own additions.
        public static readonly Color CardBack = Color.FromArgb(23, 26, 36);
        public static readonly Color LogBack = Color.FromArgb(14, 16, 22);
        public static readonly Color HeaderBack = Color.FromArgb(24, 27, 38);
        public static readonly Color Amber = Color.FromArgb(230, 176, 96);
        public static readonly Color GoldShade = Color.FromArgb(62, 52, 28);

        public static readonly ToolStripRenderer Renderer = new DarkRenderer();

        public static void ApplyToForm(Form form)
        {
            form.BackColor = Window;
            form.ForeColor = Text;
            form.HandleCreated += delegate { UseDarkTitleBar(form.Handle); };
        }

        public static void StyleButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = ButtonBack;
            button.ForeColor = Text;
            button.FlatAppearance.BorderColor = FieldBorder;
            button.FlatAppearance.MouseOverBackColor = ButtonHover;
            button.FlatAppearance.MouseDownBackColor = FieldBack;
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
        }

        public static void StyleStrip(ToolStrip strip)
        {
            strip.Renderer = Renderer;
            strip.BackColor = strip is StatusStrip ? Footer : Window;
            strip.ForeColor = Text;
        }

        public static void StyleMenu(ToolStripDropDown menu)
        {
            menu.Renderer = Renderer;
            menu.BackColor = FieldBack;
            menu.ForeColor = Text;
        }

        public static void StyleTextBox(TextBox box, Color back)
        {
            box.BackColor = back;
            box.ForeColor = Text;
            box.BorderStyle = BorderStyle.None;
            UseDarkScrollBars(box);
        }

        public static void StyleSplit(SplitContainer split)
        {
            split.BackColor = Divider;
            split.Panel1.BackColor = Window;
            split.Panel2.BackColor = Window;
        }

        // A details ListView in the theme: dark rows, a drawn header, dark scroll bars where Windows has them.
        // The last column grows to fill the width (never below minLastWidth), so no light header area is left over.
        public static void StyleListView(ListView list, Color back, int minLastWidth)
        {
            list.BackColor = back;
            list.ForeColor = Text;
            list.BorderStyle = BorderStyle.None;
            list.OwnerDraw = true;
            list.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
            list.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };
            list.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush headerFill = new SolidBrush(HeaderBack))
                    e.Graphics.FillRectangle(headerFill, e.Bounds);
                using (Pen line = new Pen(Divider))
                {
                    e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                    e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
                }
                Rectangle text = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, HeaderFont, text, Caption,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            list.Tag = minLastWidth;
            EventHandler fill = delegate { FitLastColumn(list); };
            list.Resize += fill;
            list.HandleCreated += fill;
            UseDarkScrollBars(list);
        }

        private static readonly Font HeaderFont = new Font("Segoe UI", 9f);

        // Makes the last column fill the list's width. Call it again when the vertical scroll bar may have
        // appeared or gone, which changes the width without a Resize event.
        public static void FitLastColumn(ListView list)
        {
            if (list.Columns.Count == 0 || !(list.Tag is int)) return;
            int others = 0;
            for (int i = 0; i < list.Columns.Count - 1; i++) others += list.Columns[i].Width;
            int want = Math.Max((int)list.Tag, list.ClientSize.Width - others);
            ColumnHeader last = list.Columns[list.Columns.Count - 1];
            if (last.Width != want) last.Width = want;
        }

        public static Label MakeCaption(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.ForeColor = Caption;
            return label;
        }

        public static void StylePropertyGrid(PropertyGrid grid)
        {
            grid.BackColor = Window;
            grid.ViewBackColor = FieldBack;
            grid.ViewForeColor = Text;
            grid.LineColor = HeaderBack;
            grid.CategoryForeColor = GoldText;
            grid.CategorySplitterColor = Divider;
            grid.HelpBackColor = Window;
            grid.HelpForeColor = Caption;
            grid.HelpBorderColor = Divider;
            grid.ViewBorderColor = Divider;
            grid.CommandsBackColor = Window;
            grid.CommandsForeColor = Text;
            grid.DisabledItemForeColor = Muted;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        // Asks Windows 10 (2004 and later) and 11 for a dark title bar. Older Windows ignores it.
        private static void UseDarkTitleBar(IntPtr handle)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref on, sizeof(int)); // Windows 10 before 2004
            }
            catch (Exception)
            {
                // dwmapi missing or refusing: keep the normal title bar.
            }
        }

        // Windows 10 (1809 and later) and 11 have dark scroll bars for the Explorer style. Older Windows keeps the light ones.
        public static void UseDarkScrollBars(Control control)
        {
            EventHandler apply = delegate
            {
                try { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); }
                catch (Exception) { }
            };
            if (control.IsHandleCreated) apply(control, EventArgs.Empty);
            control.HandleCreated += apply;
        }
    }

    // Colours for menus, tool bars and the status bar.
    internal sealed class DarkColors : ProfessionalColorTable
    {
        public DarkColors() { UseSystemColors = false; }

        public override Color ToolStripGradientBegin { get { return Theme.Window; } }
        public override Color ToolStripGradientMiddle { get { return Theme.Window; } }
        public override Color ToolStripGradientEnd { get { return Theme.Window; } }
        public override Color ToolStripBorder { get { return Theme.Window; } }
        public override Color ToolStripDropDownBackground { get { return Theme.FieldBack; } }
        public override Color ToolStripContentPanelGradientBegin { get { return Theme.Window; } }
        public override Color ToolStripContentPanelGradientEnd { get { return Theme.Window; } }
        public override Color StatusStripGradientBegin { get { return Theme.Footer; } }
        public override Color StatusStripGradientEnd { get { return Theme.Footer; } }
        public override Color MenuStripGradientBegin { get { return Theme.Window; } }
        public override Color MenuStripGradientEnd { get { return Theme.Window; } }
        public override Color ImageMarginGradientBegin { get { return Theme.FieldBack; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.FieldBack; } }
        public override Color ImageMarginGradientEnd { get { return Theme.FieldBack; } }
        public override Color MenuBorder { get { return Theme.FieldBorder; } }
        public override Color MenuItemBorder { get { return Theme.FieldBorder; } }
        public override Color MenuItemSelected { get { return Theme.ButtonHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.ButtonHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.ButtonHover; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.FieldBack; } }
        public override Color MenuItemPressedGradientMiddle { get { return Theme.FieldBack; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.FieldBack; } }
        public override Color ButtonSelectedHighlight { get { return Theme.ButtonHover; } }
        public override Color ButtonSelectedHighlightBorder { get { return Theme.FieldBorder; } }
        public override Color ButtonSelectedBorder { get { return Theme.FieldBorder; } }
        public override Color ButtonSelectedGradientBegin { get { return Theme.ButtonHover; } }
        public override Color ButtonSelectedGradientMiddle { get { return Theme.ButtonHover; } }
        public override Color ButtonSelectedGradientEnd { get { return Theme.ButtonHover; } }
        public override Color ButtonPressedHighlight { get { return Theme.FieldBack; } }
        public override Color ButtonPressedHighlightBorder { get { return Theme.FieldBorder; } }
        public override Color ButtonPressedBorder { get { return Theme.FieldBorder; } }
        public override Color ButtonPressedGradientBegin { get { return Theme.FieldBack; } }
        public override Color ButtonPressedGradientMiddle { get { return Theme.FieldBack; } }
        public override Color ButtonPressedGradientEnd { get { return Theme.FieldBack; } }
        public override Color ButtonCheckedHighlight { get { return Theme.GoldShade; } }
        public override Color ButtonCheckedHighlightBorder { get { return Theme.Gold; } }
        public override Color ButtonCheckedGradientBegin { get { return Theme.GoldShade; } }
        public override Color ButtonCheckedGradientMiddle { get { return Theme.GoldShade; } }
        public override Color ButtonCheckedGradientEnd { get { return Theme.GoldShade; } }
        public override Color CheckBackground { get { return Theme.GoldShade; } }
        public override Color CheckSelectedBackground { get { return Theme.GoldShade; } }
        public override Color CheckPressedBackground { get { return Theme.GoldShade; } }
        public override Color SeparatorDark { get { return Theme.Divider; } }
        public override Color SeparatorLight { get { return Theme.Window; } }
        public override Color GripDark { get { return Theme.FieldBorder; } }
        public override Color GripLight { get { return Theme.Footer; } }
        public override Color OverflowButtonGradientBegin { get { return Theme.Window; } }
        public override Color OverflowButtonGradientMiddle { get { return Theme.Window; } }
        public override Color OverflowButtonGradientEnd { get { return Theme.Window; } }
    }

    internal sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            ToolStripButton button = e.Item as ToolStripButton;
            if (!e.Item.Enabled) e.TextColor = Theme.Muted;
            else if (button != null && button.CheckOnClick && button.Checked) e.TextColor = Theme.GoldLight;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // A gold tick instead of the system's image.
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Theme.GoldLight, 2f))
                e.Graphics.DrawLines(pen, new[] { new Point(r.Left + 3, r.Top + r.Height / 2), new Point(r.Left + r.Width / 2 - 1, r.Bottom - 4), new Point(r.Right - 3, r.Top + 3) });
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // Only menus get a border; tool bars and the status bar sit flat on the window.
            if (e.ToolStrip is ToolStripDropDown)
            {
                using (Pen pen = new Pen(Theme.FieldBorder))
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Rectangle r = e.Item.ContentRectangle;
            using (Pen pen = new Pen(Theme.Divider))
            {
                if (e.Vertical) e.Graphics.DrawLine(pen, r.Width / 2, r.Top + 3, r.Width / 2, r.Bottom - 3);
                else e.Graphics.DrawLine(pen, r.Left + 4, r.Height / 2, r.Right - 4, r.Height / 2);
            }
        }
    }

    // A text box on the dark theme: a borderless TextBox inside a panel that draws a thin border,
    // gold while the box has the focus. (From Calamity Launcher.)
    internal sealed class Field : Panel
    {
        public readonly TextBox Box;

        public Field(TextBox box)
        {
            Box = box;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Theme.FieldBack;
            box.ForeColor = Theme.Text;
            box.Dock = DockStyle.Fill;
            BackColor = Theme.FieldBack;
            Padding = new Padding(7, 5, 7, 4);
            Controls.Add(box);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            Click += delegate { box.Focus(); };
            Cursor = Cursors.IBeam;
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            return new Size(base.GetPreferredSize(proposedSize).Width, Box.PreferredHeight + Padding.Vertical);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            Height = Box.PreferredHeight + Padding.Vertical;
            base.OnLayout(levent);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Box.Focused ? Theme.Gold : Theme.FieldBorder))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    // A rounded dark panel with a serif gold title and a fading gold rule under it. Replaces the GroupBox.
    public class Card : Panel
    {
        private readonly FontFamily serif = Art.Serif();
        private string subtitle = "";
        public const int TitleHeight = 34;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBack;
            ForeColor = Theme.Text;
            Padding = new Padding(12, TitleHeight + 2, 12, 10);
            Margin = new Padding(5);
        }

        // Shown at the right of the title, in a quieter colour.
        public string Subtitle
        {
            get { return subtitle; }
            set { subtitle = value ?? ""; Invalidate(); }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath shape = Art.RoundedRectangle(box, 6))
            using (SolidBrush fill = new SolidBrush(BackColor))
            using (Pen edge = new Pen(Theme.FieldBorder))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (Font title = new Font(serif, 11.5f, FontStyle.Bold))
            using (SolidBrush gold = new SolidBrush(Theme.GoldText))
                g.DrawString(Text, title, gold, 11, 8);
            if (subtitle.Length > 0)
            {
                Rectangle right = new Rectangle(12, 8, Width - 24, 20);
                TextRenderer.DrawText(g, subtitle, Font, right, Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            RectangleF rule = new RectangleF(12, TitleHeight - 3, Math.Max(1, Width - 24), 1f);
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(rule.X - 1, rule.Y, rule.Width + 2, 1), Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] { Color.FromArgb(200, Theme.Gold), Color.FromArgb(120, Theme.Gold), Color.FromArgb(0, Theme.Gold) };
                blend.Positions = new[] { 0f, 0.5f, 1f };
                brush.InterpolationColors = blend;
                g.FillRectangle(brush, rule);
            }
        }
    }

    // One page of a ThemedTabs.
    public class ThemedTabPage : Panel
    {
        private bool alert;

        public ThemedTabPage(string text)
        {
            Text = text;
            BackColor = Theme.Window;
            Dock = DockStyle.Fill;
        }

        // Draws the tab's title in red while it is not selected (unread errors).
        public bool Alert
        {
            get { return alert; }
            set { if (alert == value) return; alert = value; OnTextChanged(EventArgs.Empty); }
        }
    }

    // Tabs drawn in the theme: plain titles, the selected one in gold with a gold underline.
    // (The system TabControl keeps its light frame whatever its colours are set to.)
    public class ThemedTabs : Panel
    {
        public readonly List<ThemedTabPage> TabPages = new List<ThemedTabPage>();
        public event EventHandler SelectedIndexChanged;
        private readonly TabHeader header;
        private readonly Panel body;
        private int selected = -1;

        public ThemedTabs()
        {
            BackColor = Theme.Window;
            header = new TabHeader(this);
            header.Dock = DockStyle.Top;
            body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Window;
            Controls.Add(body);
            Controls.Add(header);
        }

        public void Add(ThemedTabPage page)
        {
            TabPages.Add(page);
            page.Visible = false;
            body.Controls.Add(page);
            page.TextChanged += delegate { header.Invalidate(); };
            if (selected < 0) SelectedIndex = 0;
            header.Invalidate();
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value == selected || value < 0 || value >= TabPages.Count) return;
                ThemedTabPage show = TabPages[value];
                show.Visible = true;
                show.BringToFront();
                if (selected >= 0) TabPages[selected].Visible = false;
                selected = value;
                header.Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public ThemedTabPage SelectedTab
        {
            get { return selected >= 0 ? TabPages[selected] : null; }
            set { int i = TabPages.IndexOf(value); if (i >= 0) SelectedIndex = i; }
        }

        private sealed class TabHeader : Control
        {
            private readonly ThemedTabs owner;
            private readonly List<Rectangle> spots = new List<Rectangle>();
            private int hover = -1;

            public TabHeader(ThemedTabs owner)
            {
                this.owner = owner;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                Height = 32;
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.Window);
                using (Pen line = new Pen(Theme.Divider))
                    g.DrawLine(line, 0, Height - 1, Width, Height - 1);

                spots.Clear();
                int x = 6;
                using (Font bold = new Font(Font, FontStyle.Bold))
                {
                    for (int i = 0; i < owner.TabPages.Count; i++)
                    {
                        ThemedTabPage p = owner.TabPages[i];
                        bool sel = i == owner.selected;
                        Font f = sel ? bold : Font;
                        int w = TextRenderer.MeasureText(g, p.Text, bold, Size.Empty, TextFormatFlags.NoPrefix).Width + 24;
                        Rectangle spot = new Rectangle(x, 4, w, Height - 5);
                        spots.Add(spot);
                        if (i == hover && !sel)
                        {
                            using (SolidBrush b = new SolidBrush(Theme.ButtonBack))
                                g.FillRectangle(b, spot);
                        }
                        Color c = sel ? Theme.GoldLight : p.Alert ? Theme.Bad : (i == hover ? Theme.Text : Theme.Caption);
                        TextRenderer.DrawText(g, p.Text, f, spot, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        if (sel)
                        {
                            using (SolidBrush b = new SolidBrush(Theme.Gold))
                                g.FillRectangle(b, spot.Left + 6, Height - 3, spot.Width - 12, 2);
                        }
                        x += w + 2;
                    }
                }
            }

            private int HitTest(Point p)
            {
                for (int i = 0; i < spots.Count; i++) if (spots[i].Contains(p)) return i;
                return -1;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int h = HitTest(e.Location);
                if (h != hover) { hover = h; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                int h = HitTest(e.Location);
                if (h >= 0 && e.Button == MouseButtons.Left) owner.SelectedIndex = h;
                base.OnMouseDown(e);
            }
        }
    }

    // Every other button: the same rounded shape, soft top highlight and inner rim as the gold button, in the
    // dark slate of the theme, so the gold one still stands out. Accent gives it a gold edge and gold lettering
    // (the default button of a dialog).
    internal sealed class RoundButton : Button
    {
        private bool hover, pressed;
        public bool Accent;

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { hover = pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color top, bottom, border, text;
            if (!Enabled)
            {
                top = Color.FromArgb(28, 31, 42); bottom = Color.FromArgb(24, 27, 37);
                border = Color.FromArgb(40, 44, 58); text = Theme.Muted;
            }
            else if (pressed)
            {
                top = Color.FromArgb(24, 27, 38); bottom = Color.FromArgb(34, 38, 52);
                border = Accent ? Theme.Gold : Color.FromArgb(70, 78, 100); text = Accent ? Theme.GoldLight : Theme.Text;
            }
            else if (hover)
            {
                top = Color.FromArgb(56, 63, 84); bottom = Color.FromArgb(38, 43, 59);
                border = Accent ? Theme.GoldLight : Color.FromArgb(84, 93, 118); text = Accent ? Color.FromArgb(236, 206, 128) : Color.FromArgb(236, 232, 220);
            }
            else
            {
                top = Color.FromArgb(44, 50, 68); bottom = Color.FromArgb(30, 34, 47);
                border = Accent ? Theme.Gold : Theme.FieldBorder; text = Accent ? Theme.GoldLight : Theme.Text;
            }

            float radius = Math.Max(3f, Math.Min(Height * 0.2f, 7f));
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath shape = Art.RoundedRectangle(outer, radius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(outer, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(fill, shape);

                if (Enabled && !pressed)
                {
                    RectangleF band = new RectangleF(outer.X + 1.5f, outer.Y + 1.5f, outer.Width - 3, outer.Height * 0.48f);
                    using (GraphicsPath bandPath = Art.RoundedRectangle(band, Math.Max(2f, radius - 1.5f)))
                    using (LinearGradientBrush shine = new LinearGradientBrush(new RectangleF(band.X, band.Y - 1, band.Width, band.Height + 2), Color.FromArgb(hover ? 34 : 22, 255, 250, 235), Color.FromArgb(0, 255, 250, 235), LinearGradientMode.Vertical))
                        g.FillPath(shine, bandPath);
                }

                RectangleF inner = new RectangleF(outer.X + 1, outer.Y + 1, outer.Width - 2, outer.Height - 2);
                using (GraphicsPath innerPath = Art.RoundedRectangle(inner, Math.Max(2f, radius - 1)))
                using (LinearGradientBrush rimBrush = new LinearGradientBrush(new RectangleF(inner.X, inner.Y - 1, inner.Width, inner.Height + 2), Color.FromArgb(Enabled && !pressed ? 60 : 16, 230, 226, 214), Color.FromArgb(0, 230, 226, 214), LinearGradientMode.Vertical))
                using (Pen rim = new Pen(rimBrush, 1f))
                    g.DrawPath(rim, innerPath);

                using (Pen edge = new Pen(border, 1f))
                    g.DrawPath(edge, shape);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF focus = new RectangleF(outer.X + 3, outer.Y + 3, outer.Width - 6, outer.Height - 6);
                using (GraphicsPath focusPath = Art.RoundedRectangle(focus, Math.Max(2f, radius - 2)))
                using (Pen dotted = new Pen(Color.FromArgb(140, Theme.GoldLight), 1f))
                {
                    dotted.DashStyle = DashStyle.Dot;
                    g.DrawPath(dotted, focusPath);
                }
            }

            Rectangle area = new Rectangle(0, pressed ? 1 : 0, Width, Height);
            TextRenderer.DrawText(g, Text, Font, area, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    // The one gold button of a window (Start All): rounded, with a gold gradient, a soft highlight along the top,
    // serif lettering and an optional play triangle. (From Calamity Launcher.)
    internal sealed class GoldButton : Button
    {
        private bool hover, pressed;
        private readonly FontFamily serif = Art.Serif();

        public bool ShowPlayIcon;
        public float LetterSpacing = 0.05f;

        public GoldButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { hover = pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color top, bottom, border, text;
            if (!Enabled)
            {
                top = Color.FromArgb(98, 86, 58); bottom = Color.FromArgb(70, 60, 40);
                border = Color.FromArgb(58, 50, 34); text = Color.FromArgb(44, 38, 24);
            }
            else if (pressed)
            {
                top = Color.FromArgb(150, 116, 44); bottom = Color.FromArgb(196, 160, 74);
                border = Color.FromArgb(96, 72, 24); text = Theme.OnGold;
            }
            else if (hover)
            {
                top = Color.FromArgb(246, 218, 140); bottom = Color.FromArgb(190, 150, 62);
                border = Color.FromArgb(120, 92, 32); text = Theme.OnGold;
            }
            else
            {
                top = Color.FromArgb(232, 200, 116); bottom = Color.FromArgb(166, 128, 48);
                border = Color.FromArgb(110, 82, 28); text = Theme.OnGold;
            }

            float radius = Math.Max(3f, Height * 0.14f);
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath shape = Art.RoundedRectangle(outer, radius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(outer, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(fill, shape);

                if (Enabled && !pressed)
                {
                    RectangleF band = new RectangleF(outer.X + 1.5f, outer.Y + 1.5f, outer.Width - 3, outer.Height * 0.48f);
                    using (GraphicsPath bandPath = Art.RoundedRectangle(band, Math.Max(2f, radius - 1.5f)))
                    using (LinearGradientBrush shine = new LinearGradientBrush(new RectangleF(band.X, band.Y - 1, band.Width, band.Height + 2), Color.FromArgb(hover ? 90 : 70, 255, 250, 225), Color.FromArgb(0, 255, 250, 225), LinearGradientMode.Vertical))
                        g.FillPath(shine, bandPath);
                }

                RectangleF inner = new RectangleF(outer.X + 1, outer.Y + 1, outer.Width - 2, outer.Height - 2);
                using (GraphicsPath innerPath = Art.RoundedRectangle(inner, Math.Max(2f, radius - 1)))
                using (LinearGradientBrush rimBrush = new LinearGradientBrush(new RectangleF(inner.X, inner.Y - 1, inner.Width, inner.Height + 2), Color.FromArgb(Enabled ? 150 : 40, 255, 240, 196), Color.FromArgb(0, 255, 240, 196), LinearGradientMode.Vertical))
                using (Pen rim = new Pen(rimBrush, 1f))
                    g.DrawPath(rim, innerPath);

                using (Pen edge = new Pen(border, 1f))
                    g.DrawPath(edge, shape);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF focus = new RectangleF(outer.X + 4, outer.Y + 4, outer.Width - 8, outer.Height - 8);
                using (GraphicsPath focusPath = Art.RoundedRectangle(focus, Math.Max(2f, radius - 3)))
                using (Pen dotted = new Pen(Color.FromArgb(120, Theme.OnGold), 1f))
                {
                    dotted.DashStyle = DashStyle.Dot;
                    g.DrawPath(dotted, focusPath);
                }
            }

            float emSize = Font.SizeInPoints * g.DpiY / 72f * 1.15f;
            float width;
            using (GraphicsPath letters = Art.SpacedTextPath(g, Text, serif, FontStyle.Bold, emSize, PointF.Empty, emSize * LetterSpacing, out width))
            {
                RectangleF bounds = letters.GetBounds();
                if (bounds.Width <= 0) return;
                float icon = ShowPlayIcon ? bounds.Height * 0.95f : 0;
                float gap = ShowPlayIcon ? bounds.Height * 0.6f : 0;
                float total = icon + gap + bounds.Width;
                float offset = pressed ? 1 : 0;
                float left = (Width - total) / 2f;
                float topY = (Height - bounds.Height) / 2f + offset;

                using (Matrix move = new Matrix())
                {
                    move.Translate(left + icon + gap - bounds.X, topY - bounds.Y);
                    letters.Transform(move);
                }

                using (GraphicsPath triangle = new GraphicsPath())
                {
                    if (ShowPlayIcon)
                    {
                        float h = bounds.Height;
                        triangle.AddPolygon(new[] { new PointF(left, topY), new PointF(left + icon, topY + h / 2f), new PointF(left, topY + h) });
                    }
                    if (Enabled)
                    {
                        using (Matrix down = new Matrix())
                        using (GraphicsPath glow = (GraphicsPath)letters.Clone())
                        using (GraphicsPath glowTriangle = (GraphicsPath)triangle.Clone())
                        using (SolidBrush light = new SolidBrush(Color.FromArgb(pressed ? 40 : 90, 255, 244, 210)))
                        {
                            down.Translate(0, 1);
                            glow.Transform(down);
                            glowTriangle.Transform(down);
                            g.FillPath(light, glow);
                            if (ShowPlayIcon) g.FillPath(light, glowTriangle);
                        }
                    }
                    using (SolidBrush ink = new SolidBrush(text))
                    {
                        g.FillPath(ink, letters);
                        if (ShowPlayIcon) g.FillPath(ink, triangle);
                    }
                }
            }
        }
    }
}
