using System;
using SWAIAssistant.Services;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SWAIAssistant
{
    internal static class ProportionalLayout
    {
        private sealed record Item(Control Control, Rectangle Bounds);

        public static void Enable(Form form)
        {
            form.FormBorderStyle = FormBorderStyle.Sizable;
            foreach (Control child in form.Controls)
            {
                if (child is Button button)
                {
                    bool primary = button.Text is "全局扫描   F5" or "保存设置" or "开始咨询"
                        or "开始融合诊断" or "发送 →" or "完成 / 关闭";
                    button.Font = UiTheme.ButtonFont;
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 0;
                    button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(51, 127, 235) : Color.FromArgb(53, 73, 101);
                    button.BackColor = primary ? Color.FromArgb(33, 103, 206) :
                        form is Form1 && button.Text is not ("手动诊断" or "撤销" or "AI 示范") &&
                        !button.Text.StartsWith("L") ? UiTheme.Bg : UiTheme.Surface;
                    button.ForeColor = primary ? Color.White : UiTheme.Text;
                    button.Cursor = Cursors.Hand;
                    button.Paint += (_, e) =>
                    {
                        if (button.Enabled) return;
                        e.Graphics.Clear(UiTheme.Panel);
                        TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle,
                            UiTheme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    };
                }
                if (child is TextBox or NumericUpDown or ComboBox)
                {
                    child.BackColor = UiTheme.Surface;
                    child.ForeColor = UiTheme.Text;
                    if (child is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
                    if (child is TextBox input) input.BorderStyle = BorderStyle.FixedSingle;
                }
                if (child is RichTextBox rich) rich.BorderStyle = BorderStyle.None;
            }
            var items = Capture(form);
            int footerHeight = 0;
            int width = form.ClientSize.Width;
            int height = form.ClientSize.Height - form.Padding.Vertical;
            foreach (var item in items)
            {
                if (item.Control.Parent != form) continue;
                width = Math.Max(width, item.Bounds.Right + 14);
                height = Math.Max(height, item.Bounds.Bottom + 10);
            }
            foreach (Control child in form.Controls)
                if (child.Dock == DockStyle.Bottom) footerHeight += child.Height;
            height = Math.Max(height, form.ClientSize.Height - footerHeight);
            if (form is Form1) { width = 800; height = 456; }
            else form.ClientSize = new Size(width, height + footerHeight);

            form.AutoScaleMode = AutoScaleMode.None;
            form.AutoScroll = true;
            bool resizing = false;
            form.ClientSizeChanged += (_, _) => Resize();
            form.DpiChanged += (_, _) => Resize();
            form.Shown += (_, _) =>
            {
                var area = Screen.FromControl(form).WorkingArea;
                int targetWidth = Math.Min(area.Width, form.AutoScrollMinSize.Width + form.Width - form.ClientSize.Width);
                int targetHeight = Math.Min(area.Height, form.AutoScrollMinSize.Height + footerHeight + form.Height - form.ClientSize.Height);
                if (form.WindowState == FormWindowState.Normal)
                {
                    form.Size = new Size(Math.Min(area.Width, Math.Max(form.Width, targetWidth)),
                        Math.Min(area.Height, Math.Max(form.Height, targetHeight)));
                    form.Location = new Point(Math.Max(area.Left, Math.Min(form.Left, area.Right - form.Width)),
                        Math.Max(area.Top, Math.Min(form.Top, area.Bottom - form.Height)));
                }
                Resize();
            };
            Resize();

            void Resize()
            {
                if (resizing || form.WindowState == FormWindowState.Minimized) return;
                resizing = true;
                form.SuspendLayout();
                try
                {
                    float dpi = form.DeviceDpi / 96f;
                    if (form is Form1 { Floating: true } compact)
                    {
                        compact.ArrangeFloating();
                        return;
                    }
                    if (form is Form1)
                        foreach (Control child in form.Controls)
                            if (child is StatusStrip) footerHeight = child.Height;
                    var minimum = new Size(Scale(width, dpi), Scale(height, dpi));
                    if (form.AutoScrollMinSize != minimum) form.AutoScrollMinSize = minimum;
                    float sx = Math.Max(dpi, (float)form.ClientSize.Width / width);
                    float sy = Math.Max(dpi, (float)(form.ClientSize.Height - footerHeight) / height);
                    var scroll = form.AutoScrollPosition;
                    if (form is Form1 main)
                    {
                        main.ArrangeWorkspace(new Rectangle(scroll, new Size(
                            Math.Max(minimum.Width, form.ClientSize.Width),
                            Math.Max(minimum.Height, form.ClientSize.Height - footerHeight))), dpi);
                        return;
                    }
                    foreach (var item in items)
                    {
                        var b = item.Bounds;
                        int x = Scale(b.X, sx);
                        int y = Scale(b.Y, sy);
                        int w = Scale(b.Right, sx) - x;
                        int h = Scale(b.Bottom, sy) - y;
                        if (item.Control is Button button)
                        {
                            int compactWidth = Math.Max(Scale(68, dpi),
                                TextRenderer.MeasureText(button.Text, button.Font).Width + Scale(24, dpi));
                            int compactHeight = Scale(30, dpi);
                            if (form is SettingsForm)
                                x = Scale(175, sx) + Scale(b.X - 175, dpi);
                            if (form is ManualDiagnosisForm && button.Text.StartsWith("L"))
                                x = Scale(20, sx) + Scale(b.X - 20, dpi);
                            if (form is CoachForm or PracticeForm || button.Text == "关闭")
                                x += w - compactWidth;
                            y += (h - compactHeight) / 2;
                            w = compactWidth;
                            h = compactHeight;
                        }
                        if (item.Control.Parent == form)
                        {
                            x += scroll.X;
                            y += scroll.Y;
                        }
                        item.Control.SetBounds(x, y, w, h);
                    }
                }
                finally
                {
                    form.ResumeLayout(true);
                    resizing = false;
                }
            }
        }

        private static List<Item> Capture(Control parent)
        {
            var items = new List<Item>();
            foreach (Control child in parent.Controls)
            {
                if (child.Dock != DockStyle.None) continue;
                items.Add(new Item(child, child.Bounds));
                if (child is Panel panel) items.AddRange(Capture(panel));
            }
            return items;
        }

        private static int Scale(int value, float factor) => (int)Math.Round(value * factor);
    }
}
