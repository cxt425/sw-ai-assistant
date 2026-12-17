using System;
using System.Windows.Forms;

namespace SWAIAssistant
{
    /// <summary>
    /// 程序入口。
    /// 说明：本文件一般保持项目默认值即可，无需改动。
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 高 DPI 支持：V24 改用 PerMonitorV2（微软推荐的现代高分屏模式），
            // 字体与控件随屏幕缩放同步放大，避免中文按钮末字被裁切/界面模糊
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 全局异常兜底：即使某个功能出错，也不让程序直接闪退
            Application.ThreadException += (sender, e) =>
                MessageBox.Show("发生了一个错误，但程序仍可继续：\n" + e.Exception.Message,
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null)
                    MessageBox.Show("发生了一个严重错误：\n" + ex.Message,
                        "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            Application.Run(new Form1());
        }
    }
}
