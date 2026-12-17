using System;
using System.Drawing;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    public partial class Form1
    {
        private Button _floatButton = null!;
        private readonly Label _floatStatus = new Label
        {
            Visible = false, ForeColor = UiTheme.TextDim, Font = UiTheme.ButtonFont,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false
        };
        private Rectangle _fullBounds, _floatBounds;
        private Size _fullMinimum;
        private bool _wasMaximized;
        internal bool Floating { get; private set; }

        private void ToggleFloating()
        {
            var work = Screen.FromControl(this).WorkingArea;
            SuspendLayout();
            try
            {
                if (!Floating)
                {
                    _wasMaximized = WindowState == FormWindowState.Maximized;
                    _fullBounds = _wasMaximized ? RestoreBounds : Bounds;
                    _fullMinimum = MinimumSize;
                }
                else _floatBounds = Bounds;
                WindowState = FormWindowState.Normal;
                AutoScrollPosition = Point.Empty;
                Floating = !Floating;
                TopMost = Floating;
                MaximizeBox = !Floating;
                Text = Floating ? "SW-AI  ·  悬浮诊断" : "SW-AI 过程诊断助手 V24";
                _floatButton.Text = Floating ? "返回主界面" : "悬浮精简";
                foreach (Control child in Controls)
                {
                    if (child == _floatStatus) child.Visible = Floating;
                    else child.Visible = !Floating || child == _floatButton || child == btnScan ||
                        child == btnRecheck || child == btnL1 || child == btnL2 || child == btnL3 ||
                        child == btnPractice || child == btnCoach || child == btnConsult ||
                        child == dgvTasks || child == rtbResult;
                }
                if (Floating)
                {
                    AutoScrollMinSize = Size.Empty;
                    AutoScroll = false;
                    MinimumSize = SizeFromClientSize(LogicalToDeviceUnits(new Size(324, 300)));
                    if (_floatBounds.IsEmpty)
                    {
                        var size = SizeFromClientSize(LogicalToDeviceUnits(new Size(350, 404)));
                        _floatBounds = new Rectangle(work.Right - size.Width - LogicalToDeviceUnits(16),
                            work.Top + LogicalToDeviceUnits(50), size.Width, size.Height);
                    }
                    var target = _floatBounds;
                    target.Width = Math.Min(target.Width, work.Width);
                    target.Height = Math.Min(target.Height, work.Height);
                    target.X = Math.Max(work.Left, Math.Min(target.X, work.Right - target.Width));
                    target.Y = Math.Max(work.Top, Math.Min(target.Y, work.Bottom - target.Height));
                    Bounds = target;
                    ArrangeFloating();
                }
                else
                {
                    MinimumSize = _fullMinimum;
                    AutoScroll = true;
                    Bounds = _fullBounds;
                    if (_wasMaximized) WindowState = FormWindowState.Maximized;
                }
            }
            finally { ResumeLayout(true); }
        }

        internal void ArrangeFloating()
        {
            int D(int value) => LogicalToDeviceUnits(value);
            int gap = D(6), pad = D(10), width = ClientSize.Width - 2 * pad;
            int height = D(28), top = pad;
            int scan = D(104), restore = D(94);
            btnScan!.SetBounds(pad, top, scan, height);
            btnRecheck.SetBounds(pad + scan + gap, top, D(82), height);
            _floatButton.SetBounds(pad + width - restore, top, restore, height);
            top += height + gap;
            int third = (width - 2 * gap) / 3;
            void Row(Button first, Button second, Button last)
            {
                first.SetBounds(pad, top, third, height);
                second.SetBounds(pad + third + gap, top, third, height);
                last.SetBounds(pad + 2 * (third + gap), top, width - 2 * (third + gap), height);
            }
            Row(btnL1!, btnL2!, btnL3!);
            top += height + gap;
            Row(btnPractice!, btnCoach!, btnConsult!);
            top += height + pad;
            int bottom = ClientSize.Height - D(46);
            int list = Math.Min(D(152), (bottom - top) * 2 / 5);
            dgvTasks!.SetBounds(pad, top, width, list);
            dgvTasks.ColumnHeadersHeight = D(26);
            dgvTasks.DefaultCellStyle.Padding = new Padding(D(4), D(2), D(4), D(2));
            top += list + gap;
            rtbResult!.SetBounds(pad, top, width, Math.Max(1, bottom - top));
            _floatStatus.SetBounds(pad, bottom, width, D(44));
        }
    }
}
