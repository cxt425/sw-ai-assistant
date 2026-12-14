using SWAIAssistant.Models;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// SolidWorks 互操作服务：封装 COM 连接、错误扫描、气泡提示、示范与撤销。
    /// 所有与 SolidWorks API 打交道的细节集中在此，界面层不直接接触 COM。
    ///
    /// 优先使用程序目录中的 SolidWorks 互操作程序集调用 COM 接口。
    /// 未提供该程序集时，使用 COM 对象公开的成员。编译时无需安装 SolidWorks。
    /// </summary>
    public class SwService
    {
        // —— 连接正在运行的 SolidWorks（靠 COM 拿到实例）——
        [DllImport("oleaut32.dll", PreserveSig = false)]
        private static extern void GetActiveObject(ref Guid rclsid, IntPtr reserved,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

        [DllImport("ole32.dll")]
        private static extern int CLSIDFromProgID(
            [MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid lpclsid);

        private static readonly Lazy<Assembly?> Interop = new(() =>
        {
            var path = Path.Combine(AppContext.BaseDirectory, "SolidWorks.Interop.sldworks.dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        });

        private static object? ReadMember(object target, string interfaceName, string name,
            BindingFlags operation, params object?[] arguments)
        {
            Type? api = Marshal.IsComObject(target)
                ? Interop.Value?.GetType("SolidWorks.Interop.sldworks." + interfaceName, throwOnError: true)
                : null;
            return (api ?? target.GetType()).InvokeMember(name,
                operation | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DoNotWrapExceptions,
                null, target, arguments);
        }

        private static object? Property(object target, string interfaceName, string name) =>
            ReadMember(target, interfaceName, name, BindingFlags.GetProperty);

        private static object? Call(object target, string interfaceName, string name, params object?[] args) =>
            ReadMember(target, interfaceName, name, BindingFlags.InvokeMethod, args);

        private static object GetRunningInstance()
        {
            Marshal.ThrowExceptionForHR(CLSIDFromProgID("SldWorks.Application", out Guid clsid));
            GetActiveObject(ref clsid, IntPtr.Zero, out object instance);
            return instance;
        }

        public dynamic? GetInstance()
        {
            try { return GetRunningInstance(); }
            catch { return null; }
        }

        public dynamic? GetActiveDoc() => GetActiveDoc(out _);

        public object? GetActiveDoc(out string? reason)
        {
            object instance;
            try
            {
                instance = GetRunningInstance();
            }
            catch (Exception ex)
            {
                reason = "无法连接正在运行的 SolidWorks。" + Environment.NewLine + DescribeFailure("GetActiveObject", ex);
                return null;
            }

            var failures = new List<string>();
            bool readSucceeded = false;
#if SOLIDWORKS_INTEROP
            object? doc = TryRead("ISldWorks.ActiveDoc", () =>
                ((SolidWorks.Interop.sldworks.ISldWorks)instance).ActiveDoc);
            if (doc != null)
            {
                reason = null;
                return doc;
            }
            doc = TryRead("ISldWorks.IActiveDoc2", () =>
                ((SolidWorks.Interop.sldworks.ISldWorks)instance).IActiveDoc2);
#else
            object? doc = null;
#endif
            doc ??= TryRead("COM ActiveDoc", () => instance.GetType().InvokeMember(
                "ActiveDoc", BindingFlags.GetProperty | BindingFlags.DoNotWrapExceptions, null, instance, null));
            if (doc != null)
                reason = null;
            else if (readSucceeded)
                reason = "已连接 SolidWorks，但没有读到活动模型。请先打开并选中一个零件。";
            else
                reason = "已连接 SolidWorks，但读取活动模型失败。" + Environment.NewLine
                    + string.Join(Environment.NewLine, failures);
            return doc;

            object? TryRead(string member, Func<object?> read)
            {
                try
                {
                    object? model = read();
                    readSucceeded = true;
                    return model;
                }
                catch (Exception ex)
                {
                    failures.Add(DescribeFailure(member, ex));
                    return null;
                }
            }
        }

        private static string DescribeFailure(string member, Exception ex) =>
            $"{member}：{ex.GetType().Name}（0x{ex.HResult:X8}） {ex.Message}";

        public List<string> ScanErrors(dynamic doc) => ScanErrors((object)doc, out _);

        public List<string> ScanErrors(object document, out string? warning) =>
            ScanErrors(document, out warning, out _);

        public List<string> ScanErrors(object document, out string? warning,
            out Dictionary<string, ErrorCategory> sketchCategories)
        {
            var errors = new List<string>();
            sketchCategories = new Dictionary<string, ErrorCategory>(StringComparer.Ordinal);
            var failures = new List<string>();
            try
            {
                object ext = Property(document, "IModelDoc2", "Extension")!;
                int count = (int)Call(ext, "IModelDocExtension", "GetWhatsWrongCount")!;
                if (count > 0)
                {
                    var outputs = new object?[3];
                    if (Call(ext, "IModelDocExtension", "GetWhatsWrong", outputs) is not true
                        || outputs[0] is not Array featureArray || outputs[1] is not Array codeArray
                        || featureArray.Length != count || codeArray.Length != count)
                        throw new InvalidOperationException("SolidWorks 未返回完整的错误列表");

                    for (int i = 0; i < count; i++)
                    {
                        if (Convert.ToInt32(codeArray.GetValue(i + codeArray.GetLowerBound(0))) != 0
                            && featureArray.GetValue(i + featureArray.GetLowerBound(0)) is object feature)
                            AddFeatureName(errors, feature);
                    }
                }
            }
            catch (Exception ex)
            {
                failures.Add($"重建错误读取失败（0x{ex.HResult:X8}）");
            }

            try
            {
                object? feature = Call(document, "IModelDoc2", "FirstFeature");
                int visited = 0;
                while (feature != null && visited++ < 5000)
                {
                    string? type = (string?)Call(feature, "IFeature", "GetTypeName2");
                    if (type == "ProfileFeature" || type == "3DProfileFeature")
                    {
                        try
                        {
                            object? sketch = Call(feature, "IFeature", "GetSpecificFeature2");
                            if (sketch == null)
                                throw new InvalidOperationException("无法读取草图");
                            int status = (int)Call(sketch, "ISketch", "GetConstrainedStatus")!;
                            if (status != 3 && Property(feature, "IFeature", "Name") is string name
                                && !string.IsNullOrEmpty(name))
                            {
                                if (!errors.Contains(name)) errors.Add(name);
                                if (status == 2) sketchCategories[name] = ErrorCategory.UnderDefined;
                                if (status == 4) sketchCategories[name] = ErrorCategory.OverDefined;
                            }
                        }
                        catch (Exception ex)
                        {
                            string failure = $"部分草图读取失败（0x{ex.HResult:X8}）";
                            if (!failures.Contains(failure)) failures.Add(failure);
                        }
                    }
                    feature = Call(feature, "IFeature", "GetNextFeature");
                }
                if (feature != null) failures.Add("草图检查达到特征数量上限");
            }
            catch (Exception ex)
            {
                failures.Add($"特征遍历未完成（0x{ex.HResult:X8}）");
            }

            warning = failures.Count == 0 ? null : string.Join("；", failures);
            return errors;
        }

        private static void AddFeatureName(List<string> errors, object feature)
        {
            string? name = (string?)Property(feature, "IFeature", "Name");
            if (!string.IsNullOrEmpty(name) && !errors.Contains(name))
                errors.Add(name);
        }

        /// <summary>在 SolidWorks 视口弹出"屏幕指路"气泡。</summary>
        public string? ShowBubble(object doc, string hint)
        {
            try
            {
#if SOLIDWORKS_INTEROP
                if (Marshal.IsComObject(doc))
                {
                    var model = (SolidWorks.Interop.sldworks.IModelDoc2)doc;
                    model.Extension.ShowSmartMessage(hint, 10000, true, false);
                    return null;
                }
#endif
                object ext = Property(doc, "IModelDoc2", "Extension")
                    ?? throw new InvalidOperationException("无法读取模型扩展接口");
                Call(ext, "IModelDocExtension", "ShowSmartMessage", hint, 10000, true, false);
                return null;
            }
            catch (Exception ex)
            {
                return DescribeFailure("ShowSmartMessage", ex);
            }
        }

        /// <summary>
        /// AI 示范：自动选中出错特征 / 进入草图编辑态。
        /// 注意：只做"选中并进入编辑"的示范动作，不代替学生真正修改模型。
        /// </summary>
        public bool AutoFixFeature(dynamic doc, string featureName)
        {
            try
            {
                object? feat = Call((object)doc, "IModelDoc2", "FirstFeature");
                int guard = 0;
                while (feat != null && guard++ < 5000)
                {
                    string? name = (string?)Property(feat, "IFeature", "Name");
                    // 特征显示名可能带前缀，做一次包含匹配
                    if (name == featureName || (!string.IsNullOrEmpty(name) && featureName.Contains(name)))
                    {
                        Call(feat, "IFeature", "Select2", false, 0);
                        if ((string?)Call(feat, "IFeature", "GetTypeName2") == "ProfileFeature")
                            Call((object)doc, "IModelDoc2", "EditSketch");
                        return true;
                    }
                    feat = Call(feat, "IFeature", "GetNextFeature");
                }
            }
            catch { }
            return false;
        }

        /// <summary>撤销：回退上一次示范动作。</summary>
        public void Undo(dynamic doc)
        {
            try { Call((object)doc, "IModelDoc2", "EditUndo2", 1); }
            catch { }
        }
    }
}
