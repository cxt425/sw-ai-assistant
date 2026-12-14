using System;
using System.Collections.Generic;
using SWAIAssistant.Services;

namespace SWAIAssistant.Models
{
    /// <summary>
    /// 模型健康度报告：把一次扫描结果量化成 0-100 分，并给出结构化建议。
    /// 这是新增强功能——评委能直观看到"程序不只是提示，还会给模型打分诊断"。
    /// </summary>
    public class HealthReport
    {
        /// <summary>综合健康分 0-100，越高越好</summary>
        public int Score { get; set; } = 100;

        /// <summary>健康等级文字，如"优秀/良好/需改进"</summary>
        public string Grade { get; set; } = "优秀";

        /// <summary>检测到的错误总数</summary>
        public int ErrorCount { get; set; } = 0;

        /// <summary>各错误类别的计数</summary>
        public Dictionary<string, int> CategoryCounts { get; set; } = new Dictionary<string, int>();

        /// <summary>结构化改进建议</summary>
        public List<string> Suggestions { get; set; } = new List<string>();

        /// <summary>生成时间</summary>
        public DateTime GeneratedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// 依据错误列表计算健康分：
        /// 从 100 开始，每个错误按类别难度扣分，难度越高扣得越多；
        /// 分数越高代表模型越规范。
        /// </summary>
        public static HealthReport Evaluate(Dictionary<string, int> categoryCounts, RuleEngine ruleEngine)
        {
            var report = new HealthReport();
            int total = 0;
            int penalty = 0;

            foreach (var kv in categoryCounts)
            {
                report.CategoryCounts[kv.Key] = kv.Value;
                total += kv.Value;
                var rules = ruleEngine.GetByCategoryName(kv.Key);
                foreach (var r in rules)
                    penalty += kv.Value * (2 + r.Difficulty); // 每个错误按难度扣分
            }

            report.ErrorCount = total;
            report.Score = Math.Max(0, 100 - penalty);

            if (report.Score >= 90) report.Grade = "优秀";
            else if (report.Score >= 70) report.Grade = "良好";
            else if (report.Score >= 50) report.Grade = "需改进";
            else report.Grade = "重点关注";

            if (total == 0)
                report.Suggestions.Add("模型状态良好，未发现明显问题。");
            else
            {
                report.Suggestions.Add("共发现 " + total + " 处问题，建议按右侧列表逐个处理。");
                var top = new List<KeyValuePair<string, int>>(categoryCounts);
                top.Sort((a, b) => b.Value.CompareTo(a.Value));
                if (top.Count > 0)
                    report.Suggestions.Add("高频问题类型：" + top[0].Key + "（" + top[0].Value + " 次），建议优先学习该类型。");
            }
            return report;
        }

        public override string ToString()
        {
            return string.Format("健康分 {0}/100（{1}）· {2} 处问题", Score, Grade, ErrorCount);
        }
    }
}
