using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// 专项练习窗口（V16 新增）——"诊断 → 练习"闭环的界面。
    /// 根据当前扫描出的错误推荐一套针对性练习：
    ///   练习目标 / 准备步骤 / 练习任务 / 自测清单（可勾选）/ 验收标准。
    /// 学生照着任务在 SolidWorks 里重做一遍，逐条勾选自测清单，形成肌肉记忆。
    /// 配置 AI 后可一键生成"变式练习"，换场景再练，防止背答案。
    /// </summary>
    public class PracticeForm : Form
    {
        private readonly PracticeService _service;
        private PracticeService.Practice _current;
        private readonly RichTextBox rtb = new RichTextBox();
        private readonly Button btnVariant = new Button();
        private readonly Button btnDone = new Button();
        private readonly CheckedListBox chkList = new CheckedListBox();
        private readonly Label lblProgress = new Label();

        public PracticeForm(PracticeService service, string errorText)
        {
            _service = service;
            _current = service.Recommend(errorText);
            Text = "专项练习 · 针对当前错误练一遍";
            Size = new Size(720, 660);
            MinimumSize = new Size(640, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildUI();
            ProportionalLayout.Enable(this);
            Render();
        }

        private void BuildUI()
        {
            // 顶部说明
            var lbl = new Label
            {
                Text = "光看懂不够——照着下面的任务，在 SolidWorks 里自己再做一遍。",
                Location = new Point(20, 16), Size = new Size(660, 28),
                Font = UiTheme.BodyFont, ForeColor = UiTheme.TextDim
            };
            Controls.Add(lbl);

            // 练习正文
            rtb.Location = new Point(20, 50); rtb.Size = new Size(660, 350);
            rtb.BackColor = UiTheme.Panel; rtb.ForeColor = UiTheme.Text;
            rtb.ReadOnly = true; rtb.Font = UiTheme.BodyFont;
            rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
            Controls.Add(rtb);

            // 自测清单
            var lblChk = new Label
            {
                Text = "自测清单（做到就勾选）：", Location = new Point(20, 408),
                Size = new Size(300, 26), Font = UiTheme.BodyFont, ForeColor = UiTheme.Text
            };
            Controls.Add(lblChk);
            chkList.Location = new Point(20, 436); chkList.Size = new Size(660, 120);
            chkList.BackColor = UiTheme.Panel; chkList.ForeColor = UiTheme.Text;
            chkList.Font = UiTheme.BodyFont;
            chkList.CheckOnClick = true;
            chkList.ItemCheck += ChkList_ItemCheck;
            Controls.Add(chkList);

            lblProgress.Location = new Point(20, 566); lblProgress.Size = new Size(400, 28);
            lblProgress.Font = UiTheme.BodyFont; lblProgress.ForeColor = UiTheme.Warn;
            Controls.Add(lblProgress);

            // 变式练习按钮
            btnVariant.Text = "生成变式练习";
            btnVariant.Location = new Point(430, 560); btnVariant.Size = new Size(130, 36);
            btnVariant.BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Demo);
            btnVariant.ForeColor = Color.White; btnVariant.FlatStyle = FlatStyle.Flat;
            btnVariant.Cursor = Cursors.Hand; btnVariant.Font = UiTheme.BodyFont;
            btnVariant.Click += BtnVariant_Click;
            Controls.Add(btnVariant);

            btnDone.Text = "完成 / 关闭";
            btnDone.Location = new Point(570, 560); btnDone.Size = new Size(110, 36);
            btnDone.BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Scan);
            btnDone.ForeColor = Color.White; btnDone.FlatStyle = FlatStyle.Flat;
            btnDone.Cursor = Cursors.Hand; btnDone.Font = UiTheme.BodyFont;
            btnDone.Click += (s, e) => Close();
            Controls.Add(btnDone);

            var tip = new ToolTip { AutoPopDelay = 5000 };
            tip.SetToolTip(btnVariant, "配置 AI 后，换一个场景生成同知识点的变式练习，防止背答案");
        }

        private void Render()
        {
            Text = "专项练习 · " + _current.Title;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("════════ " + _current.Title + " ════════");
            sb.AppendLine("难度：" + new string('★', Math.Max(1, Math.Min(5, _current.Difficulty)))
                        + "   规则：" + _current.RuleId);
            sb.AppendLine();
            sb.AppendLine("【练习目标】");
            sb.AppendLine("  " + _current.Goal);
            sb.AppendLine();
            sb.AppendLine("【一、准备 / 复现场景】");
            for (int i = 0; i < _current.Prep.Count; i++)
                sb.AppendLine("  " + (i + 1) + ". " + _current.Prep[i]);
            sb.AppendLine();
            sb.AppendLine("【二、练习任务（自己动手做）】");
            for (int i = 0; i < _current.Tasks.Count; i++)
                sb.AppendLine("  " + (i + 1) + ". " + _current.Tasks[i]);
            sb.AppendLine();
            sb.AppendLine("【验收标准】");
            sb.AppendLine("  " + _current.Acceptance);
            sb.AppendLine();
            sb.AppendLine("【小贴士】");
            sb.AppendLine("  " + _current.Tip);
            rtb.Text = sb.ToString();

            chkList.Items.Clear();
            foreach (string s in _current.Checklist) chkList.Items.Add(s, false);
            UpdateProgress();
        }

        private void ChkList_ItemCheck(object? sender, ItemCheckEventArgs e)
        {
            // ItemCheck 发生在状态改变前，用 Task 延后刷新进度
            this.BeginInvoke(new Action(UpdateProgress));
        }

        private void UpdateProgress()
        {
            int done = 0;
            for (int i = 0; i < chkList.Items.Count; i++)
                if (chkList.GetItemChecked(i)) done++;
            int total = chkList.Items.Count;
            lblProgress.Text = total == 0 ? "自测进度：—"
                : "自测进度：" + done + " / " + total
                  + (done == total ? "  ✓ 全部达成，可以收工！" : "");
        }

        private async void BtnVariant_Click(object? sender, EventArgs e)
        {
            btnVariant.Enabled = false;
            btnVariant.Text = "生成中…";
            try
            {
                var variant = await _service.GenerateVariantAsync(_current);
                if (variant == null)
                {
                    MessageBox.Show("生成变式练习需要先配置 AI：点主界面「AI 设置」填服务商和 Key 即可。" +
                                    "\n\n不配置也没关系——上面的标准练习完全够用，且离线就能做。",
                        "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    _current = variant;
                    Render();
                    MessageBox.Show("已生成变式练习：换了个场景，考察的还是同一个知识点。",
                        "变式练习", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnVariant.Enabled = true;
                btnVariant.Text = "生成变式练习";
            }
        }
    }
}
