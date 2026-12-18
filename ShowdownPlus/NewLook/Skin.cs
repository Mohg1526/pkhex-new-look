using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Dresses PKHeX's own windows (the bag, trainer, Pokédex, event flag editors and the rest) in the new look's colors
/// while they're opened from the new look. Only colors and borders change: every box, list and button stays where
/// PKHeX put it and does what it always did.
/// </summary>
internal static class Skin
{
    private static readonly ConditionalWeakTable<Control, object> Done = new();
    private static readonly Color Field = Theme.Deep;
    private static readonly Color Text = Color.White;

    /// <summary>
    /// While the returned object is alive, every new window that opens on this thread gets the new look,
    /// including windows those windows open. Windows already open (PKHeX's main window) are left alone.
    /// </summary>
    public static IDisposable Scope() => new Hook();

    private sealed class Hook : IDisposable
    {
        private readonly HashSet<IntPtr> before = [];
        private readonly HookProc proc;
        private IntPtr handle;

        public Hook()
        {
            foreach (Form f in Application.OpenForms)
            {
                if (f.IsHandleCreated)
                    before.Add(f.Handle);
            }
            proc = OnHook;
            try { handle = SetWindowsHookEx(5 /* WH_CBT */, proc, IntPtr.Zero, GetCurrentThreadId()); }
            catch { handle = IntPtr.Zero; }
        }

        private IntPtr OnHook(int code, IntPtr wParam, IntPtr lParam)
        {
            // HCBT_ACTIVATE: a window is about to become the active one, just before it first paints.
            if (code == 5 && !before.Contains(wParam))
            {
                try
                {
                    if (Control.FromHandle(wParam) is Form f)
                        Apply(f);
                }
                catch { }
            }
            return CallNextHookEx(handle, code, wParam, lParam);
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
                UnhookWindowsHookEx(handle);
            handle = IntPtr.Zero;
            GC.KeepAlive(proc);
        }
    }

    public static void Apply(Form f)
    {
        if (Done.TryGetValue(f, out _))
            return;
        DarkTitle(f);
        f.SuspendLayout();
        Paint(f);
        f.ResumeLayout(false);
        f.Invalidate(true);
    }

