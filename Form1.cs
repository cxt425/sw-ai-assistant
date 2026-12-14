using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SWAIAssistant.Models;
using SWAIAssistant.Services;
using Newtonsoft.Json.Linq;

namespace SWAIAssistant
{
    /// <summary>
    /// SW-AI 过程诊断助手 V13 最终版。
    /// 面向工程图学教学：扫描 SolidWorks 模型错误 → 分级启发提示 → 示范/撤销 → 学情报告。
    /// 核心理念：不替学生做，而是"先提问、再给方向、最后给操作"的支架式引导。
    /// </summary>
    public partial class Form1 : Form
    {
        // —— 服务实例 ——
        private readonly SwService _swService = new SwService();
        private readonly LogService _logService = new LogService();
        private readonly RuleEngine _ruleEngine = new RuleEngine();
        private AiService? _aiService;
        private AiHintService? _hintService;

        // —— 会话状态 ——
        private DiagnosisSession? _session;
        private string _currentTask = "";
        private string _currentRuleId = "";
        private ErrorCategory _currentCategory = ErrorCategory.Unknown;
        private DateTime _lastActionTime = DateTime.Now;

        // —— 控件 ——
        private RichTextBox? rtbResult;
        private DataGridView? dgvTasks;
        private Button? btnScan, btnL1, btnL2, btnL3, btnAutoFix, btnUndo;
        private Button? btnRules, btnReport, btnExport, btnHealth, btnAbout, btnSettings;
        private StatusStrip? statusStrip;
        private ToolStripStatusLabel? lblStatus;
        private Label? lblTitle;

        public Form1()
        {
            InitializeComponent();
            InitializeUI();

            // 从本地配置加载 AI 服务商/地址/Key/模型（Key 不写死在代码里）
            var cfg = AiConfig.Load();
            _aiService = new AiService(cfg);
            _hintService = new AiHintService(_ruleEngine, _aiService);
            _session = NewSession();
        }

        private DiagnosisSession NewSession()
        {
            return new DiagnosisSession { ModelName = _aiService?.ModelName ?? "GLM-4" };
        }

        // ================= 界面构建 =================

