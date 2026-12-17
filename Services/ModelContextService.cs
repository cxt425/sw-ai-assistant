using System;
using System.Text;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// 模型上下文服务：把当前 SolidWorks 文档的工程语义转成纯文本，
    /// 注入 AI Prompt，让回答贴合"当前这个零件"，而不是泛泛而谈。
    ///
    /// 思路借鉴自 SolidWorks 集成大模型的实践：真正的效率提升不在"能聊天"，
    /// 而在"少切窗口 + 让 AI 听得懂设计上下文"。选区、特征树、自定义属性
    /// 都携带大量工程语义，自动拼进 Prompt 才能得到贴合当前场景的回答。
    ///
    /// 用 dynamic 后期绑定调用 COM：没装 SolidWorks 时安全降级为演示上下文。
    /// </summary>
    public class ModelContextService
    {
        private readonly SwService _sw;

        public ModelContextService(SwService sw)
        {
            _sw = sw;
        }

        /// <summary>
        /// 采集当前活动文档上下文；未打开文档时返回提示文本（不会抛异常）。
        /// </summary>
        public string Collect()
        {
            try
            {
                dynamic? doc = _sw.GetActiveDoc();
                if (doc == null) return "（当前没有打开的 SolidWorks 文档，以下为通用咨询模式）";

                var sb = new StringBuilder();
                sb.AppendLine("【当前模型上下文】");

                SafeAppend(sb, "文档名称", () => (string)doc.GetTitle());
                SafeAppend(sb, "文档路径", () => (string)doc.GetPathName());

                // 文档类型：零件 / 装配体 / 工程图
                SafeAppend(sb, "文档类型", () =>
                {
                    int t = (int)doc.Type;   // 1=零件 2=装配体 3=工程图
                    return t == 1 ? "零件" : t == 2 ? "装配体" : t == 3 ? "工程图" : "其他(" + t + ")";
                });

                // 自定义属性：零件号、设计者（自定义属性标签页）
                SafeAppend(sb, "零件号", () => (string)doc.GetCustomInfoValue("Custom", "零件号"));
                SafeAppend(sb, "设计者", () => (string)doc.GetCustomInfoValue("Custom", "设计"));

                // 材料：材料库分配的存在"摘要信息"里，不在"自定义"里
                SafeAppend(sb, "材料", () =>
                {
                    string m = (string)doc.GetCustomInfoValue("SummaryInformation", "Material");
                    if (string.IsNullOrEmpty(m)) m = (string)doc.GetCustomInfoValue("Custom", "材料");
                    return m;
                });

                // 当前选中实体数量（SelectionManager.GetSelectedObjectCount2(-1)）
                SafeAppend(sb, "选中实体数", () =>
                {
                    dynamic sel = doc.SelectionManager;
                    int n = (int)sel.GetSelectedObjectCount2(-1);
                    return n.ToString();
                });

                // 特征总数（遍历特征树计数，设上限防止卡死）
                SafeAppend(sb, "特征数量", () =>
                {
                    dynamic feat = doc.FirstFeature();
                    int count = 0, guard = 0;
                    while (feat != null && guard++ < 5000)
                    {
                        count++;
                        feat = feat!.GetNextFeature();
                    }
                    return count.ToString();
                });

                return sb.ToString();
            }
            catch
            {
                return "（读取模型上下文失败，以下为通用咨询模式）";
            }
        }

        /// <summary>无异常地追加一行：值为空则跳过，读取失败则忽略该项。</summary>
        private static void SafeAppend(StringBuilder sb, string label, Func<string> getter)
        {
            try
            {
                string v = getter() ?? "";
                if (!string.IsNullOrWhiteSpace(v))
                    sb.AppendLine(label + "：" + v.Trim());
            }
            catch { /* 单个属性读取失败不影响整体 */ }
        }
    }
}
