using System;
using System.Drawing;
using System.Windows.Forms;
using SWAIAssistant.Models;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// 手动诊断窗口（V21 新增）——功能①「手动输入错误入口」+ 功能③「多源证据融合诊断」的展示界面。
    ///
    /// 解决的真实痛点：SolidWorks 里很多错误（自相交、悬空参考、零厚度、圆角失败等）
    /// 程序无法自动扫出来，但用户能看到报错文字。以往这些错误用不上规则库。
    /// 现在用户直接把报错文字粘进来，就能命中全部 11 类规则并拿到三级提示——
    /// 让"话术库再全也不会对不上号"。
    ///
    /// 同时可填特征类型、草图约束状态、系统错误数，四路证据融合出置信度（功能③），
    /// 让诊断从"命中一个词就下结论"升级为"多源证据加权、可解释、可复核"。
    /// </summary>
    public class ManualDiagnosisForm : Form
    {
        private readonly RuleEngine _ruleEngine;
        private readonly DiagnosisService _diagnosisService;
        private readonly AiHintService _hintService;
        private readonly Action<string>? _onErrorChosen;

        private TextBox? txtError;
        private ComboBox? cbFeatureType, cbConstraint, cbSysError;
        private RichTextBox? rtbResult;
        private Button? btnDiagnose, btnL1, btnL2, btnL3;
        private string _currentError = "";

        public ManualDiagnosisForm(RuleEngine ruleEngine, DiagnosisService diagnosisService,
            AiHintService hintService, Action<string>? onErrorChosen = null)
        {
            _ruleEngine = ruleEngine;
            _diagnosisService = diagnosisService;
            _hintService = hintService;
            _onErrorChosen = onErrorChosen;
            Text = "手动诊断 · 多源证据融合";
            Size = new Size(760, 620);
            MinimumSize = new Size(700, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;
            BuildUI();
            ProportionalLayout.Enable(this);
        }

        private void BuildUI()
        {
            int left = 18;

            var lblIntro = new Label
            {
                Text = "把 SolidWorks 的报错文字粘进来，或自己描述问题 —— 无需连接 SW 也能命中全部规则",
                Location = new Point(left, 14), Size = new Size(720, 24),
                ForeColor = UiTheme.Text, Font = UiTheme.BodyFont
            };
            Controls.Add(lblIntro);

            Controls.Add(new Label
            {
                Text = "报错描述 / 问题现象：", Location = new Point(left, 46), Size = new Size(200, 22),
                ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont
            });
            txtError = new TextBox
            {
                Location = new Point(left, 70), Size = new Size(720, 60),
                Multiline = true, ScrollBars = ScrollBars.Vertical,
                BackColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                Font = UiTheme.BodyFont, BorderStyle = BorderStyle.FixedSingle,
                Text = "示例：圆角失败，所选边无法生成指定半径；草图欠定义还有 2 个自由度"
            };
            Controls.Add(txtError);

            // 三个可选证据源
            int y = 142;
            Controls.Add(new Label
            {
                Text = "可选证据（用于多源融合，提高置信度）：", Location = new Point(left, y), Size = new Size(360, 22),
                ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont
            });

            Controls.Add(new Label { Text = "特征类型", Location = new Point(left, y + 26), Size = new Size(90, 20), ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont });
            cbFeatureType = NewCombo(new string[] { "未提供", "圆角 fillet", "倒角 chamfer", "孔 hole", "拉伸 extrude", "草图 profile" }, left, y + 46, 150);

            Controls.Add(new Label { Text = "草图约束状态", Location = new Point(left + 170, y + 26), Size = new Size(120, 20), ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont });
            cbConstraint = NewCombo(new string[] { "未提供", "0 无法解算", "1 欠定义", "2 过定义", "3 完全定义" }, left + 170, y + 46, 160);

            Controls.Add(new Label { Text = "系统错误数", Location = new Point(left + 350, y + 26), Size = new Size(120, 20), ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont });
            cbSysError = NewCombo(new string[] { "未提供", "0 无系统报错", ">0 有系统报错" }, left + 350, y + 46, 150);

            btnDiagnose = new Button
            {
                Text = "开始融合诊断", Location = new Point(left + 520, y + 44), Size = new Size(160, 34),
                BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Scan), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UiTheme.BodyFont
            };
            btnDiagnose.FlatAppearance.BorderSize = 0;
            btnDiagnose.Click += BtnDiagnose_Click;
            Controls.Add(btnDiagnose);

            rtbResult = new RichTextBox
            {
                Location = new Point(left, y + 92), Size = new Size(720, 268),
                BackColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                ReadOnly = true, Font = UiTheme.BodyFont,
                ScrollBars = RichTextBoxScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(rtbResult);

            // 三级提示按钮
            btnL1 = NewHintButton("L1 屏幕指路", left, y + 372, 1);
            btnL2 = NewHintButton("L2 方向提示", left + 108, y + 372, 2);
            btnL3 = NewHintButton("L3 操作提示", left + 216, y + 372, 3);
            var btnClose = new Button
            {
                Text = "关闭", Location = new Point(left + 600, y + 372), Size = new Size(120, 34),
                BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UiTheme.BodyFont
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            SetHintButtonsEnabled(false);
        }

        private ComboBox NewCombo(string[] items, int x, int y, int w)
        {
            var cb = new ComboBox
            {
                Location = new Point(x, y), Size = new Size(w, 28),
                BackColor = UiTheme.Surface, ForeColor = UiTheme.Text,
                Font = UiTheme.BodyFont, DropDownStyle = ComboBoxStyle.DropDownList
            };
            foreach (var it in items) cb.Items.Add(it);
            cb.SelectedIndex = 0;
            Controls.Add(cb);
            return cb;
        }

        private Button NewHintButton(string text, int x, int y, int level)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(104, 34),
                BackColor = UiTheme.ButtonColor(UiTheme.ButtonKind.Hint), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UiTheme.BodyFont
            };
            b.FlatAppearance.BorderSize = 0;
            b.Click += async (s, e) => await AskLevelAsync(level);
            Controls.Add(b);
            return b;
        }

        private void SetHintButtonsEnabled(bool enabled)
        {
            if (btnL1 != null) btnL1.Enabled = enabled;
            if (btnL2 != null) btnL2.Enabled = enabled;
            if (btnL3 != null) btnL3.Enabled = enabled;
        }

        private void BtnDiagnose_Click(object? sender, EventArgs e)
        {
            string text = txtError!.Text.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show("请先输入报错描述。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var input = new DiagnosisService.EvidenceInput { ErrorText = text };

            // ② 特征类型
            string ft = cbFeatureType!.SelectedIndex > 0 ? cbFeatureType.SelectedItem!.ToString()! : "";
            input.FeatureType = ft;

            // ③ 草图约束状态
            int csIdx = cbConstraint!.SelectedIndex;
            input.ConstraintStatus = csIdx == 0 ? -1 : csIdx - 1; // 项1=0无解 ... 项4=3完全

            // ④ 系统错误数
            int seIdx = cbSysError!.SelectedIndex;
            input.SystemErrorCount = seIdx == 0 ? -1 : (seIdx == 1 ? 0 : 1);

            var verdicts = _diagnosisService.Diagnose(input);
            _currentError = text;
            SetHintButtonsEnabled(verdicts.Count > 0);

            string report = _diagnosisService.RenderReport(verdicts)
                + Environment.NewLine
                + "————————————————" + Environment.NewLine
                + "规则库直接匹配（BestMatch）：" + Environment.NewLine;
            var best = _ruleEngine.BestMatch(text);
            report += best != null
                ? ("  " + best.DisplayName + "（" + best.RuleId + "）" + Environment.NewLine + "  " + best.CommonCause)
                : "  未命中——可尝试补充更具体的关键词（如：欠定义、圆角、自相交、悬空参考）。";
            rtbResult!.Text = report;

            _onErrorChosen?.Invoke(text);
        }

        private async System.Threading.Tasks.Task AskLevelAsync(int level)
        {
            if (string.IsNullOrEmpty(_currentError)) return;
            string label = level == 1 ? "L1 屏幕指路" : level == 2 ? "L2 方向提示" : "L3 操作提示";
            rtbResult!.Text = "正在生成 " + label + " ...";
            var result = await _hintService.GetHintAsync(_currentError, level);
            rtbResult.Text = label + "（来源：" + result.Source + "）：" + Environment.NewLine + Environment.NewLine
                + result.Text
                + Environment.NewLine + Environment.NewLine + "———" + Environment.NewLine
                + "可继续点 L1/L2/L3，或按同样问题在 SolidWorks 里实操验证。";
        }
    }
}
