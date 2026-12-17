using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// 工程咨询窗口：像"嵌在工具里的即时工程助手"。
    /// 选咨询类型 → 填问题 → 系统自动带当前模型上下文问 AI → 显示回答。
    /// 让用户不用切浏览器查公差/选轴承/估受力，思路不打断。
    /// </summary>
    public class ConsultForm : Form
    {
        private readonly EngineeringConsultService _consult;
        private readonly ComboBox cmbTask = new ComboBox();
        private readonly TextBox txtQuestion = new TextBox();
        private readonly RichTextBox rtbAnswer = new RichTextBox();
        private readonly Label lblContext = new Label();
        private readonly Button btnAsk = new Button();
        private string _taskKey = "fit";

        public ConsultForm(EngineeringConsultService consult)
        {
            _consult = consult;
            Text = "工程咨询 · 带当前模型上下文";
            Size = new Size(720, 560);
            MinimumSize = new Size(620, 480);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildUI();
            ProportionalLayout.Enable(this);
        }

        private void BuildUI()
        {
            // 任务下拉
            var lblTask = new Label { Text = "咨询类型：", Location = new Point(24, 22),
                Size = new Size(90, 26), Font = UiTheme.BodyFont, ForeColor = UiTheme.Text };
            Controls.Add(lblTask);
            cmbTask.Location = new Point(120, 18);
            cmbTask.Size = new Size(250, 28);
            cmbTask.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTask.Font = UiTheme.BodyFont;
            foreach (var t in EngineeringConsultService.GetTasks())
                cmbTask.Items.Add(t.Name);
            cmbTask.SelectedIndex = 0;
            cmbTask.SelectedIndexChanged += CmbTask_SelectedIndexChanged;
            Controls.Add(cmbTask);

            // 上下文提示
            lblContext.Location = new Point(390, 20);
            lblContext.Size = new Size(300, 30);
            lblContext.Font = new Font(UiTheme.BodyFont, FontStyle.Italic);
            lblContext.ForeColor = Color.Gray;
            lblContext.Text = "自动附带当前模型信息";
            Controls.Add(lblContext);

            // 问题输入
            var lblQ = new Label { Text = "你的问题：", Location = new Point(24, 62),
                Size = new Size(90, 26), Font = UiTheme.BodyFont, ForeColor = UiTheme.Text };
            Controls.Add(lblQ);
            txtQuestion.Location = new Point(120, 58);
            txtQuestion.Size = new Size(570, 70);
            txtQuestion.Multiline = true;
            txtQuestion.Font = UiTheme.BodyFont;
            txtQuestion.Text = EngineeringConsultService.GetTasks()[0].Placeholder;
            Controls.Add(txtQuestion);

            // 咨询按钮
            btnAsk.Text = "开始咨询";
            btnAsk.Location = new Point(120, 140);
            btnAsk.Size = new Size(120, 36);
            btnAsk.BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Hint);
            btnAsk.ForeColor = Color.White;
            btnAsk.FlatStyle = FlatStyle.Flat;
            btnAsk.Cursor = Cursors.Hand;
            btnAsk.Font = UiTheme.BodyFont;
            btnAsk.Click += BtnAsk_Click;
            Controls.Add(btnAsk);

            // 回答区
            var lblA = new Label { Text = "AI 回答：", Location = new Point(24, 190),
                Size = new Size(90, 26), Font = UiTheme.BodyFont, ForeColor = UiTheme.Text };
            Controls.Add(lblA);
            rtbAnswer.Location = new Point(24, 220);
            rtbAnswer.Size = new Size(666, 280);
            rtbAnswer.BackColor = UiTheme.Panel;
            rtbAnswer.ForeColor = UiTheme.Text;
            rtbAnswer.ReadOnly = true;
            rtbAnswer.Font = UiTheme.BodyFont;
            rtbAnswer.ScrollBars = RichTextBoxScrollBars.Vertical;
            Controls.Add(rtbAnswer);
        }

        private void CmbTask_SelectedIndexChanged(object? sender, EventArgs e)
        {
            int idx = cmbTask.SelectedIndex;
            var tasks = EngineeringConsultService.GetTasks();
            if (idx >= 0 && idx < tasks.Count)
            {
                _taskKey = tasks[idx].Key;
                txtQuestion.Text = tasks[idx].Placeholder;
            }
        }

        private async void BtnAsk_Click(object? sender, EventArgs e)
        {
            string question = txtQuestion.Text.Trim();
            if (string.IsNullOrWhiteSpace(question))
            {
                MessageBox.Show("请先输入你的问题。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnAsk.Enabled = false;
            rtbAnswer.Text = "正在结合当前模型上下文咨询 AI，请稍候…";
            try
            {
                var result = await _consult.ConsultAsync(_taskKey, question);
                rtbAnswer.Text =
                    "──── AI 回答 ────\n\n" + result.Answer + "\n\n" +
                    "──── 本次使用的上下文 ────\n" + result.Context + "\n\n" +
                    "提示：涉及具体标准/参数时请以国家标准手册为准。";
            }
            catch (Exception ex)
            {
                rtbAnswer.Text = "咨询失败：" + ex.Message;
            }
            finally
            {
                btnAsk.Enabled = true;
            }
        }
    }
}
