using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SWAIAssistant.Models;

namespace SWAIAssistant.Models
{
    /// <summary>
    /// 诊断会话：记录一次完整辅导过程（扫描 → 选特征 → 求助 → 修复 → 撤销），
    /// 用于过程回放、学情分析与佐证材料中的"过程数据"证据。
    /// </summary>
    public class DiagnosisSession
    {
        public string SessionId { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime StartTime { get; set; } = DateTime.Now;
        public DateTime? EndTime { get; set; } = null;
        public string ModelName { get; set; } = "";

        private readonly List<SessionStep> _steps = new List<SessionStep>();

        public IReadOnlyList<SessionStep> Steps { get { return _steps.AsReadOnly(); } }

        /// <summary>添加一个过程步骤。</summary>
        public void AddStep(string action, string featureName, string detail, int hintLevel = 0)
        {
            _steps.Add(new SessionStep
            {
                Index = _steps.Count + 1,
                Timestamp = DateTime.Now,
                Action = action,
                FeatureName = featureName,
                Detail = detail,
                HintLevel = hintLevel
            });
        }

        /// <summary>结束会话，记录结束时间。</summary>
        public void End()
        {
            EndTime = DateTime.Now;
        }

        /// <summary>会话总时长（毫秒）。</summary>
        public long GetDurationMs()
        {
            DateTime end = EndTime ?? DateTime.Now;
            return (long)(end - StartTime).TotalMilliseconds;
        }

        /// <summary>统计会话中的求助次数。</summary>
        public int CountHelps()
        {
            return _steps.Count(s => s.Action.Contains("求助") || s.Action.Contains("气泡") || s.Action.Contains("hint")
                || s.Action.Contains("L1") || s.Action.Contains("L2") || s.Action.Contains("L3"));
        }

        /// <summary>统计会话中的修复次数。</summary>
        public int CountFixes()
        {
            return _steps.Count(s => s.Action.Contains("修复") || s.Action.Contains("示范") || s.Action.Contains("fix"));
        }

        /// <summary>序列化为 JSON，供日志记录与报告导出。</summary>
        public string ToJson()
        {
            var payload = new
            {
                sessionId = SessionId,
                startTime = StartTime,
                endTime = EndTime,
                modelName = ModelName,
                durationMs = GetDurationMs(),
                helps = CountHelps(),
                fixes = CountFixes(),
                steps = _steps
            };
            return JsonConvert.SerializeObject(payload, Formatting.Indented);
        }

        /// <summary>单步过程记录。</summary>
        public class SessionStep
        {
            public int Index { get; set; }
            public DateTime Timestamp { get; set; }
            public string Action { get; set; } = "";
            public string FeatureName { get; set; } = "";
            public string Detail { get; set; } = "";
            public int HintLevel { get; set; } = 0;

            public override string ToString()
            {
                return string.Format("{0}. [{1:HH:mm:ss}] {2} - {3}", Index, Timestamp, Action, FeatureName);
            }
        }
    }
}
