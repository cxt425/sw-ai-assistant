using System;
using System.Collections.Generic;
using System.Linq;
using SWAIAssistant.Models;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 诊断规则引擎：内置 SolidWorks 常见错误的结构化规则库，
    /// 负责"报错文本 → 命中规则 → 分层话术"的映射，是大模型提示词的规则底座。
    /// 即使不联网、不配 Key，本引擎也能独立给出本地规则提示（离线可用）。
    /// 【V24】三级话术全部改为大一新生能懂的大白话+具体动作，去掉术语堆砌。
    /// </summary>
    public class RuleEngine
    {
        private readonly List<ErrorRule> _rules = new List<ErrorRule>();

        public RuleEngine()
        {
            BuildRuleLibrary();
        }

        /// <summary>规则库只读视图</summary>
        public IReadOnlyList<ErrorRule> Rules { get { return _rules.AsReadOnly(); } }

        /// <summary>
        /// 构建规则库：每条规则绑定"关键词 + 诊断信号 + L1/L2/L3 三级话术 + 修复步骤"。
        /// 话术遵循支架式教学：先提问、再给方向、最后才给操作；且全部用大白话。
        /// </summary>
        private void BuildRuleLibrary()
        {
            _rules.Add(new ErrorRule
            {
                RuleId = "R-UNDER-01", Category = ErrorCategory.UnderDefined, DisplayName = "草图没定死（欠定义）",
                Keywords = new List<string> { "under defined", "underdefined", "欠定义", "未完全定义", "自由度" },
                DiagnosticSignals = new List<string> { "GetConstrainedStatus() == 2 或部分实体无约束", "草图中存在可拖动的蓝色线", "状态栏显示 Under defined" },
                HintL1 = "看看图里是不是还有蓝色的线？蓝色就是还没定死、能被你拖动的地方。",
                HintL2 = "蓝色的线还能被拖动。想想：这条边到底多长、那个角到底多大，是不是还没标出来？",
                HintL3 = "双击进草图 → 点【智能尺寸】标出长度/角度 → 选竖线加【竖直】、横线加【水平】 → 直到蓝线全变黑再退出。",
                FixSteps = new List<string> { "双击进入草图", "观察蓝色未定义线", "用智能尺寸标出长度和角度", "给线加水平/竖直等关系", "确认全部变黑后退出" },
                CommonCause = "只画了形状，没标尺寸、没加固定关系，所以线还是活的。", Difficulty = 1
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-OVER-01", Category = ErrorCategory.OverDefined, DisplayName = "尺寸标重复了（过定义）",
                Keywords = new List<string> { "over defined", "overdefined", "过定义", "冗余约束", "冲突" },
                DiagnosticSignals = new List<string> { "GetConstrainedStatus() == 4 或更高", "状态栏显示 Over defined", "约束图标变红/黄" },
                HintL1 = "图里有没有变成红色的尺寸？红色就是标重复了、互相打架。",
                HintL2 = "同一个地方被标了两次，SolidWorks 不知道该听谁的。删掉一个多余的就好。",
                HintL3 = "右键那个红色尺寸 → 选【删除】；想留着做参考就右键 →【设为参考尺寸】。红色消失就对了。",
                FixSteps = new List<string> { "双击进入草图", "找到红色/黄色冲突尺寸", "判断哪个标重复了", "删除或改为参考尺寸", "确认红色消失" },
                CommonCause = "同一个位置既标了尺寸又加了关系，重复了。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-SELFINT-01", Category = ErrorCategory.SelfIntersect, DisplayName = "线条自己交叉了（自相交）",
                Keywords = new List<string> { "self intersect", "self-intersect", "自相交", "相交", "交叉", "loop" },
                DiagnosticSignals = new List<string> { "GetWhatsWrong 返回自相交错误码", "草图轮廓高亮红色交叉点" },
                HintL1 = "看看轮廓，是不是有两条线自己交叉了，像个'X'？",
                HintL2 = "拉伸要求轮廓是一圈闭合、互不打架的线。交叉的地方得剪掉。",
                HintL3 = "进草图 → 点【剪裁】工具 → 把交叉多出来的那段线剪掉，让它变成一个干净的封闭图形。",
                FixSteps = new List<string> { "双击进入草图", "找到交叉点", "用剪裁删掉多余线段", "确认轮廓不再交叉", "退出草图重建" },
                CommonCause = "画线时交叉或重复了，形成非法轮廓。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-OPEN-01", Category = ErrorCategory.OpenContour, DisplayName = "轮廓没闭合（有缺口）",
                Keywords = new List<string> { "open contour", "not closed", "不封闭", "未闭合", "开口", "open loop" },
                DiagnosticSignals = new List<string> { "特征重建报错：轮廓未闭合", "草图端点存在未连接缺口" },
                HintL1 = "放大看看，是不是有个小缺口，起点和终点没接上？",
                HintL2 = "要长出实体，轮廓必须首尾连起来，一点缝都不能有。",
                HintL3 = "进草图 → 放大缺口 → 用【直线】把断开的两个端点连上，或删掉多伸出去的线，直到轮廓闭合。",
                FixSteps = new List<string> { "双击进入草图", "放大检查缺口", "用直线连上断开处", "确认形成闭合环", "退出草图重建" },
                CommonCause = "线段端点没对齐，留了缺口。", Difficulty = 1
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-DANGLE-01", Category = ErrorCategory.DanglingReference, DisplayName = "尺寸找不到依靠了（悬空）",
                Keywords = new List<string> { "dangling", "悬空", "丢失参考", "参考失效", "orphan" },
                DiagnosticSignals = new List<string> { "尺寸/特征标注问号", "上游几何被删除导致参考丢失" },
                HintL1 = "有没有哪个尺寸带个问号'?'？问号就是它找不到依靠了。",
                HintL2 = "这个尺寸原来是量着某条边标的，那条边被你删了，它就更不到了。",
                HintL3 = "右键带问号的尺寸 →【编辑参考】→ 重新点一条还在的边或顶点；或者直接删掉这个尺寸重新标。",
                FixSteps = new List<string> { "找到问号标记", "确认被参考的边是否删掉了", "右键编辑尺寸重新选边", "或删除后重新标", "重建确认" },
                CommonCause = "删掉了被尺寸参考的边或面。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-REBUILD-01", Category = ErrorCategory.RebuildFailed, DisplayName = "特征出错了（重建失败）",
                Keywords = new List<string> { "rebuild", "重建失败", "重建错误", "failed to rebuild", "error rebuilding" },
                DiagnosticSignals = new List<string> { "EditRebuild3() 返回失败", "特征树图标显示红色叉" },
                HintL1 = "左边特征树里，第一个打红叉的是哪一步？",
                HintL2 = "一般从第一个红叉开始坏，它后面的步骤全跟着断。先修第一个。",
                HintL3 = "右键最上面那个红叉 →【编辑特征】→ 检查数值是不是填错了（负数、0、太大）→ 确定后看红叉消没消。",
                FixSteps = new List<string> { "定位第一个红叉", "右键编辑该特征检查数值", "修正后重建", "逐个排查下游错误", "确认全部通过" },
                CommonCause = "数值填错，或上游改了导致下游找不到依据。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-ZERO-01", Category = ErrorCategory.ZeroThickness, DisplayName = "面贴太近做不出实体（零厚度）",
                Keywords = new List<string> { "zero thickness", "零厚度", "厚度为零", "thin", "面重合" },
                DiagnosticSignals = new List<string> { "布尔运算报错零厚度面", "两实体面完全重合" },
                HintL1 = "是不是有两个面贴得太近、几乎重合了？",
                HintL2 = "SolidWorks 做不出'纸片一样薄'的东西，两个面贴一起就长不出实体。",
                HintL3 = "给这个特征填一个明确的厚度值（比如 2mm），或者把重合的两个面错开一点点距离。",
                FixSteps = new List<string> { "定位报错特征", "检查是否有面重合", "增加厚度或错开距离", "重新计算", "确认生成实体" },
                CommonCause = "特征正好和已有的面重合，没留出厚度。", Difficulty = 4
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-ORDER-01", Category = ErrorCategory.FeatureOrder, DisplayName = "步骤顺序反了",
                Keywords = new List<string> { "feature order", "特征顺序", "顺序", "before", "after", "parent" },
                DiagnosticSignals = new List<string> { "子特征找不到父几何", "圆角/倒角施加在尚未生成的边上" },
                HintL1 = "这一步要用的那条边，在你做这一步之前，是不是还没画出来？",
                HintL2 = "得先有东西，才能对它倒角、打孔。顺序反了就找不到那条边。",
                HintL3 = "在特征树里，把'提供这条边的那个特征'拖到出错特征前面；或者先把缺的那一步补上。",
                FixSteps = new List<string> { "找到报错特征", "确认它要用哪条边、谁提供的", "拖动调整特征顺序", "重新计算", "验证" },
                CommonCause = "先做了后面的步骤，前一步还没生成。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-DUP-01", Category = ErrorCategory.DuplicateGeometry, DisplayName = "东西画重复了",
                Keywords = new List<string> { "duplicate", "重复", "重叠", "identical", "重合实体" },
                DiagnosticSignals = new List<string> { "存在完全相同的实体或草图", "阵列产生重叠副本" },
                HintL1 = "是不是同一个东西画了两遍，叠在一起了？",
                HintL2 = "两个一模一样的实体叠着，软件算不明白，也会让电脑变卡。",
                HintL3 = "删掉重复的那个。如果是阵列做出来的，检查方向和个数，别让它们重叠。",
                FixSteps = new List<string> { "定位重复几何", "判断是画重了还是阵列重叠", "删除重复项或调整阵列", "重新计算" },
                CommonCause = "重复绘制，或阵列间距没设好。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-SOLVE-01", Category = ErrorCategory.CannotSolve, DisplayName = "尺寸打架算不出来",
                Keywords = new List<string> { "cannot solve", "无法解算", "求解失败", "solver", "过约束" },
                DiagnosticSignals = new List<string> { "约束求解器报错", "拖动草图时卡死或跳动" },
                HintL1 = "是不是标了好几个尺寸，互相矛盾，软件算不出来？",
                HintL2 = "几个要求打架时，SolidWorks 找不到都满足的办法。通常是标多了。",
                HintL3 = "先【撤销】回退一步，把刚加的尺寸删掉重新标；也检查有没有填 0 或负数。",
                FixSteps = new List<string> { "先撤销回退", "逐个删掉可疑尺寸", "找到打架的那个", "删掉或改对", "重新计算" },
                CommonCause = "尺寸互相矛盾，或数值不合法。", Difficulty = 4
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-FILLET-01", Category = ErrorCategory.FilletFailure, DisplayName = "圆角/倒角做不出来",
                Keywords = new List<string> { "fillet", "chamfer", "圆角", "倒角", "圆角失败" },
                DiagnosticSignals = new List<string> { "Fillet/Chamfer 特征显示红叉", "所选边无法生成圆角半径" },
                HintL1 = "你选的那条边，够不够长做一个这么大的圆角？",
                HintL2 = "圆角太大、边太短，或者一次选了好几条挨着的边，就会做不出来。",
                HintL3 = "把圆角半径改小一点（比如从 100 改成 5）；还不行就一条边一条边单独加。",
                FixSteps = new List<string> { "定位失败的圆角", "把半径改小重试", "改成逐边添加", "必要时调整顺序", "重新生成" },
                CommonCause = "圆角半径太大，或选了会互相冲突的边。", Difficulty = 3
            });
        }

        /// <summary>根据报错文本匹配规则：返回所有命中的、已启用的规则，按难度升序。</summary>
        public List<ErrorRule> MatchRules(string errorText)
        {
            var result = new List<ErrorRule>();
            foreach (var rule in _rules)
                if (rule.Enabled && rule.Matches(errorText)) result.Add(rule);
            return result.OrderBy(r => r.Difficulty).ToList();
        }

        /// <summary>取最可能的一条规则（难度最低的命中项）；没命中返回 null。</summary>
        public ErrorRule? BestMatch(string errorText)
        {
            var matched = MatchRules(errorText);
            return matched.Count > 0 ? matched[0] : null;
        }

        /// <summary>
        /// 按类别名称字符串取规则列表（供健康度报告按错误类别名查找难度）。
        /// 同时兼容"枚举名"和"中文显示名"两种写法。
        /// </summary>
        public List<ErrorRule> GetByCategoryName(string categoryName)
        {
            if (string.IsNullOrWhiteSpace(categoryName)) return new List<ErrorRule>();
            return _rules.Where(r =>
                r.Category.ToString() == categoryName || r.DisplayName == categoryName).ToList();
        }

        /// <summary>
        /// 生成给大模型的提示词（V24 大白话版）：强制 AI 用新生能懂的人话，
        /// 禁止术语堆砌和空话，并要求按 L1/L2/L3 给不同具体度的内容。
        /// </summary>
        public string BuildAiPrompt(string errorText, int level)
        {
            var rule = BestMatch(errorText);
            string baseHint = rule != null ? rule.GetHint(level) : "先观察模型哪里标红、变蓝或带问号，再一步步排查。";
            string levelReq = level == 1
                ? "本次是 L1：用一个具体问题引导学生自己发现，别给答案。"
                : level == 2
                    ? "本次是 L2：给出排查方向，让他知道该往哪想，但仍不直接给完整做法。"
                    : "本次是 L3：给出能照着做的具体动作，说清点哪个按钮、怎么改。";

            if (rule == null)
            {
                return "你是面向大一新生的 SolidWorks 助教。学生遇到问题：【" + errorText + "】。\n"
                    + levelReq + "\n"
                    + "要求：用大白话、说具体的，30~60字；禁止'约束/自由度/求解器/布尔/拓扑/冗余'等术语（要用就括号解释）；"
                    + "禁止'检查一下''想想原因'这类空话。只返回 JSON：{\"hint\": \"话\"}";
            }

            return "你是面向大一新生的 SolidWorks 助教。学生遇到问题：【" + errorText + "】，"
                + "属于【" + rule.DisplayName + "】，常见原因是：" + rule.CommonCause + "。\n"
                + levelReq + "\n"
                + "要求：用大白话、说具体的，30~60字；禁止'约束/自由度/求解器/布尔/拓扑/冗余'等术语（要用就括号解释）；"
                + "禁止'检查一下''想想原因'这类空话。只返回 JSON：{\"hint\": \"话\"}。\n"
                + "可以参考这个方向，但要用你自己的大白话说，别照抄：" + baseHint;
        }

        /// <summary>规则库统计：总数、启用数、按类别分布。</summary>
        public string GetStatistics()
        {
            int total = _rules.Count;
            int enabled = _rules.Count(r => r.Enabled);
            int avgSteps = _rules.Count > 0 ? (int)_rules.Average(r => r.FixSteps.Count) : 0;
            var groups = _rules.GroupBy(r => r.Category).OrderByDescending(g => g.Count());
            string s = string.Format("规则总数：{0}，启用：{1}，平均修复步骤：{2}。分类分布：", total, enabled, avgSteps);
            foreach (var g in groups)
                s += string.Format(" {0}={1}；", g.Key, g.Count());
            return s.TrimEnd('；');
        }

        /// <summary>校验整个规则库的完整性，返回无效规则的编号列表。</summary>
        public List<string> ValidateRules()
        {
            return _rules.Where(r => !r.IsValid()).Select(r => r.RuleId).ToList();
        }
    }
}
