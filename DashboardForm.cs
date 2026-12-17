using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SWAIAssistant.Services;

namespace SWAIAssistant
{
    /// <summary>
    /// 教师端学情看板（V21 新增）——功能②。
    ///
    /// 把 LearningAnalytics 从日志里统计出的过程数据可视化成图表：
    ///   • 错误类型分布（条形图）——看出学生最常卡在哪类问题
    ///   • L1/L2/L3 使用比例——看出学生依赖哪级提示
    ///   • 关键指标：记录数、采纳率、平均耗时
    /// 价值：把"辅导过程"变成"可评估的教学证据"，也是大挑"数据支撑"评分项的直接素材。
    /// 若日志为空，自动生成一组演示数据并标注"演示"，保证答辩现场有内容可展示。
    /// </summary>
    public class DashboardForm : Form
    {
        private readonly LearningAnalytics _analytics;
        private readonly bool _isDemo;

        private Dictionary<string, int> _errorDist = new Dictionary<string, int>();
        private Dictionary<string, int> _hintDist = new Dictionary<string, int>();
        private double _adoption = 0, _avgMs = 0;
        private int _total = 0;

        public DashboardForm(LearningAnalytics analytics)
        {
            _analytics = analytics;
            Text = "教师端 · 学情看板";
            ClientSize = new Size(880, 512);
            MinimumSize = new Size(740, 450);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiTheme.Bg;

            _total = _analytics.LoadEntries().Count;
            _isDemo = _total == 0;
            if (_isDemo)
            {
                _errorDist = new Dictionary<string, int>
                {
                    { "草图欠定义", 18 }, { "圆角失败", 12 }, { "特征重建失败", 9 },
                    { "草图过定义", 7 }, { "轮廓自相交", 5 }, { "悬空参考", 3 }
                };
                _hintDist = new Dictionary<string, int> { { "L1", 22 }, { "L2", 18 }, { "L3", 14 } };
                _adoption = 68.5;
                _avgMs = 4200;
                _total = 54;
            }
            else
            {
                _errorDist = _analytics.CountByErrorType();
                _hintDist = _analytics.CountByHintLevel();
                _adoption = _analytics.GetAdoptionRate();
                _avgMs = _analytics.GetAverageElapsedMs();
            }

            BuildUI();
            ProportionalLayout.Enable(this);
        }

        private void BuildUI()
        {
            var title = new Label
            {
                Text = "学情看板" + (_isDemo ? "    /    演示数据" : "    /    诊断记录"),
                Location = new Point(20, 14), Size = new Size(840, 30),
                ForeColor = UiTheme.Text, Font = UiTheme.TitleFont
            };
            Controls.Add(title);

            // 指标卡
            AddMetric("诊断记录数", _total.ToString(), 20);
            AddMetric("提示采纳率", _adoption + "%", 233);
            AddMetric("平均修复耗时", (_avgMs / 1000).ToString("0.0") + " 秒", 446);
            AddMetric("错误类型数", _errorDist.Count.ToString(), 659);

            // 两块图表（自绘）
            var chartError = new BarChart(_errorDist, "错误类型分布", UiTheme.Primary);
            chartError.Location = new Point(20, 136);
            chartError.Size = new Size(414, 310);
            Controls.Add(chartError);

            var chartHint = new BarChart(_hintDist, "各级提示使用次数", UiTheme.Accent);
            chartHint.Location = new Point(446, 136);
            chartHint.Size = new Size(414, 310);
            Controls.Add(chartHint);

            var note = new Label
            {
                Text = _isDemo ? "当前为演示数据。产生诊断记录后，看板将自动显示实际统计。" : "数据来源   DiagnosisLog.txt    ·    扫描、求助和示范操作自动记录。",
                Location = new Point(20, 464), Size = new Size(840, 32),
                ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont
            };
            Controls.Add(note);
        }

