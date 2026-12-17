#nullable enable
namespace SWAIAssistant
{
    /// <summary>
    /// 窗体设计器文件：所有控件在 Form1.cs 的 InitializeUI 中代码化创建，
    /// 因此这里只需要最小化实现，保证 partial 类完整。
    /// </summary>
    public partial class Form1
    {
        private System.ComponentModel.IContainer? components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.SuspendLayout();
            //
            // Form1
            //
            this.ClientSize = new System.Drawing.Size(1024, 720);
            this.Name = "Form1";
            this.Text = "SW-AI 过程诊断助手";
            this.ResumeLayout(false);
        }
    }
}
