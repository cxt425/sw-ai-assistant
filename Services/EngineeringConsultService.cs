using System.Collections.Generic;
using System.Threading.Tasks;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 工程咨询助手（V14 新增）——借鉴"把大模型对话塞进 CAD 工作流"的思路。
    ///
    /// 核心价值不在"能聊天"，而在"少切窗口 + 让 AI 听得懂设计上下文"：
    /// 画图时想查公差、选轴承、估受力，不用切浏览器，直接在本工具里问，
    /// 系统自动把当前零件名、材料、选区等上下文拼进提问，回答更贴合当前场景。
    ///
    /// 三类预设任务流（可参数化模板，复用同一条管道）：
    ///   1. 公差配合咨询  2. 标准件选型推荐  3. 加工方式咨询
    /// 并加入"不确定性声明"：涉及不确定的标准/参数，要求 AI 明确标注并建议查手册，
    /// 避免一本正经地胡说八道——这是工程场景严谨性的关键。
    /// </summary>
    public class EngineeringConsultService
    {
        private readonly AiService _ai;
        private readonly ModelContextService _ctx;

        public EngineeringConsultService(AiService ai, ModelContextService ctx)
        {
            _ai = ai;
            _ctx = ctx;
        }

        /// <summary>预设咨询任务模板。</summary>
        public class ConsultTask
        {
            public string Key { get; set; } = "";
            public string Name { get; set; } = "";
            public string Placeholder { get; set; } = "";
        }

        /// <summary>三类任务 + 一个自由提问。</summary>
        public static List<ConsultTask> GetTasks()
        {
            return new List<ConsultTask>
            {
                new ConsultTask { Key = "fit", Name = "公差配合咨询",
                    Placeholder = "例：这个轴与孔的配合该选 H7/g6 还是 H7/h6？" },
                new ConsultTask { Key = "standard", Name = "标准件选型",
                    Placeholder = "例：直径 12mm 的孔，推荐合适的圆柱销型号与公差" },
                new ConsultTask { Key = "machining", Name = "加工方式咨询",
                    Placeholder = "例：6061 铝合金薄壁件适合 CNC 加工吗？注意什么？" },
                new ConsultTask { Key = "free", Name = "自由提问",
                    Placeholder = "结合当前模型，问一个工程问题…" }
            };
        }

        /// <summary>咨询结果：回答 + 用到的上下文 + 来源标记。</summary>
        public class ConsultResult
        {
            public string Answer { get; set; } = "";
            public string Context { get; set; } = "";
            public string Source { get; set; } = "AI 工程咨询";
        }

        /// <summary>系统提示词：工程专家角色 + 不确定性声明（核心严谨性设计）。</summary>
        private const string SystemPrompt =
            "你是一位经验丰富的机械设计工程师，正在 CAD 建模环境中协助用户。" +
            "回答要简洁、具体、可操作，尽量给出参考标准号或经验取值范围。" +
            "重要：如果问题涉及不确定的国家标准、历史图纸或特定企业规范，" +
            "请明确说明不确定性，并建议用户查阅相关标准手册，" +
            "绝不要把不确定的参数当成确定结论。回答使用中文，分点表述。";

        /// <summary>执行咨询：采集上下文 → 组织 Prompt → 调 AI → 返回结果。</summary>
        public async Task<ConsultResult> ConsultAsync(string taskKey, string question)
        {
            string context = _ctx.Collect();
            string taskName = TaskName(taskKey);
            string userMessage =
                context + "\n\n" +
                "【咨询类型】" + taskName + "\n" +
                "【用户问题】" + question + "\n\n" +
                "请结合上面的模型上下文回答；如果上下文显示没有打开文档，就按通用工程问题回答。";

            string answer = await _ai.ChatAsync(SystemPrompt, userMessage);
            return new ConsultResult { Answer = answer, Context = context, Source = "AI 工程咨询" };
        }

        private static string TaskName(string key)
        {
            switch (key)
            {
                case "fit": return "公差配合咨询";
                case "standard": return "标准件选型推荐";
                case "machining": return "加工方式咨询";
                default: return "自由提问";
            }
        }
    }
}
