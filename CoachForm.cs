using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// AI 苏格拉底教练窗口（V15 新增）。
    /// 与"三级提示"的单方面输出不同，这里是一场对话：
    ///   学生说出自己的判断 → 教练连续追问 → 逼学生自己想明白，全程不给答案。
    /// 顶部可切换 L1/L2/L3 辅导层级，中间是对话记录，底部输入学生的回答。
    /// 在线走大模型，离线走本地追问阶梯，断网也能完整演示。
    /// </summary>
    public class CoachForm : Form
    {
        private readonly SocraticCoachService _coach;
        private readonly string _errorText;
        private readonly RichTextBox rtbChat = new RichTextBox();
        private readonly TextBox txtInput = new TextBox();
        private readonly Button btnSend = new Button();
        private readonly Button btnRestart = new Button();
        private readonly RadioButton rbL1 = new RadioButton();
        private readonly RadioButton rbL2 = new RadioButton();
        private readonly RadioButton rbL3 = new RadioButton();
        private readonly Label lblHint = new Label();
        private bool _busy;

        public CoachForm(SocraticCoachService coach, string errorText, int level)
        {
            _coach = coach;
            _errorText = errorText;
            Text = "AI 苏格拉底教练 · 只追问，不给答案";
            Size = new Size(680, 620);
            MinimumSize = new Size(600, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildUI(level);
            ProportionalLayout.Enable(this);
            Start(level);
        }

        private void BuildUI(int level)
        {
            // 层级选择
            var lblLevel = new Label { Text = "辅导层级：", Location = new Point(20, 18),
                Size = new Size(90, 26), Font = UiTheme.BodyFont, ForeColor = UiTheme.Text };
            Controls.Add(lblLevel);

            rbL1.Text = "L1 引导观察"; rbL1.Location = new Point(110, 16); rbL1.Size = new Size(120, 28);
            rbL2.Text = "L2 给方向"; rbL2.Location = new Point(240, 16); rbL2.Size = new Size(115, 28);
            rbL3.Text = "L3 谈操作"; rbL3.Location = new Point(365, 16); rbL3.Size = new Size(115, 28);
            foreach (var rb in new RadioButton[] { rbL1, rbL2, rbL3 })
            {
                rb.Font = UiTheme.BodyFont; rb.ForeColor = UiTheme.Text;
                rb.CheckedChanged += RbLevel_CheckedChanged;
                Controls.Add(rb);
            }
            if (level == 2) rbL2.Checked = true;
            else if (level == 3) rbL3.Checked = true;
            else rbL1.Checked = true;

            btnRestart.Text = "重新开始"; btnRestart.Location = new Point(510, 14); btnRestart.Size = new Size(130, 32);
            btnRestart.BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral);
            btnRestart.ForeColor = Color.White; btnRestart.FlatStyle = FlatStyle.Flat;
            btnRestart.Cursor = Cursors.Hand; btnRestart.Font = UiTheme.BodyFont;
            btnRestart.Click += BtnRestart_Click;
            Controls.Add(btnRestart);

            // 说明条
            lblHint.Location = new Point(20, 50); lblHint.Size = new Size(620, 30);
            lblHint.Font = new Font(UiTheme.BodyFont, FontStyle.Italic);
            lblHint.ForeColor = UiTheme.TextDim;
            lblHint.Text = "规则：教练只问不答。把你的想法说出来，它会一路追问，逼你自己找到答案。";
            Controls.Add(lblHint);

            // 对话区
            rtbChat.Location = new Point(20, 86); rtbChat.Size = new Size(620, 390);
            rtbChat.BackColor = UiTheme.Panel; rtbChat.ForeColor = UiTheme.Text;
            rtbChat.ReadOnly = true; rtbChat.Font = UiTheme.BodyFont;
            rtbChat.ScrollBars = RichTextBoxScrollBars.Vertical;
            Controls.Add(rtbChat);

            // 输入区
            txtInput.Location = new Point(20, 488); txtInput.Size = new Size(500, 70);
            txtInput.Multiline = true; txtInput.Font = UiTheme.BodyFont;
            txtInput.BackColor = UiTheme.Surface; txtInput.ForeColor = UiTheme.Text;
            txtInput.KeyDown += TxtInput_KeyDown;
            Controls.Add(txtInput);

            btnSend.Text = "发送 →"; btnSend.Location = new Point(530, 488); btnSend.Size = new Size(110, 70);
            btnSend.BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Demo);
            btnSend.ForeColor = Color.White; btnSend.FlatStyle = FlatStyle.Flat;
            btnSend.Cursor = Cursors.Hand; btnSend.Font = UiTheme.BodyFont;
            btnSend.Click += BtnSend_Click;
            Controls.Add(btnSend);
        }

        private void Start(int level)
        {
            var reply = _coach.Start(_errorText, level);
            RenderChat();
            AppendLine(" coach-msg", "【" + _coach.RuleName + "】追问开始 · " + reply.Source);
        }

        private void RbLevel_CheckedChanged(object? sender, EventArgs e)
        {
            if (_busy) return;
            int level = rbL2.Checked ? 2 : rbL3.Checked ? 3 : 1;
            Start(level);
        }

        private void BtnRestart_Click(object? sender, EventArgs e)
        {
            if (_busy) return;
            int level = rbL2.Checked ? 2 : rbL3.Checked ? 3 : 1;
            Start(level);
        }

        private void TxtInput_KeyDown(object? sender, KeyEventArgs e)
        {
            // Ctrl+Enter 发送，避免回车换行冲突
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                BtnSend_Click(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            if (_busy) return;
            string answer = txtInput.Text.Trim();
            if (string.IsNullOrEmpty(answer))
            {
                MessageBox.Show("先把你的想法写出来，教练才能顺着追问。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _busy = true;
            btnSend.Enabled = false;
            txtInput.Clear();
            RenderChat();
            AppendLine("sys-msg", "正在思考下一个追问…");

            try
            {
                var reply = await _coach.ReplyAsync(answer);
                RenderChat();
                AppendLine("done-msg", "完成度 " + reply.Progress + "% · " + reply.Source
                    + (reply.IsComplete ? " · 本轮结束" : ""));
            }
            catch (Exception ex)
            {
                RenderChat();
                AppendLine("sys-msg", "追问失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
                btnSend.Enabled = true;
                txtInput.Focus();
            }
        }

        private void RenderChat()
        {
            rtbChat.Clear();
            foreach (var t in _coach.History)
            {
                if (t.Speaker == "我")
                {
                    AppendLine("me", "我：" + t.Text);
                }
                else
                {
                    AppendLine("coach", "教练（" + t.Source + "）：" + t.Text);
                }
            }
            rtbChat.SelectionStart = rtbChat.TextLength;
            rtbChat.ScrollToCaret();
        }

        private void AppendLine(string tag, string text)
        {
            int start = rtbChat.TextLength;
            rtbChat.AppendText(text + "\n");
            rtbChat.Select(start, text.Length);
            switch (tag)
            {
                case "me":
                    rtbChat.SelectionColor = UiTheme.Success; break;
                case "coach":
                    rtbChat.SelectionColor = UiTheme.Text; break;
                case "done-msg":
                    rtbChat.SelectionColor = UiTheme.Warn; break;
                case "sys-msg":
                    rtbChat.SelectionColor = UiTheme.TextDim; break;
                default:
                    rtbChat.SelectionColor = UiTheme.Accent; break;
            }
            rtbChat.Select(rtbChat.TextLength, 0);
            rtbChat.SelectionColor = UiTheme.Text;
            rtbChat.ScrollToCaret();
        }
    }
}