        private void InitializeUI()
        {
            Text = "SW-AI 过程诊断助手 V13 · 支架式智能辅导";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1020, 680);
            MinimumSize = new Size(480, 380);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.Bg;
            KeyPreview = true;                       // 启用快捷键
            KeyDown += Form1_KeyDown;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 8),
                ColumnCount = 1, RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            // 标题
            lblTitle = new Label
            {
                Text = "SW-AI 过程诊断助手   ·   先提问 → 给方向 → 给操作",
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8),
                Font = UiTheme.TitleFont, ForeColor = UiTheme.Text
            };
            layout.Controls.Add(lblTitle, 0, 0);

            // 第一行：核心操作
            btnScan = NewButton("① 全局扫描", 130, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Scan));
            btnScan.Click += BtnScan_Click;
            btnL1 = NewButton("L1 屏幕指路", 125, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Hint));
            btnL1.Click += (s, e) => AskAi(1);
            btnL2 = NewButton("L2 方向提示", 125, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Hint));
            btnL2.Click += (s, e) => AskAi(2);
            btnL3 = NewButton("L3 操作提示", 125, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Hint));
            btnL3.Click += (s, e) => AskAi(3);
            btnAutoFix = NewButton("AI 示范", 110, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Demo));
            btnAutoFix.Click += BtnAutoFix_Click;
            btnUndo = NewButton("撤销", 90, 40, UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral));
            btnUndo.Click += BtnUndo_Click;

            // 第二行：工具
            btnRules = NewButton("规则库", 100, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnRules.Click += BtnRules_Click;
            btnHealth = NewButton("模型体检", 100, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnHealth.Click += BtnHealth_Click;
            btnReport = NewButton("学情报告", 100, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnReport.Click += BtnReport_Click;
            btnExport = NewButton("导出报告", 100, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Tool));
            btnExport.Click += BtnExport_Click;
            btnSettings = NewButton("AI 设置", 100, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Demo));
            btnSettings.Click += BtnSettings_Click;
            btnAbout = NewButton("关于", 80, 32, UiTheme.ButtonColor(UiTheme.ButtonKind.Neutral));
            btnAbout.Click += (s, e) => ShowAbout();

            layout.Controls.Add(CreateToolbar(btnScan, btnL1, btnL2, btnL3, btnAutoFix, btnUndo), 0, 1);
            layout.Controls.Add(CreateToolbar(btnRules, btnHealth, btnReport, btnExport, btnSettings, btnAbout), 0, 2);

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(content, 0, 3);

            // 诊断输出区
            rtbResult = new RichTextBox
            {
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0),
                BackColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                ReadOnly = true, Font = UiTheme.BodyFont,
                WordWrap = true, ScrollBars = RichTextBoxScrollBars.ForcedVertical,
                BorderStyle = BorderStyle.FixedSingle
            };
            content.Controls.Add(rtbResult, 0, 0);

            // 错误特征列表
            dgvTasks = new DataGridView
            {
                Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0),
                BackgroundColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                AllowUserToAddRows = false, RowHeadersVisible = false, ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                BorderStyle = BorderStyle.FixedSingle, Font = UiTheme.BodyFont
            };
            dgvTasks.ForeColor = Color.Black;
            dgvTasks.EnableHeadersVisualStyles = false;
            dgvTasks.ColumnHeadersDefaultCellStyle.ForeColor = Color.Black;
            dgvTasks.ColumnHeadersDefaultCellStyle.BackColor = Color.Gainsboro;
            dgvTasks.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.Black;
            dgvTasks.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.Gainsboro;
            dgvTasks.DefaultCellStyle.ForeColor = Color.Black;
            dgvTasks.DefaultCellStyle.BackColor = Color.White;
            dgvTasks.DefaultCellStyle.SelectionForeColor = Color.Black;
            dgvTasks.DefaultCellStyle.SelectionBackColor = Color.LightBlue;
            dgvTasks.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dgvTasks.Columns.Add("task", "错误特征 / 类型");
            dgvTasks.Columns.Add("status", "状态");
            dgvTasks.CellClick += DgvTasks_CellClick;
            content.Controls.Add(dgvTasks, 1, 0);

            // 底部状态栏
            statusStrip = new StatusStrip { BackColor = UiTheme.Panel, ForeColor = UiTheme.Text };
            lblStatus = new ToolStripStatusLabel("就绪 · 打开 SolidWorks 模型后点「全局扫描」（快捷键 F5）")
            {
                ForeColor = UiTheme.Text, Spring = true, TextAlign = ContentAlignment.MiddleLeft
            };
            statusStrip.Items.Add(lblStatus);
            Controls.Add(statusStrip);
            statusStrip.BringToFront();

            // 悬浮提示
            var tip = new ToolTip { AutoPopDelay = 5000, InitialDelay = 400 };
            tip.SetToolTip(btnScan, "读取当前模型的报错特征并按规则库分类（F5）");
            tip.SetToolTip(btnL1, "L1 提问级：引导学生自己发现问题（快捷键 1）");
            tip.SetToolTip(btnL2, "L2 方向级：给出排查方向，不给完整答案（快捷键 2）");
            tip.SetToolTip(btnL3, "L3 操作级：给出具体操作步骤（快捷键 3）");
            tip.SetToolTip(btnAutoFix, "自动选中出错特征做动作示范，之后可撤销并重做");
            tip.SetToolTip(btnUndo, "回退上一步示范动作（Ctrl+Z）");
            tip.SetToolTip(btnRules, "查看内置规则库统计与清单");
            tip.SetToolTip(btnHealth, "给当前模型健康度打分并列出建议");
            tip.SetToolTip(btnReport, "汇总过程日志生成学情画像报告");
            tip.SetToolTip(btnExport, "导出带图表的 HTML 诊断报告（Ctrl+E）");
            tip.SetToolTip(btnSettings, "自由选择 AI 服务商、模型、API 地址与 Key");
            tip.SetToolTip(btnAbout, "查看项目说明与快捷键");

            RefreshButtons();
            SetStatus("规则库已加载 · " + _ruleEngine.GetStatistics());
            ShowWelcome();
        }

        private static FlowLayoutPanel CreateToolbar(params Button[] buttons)
        {
            var toolbar = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill, Margin = Padding.Empty
            };
            toolbar.Controls.AddRange(buttons);
            return toolbar;
        }

        private static Button NewButton(string text, int width, int height, Color color)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(width, height), Padding = new Padding(12, 4, 12, 4),
                Margin = new Padding(0, 0, 10, 8),
                BackColor = color, ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = UiTheme.BodyFont
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void ShowWelcome()
        {
            rtbResult!.Text =
                "欢迎使用 SW-AI 过程诊断助手 V13\n" +
                "================================\n\n" +
                "本工具不替你画图，而是像老师一样一步步引导：\n" +
                "  • L1 屏幕指路：先问你一个问题\n" +
                "  • L2 方向提示：告诉你往哪想\n" +
                "  • L3 操作提示：给出具体做法\n\n" +
                "使用步骤：\n" +
                "  1. 打开 SolidWorks 模型\n" +
                "  2. 点「全局扫描」(F5)\n" +
                "  3. 点右侧某条错误 → 选 L1/L2/L3\n\n" +
                "提示来源：" + (_aiService != null && _aiService.IsConfigured
                    ? "AI增强（" + _aiService.ProviderName + " / " + _aiService.ModelName + "）+ 本地规则"
                    : "本地规则（未配置 AI，可离线使用；点「AI 设置」可选服务商与模型）");
            if (_aiService != null && !_aiService.IsConfigured)
                SetStatus("未检测到 API Key · 已启用离线规则模式，功能仍可完整演示");
        }

        private void SetStatus(string text)
        {
            if (lblStatus != null) lblStatus.Text = text;
        }

        private void RefreshButtons()
        {
            bool hasTask = !string.IsNullOrEmpty(_currentTask);
            if (btnL1 != null) btnL1.Enabled = hasTask;
            if (btnL2 != null) btnL2.Enabled = hasTask;
            if (btnL3 != null) btnL3.Enabled = hasTask;
            if (btnAutoFix != null) btnAutoFix.Enabled = hasTask;
        }

        // ================= 核心功能 =================

        private void BtnScan_Click(object? sender, EventArgs e)
        {
            rtbResult!.Text = "正在连接 SolidWorks 并扫描活动模型…";
            SetStatus("正在扫描");
            Refresh();
            object? doc = _swService.GetActiveDoc(out string? reason);

            dgvTasks!.Rows.Clear();
            _currentTask = "";
            _currentRuleId = "";
            RefreshButtons();
            if (btnUndo != null) btnUndo.Enabled = false;

            if (doc == null)
            {
                rtbResult.Text = reason;
                SetStatus("扫描未开始 · 无法读取活动模型");
                return;
            }

            _session = NewSession();
            _session.AddStep("全局扫描", "", "扫描模型错误");

            var errors = _swService.ScanErrors(doc, out string? warning, out var sketchCategories);
            if (errors.Count == 0)
            {
                rtbResult!.Text = warning == null ? "扫描完成：没有发现错误，模型状态良好。" : "扫描未完成，无法判断模型是否存在问题。" + "\n" + warning;
                SetStatus(warning == null ? "扫描完成 · 0 个错误" : "扫描未完成");
                return;
            }

            foreach (var err in errors)
            {
                var hit = sketchCategories.TryGetValue(err, out var category)
                    ? _ruleEngine.GetByCategoryName(category.ToString()).Find(rule => rule.Enabled)
                    : _ruleEngine.BestMatch(err);
                string label = hit != null ? hit.DisplayName + "：" + err : err;
                dgvTasks.Rows.Add(label, "待修复");
            }
            rtbResult!.Text = "发现 " + errors.Count + " 处问题，已按规则库分类。\n点击右侧任意一行，再选择 L1/L2/L3 提示级别。";
            if (warning != null) rtbResult.AppendText("\n\n扫描未完成：" + warning);
            SetStatus((warning == null ? "扫描完成" : "扫描未完成") + " · 发现 " + errors.Count + " 处问题");
        }

        private void DgvTasks_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgvTasks!.Rows.Count) return;
            _currentTask = dgvTasks.Rows[e.RowIndex].Cells[0].Value?.ToString() ?? "";
            var hit = _ruleEngine.BestMatch(_currentTask);
            _currentRuleId = hit?.RuleId ?? "";
            _currentCategory = hit?.Category ?? ErrorCategory.Unknown;

            ShowResultFromTop(
                "已选中\n" + _currentTask + "\n\n" +
                "匹配规则\n" + (hit?.DisplayName ?? "未命中规则库，将用通用提示") + "\n\n" +
                "选择上方按钮或按数字键\n" +
                "1 观察现象\n2 排查原因\n3 查看操作步骤");
            RefreshButtons();
            _session?.AddStep("选中特征", _currentTask, "用户点选错误特征");
            SetStatus("已选中特征 · 可获取 L1/L2/L3 提示");
        }

        private void ShowResultFromTop(string text)
        {
            rtbResult!.Text = text.TrimEnd('\r', '\n') + "\n ";
            rtbResult.Select(0, 0);
            rtbResult.ScrollToCaret();
        }

        /// <summary>按层级获取启发式提示（AI 增强 + 本地规则兜底），并冒泡到 SolidWorks 视口。</summary>
        private async void AskAi(int level)
        {
            if (string.IsNullOrEmpty(_currentTask)) return;
            string label = level == 1 ? "L1 屏幕指路" : level == 2 ? "L2 方向提示" : "L3 操作提示";
            rtbResult!.Text = "正在生成 " + label + " ...";
            SetStatus("正在生成 " + label + " ...");
            _lastActionTime = DateTime.Now;

            var result = await _hintService!.GetHintAsync(_currentTask, level);
            string hint = result.Text;

            object? doc = _swService.GetActiveDoc(out string? reason);
            string bubbleStatus;
            if (doc == null)
            {
                bubbleStatus = "未发送视口提示：" + reason;
            }
            else
            {
                string? failure = _swService.ShowBubble(doc, hint);
                bubbleStatus = failure == null
                    ? "（提示已在 SolidWorks 视口以气泡显示）"
                    : "未能发送视口提示：" + failure;
            }

            long elapsed = (long)(DateTime.Now - _lastActionTime).TotalMilliseconds;
            ShowResultFromTop(label + "（来源：" + result.Source + "）\n\n" + hint + "\n\n" + bubbleStatus);
            _logService.WriteLog(_currentTask, _currentCategory.ToString(), "L" + level, label, elapsed);
            _session?.AddStep(label, _currentTask, hint, level);
            SetStatus(label + " 已生成 · 来源 " + result.Source + " · 已记入过程日志");
        }

        private void BtnAutoFix_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_currentTask)) return;
            var doc = _swService.GetActiveDoc();
            if (doc == null)
            {
                rtbResult!.Text = "未检测到 SolidWorks，无法执行示范。";
                return;
            }
            long elapsed = (long)(DateTime.Now - _lastActionTime).TotalMilliseconds;
            bool success = _swService.AutoFixFeature(doc, _currentTask);
            if (success)
            {
                rtbResult!.Text = "演示成功：已自动选中【" + _currentTask + "】并进入编辑态。\n请点「撤销」，然后自己重做一遍——这样才能真正学会。";
                if (btnUndo != null) btnUndo.Enabled = true;
                _logService.WriteLog(_currentTask, _currentCategory.ToString(), "", "触发AI示范", elapsed);
                _session?.AddStep("AI示范", _currentTask, "自动选中并进入编辑态");
                SetStatus("AI 示范完成 · 可撤销后自行重做");
            }
            else
            {
                rtbResult!.Text = "演示失败：找不到该特征，请确认特征名是否一致。";
                SetStatus("演示失败");
            }
        }

        private void BtnUndo_Click(object? sender, EventArgs e)
        {
            var doc = _swService.GetActiveDoc();
            if (doc != null) _swService.Undo(doc);
            _session?.AddStep("撤销操作", _currentTask, "回退示范动作");
            if (btnUndo != null) btnUndo.Enabled = false;
            SetStatus("已撤销 · 可以自己重做一遍");
        }

        private void BtnRules_Click(object? sender, EventArgs e)
        {
            string stat = _ruleEngine.GetStatistics();
            var sb = new StringBuilder();
            sb.AppendLine(stat);
            sb.AppendLine();
            sb.AppendLine("规则清单：");
            foreach (var r in _ruleEngine.Rules)
                sb.AppendLine(r.RuleId + "  " + r.DisplayName + "  [" + r.Category + "]  难度" + r.Difficulty);
            var invalid = _ruleEngine.ValidateRules();
            sb.AppendLine();
            sb.AppendLine("完整性校验：" + (invalid.Count == 0 ? "全部规则有效 ✓" : "无效规则：" + string.Join(", ", invalid)));
            rtbResult!.Text = sb.ToString();
            SetStatus("规则库 · " + _ruleEngine.Rules.Count + " 条规则");
        }

        /// <summary>
        /// 构建当前健康报告（体检与导出共用，避免重复实现）。
        /// 有 SolidWorks 时用实时扫描结果；否则退化为日志里的历史错误分布。
        /// </summary>
        private HealthReport BuildCurrentHealth()
        {
            var counts = new Dictionary<string, int>();
            var doc = _swService.GetActiveDoc();

            if (doc != null)
            {
                foreach (var err in _swService.ScanErrors((object)doc, out _, out var sketchCategories))
                {
                    var hit = sketchCategories.TryGetValue(err, out var category)
                    ? _ruleEngine.GetByCategoryName(category.ToString()).Find(rule => rule.Enabled)
                    : _ruleEngine.BestMatch(err);
                    string cat = hit != null ? hit.DisplayName : "未分类";
                    if (!counts.ContainsKey(cat)) counts[cat] = 0;
                    counts[cat]++;
                }
            }
            else
            {
                counts = _analytics().CountByErrorType();
            }
            return HealthReport.Evaluate(counts, _ruleEngine);
        }

        private void BtnHealth_Click(object? sender, EventArgs e)
        {
            var health = BuildCurrentHealth();
            var sb = new StringBuilder();
            sb.AppendLine("===== 模型健康度体检 =====");
            sb.AppendLine("健康分：" + health.Score + "/100");
            sb.AppendLine("等级：" + health.Grade);
            sb.AppendLine("问题数：" + health.ErrorCount);
            sb.AppendLine();
            sb.AppendLine("问题分布：");
            foreach (var kv in health.CategoryCounts)
                sb.AppendLine("  " + kv.Key + " × " + kv.Value);
            sb.AppendLine();
            sb.AppendLine("改进建议：");
            foreach (string s in health.Suggestions)
                sb.AppendLine("  • " + s);
            rtbResult!.Text = sb.ToString();
            SetStatus("模型体检完成 · 健康分 " + health.Score + "/100");
        }

        private void BtnReport_Click(object? sender, EventArgs e)
        {
            rtbResult!.Text = _analytics().BuildReport();
            SetStatus("学情报告已生成");
        }

        private void BtnExport_Click(object? sender, EventArgs e)
        {
            try
            {
                var analytics = _analytics();
                var exporter = new ReportExporter(analytics, _ruleEngine);

                var health = BuildCurrentHealth();
                string html = exporter.BuildHtml(health, _aiService?.ModelName ?? "GLM");

                string path = Path.Combine(Application.StartupPath, "诊断报告.html");
                File.WriteAllText(path, html, Encoding.UTF8);

                // 同步保存本次会话的过程数据（JSON），供过程回放与佐证材料使用
                if (_session != null)
                {
                    _session.End();
                    string sessionPath = Path.Combine(Application.StartupPath, "诊断会话.json");
                    File.WriteAllText(sessionPath, _session.ToJson(), Encoding.UTF8);
                }

                MessageBox.Show("已导出到：\n" + path + "\n\n双击即可用浏览器打开查看图表报告。\n过程数据已保存为 诊断会话.json。",
                    "导出成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus("报告已导出 · " + path);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetStatus("导出失败");
            }
        }

        private LearningAnalytics _analytics()
        {
            return new LearningAnalytics(Path.Combine(Application.StartupPath, _logService.LogPath));
        }

        /// <summary>打开 AI 设置窗口；保存后重建服务，立即生效。</summary>
        private void BtnSettings_Click(object? sender, EventArgs e)
        {
            using (var settings = new SettingsForm())
            {
                if (settings.ShowDialog(this) == DialogResult.OK)
                {
                    var cfg = AiConfig.Load();
                    _aiService = new AiService(cfg);
                    _hintService = new AiHintService(_ruleEngine, _aiService);
                    _session = NewSession();
                    ShowWelcome();
                    SetStatus("AI 设置已更新 · " + cfg.Provider + " / " + cfg.MainModel
                        + (cfg.IsConfigured ? "（AI增强）" : "（离线规则）"));
                }
            }
        }

        private void ShowAbout()
        {
            string keyState = _aiService != null && _aiService.IsConfigured ? "已配置（AI增强模式）" : "未配置（离线规则模式）";
            string provider = _aiService?.ProviderName ?? "未设置";
            string model = _aiService?.ModelName ?? "-";
            TextDialog.Show(this, "关于 SW-AI",
                "SW-AI 过程诊断助手 V13\n" +
                "面向工程图学教学的 SolidWorks 智能辅导工具\n\n" +
                "核心理念：支架式教学——先提问、再给方向、最后给操作，不替学生完成。\n\n" +
                "技术栈：C# / .NET 8 / WinForms / SolidWorks COM / OpenAI兼容接口 / 结构化规则库\n" +
                "规则库：" + _ruleEngine.Rules.Count + " 条 ｜ 当前服务商：" + provider + " / " + model + "\n" +
                "AI Key：" + keyState + "\n\n" +
                "快捷键：F5 扫描 · 1/2/3 分级提示 · Ctrl+Z 撤销 · Ctrl+E 导出\n" +
                "作者：杨壹凡");
        }

        // ================= 快捷键 =================

        private void Form1_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                BtnScan_Click(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) { AskAi(1); e.Handled = true; }
            else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) { AskAi(2); e.Handled = true; }
            else if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) { AskAi(3); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.Z) { BtnUndo_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.E) { BtnExport_Click(this, EventArgs.Empty); e.Handled = true; }
        }
    }
}
