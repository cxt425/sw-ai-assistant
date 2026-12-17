using System;
using System.Collections.Generic;
using System.Linq;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 多源证据融合诊断服务（V21 新增）——本项目的技术壁垒之一。
    ///
    /// 传统做法：拿报错文本做关键词匹配，"命中一个词就下结论"，经常误判。
    /// 本服务改为"多源证据融合"：把四路相互独立的证据同时纳入判断——
    ///   ① 报错文本关键词（用户描述 / SolidWorks 报错）
    ///   ② 特征类型提示（圆角、孔、拉伸等）
    ///   ③ 草图约束状态（欠定义=1 / 过定义=2 / 无解=0 / 完全定义=3）
    ///   ④ 系统错误码（GetWhatsWrongCount > 0）
    /// 每路证据按与规则的契合度贡献分值，加权归一后输出置信度（0-98），
    /// 并逐条列出"哪些证据支持了这个结论"，让诊断可解释、可复核。
    ///
    /// 这样即便某一路证据缺失或噪声干扰，结论仍有其余证据支撑，鲁棒性显著高于单源匹配。
    /// </summary>
    public class DiagnosisService
    {
        private readonly RuleEngine _ruleEngine;

        public DiagnosisService(RuleEngine ruleEngine)
        {
            _ruleEngine = ruleEngine;
        }

        /// <summary>单条汇入的证据。</summary>
        public class EvidenceInput
        {
            public string ErrorText { get; set; } = "";   // ① 报错文本
            public string FeatureType { get; set; } = ""; // ② 特征类型（如 fillet / 圆角）
            public int ConstraintStatus { get; set; } = -1; // ③ 约束状态：-1=未提供,0=无解,1=欠定义,2=过定义,3=完全
            public int SystemErrorCount { get; set; } = -1; // ④ 系统错误数：-1=未提供
        }

        /// <summary>一条证据的命中情况与贡献分。</summary>
        public class EvidenceContribution
        {
            public string Source { get; set; } = "";   // 证据来源名
            public bool Hit { get; set; }              // 是否支持该结论
            public int Points { get; set; }            // 贡献分
            public string Detail { get; set; } = "";   // 说明
        }

        /// <summary>一条融合诊断结论。</summary>
        public class Verdict
        {
            public string RuleId { get; set; } = "";
            public string DisplayName { get; set; } = "";
            public ErrorCategory Category { get; set; } = ErrorCategory.Unknown;
            public int Confidence { get; set; }                       // 置信度 0-98
            public List<EvidenceContribution> Evidence { get; set; } = new List<EvidenceContribution>();
        }

        /// <summary>
        /// 融合诊断：对每条规则累计四路证据贡献，返回置信度降序的结论列表。
        /// 只有置信度达到阈值（40）的规则才输出，避免噪声结论。
        /// </summary>
        public List<Verdict> Diagnose(EvidenceInput input)
        {
            var verdicts = new List<Verdict>();
            string text = input.ErrorText ?? "";

            foreach (var rule in _ruleEngine.Rules)
            {
                if (!rule.Enabled) continue;
                var ev = new List<EvidenceContribution>();
                int total = 0;

                // ① 报错文本关键词命中：命中越多，基础分越高（40 / 55 / 70）
                int kwHit = rule.Keywords.Count(k => !string.IsNullOrWhiteSpace(k)
                                                      && text.IndZ(k));
                int kwPoints = kwHit == 0 ? 0 : (kwHit == 1 ? 40 : kwHit == 2 ? 55 : 70);
                total += kwPoints;
                ev.Add(new EvidenceContribution
                {
                    Source = "① 报错文本关键词",
                    Hit = kwHit > 0,
                    Points = kwPoints,
                    Detail = kwHit > 0 ? ("命中 " + kwHit + " 个关键词：" + string.Join("、", rule.Keywords.Where(k => text.IndZ(k))))
                                       : "未命中该规则关键词"
                });

                // ② 特征类型提示：特征类型或名称里出现规则相关词，追加支持分
                string ft = input.FeatureType ?? "";
                bool ftHit = !string.IsNullOrWhiteSpace(ft)
                             && (rule.Keywords.Any(k => ft.IndZ(k)) || ft.IndZ(rule.DisplayName));
                int ftPoints = ftHit ? 12 : 0;
                total += ftPoints;
                ev.Add(new EvidenceContribution
                {
                    Source = "② 特征类型提示",
                    Hit = ftHit,
                    Points = ftPoints,
                    Detail = ftHit ? ("特征类型【" + ft + "】与本规则相关") : "无特征类型佐证"
                });

                // ③ 草图约束状态：与规则类别强对应的直接加权
                int csPoints = 0;
                string csDetail = "无约束状态佐证";
                if (input.ConstraintStatus >= 0)
                {
                    if (rule.Category == ErrorCategory.UnderDefined && input.ConstraintStatus == 1) { csPoints = 18; csDetail = "状态=1（欠定义），强支持"; }
                    else if (rule.Category == ErrorCategory.OverDefined && input.ConstraintStatus == 2) { csPoints = 18; csDetail = "状态=2（过定义），强支持"; }
                    else if (rule.Category == ErrorCategory.CannotSolve && input.ConstraintStatus == 0) { csPoints = 18; csDetail = "状态=0（无法解算），强支持"; }
                    else if (input.ConstraintStatus == 3) { csPoints = 0; csDetail = "状态=3（完全定义），不支持草图类错误"; }
                    else { csPoints = 3; csDetail = "约束状态与该规则弱相关"; }
                }
                total += csPoints;
                ev.Add(new EvidenceContribution
                {
                    Source = "③ 草图约束状态", Hit = csPoints > 0, Points = csPoints, Detail = csDetail
                });

                // ④ 系统错误数：>0 时支持"重建失败/圆角失败/孔"等实体类错误
                int sePoints = 0;
                string seDetail = "无系统错误数佐证";
                if (input.SystemErrorCount >= 0)
                {
                    bool entityRule = rule.Category == ErrorCategory.RebuildFailed
                                      || rule.Category == ErrorCategory.FilletFailure
                                      || rule.RuleId == "R-ZERO-01";
                    if (input.SystemErrorCount > 0 && entityRule) { sePoints = 10; seDetail = "系统错误数=" + input.SystemErrorCount + "，支持实体类错误"; }
                    else if (input.SystemErrorCount == 0) { seDetail = "系统无报错"; }
                }
                total += sePoints;
                ev.Add(new EvidenceContribution
                {
                    Source = "④ 系统错误码", Hit = sePoints > 0, Points = sePoints, Detail = seDetail
                });

                // 置信度封顶 98：刻意不给出 100%，保留"人工智能辅助判断"的不确定性声明
                int confidence = Math.Min(98, total);
                if (confidence >= 40)
                {
                    verdicts.Add(new Verdict
                    {
                        RuleId = rule.RuleId,
                        DisplayName = rule.DisplayName,
                        Category = rule.Category,
                        Confidence = confidence,
                        Evidence = ev
                    });
                }
            }

            return verdicts.OrderByDescending(v => v.Confidence).ToList();
        }

        /// <summary>把融合结论渲染成可读文本框内容（供结果框/报告使用）。</summary>
        public string RenderReport(List<Verdict> verdicts)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("===== 多源证据融合诊断 =====");
            sb.AppendLine("证据来源：①报错文本 ②特征类型 ③草图约束状态 ④系统错误码");
            sb.AppendLine("置信度 = 各路证据加权求和（上限 98%，保留不确定性）");
            sb.AppendLine();
            if (verdicts.Count == 0)
            {
                sb.AppendLine("没有达到置信度阈值（40%）的结论。");
                sb.AppendLine("建议：补充更具体的报错描述，或点「F8 连接诊断」确认 SolidWorks 已连接。");
                return sb.ToString();
            }
            foreach (var v in verdicts)
            {
                sb.AppendLine("【" + v.DisplayName + "】 " + v.RuleId + "  置信度 " + v.Confidence + "%");
                int hitCount = v.Evidence.Count(e => e.Hit);
                sb.AppendLine("  支持证据 " + hitCount + "/" + v.Evidence.Count + " 路：");
                foreach (var e in v.Evidence)
                    sb.AppendLine("   " + (e.Hit ? "●" : "○") + " " + e.Source + " +" + e.Points + " · " + e.Detail);
                sb.AppendLine();
            }
            sb.AppendLine("说明：置信度仅表示规则证据的契合程度，不代表绝对正确；请结合实际模型判断。");
            return sb.ToString();
        }
    }

    /// <summary>字符串包含的小工具（不区分大小写），避免每个文件重复实现。</summary>
    internal static class StringHitExtensions
    {
        public static bool IndZ(this string source, string sub)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(sub)) return false;
            return source.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
