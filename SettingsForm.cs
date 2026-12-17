using System;
using System.Drawing;
using System.Windows.Forms;
using SWAIAssistant.Models;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// AI 设置窗口：让使用者自由选择服务商预设，填写 API 地址、Key 与模型名。
    /// 保存后写入本地 ai-config.json，重启仍生效；留空 Key 则回退到环境变量。
    /// </summary>
    public class SettingsForm : Form
    {
        private readonly ComboBox cmbProvider = new ComboBox();
        private readonly TextBox txtApiUrl = new TextBox();
        private readonly TextBox txtApiKey = new TextBox();
        private readonly TextBox txtModels = new TextBox();
        private readonly NumericUpDown numTimeout = new NumericUpDown();
        private readonly Label lblKeyHint = new Label();

        private bool _loading = true; // 填充预设时避免触发 Changed 事件

        public SettingsForm()
        {
            Text = "AI 模型与接口设置";
            Size = new Size(620, 410);
            MinimumSize = new Size(560, 380);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildUI();
            ProportionalLayout.Enable(this);
            LoadConfig(AiConfig.Load());
            _loading = false;
        }

        private void BuildUI()
        {
            int lx = 28, tx = 175, w = 400, y = 24;

            AddLabel("服务商预设：", lx, y);
            cmbProvider.Location = new Point(tx, y - 3);
            cmbProvider.Size = new Size(w, 28);
            cmbProvider.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbProvider.Font = UiTheme.BodyFont;
            foreach (var p in AiConfig.Preset.GetAll()) cmbProvider.Items.Add(p.Name);
            cmbProvider.SelectedIndexChanged += CmbProvider_SelectedIndexChanged;
            Controls.Add(cmbProvider);

            y += 44;
            AddLabel("API 地址：", lx, y);
            txtApiUrl.Location = new Point(tx, y - 3);
            txtApiUrl.Size = new Size(w, 28);
            txtApiUrl.Font = UiTheme.BodyFont;
            Controls.Add(txtApiUrl);

            y += 44;
            AddLabel("API Key：", lx, y);
            txtApiKey.Location = new Point(tx, y - 3);
            txtApiKey.Size = new Size(w, 28);
            txtApiKey.Font = UiTheme.BodyFont;
            txtApiKey.UseSystemPasswordChar = true;
            Controls.Add(txtApiKey);

            y += 32;
            lblKeyHint.Location = new Point(tx, y);
            lblKeyHint.Size = new Size(w, 34);
            lblKeyHint.ForeColor = UiTheme.TextDim;
            lblKeyHint.Font = new Font("微软雅黑", 9);
            lblKeyHint.Text = "留空则读取该服务商对应的环境变量；Key 只存本地，不会提交。";
            Controls.Add(lblKeyHint);

            y += 44;
            AddLabel("模型名：", lx, y);
            txtModels.Location = new Point(tx, y - 3);
            txtModels.Size = new Size(w, 28);
            txtModels.Font = UiTheme.BodyFont;
            Controls.Add(txtModels);

            y += 30;
            AddLabel("多个模型用英文逗号分隔，连接失败时按顺序切换。", tx, y, UiTheme.TextDim, 9);

            y += 44;
            AddLabel("超时(秒)：", lx, y);
            numTimeout.Location = new Point(tx, y - 3);
            numTimeout.Size = new Size(90, 28);
            numTimeout.Minimum = 5;
            numTimeout.Maximum = 300;
            numTimeout.Value = 30;
            numTimeout.Font = UiTheme.BodyFont;
            Controls.Add(numTimeout);

            // 按钮
            int by = 310;
            var btnSave = MakeButton("保存设置", 175, by, 120, 38, UiTheme.ButtonColor(UiTheme.ButtonKind.Scan));
            btnSave.Click += BtnSave_Click;
            var btnTest = MakeButton("测试连接", 267, by, 120, 38, UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnTest.Click += BtnTest_Click;
            var btnCancel = MakeButton("取消", 359, by, 100, 38, UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral));
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        }

        private void AddLabel(string text, int x, int y, Color? color = null, int fontSize = 10)
        {
            var lbl = new Label
            {
                Text = text, Location = new Point(x, y), Size = x == 175 ? new Size(400, 34) : new Size(140, 26),
                ForeColor = color ?? UiTheme.Text,
                Font = fontSize == 10 ? UiTheme.BodyFont : new Font("微软雅黑", fontSize)
            };
            Controls.Add(lbl);
        }

        private Button MakeButton(string text, int x, int y, int w, int h, Color color)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, h),
                BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand, Font = UiTheme.BodyFont
            };
            b.FlatAppearance.BorderSize = 0;
            Controls.Add(b);
            return b;
        }

        /// <summary>选择预设时自动填充地址、模型，并提示对应的环境变量名。</summary>
        private void CmbProvider_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_loading) return;
            string name = cmbProvider.SelectedItem?.ToString() ?? "";
            var preset = AiConfig.Preset.Find(name);
            if (preset == null) return;
            txtApiUrl.Text = preset.ApiUrl;
            txtModels.Text = preset.Models;
            lblKeyHint.Text = string.IsNullOrEmpty(preset.KeyEnvVar)
                ? "请直接填写 API Key。"
                : "留空则读取环境变量 " + preset.KeyEnvVar + "；填写则存本地。Key 不会提交。";
        }

        private void LoadConfig(AiConfig cfg)
        {
            cmbProvider.SelectedItem = cfg.Provider;
            if (cmbProvider.SelectedIndex < 0 && cmbProvider.Items.Count > 0)
                cmbProvider.SelectedIndex = 0;
            txtApiUrl.Text = cfg.ApiUrl;
            txtApiKey.Text = cfg.ApiKey == "YOUR_API_KEY_HERE" ? "" : cfg.ApiKey;
            txtModels.Text = cfg.Models;
            numTimeout.Value = cfg.TimeoutSeconds > 0 && cfg.TimeoutSeconds <= 300 ? cfg.TimeoutSeconds : 30;
            string env = AiConfig.Preset.Find(cfg.Provider)?.KeyEnvVar ?? "ZHIPU_API_KEY";
            lblKeyHint.Text = "留空则读取环境变量 " + env + "；填写则存本地。Key 不会提交。";
        }

        /// <summary>把界面内容写成配置对象。</summary>
        private AiConfig CollectConfig()
        {
            return new AiConfig
            {
                Provider = cmbProvider.SelectedItem?.ToString() ?? "自定义",
                ApiUrl = txtApiUrl.Text.Trim(),
                ApiKey = txtApiKey.Text.Trim(),
                Models = txtModels.Text.Trim(),
                TimeoutSeconds = (int)numTimeout.Value
            };
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtApiUrl.Text))
            {
                MessageBox.Show("请填写 API 地址。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var cfg = CollectConfig();
            cfg.Save();
            MessageBox.Show("设置已保存到 ai-config.json。\n若正在使用 AI 提示，请重启程序使其完全生效。",
                "保存成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>用当前填写的地址/Key/首个模型发一条最简请求，验证连通性。</summary>
        private async void BtnTest_Click(object? sender, EventArgs e)
        {
            var cfg = CollectConfig();
            if (string.IsNullOrWhiteSpace(cfg.ApiUrl) || !cfg.IsConfigured)
            {
                MessageBox.Show("请先填写 API 地址和 Key（或配置对应环境变量）。",
                    "无法测试", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var testSvc = new AiService(cfg);
            string reply = await testSvc.GetHintAsync("请只回复 JSON：{\"hint\":\"测试成功\"}");
            string hint = AiService.ParseHint(reply);
            MessageBox.Show("测试结果：" + hint, "连接测试", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
