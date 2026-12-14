using System.Drawing;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 统一界面主题（V13 新增）：集中管理配色与字体，让界面更专业、更"不像学生作业"。
    /// 想换主题色只改这里即可，所有控件自动同步。
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Bg = Color.FromArgb(28, 30, 34);           // 主背景
        public static readonly Color Panel = Color.FromArgb(38, 41, 46);        // 面板
        public static readonly Color Surface = Color.FromArgb(48, 52, 58);      // 控件表面
        public static readonly Color Text = Color.FromArgb(240, 240, 240);      // 主文字
        public static readonly Color TextDim = Color.FromArgb(160, 165, 172);   // 次文字
        public static readonly Color Primary = Color.FromArgb(41, 128, 185);    // 主色蓝
        public static readonly Color Success = Color.FromArgb(39, 174, 96);     // 绿
        public static readonly Color Warn = Color.FromArgb(211, 138, 21);       // 橙
        public static readonly Color Accent = Color.FromArgb(142, 68, 173);     // 紫

        public static readonly Font BodyFont = new Font("微软雅黑", 10);
        public static readonly Font TitleFont = new Font("微软雅黑", 15, FontStyle.Bold);

        /// <summary>根据语义取按钮颜色。</summary>
        public static Color ButtonColor(ButtonKind kind)
        {
            switch (kind)
            {
                case ButtonKind.Scan: return Success;
                case ButtonKind.Hint: return Warn;
                case ButtonKind.Demo: return Accent;
                case ButtonKind.Tool: return Primary;
                case ButtonKind.Neutral: return Color.Gray;
                default: return Primary;
            }
        }

        public enum ButtonKind { Scan, Hint, Demo, Tool, Neutral }
    }
}
