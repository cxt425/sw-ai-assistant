using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    public partial class Form1
    {
        private Button btnRecheck = null!;
        private readonly Timer _watch = new Timer { Interval = 1800 };
        private object? _trackedDoc;
        private string _trackedConfig = "";
        private int? _lastStamp, _pendingStamp;
        private List<string> _previous = new List<string>();
        private string? _selectedIssue;
        private bool _reading, _paused;
        private string _pauseReason = "";

        private void InitializeRecheck()
        {
            _watch.Tick += (_, _) => RunScan(false, true);
            Disposed += (_, _) => { _watch.Dispose(); _trackedDoc = null; };
            btnRecheck.Enabled = false;
        }

        private void PauseCheck(string reason, bool automatic)
        {
            if (!automatic || _pauseReason != reason) SetStatus(reason);
            _pauseReason = reason;
            _paused = true;
            _pendingStamp = null;
        }

        private void RunScan(bool initial, bool automatic)
        {
            if (_reading || IsDisposed || (automatic && !Enabled)) return;
            if (!initial && _trackedDoc == null)
            {
                SetStatus("请打开 SolidWorks 模型并按 F5 扫描，演示数据不参与复检");
                return;
            }
            _reading = true;
            try
            {
                CheckDocument(initial, automatic, () => _swService.GetActiveDoc());
            }
            finally { _reading = false; }
        }

        private void CheckDocument(bool initial, bool automatic, Func<object?> active)
        {
            var doc = active();
            if (doc == null)
            {
                if (initial && _trackedDoc == null) LoadDemoTasks();
                else PauseCheck("暂时读不到活动模型，保留上次结果。请检查连接或关闭对话框", automatic);
                return;
            }
            if (!initial && !ReferenceEquals(doc, _trackedDoc))
            {
                PauseCheck("已切换模型，复检暂停。切回原模型或按 F5 扫描当前模型", automatic);
                return;
            }
            var revision = SwService.Revision(doc);
            if (!initial && (revision.Config == "" || revision.Config != _trackedConfig))
            {
                PauseCheck("配置已变化或无法读取，复检暂停。请切回原配置或按 F5", automatic);
                return;
            }
            if (automatic)
            {
                if (revision.Stamp == null)
                {
                    PauseCheck("无法读取模型更新标记，请按 F6 手动复检", true);
                    return;
                }
                if (!_paused && revision.Stamp == _lastStamp) { _pendingStamp = null; return; }
                // 等连续两次读到相同更新标记，避免在重建过程中多次扫描。
                if (_pendingStamp != revision.Stamp) { _pendingStamp = revision.Stamp; return; }
            }
            var scan = SwService.ReadScan(doc);
            if (!ReferenceEquals(doc, active()) || revision != SwService.Revision(doc))
            {
                PauseCheck("扫描期间模型有变化，本次结果未采用，请稍后再试", automatic);
                return;
            }
            if (scan.Failure != "")
            {
                string message = "读取不完整（" + scan.Failure + "），未更新复检结果";
                if (_trackedDoc == null)
                {
                    dgvTasks!.Rows.Clear();
                    ClearIssue();
                    foreach (var issue in scan.Errors) AddIssue(issue, "待确认");
                    rtbResult!.Text = message + "。请在 SolidWorks 中完成编辑后再按 F5。";
                }
                PauseCheck(message, automatic);
                return;
            }
            _paused = false;
            _pauseReason = "";
            _pendingStamp = null;
            _lastStamp = revision.Stamp;
            if (initial)
            {
                _trackedDoc = revision.Config == "" ? null : doc;
                _trackedConfig = revision.Config;
                btnRecheck.Enabled = _trackedDoc != null;
                _watch.Enabled = _trackedDoc != null;
                _session = NewSession();
                _session.AddStep("全局扫描", "", "发现 " + scan.Errors.Count + " 处问题");
                btnUndo!.Enabled = false;
                ClearIssue();
            }
            DisplayScan(scan.Errors, initial, automatic);
            _previous = scan.Errors;
        }

        private void ClearIssue()
        {
            _selectedIssue = null;
            _currentTask = _currentRuleId = "";
            _currentCategory = Models.ErrorCategory.Unknown;
            RefreshButtons();
        }

        private void AddIssue(string issue, string status)
        {
            var hit = _ruleEngine.BestMatch(issue);
            string label = hit == null ? issue : hit.DisplayName + "：" + issue;
            var row = dgvTasks!.Rows[dgvTasks.Rows.Add(label, status)];
            row.Tag = issue;
            if (status == "新增") row.Cells[1].Style.ForeColor = UiTheme.Warn;
        }

        private void DisplayScan(List<string> now, bool initial, bool automatic)
        {
            var gone = _previous.Except(now).ToList();
            var added = now.Except(_previous).ToHashSet();
            bool selectedGone = _selectedIssue != null && gone.Contains(_selectedIssue);
            if (selectedGone) ClearIssue();
            if (initial || !automatic || gone.Count + added.Count > 0)
            {
                dgvTasks!.Rows.Clear();
                DataGridViewRow? selected = null;
                foreach (var issue in now)
                {
                    AddIssue(issue, initial ? "待修复" : added.Contains(issue) ? "新增" : "仍存在");
                    if (issue == _selectedIssue) selected = dgvTasks.Rows[dgvTasks.Rows.Count - 1];
                }
                dgvTasks.CurrentCell = selected?.Cells[0];
                if (selected == null) dgvTasks.ClearSelection();
            }
            else
            {
                foreach (DataGridViewRow row in dgvTasks!.Rows)
                {
                    row.Cells[1].Value = "仍存在";
                    row.Cells[1].Style.ForeColor = System.Drawing.Color.Empty;
                }
            }
            string mode = _trackedDoc == null ? "配置不可读，请按 F5 重新扫描" :
                _lastStamp == null ? "按 F6 手动复检" : "自动复检已开启";
            if (initial)
            {
                rtbResult!.Text = $"扫描完成，发现 {now.Count} 处问题。\n\n" +
                    (now.Count > 0 ? "点击右侧问题，选择 L1、L2 或 L3 获取提示。\n\n" : "") +
                    mode + "。修改后请完成编辑或重建模型。";
                SetStatus($"扫描完成 · {now.Count} 处问题 · {mode}");
                return;
            }
            string summary = $"{(automatic ? "自动复检" : "复检")} · 已消失 {gone.Count} · 仍存在 {now.Count - added.Count} · 新增 {added.Count}";
            if (now.Count == 0) summary += " · 当前未检出问题";
            string detail = summary;
            if (gone.Count > 0) detail += "\n\n不再检出\n" + string.Join("\n", gone);
            if (added.Count > 0) detail += "\n\n新增问题\n" + string.Join("\n", added);
            if (!automatic || selectedGone || (string.IsNullOrEmpty(_currentTask) && gone.Count + added.Count > 0))
                rtbResult!.Text = detail;
            if (!automatic || gone.Count + added.Count > 0)
                _session?.AddStep("复检", "", detail);
            SetStatus(summary);
        }
    }
}
