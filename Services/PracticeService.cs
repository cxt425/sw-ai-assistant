using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 专项练习服务（V16 新增）——"诊断 → 练习"闭环的关键一环。
    ///
    /// 思路：光告诉学生"错在哪、怎么改"还不够，真正的掌握来自"再做一遍"。
    /// 本服务在扫描出某类错误后，自动生成一套针对性练习：
    ///   · 练习目标：这次要练会什么
    ///   · 准备步骤：怎么造一个同类错误场景（可复现）
    ///   · 练习任务：分步操作，学生自己动手
    ///   · 自测清单：逐条勾选，确认每个关键点都做到
    ///   · 验收标准：怎样算真正掌握
    ///
    /// 为 11 类错误各内置一套标准练习（离线可用、可复现）；
    /// 配置 AI 后可再生成"个性化变式练习"，避免学生背答案。
    /// </summary>
    public class PracticeService
    {
        private readonly AiService _ai;
        private readonly RuleEngine _rules;
        private readonly Dictionary<ErrorCategory, Practice> _library;

        public PracticeService(AiService ai, RuleEngine rules)
        {
            _ai = ai;
            _rules = rules;
            _library = BuildLibrary();
        }

        /// <summary>一套专项练习。</summary>
        public class Practice
        {
            public ErrorCategory Category { get; set; } = ErrorCategory.Unknown;
            public string RuleId { get; set; } = "";
            public string Title { get; set; } = "";
            public string Goal { get; set; } = "";
            public int Difficulty { get; set; } = 1;
            public List<string> Prep { get; set; } = new List<string>();       // 准备/复现步骤
            public List<string> Tasks { get; set; } = new List<string>();      // 练习任务
            public List<string> Checklist { get; set; } = new List<string>();  // 自测清单
            public string Acceptance { get; set; } = "";                       // 验收标准
            public string Tip { get; set; } = "";                              // 小贴士
        }

        /// <summary>根据当前错误文本推荐最匹配的专项练习。</summary>
        public Practice Recommend(string errorText)
        {
            var hit = _rules.BestMatch(errorText ?? "");
            ErrorCategory cat = hit != null ? hit.Category : ErrorCategory.Unknown;
            Practice p;
            if (!_library.TryGetValue(cat, out p!) || p == null)
                p = Fallback();
            // 把命中的规则编号带进去，方便追溯
            if (hit != null) p.RuleId = hit.RuleId;
            return p;
        }

        /// <summary>全部练习（用于练习中心浏览）。</summary>
        public List<Practice> All()
        {
            var list = new List<Practice>();
            foreach (var kv in _library) list.Add(kv.Value);
            return list;
        }

        /// <summary>
        /// AI 个性化变式练习：同样针对该错误，但换一个场景/参数，防止背答案。
        /// 未配置 Key 时返回 null，调用方回退到内置标准练习。
        /// </summary>
        public async Task<Practice?> GenerateVariantAsync(Practice basePractice)
        {
            if (!_ai.IsConfigured) return null;
            string system =
                "你是工程图学实训老师。针对给定的建模错误，设计一道「变式练习题」，" +
                "场景和参数要与原题不同但考察同一知识点，让学生换个情境再练一遍。" +
                "严格按如下 JSON 输出，不要多余文字：" +
                "{\"title\":\"\",\"goal\":\"\",\"prep\":[\"\"],\"tasks\":[\"\"],\"checklist\":[\"\"],\"acceptance\":\"\",\"tip\":\"\"}";
            string user =
                "错误类型：" + basePractice.Title + "\n" +
                "原题目标：" + basePractice.Goal + "\n" +
                "请设计一道考察同一知识点、但几何形状/尺寸/场景不同的变式练习。用中文。";
            try
            {
                string reply = await _ai.ChatAsync(system, user);
                if (string.IsNullOrWhiteSpace(reply)) return null;
                // 交给窗体解析，这里把原始 JSON 包在 tip 里返回（避免引入过多解析分支）
                var p = ParseVariant(reply, basePractice);
                return p;
            }
            catch { return null; }
        }

        private static Practice? ParseVariant(string reply, Practice fallback)
        {
            try
            {
                var obj = Newtonsoft.Json.Linq.JObject.Parse(
                    reply.Replace("```json", "").Replace("```", "").Trim());
                var p = new Practice
                {
                    Category = fallback.Category,
                    RuleId = fallback.RuleId,
                    Title = Str(obj, "title", fallback.Title + "（变式）"),
                    Goal = Str(obj, "goal", fallback.Goal),
                    Acceptance = Str(obj, "acceptance", fallback.Acceptance),
                    Tip = Str(obj, "tip", "由 AI 生成的变式练习，场景已更换。"),
                    Prep = Arr(obj, "prep", fallback.Prep),
                    Tasks = Arr(obj, "tasks", fallback.Tasks),
                    Checklist = Arr(obj, "checklist", fallback.Checklist)
                };
                return p;
            }
            catch { return null; }
        }

        private static string Str(Newtonsoft.Json.Linq.JObject o, string key, string def)
        {
            var v = o[key]; return v == null ? def : (v.ToString() ?? def);
        }

        private static List<string> Arr(Newtonsoft.Json.Linq.JObject o, string key, List<string> def)
        {
            var v = o[key] as Newtonsoft.Json.Linq.JArray;
            if (v == null || v.Count == 0) return def;
            var list = new List<string>();
            foreach (var item in v)
            {
                string s = item.ToString();
                if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
            }
            return list.Count > 0 ? list : def;
        }

        /// <summary>内置 11 类标准练习库。</summary>
        private static Dictionary<ErrorCategory, Practice> BuildLibrary()
        {
            var lib = new Dictionary<ErrorCategory, Practice>();

            lib[ErrorCategory.UnderDefined] = new Practice
            {
                Category = ErrorCategory.UnderDefined, Title = "练习一：把欠定义草图完全约束",
                Goal = "掌握用尺寸与几何关系把草图从欠定义变为完全定义。", Difficulty = 1,
                Prep = new List<string> { "新建零件，在前视基准面画一个任意矩形（不要加任何尺寸）。", "退出草图，观察矩形线还是蓝色=欠定义。" },
                Tasks = new List<string> { "重新编辑这个草图。", "先加几何关系：给上下两条线加「水平」，左右两条加「竖直」。", "用「智能尺寸」标出矩形的长和宽。", "把左下角顶点与原点加「重合」约束固定位置。", "观察所有线段由蓝变黑，退出草图。" },
                Checklist = new List<string> { "所有实体由蓝变黑", "状态栏显示 Fully Defined（完全定义）", "没有出现红色冲突约束", "退出草图后特征正常生成" },
                Acceptance = "草图状态栏显示「完全定义」，拖动任一实体都无法移动，拉伸特征成功。",
                Tip = "先加几何关系（水平/竖直/重合）再加尺寸，约束会更少、更稳。"
            };

            lib[ErrorCategory.OverDefined] = new Practice
            {
                Category = ErrorCategory.OverDefined, Title = "练习二：解开过定义约束",
                Goal = "学会识别并删除冗余约束，让过定义草图恢复可解。", Difficulty = 2,
                Prep = new List<string> { "画一个矩形并完全定义。", "再给它多加一条长度尺寸（与已有尺寸重复），制造过定义（约束变红/黄）。" },
                Tasks = new List<string> { "进入草图，找到红色/黄色的冲突约束。", "判断哪一条是多余的（重复锁定了同一自由度）。", "右键该约束→删除，或改为「参考尺寸」。", "观察约束颜色恢复正常，草图可解。" },
                Checklist = new List<string> { "红色冲突约束已消失", "草图恢复可解算", "矩形形状未被破坏", "能说清为什么那条约束多余" },
                Acceptance = "草图不再提示过定义，约束图标全部正常，特征可正常重建。",
                Tip = "一个自由度只能被约束一次；重复的尺寸改成「参考尺寸」既保留标注又不冲突。"
            };

            lib[ErrorCategory.SelfIntersect] = new Practice
            {
                Category = ErrorCategory.SelfIntersect, Title = "练习三：修复自相交轮廓",
                Goal = "掌握用剪裁/整理让轮廓不再自交，形成合法闭合环。", Difficulty = 2,
                Prep = new List<string> { "在草图里画一个「8」字形（两条线在中间交叉）。", "尝试退出草图做拉伸，观察因自相交而失败。" },
                Tasks = new List<string> { "进入草图，放大看交叉点。", "用「剪裁」删掉交叉处多余的线段。", "调整剩余线条端点，让它们首尾相接。", "确认轮廓变成一个干净、不自交的环。" },
                Checklist = new List<string> { "轮廓没有交叉点", "形成一个单一的闭合环", "拉伸特征成功生成实体" },
                Acceptance = "草图轮廓无自交，拉伸成功生成实体，无重建报错。",
                Tip = "拉伸/旋转要求轮廓是「简单闭合环」——不能打结、不能交叉。"
            };

            lib[ErrorCategory.OpenContour] = new Practice
            {
                Category = ErrorCategory.OpenContour, Title = "练习四：闭合开口轮廓",
                Goal = "学会定位并连接草图缺口，让轮廓闭合。", Difficulty = 1,
                Prep = new List<string> { "画一个「C」形轮廓（留一个缺口不闭合）。", "退出草图做拉伸，观察因轮廓不封闭而失败。" },
                Tasks = new List<string> { "进入草图，放大缺口处。", "用「线条」把断开的两个端点连起来。", "给连接处加「重合」约束确保真正接上。", "确认形成一个闭合环后退出草图。" },
                Checklist = new List<string> { "所有端点首尾相接", "无多余伸出的线段", "拉伸成功生成实体" },
                Acceptance = "草图形成完整闭合环，拉伸成功，无「轮廓未闭合」报错。",
                Tip = "端点看着贴上还不够，加「重合」约束才能在数值上真正闭合。"
            };

            lib[ErrorCategory.DanglingReference] = new Practice
            {
                Category = ErrorCategory.DanglingReference, Title = "练习五：重建悬空参考",
                Goal = "理解参数化参考关系，学会修复丢失参考的尺寸/特征。", Difficulty = 3,
                Prep = new List<string> { "做一个带圆角的零件，圆角尺寸参考某条边。", "删除那条被参考的边，观察圆角/尺寸出现问号（悬空）。" },
                Tasks = new List<string> { "找到带问号的尺寸或特征。", "确认它原本参考的几何是否已被删除。", "右键→「编辑参考」，重新点选现在存在的一条边/面。", "或删除该尺寸重新标注，再重建。" },
                Checklist = new List<string> { "问号标记消失", "尺寸/特征重新关联到有效几何", "重建成功" },
                Acceptance = "所有问号消失，特征正常重建，修改上游几何时下游能正确跟随。",
                Tip = "参数化模型的尺寸依赖上游几何——删改上游前先想清楚下游谁在引用它。"
            };

            lib[ErrorCategory.RebuildFailed] = new Practice
            {
                Category = ErrorCategory.RebuildFailed, Title = "练习六：从第一个红叉排查重建失败",
                Goal = "掌握「从上到下、先修第一个」的重建错误排查法。", Difficulty = 3,
                Prep = new List<string> { "建一个多特征零件（拉伸→圆角→孔）。", "把圆角半径改到超过实体允许值，制造重建失败。" },
                Tasks = new List<string> { "打开特征树，找到最上面的第一个红叉。", "右键该特征→「编辑特征」，检查参数。", "把圆角半径改到合法范围，重建。", "若下游还有红叉，继续逐个排查。" },
                Checklist = new List<string> { "定位到第一个出错特征", "修正参数后该特征恢复正常", "所有下游红叉消除", "特征树全部通过" },
                Acceptance = "整个特征树无红叉，模型重建成功，几何符合预期。",
                Tip = "重建错误像多米诺骨牌——只修第一个根源错误，下游往往自动恢复。"
            };

            lib[ErrorCategory.ZeroThickness] = new Practice
            {
                Category = ErrorCategory.ZeroThickness, Title = "练习七：消除零厚度几何",
                Goal = "理解实体必须有真实体积，避免面贴面/线贴线。", Difficulty = 4,
                Prep = new List<string> { "建一个凸台，其草图边恰好与已有实体表面完全重合。", "做布尔加/减，观察零厚度报错。" },
                Tasks = new List<string> { "定位零厚度报错的特征。", "检查是否有面与面完全贴合。", "给特征加一个明确厚度，或把重合面错开一小段距离。", "重新计算，确认生成实体。" },
                Checklist = new List<string> { "识别出重合的面/线", "引入了明确的厚度或间距", "实体成功生成" },
                Acceptance = "零厚度报错消失，特征生成具有真实体积的实体。",
                Tip = "CAD 实体运算要求非零体积；面贴面会让内核无法判断实体内外。"
            };

            lib[ErrorCategory.FeatureOrder] = new Practice
            {
                Category = ErrorCategory.FeatureOrder, Title = "练习八：调整特征顺序",
                Goal = "理解特征的父子依赖，学会把特征建在正确的顺序上。", Difficulty = 3,
                Prep = new List<string> { "尝试在一个尚未生成的边上做圆角（先做圆角后拉伸）。", "观察因找不到父几何而失败。" },
                Tasks = new List<string> { "查看圆角特征的父子关系。", "确认它引用的边来自哪个下游特征。", "用「拖动」调整特征顺序，把父特征放到前面。", "或删除圆角，在父特征生成后重建。" },
                Checklist = new List<string> { "理清了父子依赖", "父特征排在子特征之前", "特征重建成功" },
                Acceptance = "特征顺序合理，子特征能找到父几何，全部重建通过。",
                Tip = "特征是「先有父、后有子」的链条——被引用的几何必须先生成。"
            };

            lib[ErrorCategory.DuplicateGeometry] = new Practice
            {
                Category = ErrorCategory.DuplicateGeometry, Title = "练习九：清理重复几何",
                Goal = "学会发现并删除重复实体/重叠草图。", Difficulty = 2,
                Prep = new List<string> { "在同一位置画两个完全相同的矩形并都拉伸。", "观察重复几何导致的报错或异常。" },
                Tasks = new List<string> { "检查特征树是否有重复的拉伸特征。", "确认哪一个是多余的。", "删除重复特征，保留一个。", "重建确认。" },
                Checklist = new List<string> { "找到重复的特征/几何", "删除多余项", "模型恢复正常" },
                Acceptance = "无重复实体，特征树干净，重建成功。",
                Tip = "建模时随手检查特征树，重复几何往往来自误操作或多次重复执行。"
            };

            lib[ErrorCategory.CannotSolve] = new Practice
            {
                Category = ErrorCategory.CannotSolve, Title = "练习十：让约束可解算",
                Goal = "学会诊断约束冲突、让草图求解器成功解算。", Difficulty = 3,
                Prep = new List<string> { "画草图时加互相矛盾的约束（如让两条平行线同时要求相交）。", "观察求解失败提示。" },
                Tasks = new List<string> { "进入草图，找出相互矛盾的约束。", "用「拖动」测试哪个约束让几何无法移动。", "删除冲突约束中的一个。", "逐步重新添加，边加边看是否可解。" },
                Checklist = new List<string> { "找出矛盾约束", "草图恢复可解算", "能解释冲突原因" },
                Acceptance = "求解器成功解算，草图形状符合设计意图。",
                Tip = "约束要「刚好够、不打架」——每加一条就重建一次，最容易定位问题。"
            };

            lib[ErrorCategory.FilletFailure] = new Practice
            {
                Category = ErrorCategory.FilletFailure, Title = "练习十一：让圆角成功生成",
                Goal = "掌握圆角/倒角失败的原因分析与参数调整。", Difficulty = 2,
                Prep = new List<string> { "建一个薄壁件，尝试用大于壁厚的半径做圆角。", "观察圆角生成失败。" },
                Tasks = new List<string> { "查看圆角失败的特征。", "比较圆角半径与该处可用边长/壁厚。", "把半径改到小于最小限制，或先加大基体尺寸。", "重建确认圆角成功。" },
                Checklist = new List<string> { "找出半径超限的原因", "调整半径或基体尺寸", "圆角成功生成" },
                Acceptance = "圆角/倒角成功生成，几何过渡平滑，无重建报错。",
                Tip = "圆角半径不能超过相邻几何能提供的空间——薄壁处尤其要小心。"
            };

            return lib;
        }

        private static Practice Fallback()
        {
            return new Practice
            {
                Category = ErrorCategory.Unknown, Title = "通用练习：规范建模流程复盘",
                Goal = "当错误未归类时，按标准流程复盘一遍建模过程。", Difficulty = 1,
                Prep = new List<string> { "打开一个你最近出错的模型。" },
                Tasks = new List<string> { "从特征树第一个特征开始，逐个检查是否完全定义。", "每检查一个特征就重建一次，定位第一个出错点。", "修正后重建，确认下游恢复正常。" },
                Checklist = new List<string> { "每个草图都完全定义", "特征树无红叉", "模型重建成功" },
                Acceptance = "模型无报错，所有草图完全定义，特征树干净。",
                Tip = "养成「画一点、约束一点、重建一次」的习惯，能避免绝大多数问题。"
            };
        }
    }
}
