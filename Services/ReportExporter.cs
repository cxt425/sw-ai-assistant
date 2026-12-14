using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 精美 HTML 报告导出器（V13 新增）——评委最直观的可视化成果。
    /// 用纯 HTML + 内联 CSS 生成带条形图、健康分、建议清单的诊断报告，
    /// 双击即可在浏览器打开，无需任何第三方库。
    /// </summary>
    public class ReportExporter
    {
        private readonly LearningAnalytics _analytics;
        private readonly RuleEngine _ruleEngine;

        public ReportExporter(LearningAnalytics analytics, RuleEngine ruleEngine)
        {
            _analytics = analytics;
            _ruleEngine = ruleEngine;
        }

        /// <summary>生成完整 HTML 报告字符串。</summary>
        public string BuildHtml(HealthReport health, string modelName)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang='zh-CN'><head><meta charset='utf-8'>");
            sb.AppendLine("<title>SW-AI 诊断报告</title>");
            sb.AppendLine("<style>" + Css + "</style></head><body><div class='wrap'>");

            // 头部
            sb.AppendLine("<div class='hero'><h1>SW-AI 过程诊断报告</h1>");
            sb.AppendLine("<p>生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                + " ｜ 诊断模型：" + Escape(modelName) + "</p></div>");

            // 健康分卡片
            string gradeColor = health.Score >= 90 ? "#2ecc71" : health.Score >= 70 ? "#f1c40f" : "#e74c3c";
            sb.AppendLine("<div class='card score-card'>");
            sb.AppendLine("<div class='score' style='color:" + gradeColor + "'>" + health.Score + "<span>/100</span></div>");
            sb.AppendLine("<div class='grade'>模型健康度：" + Escape(health.Grade)
                + " ｜ 共发现 " + health.ErrorCount + " 处问题</div></div>");

            // 错误分布条形图
            sb.AppendLine("<div class='card'><h2>错误类型分布</h2>");
            var dist = health.CategoryCounts.OrderByDescending(kv => kv.Value).ToList();
            if (dist.Count == 0)
            {
                sb.AppendLine("<p class='muted'>暂无错误记录</p>");
            }
            else
            {
                int max = dist.Max(kv => kv.Value);
                foreach (var kv in dist)
                {
                    int pct = max == 0 ? 0 : (int)(kv.Value * 100 / max);
                    sb.AppendLine("<div class='bar-row'><span class='bar-label'>" + Escape(kv.Key) + "</span>");
                    sb.AppendLine("<div class='bar-track'><div class='bar-fill' style='width:" + pct + "%'></div></div>");
                    sb.AppendLine("<span class='bar-val'>" + kv.Value + "</span></div>");
                }
            }
            sb.AppendLine("</div>");

            // 学情统计
            sb.AppendLine("<div class='card'><h2>学习过程统计</h2>");
            sb.AppendLine("<div class='stats'>");
            sb.AppendLine("<div class='stat'><b>" + _analytics.GetAdoptionRate() + "%</b><span>提示采纳率</span></div>");
            sb.AppendLine("<div class='stat'><b>" + _analytics.GetAverageElapsedMs() + "</b><span>平均耗时(ms)</span></div>");
            sb.AppendLine("<div class='stat'><b>" + _analytics.LoadEntries().Count + "</b><span>诊断记录数</span></div>");
            sb.AppendLine("</div></div>");

            // 提示层级分布
            sb.AppendLine("<div class='card'><h2>分层提示使用分布</h2>");
            foreach (var kv in _analytics.CountByHintLevel())
                sb.AppendLine("<span class='chip'>" + kv.Key + "：" + kv.Value + " 次</span>");
            sb.AppendLine("</div>");

            // 改进建议
            sb.AppendLine("<div class='card'><h2>改进建议</h2><ul>");
            foreach (string s in health.Suggestions)
                sb.AppendLine("<li>" + Escape(s) + "</li>");
            sb.AppendLine("</ul></div>");

            sb.AppendLine("<div class='foot'>SW-AI 过程诊断助手 · 规则库 " + _ruleEngine.Rules.Count
                + " 条 · 作者：杨壹凡</div>");
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private const string Css = @"
*{box-sizing:border-box}body{margin:0;background:#f4f6f9;font-family:'Microsoft YaHei','PingFang SC',sans-serif;color:#222}
.wrap{max-width:860px;margin:0 auto;padding:24px}
.hero{background:linear-gradient(135deg,#1a5276,#2980b9);color:#fff;border-radius:16px;padding:26px 28px;margin-bottom:18px}
.hero h1{margin:0 0 8px;font-size:26px}.hero p{margin:0;opacity:.9;font-size:13px}
.card{background:#fff;border-radius:14px;padding:20px 24px;margin-bottom:16px;box-shadow:0 3px 14px rgba(0,0,0,.06)}
.card h2{margin:0 0 16px;font-size:17px;color:#1a5276}
.score-card{text-align:center}.score{font-size:64px;font-weight:800;line-height:1}.score span{font-size:22px;color:#999}
.grade{margin-top:10px;font-size:15px;color:#555}
.bar-row{display:flex;align-items:center;margin:11px 0}.bar-label{width:130px;font-size:13px;color:#444}
.bar-track{flex:1;height:16px;background:#eef1f5;border-radius:8px;overflow:hidden}
.bar-fill{height:100%;background:linear-gradient(90deg,#2980b9,#1a5276);border-radius:8px}
.bar-val{width:36px;text-align:right;font-size:13px;color:#666}
.stats{display:flex;gap:14px}.stat{flex:1;background:#f7f9fc;border-radius:10px;padding:16px;text-align:center}
.stat b{display:block;font-size:26px;color:#2980b9}.stat span{font-size:12px;color:#777}
.chip{display:inline-block;background:#eaf2f8;color:#1a5276;border-radius:16px;padding:6px 14px;margin:4px 6px 4px 0;font-size:13px}
.card ul{margin:0;padding-left:22px}.card li{margin:8px 0;font-size:14px;line-height:1.6}
.muted{color:#999}.foot{text-align:center;color:#999;font-size:12px;margin:20px 0}";
    }
}
