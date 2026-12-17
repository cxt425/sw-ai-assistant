using System;
using System.Threading.Tasks;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// AI 提示融合服务（V13 新增）——本项目的核心创新点之一。
    /// 策略：
    ///   1. 先用规则库确定错误类型与三级话术（永远可用、离线可用、大白话）；
    ///   2. 若 AI 已配置且可用，让 AI 基于规则生成更自然的启发式提示；
    ///   3. 【V24 质量闸门】AI 返回若是空话/术语/过短，自动丢弃并回退到本地大白话，
    ///      避免"想想看当前由什么约束造成的"这种学生看不懂的提示；
    ///   4. AI 失败时也无缝回退，用户永远拿得到提示。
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
        /// 获取指定层级的提示：优先 AI，但经质量闸门校验，不合格回退本地大白话。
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
                try
                {
                    string prompt = _ruleEngine.BuildAiPrompt(errorText, level);
                    string reply = await _aiService.GetHintAsync(prompt);
                    string aiHint = AiService.ParseHint(reply);
                    // 质量闸门：只有"够具体、够长、非空话无术语"的 AI 结果才采用
                    if (IsGoodHint(aiHint))
                    {
                        result.Text = aiHint!;
                        result.Source = "AI增强";
                    }
                }
                catch { /* 任何异常都安心用本地提示 */ }
            }
            return result;
        }

        /// <summary>
        /// 质量闸门：拦住"想想看当前由什么约束造成的"这类让学生看不懂的提示。
        /// 条件：非空、至少 12 字、不含典型空话、不堆砌专业术语。
        /// </summary>
        private static bool IsGoodHint(string? hint)
        {
            if (string.IsNullOrWhiteSpace(hint)) return false;
            string h = hint!.Trim();
            if (h.Length < 12) return false;                       // 太短，多半是空话
            if (h.Contains("未配置") || h.Contains("暂不可用")) return false;
            string[] emptyPhrases = { "想想原因", "检查一下", "仔细检查", "自行排查", "具体情况具体分析", "根据实际情况" };
            foreach (var p in emptyPhrases) if (h.Contains(p)) return false;
            // 术语堆砌检测：一句话里出现 2 个以上硬核术语，判为学生看不懂
            string[] terms = { "自由度", "求解器", "布尔运算", "拓扑", "冗余约束", "过约束", "欠约束", "约束方程" };
            int termCount = 0;
            foreach (var t in terms) if (h.Contains(t)) termCount++;
            if (termCount >= 2) return false;
            return true;
        }

        private static string DefaultHint(int level)
        {
            switch (level)
            {
                case 1: return "先看看图上哪里标红了、变蓝了，或者带了个问号？那多半就是问题所在。";
                case 2: return "从三处找：尺寸标全没、轮廓闭上没、尺寸有没有标重复。";
                default: return "双击进草图，把蓝色线标上尺寸、加上水平/竖直，退出来再看红叉消没消。";
            }
        }
    }
}
