using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 学情分析服务：读取结构化诊断日志，统计错误分布、修复效率与提示采纳率，
    /// 生成"学情画像"报告。这是把过程数据转化为教学证据的关键模块。
    /// </summary>
    public class LearningAnalytics
    {
        private readonly string _logPath;

        public LearningAnalytics(string logPath)
        {
            _logPath = logPath;
        }

        /// <summary>单条日志记录的数据形状。</summary>
        public class LogEntry
        {
            public string Time { get; set; } = "";
            public string FeatureName { get; set; } = "";
            public string ErrorType { get; set; } = "";
            public string HintLevel { get; set; } = "";
            public string Action { get; set; } = "";
            public long ElapsedMs { get; set; } = 0;
        }

        /// <summary>读取日志：兼容 JSON 数组与"管道分隔的 6 段文本"两种格式。</summary>
        public List<LogEntry> LoadEntries()
        {
            var list = new List<LogEntry>();
            if (!File.Exists(_logPath)) return list;

            string content = File.ReadAllText(_logPath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(content)) return list;

            // JSON 数组格式
            if (content.TrimStart().StartsWith("["))
            {
                try
                {
                    JArray arr = JArray.Parse(content);
                    foreach (var item in arr)
                    {
                        list.Add(new LogEntry
                        {
                            Time = item["time"]?.ToString() ?? "",
                            FeatureName = item["feature"]?.ToString() ?? "",
                            ErrorType = item["errorType"]?.ToString() ?? "",
                            HintLevel = item["hintLevel"]?.ToString() ?? "",
                            Action = item["action"]?.ToString() ?? "",
                            ElapsedMs = item["elapsedMs"]?.ToObject<long>() ?? 0
                        });
                    }
                    return list;
                }
                catch (JsonException) { /* 落到文本解析 */ }
            }

            // 管道分隔文本：时间 | 特征 | 错误类型 | 提示层级 | 动作 | 耗时
            string[] lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                string[] parts = line.Split('|');
                if (parts.Length < 2) continue;
                long ms = 0;
                if (parts.Length > 5) long.TryParse(parts[5].Trim(), out ms);
                list.Add(new LogEntry
                {
                    Time = parts.Length > 0 ? parts[0].Trim() : "",
                    FeatureName = parts.Length > 1 ? parts[1].Trim() : "",
                    ErrorType = parts.Length > 2 ? parts[2].Trim() : "",
                    HintLevel = parts.Length > 3 ? parts[3].Trim() : "",
                    Action = parts.Length > 4 ? parts[4].Trim() : "",
                    ElapsedMs = ms
                });
            }
            return list;
        }

        /// <summary>按错误类型统计频次，返回降序字典。</summary>
        public Dictionary<string, int> CountByErrorType()
        {
            var dict = new Dictionary<string, int>();
            foreach (var e in LoadEntries())
            {
                string key = string.IsNullOrWhiteSpace(e.ErrorType) ? "未分类" : e.ErrorType;
                if (!dict.ContainsKey(key)) dict[key] = 0;
                dict[key]++;
            }
            return dict.OrderByDescending(kv => kv.Value)
                       .ToDictionary(kv => kv.Key, kv => kv.Value);
        }

        /// <summary>按提示层级统计：L1/L2/L3 各用了多少次。</summary>
        public Dictionary<string, int> CountByHintLevel()
        {
            var dict = new Dictionary<string, int> { { "L1", 0 }, { "L2", 0 }, { "L3", 0 } };
            foreach (var e in LoadEntries())
            {
                string key = e.HintLevel.ToUpperInvariant();
                if (key.Contains("1")) dict["L1"]++;
                else if (key.Contains("2")) dict["L2"]++;
                else if (key.Contains("3")) dict["L3"]++;
            }
            return dict;
        }

        /// <summary>提示采纳率：求助后真正执行修复动作的比例（%）。</summary>
        public double GetAdoptionRate()
        {
            var entries = LoadEntries();
            int helpCount = entries.Count(e => IsHelp(e.Action));
            if (helpCount == 0) return 0.0;
            int fixCount = entries.Count(e => IsFix(e.Action));
            return Math.Round((double)fixCount / helpCount * 100, 1);
        }

        /// <summary>平均修复耗时（毫秒）。</summary>
        public double GetAverageElapsedMs()
        {
            var entries = LoadEntries().Where(e => e.ElapsedMs > 0).ToList();
            if (entries.Count == 0) return 0.0;
            return Math.Round(entries.Average(e => e.ElapsedMs), 0);
        }

        private static bool IsHelp(string action)
        {
            return action.Contains("求助") || action.Contains("气泡") || action.Contains("hint")
                || action.Contains("L1") || action.Contains("L2") || action.Contains("L3");
        }

        private static bool IsFix(string action)
        {
            return action.Contains("修复") || action.Contains("示范") || action.Contains("fix");
        }

        /// <summary>生成学情画像文本报告。</summary>
        public string BuildReport()
        {
            var sb = new StringBuilder();
            var entries = LoadEntries();
            sb.AppendLine("=== 学情画像报告 ===");
            sb.AppendLine("诊断记录总数：" + entries.Count);
            sb.AppendLine("提示采纳率：" + GetAdoptionRate() + "%");
            sb.AppendLine("平均修复耗时：" + GetAverageElapsedMs() + " 毫秒");
            sb.AppendLine("--- 错误类型分布 ---");
            foreach (var kv in CountByErrorType())
                sb.AppendLine(string.Format("  {0}：{1} 次", kv.Key, kv.Value));
            sb.AppendLine("--- 提示层级分布 ---");
            foreach (var kv in CountByHintLevel())
                sb.AppendLine(string.Format("  {0}：{1} 次", kv.Key, kv.Value));
            return sb.ToString();
        }

    }
}