    public static void DarkTitle(Form f)
    {
        try
        {
            int dark = 1;
            DwmSetWindowAttribute(f.Handle, 20, ref dark, 4);
            // Redraw the title bar now, not at the next resize.
            f.BeginInvoke(() =>
            {
                try { SetWindowPos(f.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020); }
                catch { }
            });
        }
        catch { }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private static bool Plain(Color c) => c.IsEmpty || c == SystemColors.Control || c == SystemColors.Window
        || c == SystemColors.ControlLight || c == SystemColors.ControlLightLight || c == SystemColors.ButtonFace
        || c == SystemColors.Menu || c == SystemColors.MenuBar || c == SystemColors.Info || c == SystemColors.AppWorkspace
        || c.ToArgb() == Color.White.ToArgb() || c.ToArgb() == SystemColors.Control.ToArgb() || c.ToArgb() == SystemColors.Window.ToArgb();

    private static bool PlainText(Color c) => c.IsEmpty || c == SystemColors.ControlText || c == SystemColors.WindowText
        || c == SystemColors.MenuText || c == SystemColors.InfoText || c.ToArgb() == Color.Black.ToArgb();

    private static void Back(Control c, Color color)
    {
        if (Plain(c.BackColor))
            c.BackColor = color;
    }

    private static void Fore(Control c)
    {
        if (PlainText(c.ForeColor))
            c.ForeColor = Text;
        else if (c.ForeColor.GetBrightness() < 0.35f)
            c.ForeColor = ControlPaint.Light(c.ForeColor, 1.2f); // dark warning text, made readable on the dark background
    }

    /// <summary>A box (GroupBox) in the new look: a soft rounded frame with a light title. Its contents draw themselves on top.</summary>
    private static void PaintBox(GroupBox gb, Graphics g)
    {
        if (gb.Width < 8 || gb.Height < 8)
            return;
        g.Clear(gb.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var title = gb.Text.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&");
        var size = string.IsNullOrEmpty(title) ? Size.Empty : TextRenderer.MeasureText(g, title, gb.Font, Size.Empty, TextFormatFlags.NoPadding);
        float top = Math.Max(1, gb.Font.Height / 2f);
        var frame = new RectangleF(0.5f, top, gb.Width - 1.5f, gb.Height - top - 1.5f);
        using (var path = Theme.Round(frame, 6))
        using (var pen = new Pen(Theme.PanelEdge, 1))
            g.DrawPath(pen, path);
        if (size.IsEmpty)
            return;
        var gap = new Rectangle(6, 0, size.Width + 6, size.Height + 1);
        using (var b = new SolidBrush(gb.BackColor))
            g.FillRectangle(b, gap);
        TextRenderer.DrawText(g, title, gb.Font, new Point(9, 0), gb.Enabled ? Text : Theme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    private static void Paint(Control c)
    {
        if (Done.TryGetValue(c, out _))
            return;
        Done.Add(c, true);
        try { Style(c); }
        catch { }
        if (c.ContextMenuStrip is { } menu)
            StyleStrip(menu);
        foreach (Control child in c.Controls)
            Paint(child);
        c.ControlAdded += (_, e) =>
        {
            if (e.Control is not null)
                Paint(e.Control);
        };
    }

    private static void Style(Control c)
    {
        switch (c)
        {
            case Form f:
                f.BackColor = Theme.Bg;
                f.ForeColor = Text;
                break;
            case TabControl tc:
                StyleTabs(tc);
                break;
            case TabPage tp:
                tp.UseVisualStyleBackColor = false;
                tp.BackColor = Theme.Bg;
                tp.ForeColor = Text;
                break;
            case DataGridView dgv:
                StyleGrid(dgv);
                break;
            case PropertyGrid pg:
                pg.BackColor = Theme.Bg;
                pg.ViewBackColor = Field;
                pg.ViewForeColor = Text;
                pg.ViewBorderColor = Theme.BarLine;
                pg.LineColor = Theme.PanelHead;
                pg.CategoryForeColor = Text;
                pg.CategorySplitterColor = Theme.PanelHead;
                pg.HelpBackColor = Theme.Bar;
                pg.HelpForeColor = Text;
                pg.HelpBorderColor = Theme.BarLine;
                pg.CommandsBackColor = Theme.Bar;
                pg.CommandsForeColor = Text;
                pg.SelectedItemWithFocusBackColor = Theme.Panel;
                pg.SelectedItemWithFocusForeColor = Text;
                break;
            case ButtonBase { } b when b is Button || (b is CheckBox { Appearance: Appearance.Button }) || (b is RadioButton { Appearance: Appearance.Button }):
                StyleButton(b);
                break;
            case CheckBox or RadioButton:
                Fore(c);
                break;
            case LinkLabel link:
                link.LinkColor = Theme.Accent;
                link.ActiveLinkColor = Theme.AccentGlow;
                link.VisitedLinkColor = Theme.Accent;
                Fore(c);
                break;
            case Label:
                Fore(c);
                break;
            case TextBoxBase tb:
                Back(tb, Field);
                if (tb.BackColor == Field)
                    tb.ForeColor = Text;
                else
                    Fore(tb);
                if (tb is TextBox { BorderStyle: BorderStyle.Fixed3D } t)
                    t.BorderStyle = BorderStyle.FixedSingle;
                if (tb is RichTextBox { BorderStyle: BorderStyle.Fixed3D } r)
                    r.BorderStyle = BorderStyle.FixedSingle;
                break;
            case NumericUpDown nud:
                Back(nud, Field);
                nud.ForeColor = Text;
                if (nud.BorderStyle == BorderStyle.Fixed3D)
                    nud.BorderStyle = BorderStyle.FixedSingle;
                break;
            case DomainUpDown dud:
                Back(dud, Field);
                dud.ForeColor = Text;
                break;
            case ComboBox cb:
                if (cb.FlatStyle == FlatStyle.Standard || cb.FlatStyle == FlatStyle.System)
                    cb.FlatStyle = FlatStyle.Flat;
                Back(cb, Field);
                cb.ForeColor = Text;
                break;
            case ListBox lb:
                Back(lb, Field);
                lb.ForeColor = Text;
                if (lb.BorderStyle == BorderStyle.Fixed3D)
                    lb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView lv:
                Back(lv, Field);
                lv.ForeColor = Text;
                if (lv.BorderStyle == BorderStyle.Fixed3D)
                    lv.BorderStyle = BorderStyle.FixedSingle;
                break;
            case TreeView tv:
                Back(tv, Field);
                tv.ForeColor = Text;
                tv.LineColor = Theme.Muted;
                if (tv.BorderStyle == BorderStyle.Fixed3D)
                    tv.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ToolStrip ts:
                StyleStrip(ts);
                break;
            case GroupBox gb:
                Back(gb, Theme.Bg);
                Fore(gb);
                // Windows draws a box's title in its own dark color, whatever ForeColor says, so draw the frame and title here.
                gb.Paint += (_, e) => PaintBox(gb, e.Graphics);
                gb.Invalidate();
                break;
            case ProgressBar or PictureBox or WebBrowser:
                break;
            case SplitContainer or Panel or UserControl or TableLayoutPanel or FlowLayoutPanel:
                Back(c, Theme.Bg);
                Fore(c);
                break;
            default:
                // PKHeX's own drawn controls (sprite grids and the like): only plain text colors change.
                if (PlainText(c.ForeColor) && c.Parent is not null && c.Parent.BackColor == Theme.Bg)
                    c.ForeColor = Text;
                break;
        }
    }

    private static void StyleButton(ButtonBase b)
    {
        bool main = IsMainButton(b);
        if (b is Button btn)
            btn.UseVisualStyleBackColor = false;
        else if (b is CheckBox cbx)
            cbx.UseVisualStyleBackColor = false;
        else if (b is RadioButton rb)
            rb.UseVisualStyleBackColor = false;
        b.FlatStyle = FlatStyle.Flat;
        if (Plain(b.BackColor) || b.BackColor == Theme.Bg)
            b.BackColor = main ? Theme.Accent : Theme.Panel;
        b.ForeColor = b.BackColor == Theme.Accent ? Theme.Ink : Text;
        b.FlatAppearance.BorderColor = main ? Theme.Accent : Theme.PanelEdge;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = main ? Theme.AccentHover : Theme.Row;
        b.FlatAppearance.MouseDownBackColor = main ? Theme.AccentGlow : Theme.PanelHead;
        b.FlatAppearance.CheckedBackColor = Theme.Accent;
        b.Cursor = Cursors.Hand;
        if (b.Image is not null && b.BackColor != Theme.Accent && b is CheckBox or RadioButton)
            b.ForeColor = Text;
    }

    private static bool IsMainButton(ButtonBase b)
    {
        var name = b.Name ?? "";
        var text = (b.Text ?? "").Replace("&", "").Trim();
        return name is "B_Save" or "B_Accept" or "B_OK" or "B_Ok"
            || text.Equals("Save", StringComparison.OrdinalIgnoreCase)
            || text.Equals("OK", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Done", StringComparison.OrdinalIgnoreCase);
    }

    private static void StyleGrid(DataGridView dgv)
    {
        dgv.EnableHeadersVisualStyles = false;
        dgv.BackgroundColor = Theme.Bg;
        dgv.GridColor = Theme.BarLine;
        dgv.BorderStyle = BorderStyle.None;
        var cell = dgv.DefaultCellStyle;
        cell.BackColor = Field;
        cell.ForeColor = Text;
        cell.SelectionBackColor = Theme.Panel;
        cell.SelectionForeColor = Text;
        dgv.AlternatingRowsDefaultCellStyle.BackColor = Theme.Track;
        dgv.AlternatingRowsDefaultCellStyle.ForeColor = Text;
        dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = Theme.Panel;
        dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = Text;
        dgv.RowsDefaultCellStyle.BackColor = Field;
        dgv.RowsDefaultCellStyle.ForeColor = Text;
        foreach (var head in new[] { dgv.ColumnHeadersDefaultCellStyle, dgv.RowHeadersDefaultCellStyle })
        {
            head.BackColor = Theme.PanelHead;
            head.ForeColor = Text;
            head.SelectionBackColor = Theme.Panel;
            head.SelectionForeColor = Text;
        }
        dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        foreach (DataGridViewColumn col in dgv.Columns)
            StyleColumn(col);
        dgv.ColumnAdded += (_, e) => StyleColumn(e.Column);
        dgv.EditingControlShowing += (_, e) =>
        {
            if (e.Control is null)
                return;
            e.Control.BackColor = Field;
            e.Control.ForeColor = Text;
            if (e.Control is ComboBox cb)
                cb.FlatStyle = FlatStyle.Flat;
        };
    }

    private static void StyleColumn(DataGridViewColumn col)
    {
        if (col is DataGridViewComboBoxColumn combo)
            combo.FlatStyle = FlatStyle.Flat;
        if (col is DataGridViewCheckBoxColumn check)
            check.FlatStyle = FlatStyle.Flat;
        var s = col.DefaultCellStyle;
        if (Plain(s.BackColor))
            s.BackColor = Color.Empty;
        if (PlainText(s.ForeColor))
            s.ForeColor = Color.Empty;
    }

    private static void StyleStrip(ToolStrip ts)
    {
        ts.Renderer = new DarkRenderer();
        ts.BackColor = Theme.Bar;
        ts.ForeColor = Text;
        foreach (ToolStripItem item in ts.Items)
            StyleItem(item);
        ts.ItemAdded += (_, e) => StyleItem(e.Item);
    }

    private static void StyleItem(ToolStripItem? item)
    {
        if (item is null)
            return;
        item.ForeColor = Text;
        if (item is ToolStripDropDownItem dd)
        {
            dd.DropDown.Renderer = new DarkRenderer();
            dd.DropDown.BackColor = Theme.Bar;
            foreach (ToolStripItem sub in dd.DropDownItems)
                StyleItem(sub);
        }
        if (item is ToolStripTextBox tb)
        {
            tb.BackColor = Field;
            tb.ForeColor = Text;
        }
        if (item is ToolStripComboBox cb)
        {
            cb.BackColor = Field;
            cb.ForeColor = Text;
            cb.FlatStyle = FlatStyle.Flat;
        }
    }

    /// <summary>Tabs drawn as dark pills, with PKHeX's tab pictures kept.</summary>
    private static void StyleTabs(TabControl tc)
    {
        if (tc.Alignment is TabAlignment.Left or TabAlignment.Right)
            return; // sideways tabs draw rotated text; leave them as PKHeX made them
        tc.DrawMode = TabDrawMode.OwnerDrawFixed;
        tc.DrawItem += (_, e) =>
        {
            var g = e.Graphics;
            if (e.Index < 0 || e.Index >= tc.TabPages.Count)
                return;
            var page = tc.TabPages[e.Index];
            bool on = e.Index == tc.SelectedIndex;
            var r = e.Bounds;
            // Paint the empty part of the header strip (beside the last tab), so no light strip shows there.
            // Only that part: Windows draws the selected tab last, so painting more would cover the other tabs.
            {
                using var strip = new SolidBrush(Theme.Bg);
                var last = tc.GetTabRect(tc.TabPages.Count - 1);
                g.FillRectangle(strip, new Rectangle(last.Right, 0, Math.Max(0, tc.Width - last.Right), last.Bottom + 2));
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 1);
            Theme.Fill(g, box, 6, on ? Theme.Panel : Theme.Bar);
            if (on)
            {
                using var pen = new Pen(Theme.Accent, 2);
                g.DrawLine(pen, box.Left + 6, box.Bottom - 1, box.Right - 6, box.Bottom - 1);
            }
            Image? img = null;
            if (tc.ImageList is { } list)
            {
                if (page.ImageIndex >= 0 && page.ImageIndex < list.Images.Count)
                    img = list.Images[page.ImageIndex];
                else if (!string.IsNullOrEmpty(page.ImageKey) && list.Images.ContainsKey(page.ImageKey))
                    img = list.Images[page.ImageKey];
            }
            var textRect = new RectangleF(r.X, r.Y, r.Width, r.Height);
            if (img is not null)
            {
                bool imageOnly = string.IsNullOrWhiteSpace(page.Text);
                float ix = imageOnly ? box.X + (box.Width - img.Width) / 2 : box.X + 5;
                g.DrawImage(img, ix, box.Y + (box.Height - img.Height) / 2, img.Width, img.Height);
                textRect = new RectangleF(ix + img.Width + 2, r.Y, r.Right - ix - img.Width - 2, r.Height);
                if (imageOnly)
                    return;
            }
            TextRenderer.DrawText(g, page.Text, tc.Font, Rectangle.Round(textRect), on ? Color.White : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        };
        tc.Invalidate();
    }

    private sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) => RoundedEdges = false;

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Color.White : Theme.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.White;
            base.OnRenderArrow(e);
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Bar;
        public override Color MenuItemSelected => Theme.Panel;
        public override Color MenuItemSelectedGradientBegin => Theme.Panel;
        public override Color MenuItemSelectedGradientEnd => Theme.Panel;
        public override Color MenuItemPressedGradientBegin => Theme.PanelHead;
        public override Color MenuItemPressedGradientEnd => Theme.PanelHead;
        public override Color MenuItemBorder => Theme.PanelEdge;
        public override Color MenuBorder => Theme.BarLine;
        public override Color MenuStripGradientBegin => Theme.Bar;
        public override Color MenuStripGradientEnd => Theme.Bar;
        public override Color ToolStripGradientBegin => Theme.Bar;
        public override Color ToolStripGradientMiddle => Theme.Bar;
        public override Color ToolStripGradientEnd => Theme.Bar;
        public override Color ToolStripBorder => Theme.BarLine;
        public override Color ImageMarginGradientBegin => Theme.Bar;
        public override Color ImageMarginGradientMiddle => Theme.Bar;
        public override Color ImageMarginGradientEnd => Theme.Bar;
        public override Color SeparatorDark => Theme.BarLine;
        public override Color SeparatorLight => Theme.BarLine;
        public override Color ButtonSelectedHighlight => Theme.Panel;
        public override Color ButtonSelectedGradientBegin => Theme.Panel;
        public override Color ButtonSelectedGradientEnd => Theme.Panel;
        public override Color ButtonPressedGradientBegin => Theme.PanelHead;
        public override Color ButtonPressedGradientEnd => Theme.PanelHead;
        public override Color CheckBackground => Theme.Panel;
        public override Color CheckSelectedBackground => Theme.Row;
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
