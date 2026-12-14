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
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(680, 445);
            MinimumSize = new Size(460, 330);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildUI();
            LoadConfig(AiConfig.Load());
            _loading = false;
        }

        private void BuildUI()
        {
            Font = UiTheme.BodyFont;
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(20),
                ColumnCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            cmbProvider.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (var preset in AiConfig.Preset.GetAll()) cmbProvider.Items.Add(preset.Name);
            cmbProvider.SelectedIndexChanged += CmbProvider_SelectedIndexChanged;
            AddField(layout, 0, "服务商预设", cmbProvider);
            AddField(layout, 1, "API 地址", txtApiUrl);
            txtApiKey.UseSystemPasswordChar = true;
            AddField(layout, 2, "API Key", txtApiKey);
            AddHint(layout, 3, lblKeyHint);
            AddField(layout, 4, "模型名", txtModels);
            AddHint(layout, 5, new Label
            {
                Text = "多个模型用英文逗号分隔，按顺序自动回退，例如 glm-4-flash,glm-4-air。"
            });

            numTimeout.Minimum = 5;
            numTimeout.Maximum = 300;
            numTimeout.Value = 30;
            AddField(layout, 6, "超时（秒）", numTimeout);
            numTimeout.Dock = DockStyle.None;
            numTimeout.Anchor = AnchorStyles.Left;
            numTimeout.Width = 100;

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 10, 0, 0)
            };
            var btnSave = MakeButton("保存设置", UiTheme.ButtonColor(UiTheme.ButtonKind.Scan));
            btnSave.Click += BtnSave_Click;
            var btnTest = MakeButton("测试连接", UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnTest.Click += BtnTest_Click;
            var btnCancel = MakeButton("取消", UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral));
            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;
            buttons.Controls.AddRange(new Control[] { btnSave, btnTest, btnCancel });
            layout.Controls.Add(buttons, 0, 7);
            layout.SetColumnSpan(buttons, 2);
            scroll.Controls.Add(layout);
            Controls.Add(scroll);
        }

        private static void AddField(TableLayoutPanel layout, int row, string label, Control field)
        {
            layout.Controls.Add(new Label
            {
                Text = label, AutoSize = true, Anchor = AnchorStyles.Left,
                ForeColor = UiTheme.Text, Margin = new Padding(0, 5, 16, 5)
            }, 0, row);
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(0, 5, 0, 5);
            layout.Controls.Add(field, 1, row);
        }

        private static void AddHint(TableLayoutPanel layout, int row, Label hint)
        {
            hint.AutoSize = true;
            hint.Dock = DockStyle.Fill;
            hint.ForeColor = UiTheme.TextDim;
            hint.Margin = new Padding(0, 0, 0, 8);
            layout.Controls.Add(hint, 1, row);
        }

        private static Button MakeButton(string text, Color color)
        {
            var button = new Button
            {
                Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 4, 12, 4), Margin = new Padding(0, 0, 10, 8),
                BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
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
            if (!IsDisposed)
                MessageBox.Show(this, "测试结果：" + hint, "连接测试",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
