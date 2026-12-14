using System.Threading.Tasks;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// AI 提示融合服务（V13 新增）——本项目的核心创新点之一。
    /// 策略："本地规则兜底 + AI 增强"：
    ///   1. 先用规则库确定错误类型与三级话术（永远可用、离线可用）；
    ///   2. 若 AI 已配置且可用，再让 AI 基于规则生成更自然的启发式提示；
    ///   3. AI 失败时无缝回退到本地规则，用户永远拿得到提示。
    /// 这样既保证"有据可依"，又体现"大模型智能"，评委现场演示不依赖网络。
    /// </summary>
    public class AiHintService
    {
        private readonly RuleEngine _ruleEngine;
        private readonly AiService _aiService;

        public AiHintService(RuleEngine ruleEngine, AiService aiService)
        {
            _ruleEngine = ruleEngine;
            _aiService = aiService;
        }

        /// <summary>提示结果：文本 + 来源标记（本地/AI）。</summary>
        public class HintResult
        {
            public string Text { get; set; } = "";
            public string Source { get; set; } = "本地规则";
            public string RuleId { get; set; } = "";
            public ErrorCategory Category { get; set; } = ErrorCategory.Unknown;
        }

        /// <summary>
        /// 获取指定层级的提示：优先 AI，失败自动回退本地规则。
        /// </summary>
        public async Task<HintResult> GetHintAsync(string errorText, int level)
        {
            var rule = _ruleEngine.BestMatch(errorText);
            string localHint = rule != null ? rule.GetHint(level) : DefaultHint(level);

            var result = new HintResult
            {
                Text = localHint,
                Source = "本地规则",
                RuleId = rule?.RuleId ?? "",
                Category = rule?.Category ?? ErrorCategory.Unknown
            };

            if (_aiService.IsConfigured)
            {
                string prompt = _ruleEngine.BuildAiPrompt(errorText, level);
                string reply = await _aiService.GetHintAsync(prompt);
                string aiHint = AiService.ParseHint(reply);
                // AI 返回了不同于兜底错误的内容，才采用
                if (!string.IsNullOrWhiteSpace(aiHint)
                    && !aiHint.Contains("未配置")
                    && !aiHint.Contains("暂不可用"))
                {
                    result.Text = aiHint;
                    result.Source = "AI增强";
                }
            }
            return result;
        }

        private static string DefaultHint(int level)
        {
            switch (level)
            {
                case 1: return "这个特征哪里不太对？先观察一下颜色标记。";
                case 2: return "从约束和几何关系两个方向排查一下。";
                default: return "检查尺寸标注是否完整，约束是否冲突，再重建模型。";
            }
        }
    }
}
