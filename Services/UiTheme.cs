using System.Drawing;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 统一界面主题（V13 新增）：集中管理配色与字体，让界面更专业、更"不像学生作业"。
    /// 想换主题色只改这里即可，所有控件自动同步。
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Bg = Color.FromArgb(19, 25, 35);           // 主背景
        public static readonly Color Panel = Color.FromArgb(28, 36, 49);        // 面板
        public static readonly Color Surface = Color.FromArgb(40, 51, 69);      // 控件表面
        public static readonly Color Text = Color.FromArgb(234, 240, 249);      // 主文字
        public static readonly Color TextDim = Color.FromArgb(166, 182, 203);   // 次文字
        public static readonly Color Primary = Color.FromArgb(86, 155, 255);    // 主色蓝
        public static readonly Color Success = Color.FromArgb(66, 208, 175);     // 绿
        public static readonly Color Warn = Color.FromArgb(245, 185, 92);       // 橙
        public static readonly Color Accent = Color.FromArgb(152, 140, 255);     // 紫

        public static readonly Font BodyFont = new Font("微软雅黑", 10);
        public static readonly Font TitleFont = new Font("微软雅黑", 13, FontStyle.Bold);
        // V24：按钮专用字体略小，避免高分屏 DPI 缩放下中文末字被裁切
        public static readonly Font ButtonFont = new Font("微软雅黑", 9);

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
