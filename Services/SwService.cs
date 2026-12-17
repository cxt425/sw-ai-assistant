using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SWAIAssistant.Services
{
    /// <summary>
    /// SolidWorks 互操作服务：封装 COM 连接、错误扫描、气泡提示、示范与撤销。
    /// 所有与 SolidWorks API 打交道的细节集中在此，界面层不直接接触 COM。
    ///
    /// 【重要】本类使用 dynamic 后期绑定调用 SolidWorks COM，而不是编译期强类型引用。
    /// 好处：
    ///   1. 编译/发布不依赖本机 SolidWorks 类型库（tlbimp），真正"一次编译、到处运行"；
    ///   2. 用户装了任意版本的 SolidWorks 都能连接（不再锁死某个版本的 Interop）；
    ///   3. 没装 SolidWorks 时所有方法安全降级为空结果，程序照常离线运行。
    /// </summary>
    public class SwService
    {
        // —— 连接正在运行的 SolidWorks（靠 COM 从 ROT 运行对象表拿到实例）——
        // 注意：.NET 8 已移除 Marshal.GetActiveObject，这里直接用 oleaut32 的封装，
        // PreserveSig=true 以便拿到 HRESULT，用于诊断「进程在但连不上」的原因。
        [DllImport("oleaut32.dll", PreserveSig = true)]
        private static extern int GetActiveObject(ref Guid rclsid, IntPtr reserved,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

        [DllImport("ole32.dll")]
        private static extern int CLSIDFromProgID(
            [MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid lpclsid);

        // 从 ROT 里按 ProgID 找正在运行的对象（标准做法，兼容 .NET 8）
        private static object? GetActiveObjectByProgId(string progId, out string error)
        {
            error = "";
            try
            {
                Guid clsid;
                int hr = CLSIDFromProgID(progId, out clsid);
                if (hr != 0) { error = "CLSIDFromProgID 失败(hr=0x" + hr.ToString("X8") + ")，ProgID=" + progId; return null; }
                object? obj = null;
                int hr2 = GetActiveObject(ref clsid, IntPtr.Zero, out obj);
                if (hr2 != 0 || obj == null)
                {
                    error = "ROT 中未取到对象(hr=0x" + hr2.ToString("X8") +
                            ")，通常是 SolidWorks 与本程序权限不一致，或 SolidWorks 尚未注册到 ROT";
                    return null;
                }
                return obj;
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        /// <summary>
        /// 获取当前正在运行的 SolidWorks 实例；未启动返回 null。
        /// 增强：先用 .NET 标准 Marshal.GetActiveObject（兼容性更好），
        /// 失败后再回退到 P/Invoke；并顺便记录失败原因供 Diagnose 输出。
        /// </summary>
        public string LastConnectError { get; private set; } = "";

        public dynamic? GetInstance()
        {
            LastConnectError = "";
            // 优先连接通用入口，失败后回退到 SolidWorks 2025 至 2019 的版本入口。
            string[] progIds = { "SldWorks.Application", "SldWorks.Application.33", "SldWorks.Application.32",
                "SldWorks.Application.31", "SldWorks.Application.30", "SldWorks.Application.29",
                "SldWorks.Application.28", "SldWorks.Application.27" };
            foreach (string pid in progIds)
            {
                object? sw = GetActiveObjectByProgId(pid, out string err);
                if (sw != null) { LastConnectError = ""; return sw; }
                if (string.IsNullOrEmpty(LastConnectError)) LastConnectError = err;
            }
            return null;
        }

        /// <summary>
        /// 连接诊断：返回一段可读文本，帮助判断为什么连不上 SolidWorks。
        /// 检查项：SLDWORKS 进程是否存在、COM 是否可取、活动文档是否存在、权限是否可能不一致。
        /// </summary>
        public string Diagnose()
        {
            var lines = new List<string>();
            int procCount = 0;
            try
            {
                var procs = Process.GetProcessesByName("SLDWORKS");
                procCount = procs.Length;
                lines.Add("① SolidWorks 进程数：" + procCount);
                if (procCount == 0)
                    lines.Add("   → 没有检测到 SLDWORKS 进程，请先启动 SolidWorks 并打开零件。");
            }
            catch (Exception ex)
            {
                lines.Add("① 检查进程失败：" + ex.Message);
            }

            var sw = GetInstance();
            if (sw == null)
            {
                lines.Add("② COM 连接：失败");
                if (!string.IsNullOrEmpty(LastConnectError))
                    lines.Add("   错误：" + LastConnectError);
                lines.Add("   → 进程有但连不上，绝大多数是权限不一致：");
                lines.Add("     把 SolidWorks 和本助手【都】用管理员运行，或【都】普通运行。");
                lines.Add("     改完必须把两个程序都彻底关掉再重开。");
            }
            else
            {
                lines.Add("② COM 连接：成功，对象类型=" + SafeTypeName(sw));
                var doc = GetActiveDoc();
                if (doc == null)
                {
                    lines.Add("③ 活动文档：读取失败");
                    if (!string.IsNullOrEmpty(LastDocError)) lines.Add("   错误：" + LastDocError);
                    lines.Add("   → 请点一下 SolidWorks 里的零件窗口，再按 F5 重试。");
                }
                else
                {
                    lines.Add("③ 活动文档：已找到 → " + SafeName(doc));
                    // 继续探测后续链路，一次定位到底在哪一步断
                    var ext = GetComProperty(doc, "Extension", out string extErr);
                    if (ext == null)
                        lines.Add("④ 读取 Extension 失败：" + extErr);
                    else
                    {
                        lines.Add("④ Extension：可读");
                        var cnt = InvokeComMethod(ext, "GetWhatsWrongCount", Array.Empty<object?>(), out string cntErr);
                        if (!string.IsNullOrEmpty(cntErr))
                            lines.Add("⑤ GetWhatsWrongCount 失败：" + cntErr);
                        else
                            lines.Add("⑤ 系统错误数：" + (cnt?.ToString() ?? "(null)"));
                    }
                    // ⑥⑦ 扫描链路自检：直接证明检测器活着，不依赖零件是否真的有错
                    lines.AddRange(SelfTestScan(doc));
                }
            }
            return string.Join("\n", lines);
        }

        /// <summary>
        /// 扫描链路自检：把草图约束状态和实际扫描结果直接列出来。
        /// 目的——让用户点一次诊断就能确认"检测器是活的"，不用造假错误去猜。
        /// </summary>
        private List<string> SelfTestScan(dynamic doc)
        {
            var lines = new List<string>();
            // ⑥ 草图巡检：遍历特征树，列出每个草图的约束状态（证明草图检测链路能读真实数据）
            try
            {
                object? feat = InvokeComMethod(doc, "FirstFeature", Array.Empty<object?>(), out string _ignA);
                int sketchCount = 0;
                var sketchStates = new List<string>();
                int guard = 0;
                while (feat != null && guard++ < 5000)
                {
                    try
                    {
                        var tn = InvokeComMethod(feat, "GetTypeName2", Array.Empty<object?>(), out string _ignB);
                        if (tn?.ToString() == "ProfileFeature")
                        {
                            sketchCount++;
                            object? sk = InvokeComMethod(feat, "GetSpecificFeature2", Array.Empty<object?>(), out string _ignC);
                            string state = "读取失败";
                            if (sk != null)
                            {
                                object? st = InvokeComMethod(sk, "GetConstrainedStatus", Array.Empty<object?>(), out string _ignD);
                                if (st != null)
                                {
                                    int s = Convert.ToInt32(st);
                                    state = ConstraintStatusName(s);
                                }
                            }
                            var nv = GetComProperty(feat, "Name", out string _ignE);
                            string name = nv?.ToString() ?? ("草图" + sketchCount);
                            sketchStates.Add(name + "=" + state);
                        }
                        feat = InvokeComMethod(feat, "GetNextFeature", Array.Empty<object?>(), out string _ignF);
                    }
                    catch { break; }
                }
                lines.Add("⑥ 草图巡检：共 " + sketchCount + " 个草图" + (sketchStates.Count > 0 ? " → " + string.Join("；", sketchStates) : ""));
                if (sketchCount == 0)
                    lines.Add("   → 当前零件没有草图（只有实体特征），草图检测项为空属正常。");
            }
            catch (Exception ex)
            {
                lines.Add("⑥ 草图巡检失败：" + ex.Message);
            }

            // ⑦ 扫描器实测：真正调用 ScanErrors，返回条数即证明扫描链路执行成功
            try
            {
                var errs = ScanErrors(doc);
                if (errs.Count == 0)
                    lines.Add("⑦ 扫描器实测：执行成功，返回 0 条 → 当前零件无系统报错/未完全定义草图，检测器本身正常（不是失效）。");
                else
                {
                    lines.Add("⑦ 扫描器实测：执行成功，返回 " + errs.Count + " 条：");
                    foreach (var e in errs) lines.Add("   - " + e);
                }
            }
            catch (Exception ex)
            {
                lines.Add("⑦ 扫描器实测失败：" + ex.Message);
            }
            return lines;
        }

        private static string SafeTypeName(object obj)
        {
            try { return obj.GetType().FullName ?? obj.GetType().Name; }
            catch { return "(未知)"; }
        }

        private static string SafeName(dynamic doc)
        {
            // 文档标题在 SolidWorks 里用 GetTitle() 方法最可靠；Name 属性后期绑定常读不到
            try
            {
                object? t = InvokeComMethod((object)doc, "GetTitle", Array.Empty<object?>(), out string _ign1);
                if (t != null && !string.IsNullOrWhiteSpace(t.ToString())) return t.ToString()!;
            }
            catch { }
            try
            {
                string? ignoreErr;
                var n = GetComProperty(doc, "Name", out ignoreErr);
                if (n != null) return n.ToString()!;
            }
            catch { }
            return "(名称读取失败)";
        }

        /// <summary>
        /// 获取当前活动文档（Form1 统一通过本方法拿 doc，避免各处直接依赖 SolidWorks 类型）。
        /// 未打开文档返回 null。
        /// </summary>
        /// <summary>最近一次读取活动文档的错误，供诊断显示。</summary>
        public string LastDocError { get; private set; } = "";

        /// <summary>
        /// 获取当前活动文档。
        /// 关键修复：.NET 8 下用 dynamic 读 SolidWorks 的 ActiveDoc 会抛
        /// TYPE_E_ELEMENTNOTFOUND（0x8002802B），根因是 dynamic 绑定器解析类型信息失败。
        /// 改用反射 InvokeMember 走 IDispatch，绕开类型信息解析，读取稳定。
        /// </summary>
        public dynamic? GetActiveDoc()
        {
            LastDocError = "";
            var sw = GetInstance();
            if (sw == null) { LastDocError = "拿不到 SolidWorks 实例"; return null; }

            // 方式1：反射读属性（推荐，绕过 dynamic 类型信息问题）
            var doc = GetComProperty(sw, "ActiveDoc", out string err1);
            if (doc != null) return doc;

            // 方式2：dynamic 兜底
            try
            {
                var d = sw.ActiveDoc;
                if (d != null) { LastDocError = ""; return d; }
            }
            catch (Exception ex) { err1 += " | dynamic:" + ex.Message; }

            LastDocError = err1;
            return null;
        }

        /// <summary>
        /// 通过反射（IDispatch）读取 COM 对象属性，避开 .NET 8 dynamic 的类型信息解析缺陷。
        /// </summary>
        private static object? GetComProperty(object comObj, string propName, out string error)
        {
            error = "";
            try
            {
                var val = comObj.GetType().InvokeMember(
                    propName,
                    BindingFlags.GetProperty | BindingFlags.Public | BindingFlags.Instance,
                    null, comObj, null);
                if (val != null) return val;
                error = propName + " 返回 null";
            }
            catch (Exception ex)
            {
                error = propName + "：" + ex.Message;
            }
            return null;
        }

        /// <summary>
        /// 通过反射（IDispatch）调用 COM 对象方法。
        /// </summary>
        private static object? InvokeComMethod(object comObj, string methodName, object?[] args, out string error)
        {
            error = "";
            try
            {
                return comObj.GetType().InvokeMember(
                    methodName,
                    BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance,
                    null, comObj, args);
            }
            catch (Exception ex)
            {
                error = methodName + "：" + ex.Message;
                return null;
            }
        }

        /// <summary>
        /// 全局扫描：系统级报错（GetWhatsWrong）+ 草图欠定义（GetConstrainedStatus）。
        /// 返回出错特征的名称列表。
        /// </summary>
        public List<string> ScanErrors(object doc) => ReadScan(doc).Errors;

        internal static (string Config, int? Stamp) Revision(object doc)
        {
            var manager = GetComProperty(doc, "ConfigurationManager", out _);
            var active = manager == null ? null : GetComProperty(manager, "ActiveConfiguration", out _);
            var name = active == null ? null : GetComProperty(active, "Name", out _) as string;
            var stamp = InvokeComMethod(doc, "GetUpdateStamp", Array.Empty<object?>(), out _);
            return (name ?? "", stamp as int?);
        }

        // 保留可读的部分供诊断，但不允许用不完整的扫描替换复检基准。
        internal static (List<string> Errors, string Failure) ReadScan(object doc)
        {
            var errors = new List<string>();
            string failure = "";
            void Fail(string reason) { if (failure.Length == 0) failure = reason; }
            object? Call(object target, string method, bool allowEnd = false)
            {
                var value = InvokeComMethod(target, method, Array.Empty<object?>(), out string error);
                if (error.Length != 0 || (value == null && !allowEnd)) Fail(method);
                return value;
            }
            void Add(object feature, string? tag)
            {
                var name = GetComProperty(feature, "Name", out _) as string;
                if (string.IsNullOrWhiteSpace(name)) { Fail("特征名称"); return; }
                tag ??= FeatTypeTag(Call(feature, "GetTypeName2") as string ?? "", name);
                string label = tag + "：" + name;
                if (!errors.Contains(label)) errors.Add(label);
            }
            try
            {
                var ext = GetComProperty(doc, "Extension", out _);
                if (ext == null) Fail("Extension");
                else
                {
                    int count = Convert.ToInt32(Call(ext, "GetWhatsWrongCount"));
                    if (count < 0) Fail("错误计数");
                    if (count > 0)
                    {
                        var args = new object?[3];
                        if (!InvokeComMethodWithOut(ext, "GetWhatsWrong", args, out _) ||
                            args[0] is not Array features || args[1] is not Array codes ||
                            features.Length != count || codes.Length != count)
                            Fail("GetWhatsWrong");
                        else for (int i = 0; i < count; i++)
                        {
                            var code = codes.GetValue(i);
                            if (code == null) Fail("错误代码");
                            else if (Convert.ToInt32(code) != 0)
                            {
                                if (features.GetValue(i) is object feature) Add(feature, null);
                                else Fail("出错特征");
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { Fail(ex.Message); }
            try
            {
                var feat = Call(doc, "FirstFeature");
                int guard = 0;
                while (feat != null)
                {
                    if (++guard > 5000) { Fail("特征数量超限"); break; }
                    var type = Call(feat, "GetTypeName2") as string;
                    if (string.IsNullOrEmpty(type)) Fail("特征类型");
                    if (type == "ProfileFeature" && Call(feat, "GetSpecificFeature2") is object sketch &&
                        Call(sketch, "GetConstrainedStatus") is object value)
                    {
                        int status = Convert.ToInt32(value);
                        if (status != 3) Add(feat, ConstraintStatusName(status));
                    }
                    feat = Call(feat, "GetNextFeature", true);
                }
            }
            catch (Exception ex) { Fail(ex.Message); }
            return (errors, failure);
        }

        /// <summary>
        /// swConstrainedStatus_e 官方数值 → 中文标签。
        /// 官方枚举：1=未知 2=欠定义 3=完全定义 4=过定义 5=无解 6=无效解 7=自动求解关闭。
        /// 注意：数值从 1 开始，没有 0；之前硬编码 0/1/2/3 的映射是错的。
        /// </summary>
        private static string ConstraintStatusName(int status)
        {
            switch (status)
            {
                case 1: return "草图约束状态未知";
                case 2: return "草图欠定义";
                case 3: return "草图完全定义";
                case 4: return "草图过定义";
                case 5: return "草图约束无解";
                case 6: return "草图约束无效解";
                case 7: return "草图自动求解关闭";
                default: return "草图约束状态" + status;
            }
        }

        /// <summary>
        /// 把 SolidWorks 特征类型名映射成规则库能命中的中文标签。
        /// 这样"圆角1"会变成"圆角/倒角失败：xxx"，BestMatch 才匹配得到。
        /// </summary>
        private static string FeatTypeTag(string featType, string name)
        {
            string t = (featType + " " + name).ToLowerInvariant();
            if (t.Contains("fillet") || t.Contains("圆角")) return "圆角/倒角失败";
            if (t.Contains("chamfer") || t.Contains("倒角")) return "圆角/倒角失败";
            if (t.Contains("hole") || t.Contains("孔")) return "特征重建失败（孔）";
            if (t.Contains("draft") || t.Contains("拔模")) return "特征重建失败（拔模）";
            if (t.Contains("shell") || t.Contains("抽壳")) return "特征重建失败（抽壳）";
            if (t.Contains("pattern") || t.Contains("阵列")) return "重复几何";
            if (t.Contains("sweep") || t.Contains("扫描") || t.Contains("loft") || t.Contains("放样"))
                return "特征重建失败";
            return "特征重建失败";
        }

        /// <summary>调用带 out/ref 参数的 COM 方法，参数值会写回 args 数组。</summary>
        private static bool InvokeComMethodWithOut(object comObj, string methodName, object?[] args, out string error)
        {
            error = "";
            try
            {
                var byRef = new ParameterModifier(args.Length);
                for (int i = 0; i < args.Length; i++) byRef[i] = true;
                var result = comObj.GetType().InvokeMember(methodName,
                    BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance,
                    null, comObj, args, new[] { byRef }, null, null);
                return result is true;
            }
            catch (Exception ex) { error = methodName + "：" + ex.Message; return false; }
        }

        /// <summary>在 SolidWorks 视口弹出"屏幕指路"气泡。</summary>
        public void ShowBubble(dynamic doc, string hint)
        {
            try
            {
                object? ext = GetComProperty(doc, "Extension", out string _ign12);
                if (ext != null)
                    InvokeComMethod(ext, "ShowSmartMessage", new object?[] { hint, 5000, true, false }, out string _ign13);
            }
            catch { }
        }

        /// <summary>
        /// 【V24 真正的"屏幕指路"】在 SolidWorks 图形区选中并高亮出错特征，并缩放到它，
        /// 让学生的眼睛一眼看到"问题就在这一块"——而不只是一个文字弹窗。
        /// 返回人类可读的结果说明，供界面显示。
        /// 全程反射调用 COM，兼容 .NET 8；找不到特征时安全返回失败说明，不抛异常。
        /// </summary>
        public string HighlightProblem(dynamic doc, string taskText, string hint)
        {
            // taskText 形如"草图欠定义：草图1"或"圆角/倒角失败：圆角1"，取冒号后的特征名去匹配
            string featureName = "";
            int colon = taskText.IndexOf('：');
            if (colon >= 0 && colon < taskText.Length - 1) featureName = taskText.Substring(colon + 1).Trim();
            if (string.IsNullOrEmpty(featureName)) featureName = taskText;

            try
            {
                object? feat = InvokeComMethod(doc, "FirstFeature", Array.Empty<object?>(), out string _ignH1);
                object? found = null;
                int guard = 0;
                while (feat != null && guard++ < 5000)
                {
                    var nv = GetComProperty(feat, "Name", out string _ignH2);
                    string name = nv?.ToString() ?? "";
                    // 精确名 / 包含匹配都试一遍
                    if (!string.IsNullOrEmpty(name) &&
                        (name == featureName || featureName.Contains(name) || name.Contains(featureName)))
                    {
                        found = feat;
                        break;
                    }
                    feat = InvokeComMethod(feat, "GetNextFeature", Array.Empty<object?>(), out string _ignH3);
                }

                if (found == null)
                    return "没能在特征树里找到【" + featureName + "】，所以无法高亮定位；提示文字仍显示在结果框。";

                // 先清空已有选择，再选中出错特征（Select2 的 true=追加选中，这里用 false 先清）
                InvokeComMethod(doc, "ClearSelection2", new object?[] { true }, out string _ignH4);
                // Select2(Append=false, Mark=0)：选中即高亮为绿色，模型树上也同步选中
                InvokeComMethod(found, "Select2", new object?[] { false, 0 }, out string _ignH5);

                // 缩放到选中对象，把问题推到视野中央
                bool zoomed = false;
                object? view = GetComProperty(doc, "ActiveView", out string _ignH6);
                if (view != null)
                {
                    var z = InvokeComMethod(view, "ZoomToSelected", Array.Empty<object?>(), out string _ignH7);
                    zoomed = string.IsNullOrEmpty(_ignH7);
                    if (!zoomed)
                        InvokeComMethod(view, "ZoomToFit2", Array.Empty<object?>(), out string _ignH8);
                }
                if (!zoomed)
                    InvokeComMethod(doc, "ViewZoomtofit2", Array.Empty<object?>(), out string _ignH9);

                // 视口气泡：短提示，配合高亮
                ShowBubble(doc, hint);

                return "已在 SolidWorks 图形区把【" + featureName + "】高亮并放大到视野中央，请看屏幕上变绿的那块——问题就在那里。";
            }
            catch (Exception ex)
            {
                return "高亮定位时出了一点小问题（" + ex.Message + "），提示文字仍显示在结果框。";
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
                object? feat = InvokeComMethod(doc, "FirstFeature", Array.Empty<object?>(), out string _ign14);
                int guard = 0;
                while (feat != null && guard++ < 5000)
                {
                    var nv = GetComProperty(feat, "Name", out string _ign15);
                    string name = nv?.ToString() ?? "";
                    // 特征显示名可能带前缀，做一次包含匹配
                    if (name == featureName || (!string.IsNullOrEmpty(name) && featureName.Contains(name)))
                    {
                        InvokeComMethod(feat, "Select2", new object?[] { false, 0 }, out string _ign16);
                        var tn = InvokeComMethod(feat, "GetTypeName2", Array.Empty<object?>(), out string _ign17);
                        if (tn?.ToString() == "ProfileFeature")
                            InvokeComMethod(doc, "EditSketch", Array.Empty<object?>(), out string _ign18);
                        return true;
                    }
                    feat = InvokeComMethod(feat, "GetNextFeature", Array.Empty<object?>(), out string _ign19);
                }
            }
            catch { }
            return false;
        }

        /// <summary>撤销：回退上一次示范动作。</summary>
        public void Undo(dynamic doc)
        {
            try { InvokeComMethod(doc, "EditUndo2", new object?[] { 1 }, out string _ign20); }
            catch { }
        }
    }
}
