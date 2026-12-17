using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// AI 苏格拉底教练（V15 新增）——本项目核心教学理念的终极形态。
    ///
    /// 普通"三级提示"是系统单方面给提示；本教练则把学生变成主动方：
    ///   学生说出自己的判断/思路 → 教练用连续追问逼其自己发现问题、自己找到做法，
    ///   全程只问不答，直到学生说"懂了/我试试"或走完追问阶梯。
    ///
    /// 这正是"支架式教学·先提问→给方向→给操作、绝不替学生做"的最高体现，
    /// 也是区别于普通 AI 问答/报错弹窗的原创创意点。
    ///
    /// 双引擎保证任何环境都能演示：
    ///   · 在线：调用大模型，system prompt 强制"只追问、不给答案"；
    ///   · 离线：按错误类别 + 层级的追问阶梯生成结构化追问，断网照常走完对话。
    /// </summary>
    public class SocraticCoachService
    {
        private readonly AiService _ai;
        private readonly RuleEngine _rules;
        private readonly List<Turn> _history = new List<Turn>();

        private string _errorText = "";
        private string _ruleName = "";
        private ErrorCategory _category = ErrorCategory.Unknown;
        private int _level = 1;
        private int _round = 0;
        private const int MaxRounds = 6;

        public SocraticCoachService(AiService ai, RuleEngine rules)
        {
            _ai = ai;
            _rules = rules;
        }

        /// <summary>一轮对话。</summary>
        public class Turn
        {
            public string Speaker { get; set; } = "教练";
            public string Text { get; set; } = "";
            public string Source { get; set; } = "";
            public int Round { get; set; }
        }

        /// <summary>教练的一次回应。</summary>
        public class CoachReply
        {
            public string Text { get; set; } = "";
            public string Source { get; set; } = "";
            public int Round { get; set; }
            public int Progress { get; set; }        // 完成度百分比
            public bool IsComplete { get; set; }     // 对话是否结束
        }

        public IReadOnlyList<Turn> History { get { return _history; } }
        public string RuleName { get { return _ruleName; } }
        public ErrorCategory Category { get { return _category; } }
        public int Level { get { return _level; } }

        /// <summary>开始一轮教练对话：锁定错误上下文与提示层级，抛出第一个问题。</summary>
        public CoachReply Start(string errorText, int level)
        {
            _errorText = errorText ?? "";
            _level = level < 1 || level > 3 ? 1 : level;
            var hit = _rules.BestMatch(_errorText);
            _ruleName = hit != null ? hit.DisplayName : "未归类的建模问题";
            _category = hit != null ? hit.Category : ErrorCategory.Unknown;
            _round = 0;
            _history.Clear();

            string opening = OpeningQuestion();
            _history.Add(new Turn { Speaker = "教练", Text = opening, Source = SourceTag(), Round = 0 });
            return new CoachReply
            {
                Text = opening, Source = SourceTag(), Round = 0,
                Progress = 15, IsComplete = false
            };
        }

        /// <summary>学生回答后，教练继续追问（或在其顿悟时收尾）。</summary>
        public async Task<CoachReply> ReplyAsync(string studentAnswer)
        {
            _round++;
            string answer = (studentAnswer ?? "").Trim();
            _history.Add(new Turn { Speaker = "我", Text = answer, Source = "", Round = _round });

            // 学生表示已理解 / 想自己动手 —— 收尾鼓励，不再追问
            if (IsClosure(answer))
            {
                string done = "很好，思路已经清楚了。现在就按你刚才说的方法自己动手做一遍——" +
                              "做完再看结果，这比任何提示都记得牢。需要时可以按 L1/L2/L3 再看提示。";
                _history.Add(new Turn { Speaker = "教练", Text = done, Source = SourceTag(), Round = _round });
                return new CoachReply { Text = done, Source = SourceTag(), Round = _round,
                    Progress = 100, IsComplete = true };
            }

            // 走完追问阶梯 —— 温和收束，引导去看对应层级提示
            if (_round >= MaxRounds)
            {
                string wrap = "你已经把问题想得很深入了。到这里先停一下，" +
                              "按 " + LevelName(_level) + " 的提示对照验证一下你的判断，" +
                              "然后自己动手改——卡住了随时回来接着问。";
                _history.Add(new Turn { Speaker = "教练", Text = wrap, Source = SourceTag(), Round = _round });
                return new CoachReply { Text = wrap, Source = SourceTag(), Round = _round,
                    Progress = 100, IsComplete = true };
            }

            string text;
            if (_ai.IsConfigured)
            {
                try
                {
                    text = await AskAiAsync(answer);
                }
                catch { text = OfflineQuestion(); }
            }
            else
            {
                text = OfflineQuestion();
            }

            _history.Add(new Turn { Speaker = "教练", Text = text, Source = SourceTag(), Round = _round });
            int progress = Math.Min(95, 15 + _round * (80 / MaxRounds));
            return new CoachReply { Text = text, Source = SourceTag(), Round = _round,
                Progress = progress, IsComplete = false };
        }

        /// <summary>在线：用严格 system prompt 让 AI 只追问、不给答案。</summary>
        private async Task<string> AskAiAsync(string studentAnswer)
        {
            string system =
                "你是一位坚持苏格拉底式教学的工程图学老师，正在辅导学生修复 SolidWorks 建模错误。" +
                "铁律：绝不直接给出答案或完整操作步骤；每一轮只用一个问题回应，" +
                "通过提问引导学生自己观察、自己判断、自己说出解决办法。" +
                "先肯定学生回答中合理的部分（一句话），再提出下一个递进的问题。" +
                "语气耐心、简短（不超过 80 字），全程中文，不要分点、不要列表。";

            string recent = RecentDialogue();
            string user =
                "【当前问题】" + _ruleName + "（" + _errorText + "）\n" +
                "【辅导层级】" + LevelName(_level) + "（1=引导观察，2=给方向，3=给操作步骤）\n" +
                "【追问进度】第 " + _round + " / " + MaxRounds + " 轮\n" +
                "【刚才对话】\n" + recent + "\n" +
                "【学生最新回答】" + studentAnswer + "\n\n" +
                "请用一句肯定 + 一个递进的问题回应，记住：不要给答案。";

            string reply = await _ai.ChatAsync(system, user);
            if (string.IsNullOrWhiteSpace(reply)) return OfflineQuestion();
            // 去掉 AI 偶尔加的引号/列表符号，保持口语化
            return reply.Trim().TrimStart('-', '•', '*').Trim();
        }

        /// <summary>离线：错误类别 × 层级 × 轮次的追问阶梯。</summary>
        private string OfflineQuestion()
        {
            // 按类别取专属追问链，不足则回退通用链
            string[] chain = QuestionChain();
            int idx = Math.Min(_round - 1, chain.Length - 1);
            if (idx < 0) idx = 0;
            return chain[idx];
        }

        /// <summary>按层级构建本轮追问链：每级都从"观察→判断→自解"递进。</summary>
        private string[] QuestionChain()
        {
            string subject = _ruleName;
            if (_level <= 1)
            {
                return new string[]
                {
                    "先别急着改。你观察到模型上哪里不对劲？用你自己的话描述一下。",
                    "很好。那这个现象出现在草图阶段还是特征阶段？是颜色提示还是报错信息？",
                    "回想一下这类" + subject + "通常在什么情况下出现，你现在的操作有符合吗？",
                    "如果把出错的那一步单独拿出来看，你觉得自己当时漏掉了什么？",
                    "你现在的判断是什么？先说出来，哪怕不确定也没关系。",
                    "再确认一次你的思路，然后自己动手试——教练在旁边看着。"
                };
            }
            else if (_level == 2)
            {
                return new string[]
                {
                    "方向已经给你了：这类" + subject + "一般从约束和几何关系入手。你打算先查哪一个？",
                    "为什么选这个方向？它和" + subject + "的直接关联是什么？",
                    "如果这条路走不通，你还能想到第二种排查方向吗？",
                    "把你排除掉的那种可能也讲讲理由——排除法也是本事。",
                    "现在聚焦你选的方向，具体该看哪个尺寸或约束？",
                    "方向对了，按你的判断自己动手，做完回来验证。"
                };
            }
            else
            {
                return new string[]
                {
                    "这一级我们谈操作。要修好" + subject + "，你觉得第一步该点哪里？",
                    "点进去之后，你会先改尺寸、改约束，还是改几何？为什么？",
                    "改完这一步，用什么办法能验证它真的好了？",
                    "如果系统还是报错，你下一步会怎么调整？",
                    "把你要做的完整步骤按顺序说一遍，就像教同学一样。",
                    "步骤清楚了，现在自己操作一遍——这就是你真正学会的证据。"
                };
            }
        }

        /// <summary>开场问题：按层级给出不同起点的第一问。</summary>
        private string OpeningQuestion()
        {
            if (_ai.IsConfigured)
                return "我们来一起看看这个「" + _ruleName + "」。" +
                       "先说说你的思路：你觉得问题出在哪？我会一路追问，直到你自己想明白。";

            switch (_level)
            {
                case 1: return "我们来一起看看这个「" + _ruleName + "」。先别急着改——" +
                               "你观察到模型上哪里不太对？用你自己的话描述一下。";
                case 2: return "这个「" + _ruleName + "」我们只谈方向。" +
                               "你打算从哪个方向入手排查？先说说你的判断。";
                default: return "这个「" + _ruleName + "」我们谈具体操作。" +
                                "如果要动手修，你觉得第一步该做什么？";
            }
        }

        private string RecentDialogue()
        {
            var sb = new StringBuilder();
            int from = Math.Max(0, _history.Count - 4);
            for (int i = from; i < _history.Count; i++)
                sb.AppendLine(_history[i].Speaker + "：" + _history[i].Text);
            if (sb.Length == 0) sb.Append("（刚开始）");
            return sb.ToString();
        }

        private static bool IsClosure(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer)) return false;
            string a = answer.ToLowerInvariant();
            string[] keys = { "懂了", "明白", "知道了", "会了", "我试试", "我去改", "谢谢", "清楚了", "懂啦", "ok", "好的" };
            foreach (string k in keys) if (a.Contains(k)) return true;
            return false;
        }

        private string SourceTag()
        {
            return _ai.IsConfigured ? "AI 苏格拉底追问" : "本地追问阶梯";
        }

        private static string LevelName(int level)
        {
            switch (level)
            {
                case 1: return "L1 屏幕指路";
                case 2: return "L2 方向提示";
                default: return "L3 操作提示";
            }
        }
    }
}
