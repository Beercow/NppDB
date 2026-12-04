using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace NppDB.Comm
{
    // All registrations and Notepad++ notifications run on the UI thread.
    public static class PluginTheme
    {
        private sealed class SavedStyles
        {
            public readonly List<Action> Restore = new List<Action>();
        }

        private static readonly List<WeakReference> roots = new List<WeakReference>();
        private static readonly ConditionalWeakTable<Control, SavedStyles> saved =
            new ConditionalWeakTable<Control, SavedStyles>();
        private static Color panel, field, hot, text, edge, link, error;
        private static bool dark;

        internal static bool IsDark { get { return dark; } }
        internal static Color HotColor { get { return hot; } }
        internal static Color EdgeColor { get { return edge; } }
        public static Color PanelColor { get { return dark ? panel : SystemColors.Control; } }

        public static void Register(Control root)
        {
            roots.RemoveAll(w => { var c = w.Target as Control; return c == null || c.IsDisposed; });
            roots.Add(new WeakReference(root));
            Apply(root);
        }

        public static void SetPalette(bool enabled, int[] colors)
        {
            dark = enabled;
            panel = GetColor(colors, 0, 0x303030);
            field = GetColor(colors, 3, 0x202020);
            hot = GetColor(colors, 2, 0x494949);
            text = GetColor(colors, 5, 0xe6e6e6);
            edge = GetColor(colors, 9, 0x646464);
            link = GetColor(colors, 8, 0x80baff);
            error = GetColor(colors, 4, 0x702d33);
            for (int i = roots.Count - 1; i >= 0; i--)
            {
                var root = roots[i].Target as Control;
                if (root == null || root.IsDisposed) roots.RemoveAt(i);
                else Apply(root);
            }
        }

        private static Color GetColor(int[] colors, int index, int fallback)
        {
            if (colors != null) return ColorTranslator.FromWin32(colors[index]);
            return Color.FromArgb(255, Color.FromArgb(fallback));
        }

        private static void Apply(Control root)
        {
            SavedStyles previous;
            root.SuspendLayout();
            try
            {
                if (saved.TryGetValue(root, out previous))
                {
                    foreach (var restore in previous.Restore) restore();
                    saved.Remove(root);
                }
                if (dark)
                {
                    var styles = saved.GetOrCreateValue(root);
                    Paint(root, styles.Restore);
                }
            }
            finally { root.ResumeLayout(); }
            root.Invalidate(true);
        }

        private static void Paint(Control c, List<Action> restore)
        {
            // Capture child styles before changing any inherited parent colors.
            foreach (Control child in c.Controls) Paint(child, restore);
            Color bg = c.BackColor, fg = c.ForeColor;
            restore.Add(() => { c.BackColor = bg; c.ForeColor = fg; });
            var page = c as TabPage;
            if (page != null)
            {
                bool visual = page.UseVisualStyleBackColor;
                restore.Add(() => page.UseVisualStyleBackColor = visual);
            }
            var button = c as ButtonBase;
            bool buttonVisual = button != null && button.UseVisualStyleBackColor;
            // Changing DataGridView.ForeColor also changes DefaultCellStyle.ForeColor on Windows.
            // Save the actual light cell colors before touching the control properties.
            var grid = c as DataGridView;
            if (grid != null)
            {
                Color oldGrid = grid.GridColor, oldBg = grid.BackgroundColor;
                bool headers = grid.EnableHeadersVisualStyles;
                restore.Add(() => { grid.EnableHeadersVisualStyles = headers;
                    grid.GridColor = oldGrid; grid.BackgroundColor = oldBg; });
                var rowBorder = grid.RowHeadersBorderStyle;
                var columnBorder = grid.ColumnHeadersBorderStyle;
                restore.Add(() => { grid.RowHeadersBorderStyle = rowBorder; grid.ColumnHeadersBorderStyle = columnBorder; });
                grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                grid.EnableHeadersVisualStyles = false;
                grid.Paint += PaintScrollCorner;
                restore.Add(() => grid.Paint -= PaintScrollCorner);
                grid.GridColor = edge;
                grid.BackgroundColor = field;
                PaintCells(grid.DefaultCellStyle, field, restore);
                PaintCells(grid.ColumnHeadersDefaultCellStyle, panel, restore);
                PaintCells(grid.RowHeadersDefaultCellStyle, panel, restore);
            }
            c.BackColor = c is TreeView || c is TextBoxBase || c is ComboBox ? field : panel;
            c.ForeColor = text;
            if (c.Name == "lblError") c.BackColor = error;

            var scroll = c as ScrollBar;
            if (scroll != null && Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                var painter = new ScrollBarPaint(scroll);
                restore.Add(painter.Detach);
            }
            var strip = c as ToolStrip;
            if (strip != null)
            {
                var mode = strip.RenderMode;
                var renderer = strip.Renderer;
                restore.Add(() => { if (mode == ToolStripRenderMode.Custom) strip.Renderer = renderer;
                    else strip.RenderMode = mode; });
                strip.Renderer = new ToolStripProfessionalRenderer(new StripColors()) { RoundedEdges = false };
            }
            if (button != null)
            {
                var style = button.FlatStyle;
                bool visual = buttonVisual;
                restore.Add(() => { button.FlatStyle = style; button.UseVisualStyleBackColor = visual; });
                button.FlatStyle = FlatStyle.Flat;
                button.UseVisualStyleBackColor = false;
            }
            if (page != null)
            {
                // Setting BackColor can switch off visual-style painting on a TabPage.
                page.UseVisualStyleBackColor = false;
            }
            var tabs = c as TabControl;
            if (tabs != null)
            {
                var mode = tabs.DrawMode;
                restore.Add(() => { tabs.DrawItem -= DrawTab; tabs.DrawMode = mode; });
                tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
                tabs.DrawItem += DrawTab;
                var surface = tabs as ResultTabs;
                if (surface != null)
                {
                    surface.UseDarkSurface(true);
                    restore.Add(() => surface.UseDarkSurface(false));
                }
            }
            var label = c as LinkLabel;
            if (label != null)
            {
                var old = label.LinkColor;
                restore.Add(() => label.LinkColor = old);
                label.LinkColor = link;
            }
        }

        private static void PaintScrollCorner(object sender, PaintEventArgs e)
        {
            var grid = (DataGridView)sender;
            ScrollBar horizontal = null, vertical = null;
            foreach (Control child in grid.Controls)
            {
                if (!child.Visible) continue;
                if (child is HScrollBar) horizontal = (ScrollBar)child;
                if (child is VScrollBar) vertical = (ScrollBar)child;
            }
            if (horizontal == null || vertical == null) return;
            using (var brush = new SolidBrush(panel))
                e.Graphics.FillRectangle(brush, vertical.Left, horizontal.Top, vertical.Width, horizontal.Height);
        }

        private static void PaintCells(DataGridViewCellStyle style, Color bg, List<Action> restore)
        {
            Color oldBg = style.BackColor, oldFg = style.ForeColor;
            Color oldSel = style.SelectionBackColor, oldSelText = style.SelectionForeColor;
            restore.Add(() => { style.BackColor = oldBg; style.ForeColor = oldFg;
                style.SelectionBackColor = oldSel; style.SelectionForeColor = oldSelText; });
            style.BackColor = bg; style.ForeColor = text;
            style.SelectionBackColor = hot; style.SelectionForeColor = text;
        }

        private static void DrawTab(object sender, DrawItemEventArgs e)
        {
            var tabs = (TabControl)sender;
            Color bg = tabs.SelectedIndex == e.Index ? hot : panel;
            using (var brush = new SolidBrush(bg)) e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds, text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
        }

        private sealed class StripColors : ProfessionalColorTable
        {
            public override Color ToolStripGradientBegin { get { return panel; } }
            public override Color ToolStripGradientMiddle { get { return panel; } }
            public override Color ToolStripGradientEnd { get { return panel; } }
            public override Color ToolStripDropDownBackground { get { return panel; } }
            public override Color ToolStripBorder { get { return edge; } }
            public override Color MenuBorder { get { return edge; } }
            public override Color ButtonSelectedGradientBegin { get { return hot; } }
            public override Color ButtonSelectedGradientMiddle { get { return hot; } }
            public override Color ButtonSelectedGradientEnd { get { return hot; } }
            public override Color MenuItemSelected { get { return hot; } }
            public override Color SeparatorDark { get { return edge; } }
            public override Color SeparatorLight { get { return panel; } }
        }
    }
}
