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
        /// 话术遵循支架式教学：先提问、再给方向、最后才给操作。
        /// </summary>
        private void BuildRuleLibrary()
        {
            _rules.Add(new ErrorRule
            {
                RuleId = "R-UNDER-01", Category = ErrorCategory.UnderDefined, DisplayName = "草图欠定义",
                Keywords = new List<string> { "under defined", "underdefined", "欠定义", "未完全定义", "自由度" },
                DiagnosticSignals = new List<string> { "GetConstrainedStatus() == 2（欠约束）", "草图中存在可拖动的蓝色实体", "状态栏显示 Under defined" },
                HintL1 = "看看草图里还有没有蓝色的线？",
                HintL2 = "蓝色代表还能自由移动——想想哪些尺寸或几何关系还没加。",
                HintL3 = "用「智能尺寸」标出缺失的长度/角度，或用「添加几何关系」锁定端点、圆心、水平/竖直，直到实体全部变黑。",
                FixSteps = new List<string> { "打开草图", "观察蓝色未定义实体", "补充尺寸标注", "添加几何约束", "确认全部变黑后退出草图" },
                CommonCause = "只画了形状，没有加足够的尺寸与几何约束。", Difficulty = 1
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-OVER-01", Category = ErrorCategory.OverDefined, DisplayName = "草图过定义",
                Keywords = new List<string> { "over defined", "overdefined", "过定义", "冗余约束", "冲突" },
                DiagnosticSignals = new List<string> { "GetConstrainedStatus() == 4（过约束）", "状态栏显示 Over defined", "约束图标变红/黄" },
                HintL1 = "是不是同一个位置被锁了两次？",
                HintL2 = "过定义=约束太多互相打架，红色的是冲突约束。",
                HintL3 = "右键红色的约束→删除多余的那个，或把某个「尺寸」改成「参考尺寸」，保留一套约束即可。",
                FixSteps = new List<string> { "打开草图", "找到红色/黄色冲突约束", "判断哪个约束多余", "删除或改为参考尺寸", "重新解算" },
                CommonCause = "尺寸标注与几何关系重复约束了同一自由度。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-SELFINT-01", Category = ErrorCategory.SelfIntersect, DisplayName = "轮廓自相交",
                Keywords = new List<string> { "self intersect", "self-intersect", "自相交", "相交", "交叉", "loop" },
                DiagnosticSignals = new List<string> { "GetWhatsWrong 返回自相交错误码", "草图轮廓高亮红色交叉点" },
                HintL1 = "有没有两条线自己交叉了？",
                HintL2 = "拉伸/旋转要求轮廓不能自己打结——交叉的地方要处理掉。",
                HintL3 = "用「剪裁」命令删掉交叉多余的线段，或调整端点让线条不再相交，形成一个干净不交叉的闭合轮廓。",
                FixSteps = new List<string> { "进入草图", "定位交叉点", "用剪裁删除多余段", "确认轮廓无自交", "退出草图重建" },
                CommonCause = "绘制时线条交叉或重复，形成非法轮廓。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-OPEN-01", Category = ErrorCategory.OpenContour, DisplayName = "轮廓不封闭",
                Keywords = new List<string> { "open contour", "not closed", "不封闭", "未闭合", "开口", "open loop" },
                DiagnosticSignals = new List<string> { "特征重建报错：轮廓未闭合", "草图端点存在未连接缺口" },
                HintL1 = "这个轮廓的起点和终点碰上了吗？",
                HintL2 = "要生成实体，轮廓必须首尾相接、完全闭合。",
                HintL3 = "放大看缺口处，用「线条」或「样条」把断开的两个端点连起来，或删除多余伸出的线段，确保形成一个闭合环。",
                FixSteps = new List<string> { "进入草图", "放大检查端点", "连接断开处", "确认形成闭合环", "退出草图重建" },
                CommonCause = "草图线段端点未对齐，留下缺口。", Difficulty = 1
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-DANGLE-01", Category = ErrorCategory.DanglingReference, DisplayName = "悬空参考/尺寸",
                Keywords = new List<string> { "dangling", "悬空", "丢失参考", "参考失效", "orphan" },
                DiagnosticSignals = new List<string> { "尺寸/特征标注问号", "上游几何被删除导致参考丢失" },
                HintL1 = "那个带问号的尺寸，它参考的东西还在吗？",
                HintL2 = "参考是基于别的几何的——上游被删或改了，下游就找不到依据了。",
                HintL3 = "右键问号尺寸→「编辑参考」，重新点选现在还存在的一条边、面或顶点作为参考；或删掉该尺寸重新标注。",
                FixSteps = new List<string> { "找到问号标记", "确认参考对象是否已删除", "编辑尺寸重新选参考", "或删除后重标", "重建确认" },
                CommonCause = "删除或修改了被参考的上游几何。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-REBUILD-01", Category = ErrorCategory.RebuildFailed, DisplayName = "特征重建失败",
                Keywords = new List<string> { "rebuild", "重建失败", "重建错误", "failed to rebuild", "error rebuilding" },
                DiagnosticSignals = new List<string> { "EditRebuild3() 返回失败", "特征树图标显示红色叉" },
                HintL1 = "特征树里第一个红叉是哪一步？",
                HintL2 = "重建失败往往是从某个特征开始的，改它之后所有下游都跟着断。",
                HintL3 = "从特征树最上面的红叉开始，右键→「编辑特征」检查参数；修好第一个错误后重新重建，再看下一个。",
                FixSteps = new List<string> { "定位第一个红叉", "编辑该特征检查参数", "修正后重建", "逐个排查下游错误", "确认全部通过" },
                CommonCause = "特征参数超出合法范围，或上游几何变化导致下游失效。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-ZERO-01", Category = ErrorCategory.ZeroThickness, DisplayName = "零厚度几何",
                Keywords = new List<string> { "zero thickness", "零厚度", "厚度为零", "thin", "面重合" },
                DiagnosticSignals = new List<string> { "布尔运算报错零厚度面", "两实体面完全重合" },
                HintL1 = "两个面是不是贴得太近、几乎重合了？",
                HintL2 = "实体之间需要真实体积，面贴面或线贴线会形成零厚度，无法生成实体。",
                HintL3 = "给特征加一个明确的厚度值，或把重合的面稍微错开一点距离，避免面与面完全贴合。",
                FixSteps = new List<string> { "定位零厚度报错特征", "检查是否有面重合", "增加厚度或错开距离", "重新计算", "确认生成实体" },
                CommonCause = "草图/特征恰好与已有面重合，未留实体厚度。", Difficulty = 4
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-ORDER-01", Category = ErrorCategory.FeatureOrder, DisplayName = "特征顺序不合理",
                Keywords = new List<string> { "feature order", "特征顺序", "顺序", "before", "after", "parent" },
                DiagnosticSignals = new List<string> { "子特征找不到父几何", "圆角/倒角施加在尚未生成的边上" },
                HintL1 = "这一步要用的边/面，在你做它之前就存在了吗？",
                HintL2 = "特征有先后依赖——倒角要等边生成后才能加，缩放要等实体建好。",
                HintL3 = "把特征树拖动排序，让「父特征」排在「子特征」前面；或补充缺失的中间特征。",
                FixSteps = new List<string> { "找到报错子特征", "确认它依赖的父几何", "拖动调整特征顺序", "重新计算", "验证依赖关系" },
                CommonCause = "特征创建顺序颠倒，子特征引用了尚未生成的几何。", Difficulty = 3
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-DUP-01", Category = ErrorCategory.DuplicateGeometry, DisplayName = "重复几何",
                Keywords = new List<string> { "duplicate", "重复", "重叠", "identical", "重合实体" },
                DiagnosticSignals = new List<string> { "存在完全相同的实体或草图", "阵列产生重叠副本" },
                HintL1 = "是不是同一个东西画了两遍？",
                HintL2 = "重复几何会让布尔运算和阵列失败，也可能让模型莫名变卡。",
                HintL3 = "删除重复的实体或草图；如果是阵列，检查阵列方向和数量，避免生成位置重叠的副本。",
                FixSteps = new List<string> { "定位重复几何", "判断是误画还是阵列重叠", "删除重复项或调整阵列参数", "重新计算" },
                CommonCause = "重复绘制或阵列间距设置不当产生重叠。", Difficulty = 2
            });

            _rules.Add(new ErrorRule
            {
                RuleId = "R-SOLVE-01", Category = ErrorCategory.CannotSolve, DisplayName = "约束无法解算",
                Keywords = new List<string> { "cannot solve", "无法解算", "求解失败", "solver", "过约束" },
                DiagnosticSignals = new List<string> { "约束求解器报错", "拖动草图时卡死或跳动" },
                HintL1 = "约束之间是不是互相矛盾，解不出来？",
                HintL2 = "求解器找不到同时满足所有约束的解——通常是约束冲突或数值不合理。",
                HintL3 = "用「完全定义草图」检查多余约束，逐个删除可疑约束直到能解算；检查是否有尺寸值为 0 或负数。",
                FixSteps = new List<string> { "备份草图", "逐个禁用可疑约束", "找到导致冲突的约束", "删除或修正", "重新解算" },
                CommonCause = "约束互相矛盾或尺寸数值非法。", Difficulty = 4
            });

            // 新增第 11 条规则：圆角/倒角失败（V13 扩充）
            _rules.Add(new ErrorRule
            {
                RuleId = "R-FILLET-01", Category = ErrorCategory.FilletFailure, DisplayName = "圆角/倒角失败",
                Keywords = new List<string> { "fillet", "chamfer", "圆角", "倒角", "圆角失败" },
                DiagnosticSignals = new List<string> { "Fillet/Chamfer 特征显示红叉", "所选边无法生成圆角半径" },
                HintL1 = "你选的边，能容纳下这个圆角半径吗？",
                HintL2 = "圆角半径相对于相邻边长太大，或选到了会相互冲突的一组边，就会失败。",
                HintL3 = "减小圆角半径，或分多次给单条边加圆角；先加小圆角再加大的，避免一次选太多相交边。",
                FixSteps = new List<string> { "定位失败圆角特征", "减小半径重试", "改为逐边添加", "调整特征顺序", "重新生成" },
                CommonCause = "圆角半径过大或选中了相互冲突的边。", Difficulty = 3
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
        /// 生成给大模型的提示词：把命中的规则结构化为上下文，
        /// 让 AI 基于规则产出分层话术，而不是自由发挥。
        /// </summary>
        public string BuildAiPrompt(string errorText, int level)
        {
            var rule = BestMatch(errorText);
            if (rule == null)
            {
                return "SolidWorks 建模问题：【" + errorText + "】。" +
                       "请用 20 字以内给出一句启发式操作建议，不要直接给完整答案，返回 JSON：{\"hint\": \"建议\"}";
            }
            string baseHint = rule.GetHint(level);
            return string.Format(
                "问题类型：{0}（{1}）。常见成因：{2}。" +
                "请基于以下参考方向，用 20 字以内给出启发式提示（不要照抄，也不要直接给完整答案），" +
                "返回 JSON：{{\"hint\": \"建议\"}}。参考方向：{3}",
                rule.DisplayName, rule.RuleId, rule.CommonCause, baseHint);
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
