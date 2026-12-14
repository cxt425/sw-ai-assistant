using System.Drawing;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    internal static class TextDialog
    {
        public static void Show(Form owner, string title, string text)
        {
            using var dialog = new Form
            {
                Text = title, StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(600, 340), MinimumSize = new Size(320, 220),
                AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi,
                MinimizeBox = false, ShowInTaskbar = false,
                BackColor = UiTheme.Bg, Font = UiTheme.BodyFont
            };
            var body = new RichTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, Text = text,
                WordWrap = true, ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                DetectUrls = false
            };
            var close = new Button
            {
                Text = "关闭", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                DialogResult = DialogResult.OK, Padding = new Padding(12, 4, 12, 4)
            };
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8)
            };
            footer.Controls.Add(close);
            dialog.Controls.Add(body);
            dialog.Controls.Add(footer);
            body.SendToBack();
            dialog.AcceptButton = close;
            dialog.CancelButton = close;
            dialog.ShowDialog(owner);
        }
    }
}