        private void AddMetric(string name, string value, int x)
        {
            var panel = new Panel
            {
                Location = new Point(x, 56), Size = new Size(201, 68),
                BackColor = UiTheme.Panel
            };
            panel.Controls.Add(new Label
            {
                Text = name, Location = new Point(10, 8), Size = new Size(160, 20),
                ForeColor = UiTheme.TextDim, Font = UiTheme.BodyFont
            });
            panel.Controls.Add(new Label
            {
                Text = value, Location = new Point(10, 28), Size = new Size(160, 30),
                ForeColor = UiTheme.Success, Font = new Font("微软雅黑", 16, FontStyle.Bold)
            });
            Controls.Add(panel);
        }

        /// <summary>轻量条形图控件：用 GDI+ 直接绘制，不引入第三方图表库。</summary>
        private class BarChart : Panel
        {
            private readonly Dictionary<string, int> _data;
            private readonly string _caption;
            private readonly Color _barColor;

            public BarChart(Dictionary<string, int> data, string caption, Color barColor)
            {
                _data = data;
                _caption = caption;
                _barColor = barColor;
                BackColor = UiTheme.Panel;
                DoubleBuffered = true;
                ResizeRedraw = true;
                Paint += BarChart_Paint;
            }

            private void BarChart_Paint(object? sender, PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                int width = ClientSize.Width;
                int height = ClientSize.Height;
                int pad = Math.Max(8, LogicalToDeviceUnits(12));
                int innerWidth = width - 2 * pad;
                if (innerWidth <= 0 || height <= 0) return;

                using var title = new Font("微软雅黑", 11, FontStyle.Bold);
                using var label = new Font("微软雅黑", 9);
                using var trackBrush = new SolidBrush(UiTheme.Surface);
                using var bar = new SolidBrush(_barColor);
                using var divider = new Pen(Color.FromArgb(80, 90, 95, 100));
                const TextFormatFlags heading = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                const TextFormatFlags line = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                int titleHeight = TextRenderer.MeasureText(g, _caption, title,
                    new Size(innerWidth, int.MaxValue), heading).Height;
                TextRenderer.DrawText(g, _caption, title, new Rectangle(pad, pad, innerWidth, titleHeight),
                    UiTheme.Text, heading);
                int top = titleHeight + pad * 2;
                g.DrawLine(divider, pad, top, width - pad, top);
                top += pad;
                var items = _data.OrderByDescending(kv => kv.Value).Take(8).ToList();
                if (items.Count == 0)
                {
                    TextRenderer.DrawText(g, "暂无数据", label, new Point(pad, top), UiTheme.TextDim);
                    return;
                }

                int max = items[0].Value;
                int valueWidth = TextRenderer.MeasureText(g, max.ToString(), label).Width + 2;
                int nameWidth = Math.Min(innerWidth * 2 / 5,
                    items.Max(item => TextRenderer.MeasureText(g, item.Key, label).Width) + 2);
                int start = pad + nameWidth + pad / 2;
                int track = width - pad - start - valueWidth - pad / 2;
                int rowHeight = Math.Min(LogicalToDeviceUnits(82), (height - top - pad) / items.Count);
                if (track <= 0 || rowHeight < 1) return;
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    int y = top + i * rowHeight;
                    TextRenderer.DrawText(g, item.Key, label, new Rectangle(pad, y, nameWidth, rowHeight),
                        UiTheme.TextDim, line);
                    int length = max > 0 ? (int)Math.Round((double)item.Value / max * track) : 0;
                    int barHeight = Math.Max(1, Math.Min(LogicalToDeviceUnits(14), rowHeight / 2));
                    g.FillRectangle(trackBrush, start, y + (rowHeight - barHeight) / 2, track, barHeight);
                    if (length > 0)
                        g.FillRectangle(bar, start, y + (rowHeight - barHeight) / 2, length, barHeight);
                    TextRenderer.DrawText(g, item.Value.ToString(), label,
                        new Rectangle(start + track + pad / 2, y, valueWidth, rowHeight), UiTheme.Text, line);
                }
            }
        }
    }
}