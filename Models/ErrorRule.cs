using System;
using System.Collections.Generic;

namespace SWAIAssistant.Models
{
    /// <summary>
    /// 错误类别枚举：对应 SolidWorks 建模过程中常见的问题类型。
    /// 每一类都绑定一套诊断信号与三级提示话术。
    /// </summary>
    public enum ErrorCategory
    {
        UnderDefined,      // 草图欠定义
        OverDefined,       // 草图过定义
        SelfIntersect,     // 轮廓自相交
        OpenContour,       // 轮廓不封闭
        DanglingReference, // 悬空参考/尺寸
        RebuildFailed,     // 特征重建失败
        ZeroThickness,     // 零厚度几何
        FeatureOrder,      // 特征顺序不合理
        DuplicateGeometry, // 重复几何
        CannotSolve,       // 约束无法解算
        FilletFailure,     // 圆角/倒角失败
        Unknown            // 未归类
    }

    /// <summary>
    /// 单条诊断规则：把"错误类型 → 诊断信号 → 三级话术 → 修复步骤"结构化。
    /// 这是本项目区别于普通"报错弹窗"的核心数据结构。
    /// </summary>
    public class ErrorRule
    {
        /// <summary>规则唯一编号，如 R-UNDER-01</summary>
        public string RuleId { get; set; } = "";

        /// <summary>错误类别</summary>
        public ErrorCategory Category { get; set; } = ErrorCategory.Unknown;

        /// <summary>错误的可读名称，如"草图欠定义"</summary>
        public string DisplayName { get; set; } = "";

        /// <summary>用于自动匹配的关键词列表（来自 SolidWorks 报错文本 / API 返回）</summary>
        public List<string> Keywords { get; set; } = new List<string>();

        /// <summary>诊断信号：从哪些 COM 状态可以判定属于该类错误</summary>
        public List<string> DiagnosticSignals { get; set; } = new List<string>();

        /// <summary>L1 提问级提示：用问题引导学生自己发现，不给答案</summary>
        public string HintL1 { get; set; } = "";

        /// <summary>L2 方向级提示：指出该往哪个方向想</summary>
        public string HintL2 { get; set; } = "";

        /// <summary>L3 操作级提示：给出具体可执行的操作步骤</summary>
        public string HintL3 { get; set; } = "";

        /// <summary>修复步骤序列（供 AI 示范功能参考，不直接替学生执行）</summary>
        public List<string> FixSteps { get; set; } = new List<string>();

        /// <summary>该错误的常见成因，用于生成解释性话术</summary>
        public string CommonCause { get; set; } = "";

        /// <summary>难度等级 1-5，用于分层教学</summary>
        public int Difficulty { get; set; } = 1;

        /// <summary>是否在界面中启用该规则</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// 按层级取提示：1=L1 提问，2=L2 方向，3=L3 操作。
        /// 超出范围时降级返回 L3。
        /// </summary>
        public string GetHint(int level)
        {
            switch (level)
            {
                case 1: return string.IsNullOrWhiteSpace(HintL1) ? HintL2 : HintL1;
                case 2: return string.IsNullOrWhiteSpace(HintL2) ? HintL3 : HintL2;
                case 3: default: return HintL3;
            }
        }

        /// <summary>
        /// 判断报错文本是否命中本规则的关键词（不区分大小写）。
        /// </summary>
        public bool Matches(string errorText)
        {
            if (string.IsNullOrWhiteSpace(errorText)) return false;
            string lower = errorText.ToLowerInvariant();
            foreach (string kw in Keywords)
            {
                if (!string.IsNullOrWhiteSpace(kw) && lower.Contains(kw.ToLowerInvariant()))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 规则完整性校验：三级话术、关键词、诊断信号齐全才算有效规则。
        /// </summary>
        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(RuleId)
                && !string.IsNullOrWhiteSpace(DisplayName)
                && !string.IsNullOrWhiteSpace(HintL1)
                && !string.IsNullOrWhiteSpace(HintL2)
                && !string.IsNullOrWhiteSpace(HintL3)
                && Keywords.Count > 0
                && DiagnosticSignals.Count > 0;
        }

        public override string ToString()
        {
            return string.Format("[{0}] {1} ({2})", RuleId, DisplayName, Category);
        }
    }
}
