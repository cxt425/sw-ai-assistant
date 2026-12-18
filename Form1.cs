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
    /// SW-AI 过程诊断助手 V16（专项练习版）。
    /// 面向工程图学教学：扫描 SolidWorks 模型错误 → 分级启发提示 → AI 苏格拉底追问 → 专项练习 → 示范/撤销 → 学情报告。
    /// 核心理念：不替学生做，而是"先提问、再给方向、最后给操作"的支架式引导。
    /// V16 新增「专项练习」：按11类错误生成针对性练习，"诊断→练习"形成掌握闭环。
    /// V15 新增「AI 苏格拉底教练」：从单方面提示升级为连续追问对话，把学生变成主动方。
    /// </summary>
    public partial class Form1 : Form
    {
        // —— 服务实例 ——
        private readonly SwService _swService = new SwService();
        private readonly LogService _logService = new LogService();
        private readonly RuleEngine _ruleEngine = new RuleEngine();
        private AiService? _aiService;
        private AiHintService? _hintService;
        private ModelContextService? _ctxService;
        private EngineeringConsultService? _consultService;
        private SocraticCoachService? _coachService;
        private PracticeService? _practiceService;
        private DiagnosisService? _diagnosisService;   // V21 多源证据融合诊断

        // —— 会话状态 ——
        private DiagnosisSession? _session;
        private string _currentTask = "";
        private string _currentRuleId = "";
        private ErrorCategory _currentCategory = ErrorCategory.Unknown;
        private DateTime _lastActionTime = DateTime.Now;

        // —— 控件 ——
        private RichTextBox? rtbResult;
        private DataGridView? dgvTasks;
        private Button? btnScan, btnL1, btnL2, btnL3, btnAutoFix, btnUndo, btnDiagnose;
        private Button? btnRules, btnReport, btnExport, btnHealth, btnAbout, btnSettings, btnConsult, btnCoach, btnPractice;
        private Button? btnManual, btnDashboard;   // V21 手动诊断 / 教师端看板
        private StatusStrip? statusStrip;
        private ToolStripStatusLabel? lblStatus;
        private Label? lblTitle;

        public Form1()
        {
            InitializeComponent();
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            InitializeUI();
            ProportionalLayout.Enable(this);
            InitializeRecheck();

            // 从本地配置加载 AI 服务商/地址/Key/模型（Key 不写死在代码里）
            var cfg = AiConfig.Load();
            _aiService = new AiService(cfg);
            _hintService = new AiHintService(_ruleEngine, _aiService);
            _ctxService = new ModelContextService(_swService);
            _consultService = new EngineeringConsultService(_aiService, _ctxService);
            _coachService = new SocraticCoachService(_aiService, _ruleEngine);
            _practiceService = new PracticeService(_aiService, _ruleEngine);
            _diagnosisService = new DiagnosisService(_ruleEngine);
            _session = NewSession();
            ShowWelcome();
        }

        private DiagnosisSession NewSession()
        {
            return new DiagnosisSession { ModelName = _aiService?.ModelName ?? "GLM-4" };
        }

        // ================= 界面构建 =================

        private void InitializeUI()
        {
            Text = "SW-AI 过程诊断助手 V24";
            // 留出底部余量，避免 DPI 缩放下最后一行文字/状态栏被窗口底边裁切
            ClientSize = new Size(940, 594);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.Bg;
            KeyPreview = true;                       // 启用快捷键
            KeyDown += Form1_KeyDown;

            // 标题
            lblTitle = new Label
            {
                Text = "SW-AI    过程诊断助手",
                    Location = new Point(16, 7), Size = new Size(310, 36),
                Font = UiTheme.TitleFont, ForeColor = UiTheme.Text,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(lblTitle);
            _floatButton = NewButton("悬浮精简");
            _floatButton.Click += (_, _) => ToggleFloating();
            Controls.Add(_floatStatus);

            btnScan = NewButton("全局扫描   F5");
            btnRecheck = NewButton("复检   F6");
            btnRecheck.Click += (_, _) => RunScan(false, false);
            btnScan.Click += BtnScan_Click;
            btnL1 = NewButton("L1 屏幕指路");
            btnL1.Click += (s, e) => AskAi(1);
            btnL2 = NewButton("L2 方向提示");
            btnL2.Click += (s, e) => AskAi(2);
            btnL3 = NewButton("L3 操作提示");
            btnL3.Click += (s, e) => AskAi(3);
            btnAutoFix = NewButton("AI 示范");
            btnAutoFix.Click += BtnAutoFix_Click;
            btnUndo = NewButton("撤销");
            btnUndo.Click += BtnUndo_Click;
            btnDiagnose = NewButton("连接诊断");
            btnDiagnose.Click += BtnDiagnose_Click;

            btnRules = NewButton("规则库");
            btnRules.Click += BtnRules_Click;
            btnHealth = NewButton("模型体检");
            btnHealth.Click += BtnHealth_Click;
            btnReport = NewButton("学情报告");
            btnReport.Click += BtnReport_Click;
            btnExport = NewButton("导出报告");
            btnExport.Click += BtnExport_Click;
            btnPractice = NewButton("专项练习");
            btnPractice.Click += BtnPractice_Click;
            btnSettings = NewButton("AI 设置");
            btnSettings.Click += BtnSettings_Click;
            btnConsult = NewButton("工程咨询");
            btnConsult.Click += BtnConsult_Click;
            btnCoach = NewButton("AI 教练");
            btnCoach.Click += BtnCoach_Click;
            btnAbout = NewButton("关于");
            btnAbout.Click += (s, e) => ShowAbout();

            btnManual = NewButton("手动诊断");
            btnManual.Click += BtnManual_Click;
            btnDashboard = NewButton("教师看板");
            btnDashboard.Click += BtnDashboard_Click;

            rtbResult = new RichTextBox
            {
                Location = new Point(16, 134), Size = new Size(428, 422),
                BackColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                ReadOnly = true, Font = UiTheme.BodyFont,
                ScrollBars = RichTextBoxScrollBars.Vertical, BorderStyle = BorderStyle.None
            };
            Controls.Add(rtbResult);

            // 错误特征列表
            dgvTasks = new DataGridView
            {
                Location = new Point(456, 134), Size = new Size(468, 422),
                BackgroundColor = UiTheme.Panel, ForeColor = UiTheme.Text,
                AllowUserToAddRows = false, RowHeadersVisible = false, ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BorderStyle = BorderStyle.None, Font = UiTheme.BodyFont
            };
            dgvTasks.Columns.Add("task", "错误特征 / 类型");
            dgvTasks.Columns.Add("status", "状态");
            dgvTasks.EnableHeadersVisualStyles = false;
            dgvTasks.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.Surface;
            dgvTasks.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Text;
            dgvTasks.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiTheme.Surface;
            dgvTasks.ColumnHeadersDefaultCellStyle.Font = UiTheme.ButtonFont;
            dgvTasks.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgvTasks.DefaultCellStyle.BackColor = UiTheme.Panel;
            dgvTasks.DefaultCellStyle.ForeColor = UiTheme.Text;
            dgvTasks.DefaultCellStyle.SelectionBackColor = Color.FromArgb(38, 74, 121);
            dgvTasks.DefaultCellStyle.SelectionForeColor = Color.White;
            dgvTasks.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dgvTasks.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            dgvTasks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvTasks.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgvTasks.GridColor = UiTheme.Surface;
            dgvTasks.Columns[0].FillWeight = 74;
            dgvTasks.Columns[1].FillWeight = 26;
            dgvTasks.Paint += (_, e) =>
            {
                if (dgvTasks.Rows.Count != 0) return;
                var area = dgvTasks.ClientRectangle;
                area.Y += dgvTasks.ColumnHeadersHeight;
                area.Height -= dgvTasks.ColumnHeadersHeight;
                TextRenderer.DrawText(e.Graphics, _trackedDoc == null ? "扫描后，错误特征会显示在这里" : "当前未检出问题", UiTheme.BodyFont,
                    area, UiTheme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            dgvTasks.CellClick += DgvTasks_CellClick;
            Controls.Add(dgvTasks);

            // 底部状态栏
            statusStrip = new StatusStrip { BackColor = UiTheme.Panel, ForeColor = UiTheme.TextDim, Font = UiTheme.ButtonFont, AutoSize = false, SizingGrip = false };
            lblStatus = new ToolStripStatusLabel("就绪 · 打开 SolidWorks 模型后点「全局扫描」（快捷键 F5）")
            {
                ForeColor = UiTheme.Text, Spring = true, TextAlign = ContentAlignment.MiddleLeft
            };
            statusStrip.Height = LogicalToDeviceUnits(28);
            statusStrip.Items.Add(lblStatus);
            Controls.Add(statusStrip);

            // 悬浮提示
            var tip = new ToolTip { AutoPopDelay = 5000, InitialDelay = 400 };
            tip.SetToolTip(_floatButton, "切换置顶小窗和完整界面（F2）");
            tip.SetToolTip(btnScan, "读取当前模型的报错特征并按规则库分类（F5）");
            tip.SetToolTip(btnL1, "L1 屏幕指路：在 SolidWorks 图形区高亮并放大出错位置，再用大白话提问（快捷键 1）");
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
            tip.SetToolTip(btnConsult, "工程咨询：公差配合/标准件选型/加工方式，自动带当前模型上下文（Ctrl+Q）");
            tip.SetToolTip(btnCoach, "AI 苏格拉底教练：只追问不给答案，逼你自己想明白（Ctrl+J）");
            tip.SetToolTip(btnPractice, "专项练习：针对当前错误生成一套练习，自己再做一遍（Ctrl+P）");
            tip.SetToolTip(btnManual, "手动诊断：粘贴报错文字即可命中全部规则，并做多源证据融合（Ctrl+M）");
            tip.SetToolTip(btnDashboard, "教师端学情看板：错误分布/提示层级/采纳率图表（Ctrl+D）");

            RefreshButtons();
            SetStatus("规则库已加载 · " + _ruleEngine.GetStatistics());

        }

        private Button NewButton(string text)
        {
            var button = new Button { Text = text, Cursor = Cursors.Hand };
            Controls.Add(button);
            return button;
        }

        internal void ArrangeWorkspace(Rectangle area, float dpi)
        {
            int D(int n) => (int)Math.Round(n * dpi);
            int left = area.Left + D(16), right = area.Right - D(16);
            void Row(int y, bool alignRight, params Button[] buttons)
            {
                int x = alignRight ? right : left;
                foreach (var button in buttons)
                {
                    int w = TextRenderer.MeasureText(button.Text, button.Font).Width + D(20);
                    if (alignRight) x -= w;
                    button.SetBounds(x, area.Top + D(y), w, D(29));
                    x += alignRight ? -D(6) : w + D(6);
                }
            }
            lblTitle!.SetBounds(left, area.Top + D(6), D(300), D(36));
            Row(10, true, btnAbout!, btnSettings!, btnDiagnose!, _floatButton);
            Row(50, false, btnScan!, btnManual!, btnL1!, btnL2!, btnL3!, btnAutoFix!, btnUndo!);
            Row(50, true, btnRecheck);
            Row(87, false, btnHealth!, btnRules!, btnPractice!, btnCoach!, btnConsult!);
            Row(87, true, btnDashboard!, btnExport!, btnReport!);
            int top = area.Top + D(130), h = area.Bottom - top - D(12);
            int split = left + (right - left - D(12)) * 47 / 100;
            rtbResult!.SetBounds(left, top, split - left, h);
            dgvTasks!.SetBounds(split + D(12), top, right - split - D(12), h);
            dgvTasks.ColumnHeadersHeight = D(36);
            dgvTasks.DefaultCellStyle.Padding = new Padding(D(8), D(6), D(8), D(6));
        }

        private void ShowWelcome()
        {
            var box = rtbResult!;
            box.Clear();
            void Line(string text, Font font, Color color)
            {
                box.SelectionIndent = box.LogicalToDeviceUnits(18);
                box.SelectionRightIndent = box.LogicalToDeviceUnits(14);
                box.SelectionFont = font;
                box.SelectionColor = color;
                box.AppendText(text + "\n");
            }
            Line("\n开始诊断", UiTheme.TitleFont, UiTheme.Text);
            void Section(string name) => Line("\n" + name, UiTheme.BodyFont, UiTheme.Primary);
            void Detail(string text) => Line(text, UiTheme.BodyFont, UiTheme.Text);
            Detail("在 SolidWorks 中打开模型，按 F5 全局扫描。");
            Detail("也可按 Ctrl+M 手动诊断，粘贴报错信息。");
            Detail("点「悬浮精简」或按 F2 切换置顶小窗。");
            Section("分级提示");
            Detail("选中右侧问题后，按数字键选择提示。");
            Detail("1    屏幕指路    尝试高亮并放大出错特征");
            Detail("2    方向提示    分析原因，找出排查方向");
            Detail("3    操作提示    查看具体修复步骤");
            Section("自动复检    /    F6 手动复检");
            Detail("完成编辑或重建后，查看哪些问题已消失、仍存在或新出现。切换模型后请按 F5 重新扫描。");
            Section("专项练习    /    Ctrl+P");
            Detail("针对选中的错误生成练习，按任务重新建模，再逐项勾选自测清单。");
            Section("AI 教练    /    Ctrl+J");
            Detail("说出你的思路，教练会连续追问，帮你找出遗漏的条件。");
            Section("工程咨询    /    Ctrl+Q");
            Detail("结合当前零件信息，询问公差配合、标准件选型或加工方式。");
            Section("模型与学情");
            Detail("模型体检查看健康分，规则库可查常见错误。");
            Detail("学情报告汇总诊断记录，按 Ctrl+E 导出报告。按 Ctrl+D 打开教师看板，查看错误分布和提示使用情况。");
            Section("提示来源");
            Detail(_aiService?.IsConfigured == true
                ? $"本地规则 + AI 增强（{_aiService.ProviderName} / {_aiService.ModelName}）"
                : "当前使用本地规则，可离线获取提示。需要 AI 增强时，在「AI 设置」中配置接口和模型。");
            Line("\n连接异常时按 F8 检查 SolidWorks 连接。", UiTheme.BodyFont, UiTheme.TextDim);
            box.Select(0, 0);
            box.ScrollToCaret();
            SetStatus((_aiService?.IsConfigured == true ? "AI 增强模式" : "本地规则模式")
                + "    ·    向下滚动查看全部功能    ·    F1 重新查看说明");
        }

        private void SetStatus(string text)
        {
            if (lblStatus != null) lblStatus.Text = text;
            _floatStatus.Text = text;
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

        /// <summary>
        /// 离线演示模式：当本机未安装/未打开 SolidWorks 时，
        /// 用内置示例错误填充任务列表，保证「扫描 → 点选 → 三级提示 → 报告」闭环可被完整演示。
        /// 示例文本均取自规则库关键词，能被 RuleEngine 正确命中。
        /// </summary>
        private void LoadDemoTasks()
        {
            dgvTasks!.Rows.Clear();
            _currentTask = "";
            _currentRuleId = "";
            RefreshButtons();
            if (btnUndo != null) btnUndo.Enabled = false;

            _session = NewSession();
            _session.AddStep("全局扫描（离线演示）", "", "未检测到 SolidWorks，加载内置示例错误");

            // 覆盖规则库中常见的 6 类问题，每条都能被 BestMatch 命中
            string[] demos = new string[]
            {
                "草图欠定义：矩形草图还有 2 个自由度未约束",
                "草图过定义：尺寸与几何约束冗余冲突",
                "轮廓自相交：草图中两条线段交叉形成自交环",
                "轮廓不封闭：拉伸草图端点存在开口未闭合",
                "圆角失败：所选边无法生成指定圆角半径",
                "特征重建失败：拉伸特征红叉重建错误"
            };

            foreach (string err in demos)
            {
                var hit = _ruleEngine.BestMatch(err);
                string label = hit != null ? hit.DisplayName + "：" + err : err;
                dgvTasks.Rows.Add(label, "待修复");
            }

            rtbResult!.Text =
                "\n离线演示    ·    " + demos.Length + " 条示例错误\n\n" +
                "未检测到 SolidWorks 活动模型。当前显示的是内置示例。\n\n" +
                "点击右侧一条错误，再按数字键获取提示。\n\n" +
                "1    屏幕指路\n2    方向提示\n3    操作提示\n\n" +
                "要检查自己的模型，请在 SolidWorks 中打开文件，再按 F5。";
            SetStatus("离线演示 · 已加载 " + demos.Length + " 条示例，请点选右侧任一行");
        }

        private void BtnScan_Click(object? sender, EventArgs e)
        {
            RunScan(true, false);
        }

        /// <summary>连接诊断：把 SolidWorks 进程、COM、活动文档状态显示出来，帮助排查「有窗口却连不上」。</summary>
        private void BtnDiagnose_Click(object? sender, EventArgs e)
        {
            // ⑧ 规则库自检：用内置样例跑一遍"报错→命中规则→三级提示"，证明提示链路是活的
            string ruleSelfTest;
            try
            {
                var hit = _ruleEngine.BestMatch("草图欠定义，轮廓没有完全约束");
                if (hit != null)
                {
                    var l1 = hit.HintL1;
                    ruleSelfTest = "⑧ 规则库自检：命中 " + hit.RuleId + "（" + hit.DisplayName + "）" +
                                   "\n   L1 提示可读：" + (string.IsNullOrEmpty(l1) ? "(空)" : l1.Substring(0, Math.Min(30, l1.Length)) + "…") +
                                   "\n   → 提示链路正常，按 1/2/3 能出三级提示。";
                }
                else ruleSelfTest = "⑧ 规则库自检：未命中规则 → 规则库异常，请检查 RuleEngine。";
            }
            catch (Exception ex) { ruleSelfTest = "⑧ 规则库自检异常：" + ex.Message; }

            rtbResult!.Text = "===== SolidWorks 连接诊断 + 扫描自检 =====" +
                              "\n（生成时间：" + DateTime.Now.ToString("HH:mm:ss") + "）\n\n" +
                              _swService.Diagnose() +
                              "\n" + ruleSelfTest +
                              "\n\n================================\n" +
                              "怎么判定能不能检测：\n" +
                              "· ②成功 + ③找到 + ④⑤可读 = 能连上 SW；\n" +
                              "· ⑥列出草图状态 = 草图检测链路活着；\n" +
                              "· ⑦返回 0 条不是故障，是当前零件没错误（造一个圆角失败再按 F5 就会出条目）；\n" +
                              "· ⑧命中规则 = 三级提示链路活着。\n" +
                              "若②失败：把 SolidWorks 和本助手【都】管理员运行，或【都】普通运行，然后彻底关掉重开。";
            SetStatus("连接诊断 + 扫描自检已生成 · 见结果框");
        }

        private void DgvTasks_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgvTasks!.Rows.Count) return;
            _selectedIssue = dgvTasks.Rows[e.RowIndex].Tag as string;
            _currentTask = dgvTasks.Rows[e.RowIndex].Cells[0].Value?.ToString() ?? "";
            var hit = _ruleEngine.BestMatch(_currentTask);
            _currentRuleId = hit?.RuleId ?? "";
            _currentCategory = hit?.Category ?? ErrorCategory.Unknown;

            rtbResult!.Text = "已选中：" + _currentTask +
                              "\n匹配规则：" + (hit != null ? hit.ToString() : "未命中规则库，将用通用提示") +
                              "\n\n提示分级：\n  L1 提问 · 引导自己发现\n  L2 方向 · 给排查思路\n  L3 操作 · 给具体步骤\n\n点上方按钮，或按数字键 1/2/3。";
            RefreshButtons();
            _session?.AddStep("选中特征", _currentTask, "用户点选错误特征");
            SetStatus("已选中特征 · 可获取 L1/L2/L3 提示");
        }

        /// <summary>
        /// 按层级获取启发式提示（AI 增强 + 本地大白话兜底）。
        /// V24：L1=真正的屏幕指路（图形区高亮定位出错特征，不再只弹文字框）；
        ///      提示直接显示在结果框，去掉弹窗；任何情况都有明确反馈。
        /// </summary>
        private async void AskAi(int level)
        {
            string label = level == 1 ? "L1 屏幕指路" : level == 2 ? "L2 方向提示" : "L3 操作提示";

            // 没选中错误时，不再静默返回，也不弹窗，改为结果框内明确引导
            if (string.IsNullOrEmpty(_currentTask))
            {
                string guide = "还没有选中问题，暂时没法指路。\n\n" +
                    "请按下面任一方式操作：\n" +
                    "  ① 先按 F5 扫描，再在右侧列表点选一条问题，然后按 " + level + "\n" +
                    "  ② 若扫描显示 0 个错误，说明零件目前没问题——可直接点「专项练习」练手\n" +
                    "  ③ 想先看演示：关掉 SolidWorks 再按 F5，会加载 6 条内置示例";
                rtbResult!.Text = guide;
                SetStatus("请先点选一条问题，再按 1/2/3");
                return;
            }

            rtbResult!.Text = "正在生成 " + label + " ...";
            SetStatus("正在生成 " + label + " ...");
            _lastActionTime = DateTime.Now;

            var requestTask = _currentTask;
            var requestSession = _session;
            var result = await _hintService!.GetHintAsync(requestTask, level);
            if (IsDisposed || requestTask != _currentTask || requestSession != _session) return;
            string hint = result.Text;

            // L1 做真正的"屏幕指路"：在 SolidWorks 图形区高亮并放大出错特征；L2/L3 只弹气泡
            string locate = "";
            var doc = _swService.GetActiveDoc();
            if (level == 1 && doc != null)
                locate = _swService.HighlightProblem(doc, _currentTask, hint) + "\n\n";
            else if (doc != null)
                _swService.ShowBubble(doc, hint);

            long elapsed = (long)(DateTime.Now - _lastActionTime).TotalMilliseconds;
            string shown = "【" + label + "】（来源：" + result.Source + "）\n\n"
                + hint
                + "\n\n————————————————\n"
                + (string.IsNullOrEmpty(locate) ? "" : "📍 屏幕指路：" + locate + "\n")
                + "同一问题可按 1 / 2 / 3 依次获得越来越具体的引导。";
            rtbResult!.Text = shown;
            _logService.WriteLog(_currentTask, _currentCategory.ToString(), "L" + level, label, elapsed);
            _session?.AddStep(label, _currentTask, hint, level);
            SetStatus(label + " 已生成 · 来源 " + result.Source + (doc != null ? " · 已在 SW 视口定位" : ""));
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
                foreach (var err in _swService.ScanErrors(doc))
                {
                    var hit = _ruleEngine.BestMatch(err);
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

        /// <summary>打开工程咨询窗口：带当前模型上下文问 AI，不用切浏览器。</summary>
        private void BtnConsult_Click(object? sender, EventArgs e)
        {
            if (_consultService == null)
            {
                MessageBox.Show("咨询服务未初始化。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (var form = new ConsultForm(_consultService))
            {
                form.ShowDialog(this);
            }
            SetStatus("工程咨询已结束 · 结果包含当前模型上下文");
        }

        /// <summary>
        /// 打开 AI 苏格拉底教练窗口（V15 新增）。
        /// 需先选中一条错误；没选中则用通用问题，保证随时可演示。
        /// </summary>
        private void BtnCoach_Click(object? sender, EventArgs e)
        {
            if (_coachService == null)
            {
                MessageBox.Show("教练服务未初始化。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string error = string.IsNullOrEmpty(_currentTask)
                ? "草图欠定义：矩形草图还有自由度未约束"
                : _currentTask;
            int level = 1;
            using (var form = new CoachForm(_coachService, error, level))
            {
                form.ShowDialog(this);
            }
            SetStatus("苏格拉底教练已结束 · 全程只追问、不给答案");
        }

        /// <summary>
        /// 打开专项练习窗口（V16 新增）：按当前错误推荐一套练习。
        /// 未选中错误时用通用练习，保证随时可用。
        /// </summary>
        private void BtnPractice_Click(object? sender, EventArgs e)
        {
            if (_practiceService == null)
            {
                MessageBox.Show("练习服务未初始化。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string error = string.IsNullOrEmpty(_currentTask)
                ? "通用建模问题"
                : _currentTask;
            using (var form = new PracticeForm(_practiceService, error))
            {
                form.ShowDialog(this);
            }
            SetStatus("专项练习已结束 · 诊断→练习，动手再做一遍才算掌握");
        }

        /// <summary>打开手动诊断窗口（V21）：粘贴报错→多源融合诊断→三级提示。</summary>
        private void BtnManual_Click(object? sender, EventArgs e)
        {
            if (_diagnosisService == null || _hintService == null)
            {
                MessageBox.Show("诊断服务未初始化。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (var form = new ManualDiagnosisForm(_ruleEngine, _diagnosisService, _hintService,
                pickedText =>
                {
                    _selectedIssue = null;
                    _currentTask = pickedText;
                    var hit = _ruleEngine.BestMatch(pickedText);
                    _currentRuleId = hit?.RuleId ?? "";
                    _currentCategory = hit?.Category ?? ErrorCategory.Unknown;
                    RefreshButtons();
                }))
            {
                form.ShowDialog();
            }
            SetStatus("手动诊断已结束 · 结果可继续用于三级提示");
        }

        /// <summary>打开教师端学情看板（V21）：过程数据可视化。</summary>
        private void BtnDashboard_Click(object? sender, EventArgs e)
        {
            using (var form = new DashboardForm(_analytics()))
            {
                form.ShowDialog();
            }
            SetStatus("学情看板已关闭 · 数据来自本地诊断日志");
        }

        /// <summary>打开 AI 设置窗口；保存后重建服务，立即生效。</summary>
        private void BtnSettings_Click(object? sender, EventArgs e)
        {
            using (var settings = new SettingsForm())
            {
                if (settings.ShowDialog() == DialogResult.OK)
                {
                    var cfg = AiConfig.Load();
                    _aiService = new AiService(cfg);
                    _hintService = new AiHintService(_ruleEngine, _aiService);
                    _ctxService = new ModelContextService(_swService);
                    _consultService = new EngineeringConsultService(_aiService, _ctxService);
                    _coachService = new SocraticCoachService(_aiService, _ruleEngine);
                    _practiceService = new PracticeService(_aiService, _ruleEngine);
                    _session = NewSession();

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
            MessageBox.Show(
                "SW-AI 过程诊断助手 V24（屏幕指路版）\n" +
                "面向工程图学教学的 SolidWorks 智能辅导工具\n\n" +
                "核心理念：支架式教学——先提问、再给方向、最后给操作，不替学生完成。\n" +
                "V24 改进：L1 真正屏幕指路（图形区高亮定位，不再是弹窗）+ 提示全改大白话 + 按钮末字不再被裁 + 高分屏适配。\n" +
                "V21 新增：手动诊断（粘贴报错命中全部11类规则）+ 教师端学情看板 + 多源证据融合诊断（四路证据加权算置信度）。\n" +
                "V16 新增：专项练习——按11类错误生成针对性练习，诊断→练习形成掌握闭环。\n" +
                "V15 新增：AI 苏格拉底教练——连续追问、只问不答，逼学生自己想明白。\n" +
                "V14 新增：工程咨询（带模型上下文）+ 不确定性声明 + AI 错误分类。\n\n" +
                "技术栈：C# / .NET 8 / WinForms / SolidWorks COM / OpenAI兼容接口 / 结构化规则库\n" +
                "规则库：" + _ruleEngine.Rules.Count + " 条 ｜ 当前服务商：" + provider + " / " + model + "\n" +
                "AI Key：" + keyState + "\n\n" +
                "快捷键：F5 扫描 · 1/2/3 分级提示 · Ctrl+Z 撤销 · Ctrl+E 导出 · Ctrl+Q 工程咨询 · Ctrl+J 教练 · Ctrl+P 专项练习 · Ctrl+M 手动诊断 · Ctrl+D 教师看板 · F8 连接诊断\n" +
                "作者：杨壹凡",
                "关于 SW-AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ================= 快捷键 =================

        private void Form1_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F1)
            {
                ShowWelcome();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F2)
            {
                ToggleFloating();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5)
            {
                BtnScan_Click(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F6) { RunScan(false, false); e.Handled = true; }
            else if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) { AskAi(1); e.Handled = true; }
            else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) { AskAi(2); e.Handled = true; }
            else if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) { AskAi(3); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.Z) { BtnUndo_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.E) { BtnExport_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.Q) { BtnConsult_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.J) { BtnCoach_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.P) { BtnPractice_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.M) { BtnManual_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.D) { BtnDashboard_Click(this, EventArgs.Empty); e.Handled = true; }
            else if (e.KeyCode == Keys.F8) { BtnDiagnose_Click(this, EventArgs.Empty); e.Handled = true; }
        }
    }
}
