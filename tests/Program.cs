using SWAIAssistant;
using SWAIAssistant.Services;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        var rules = new RuleEngine();
        var ai = new AiService("");
        var forms = new Form[] {
            new Form1(), new SettingsForm(),
            new ConsultForm(new EngineeringConsultService(ai, new ModelContextService(new SwService()))),
            new CoachForm(new SocraticCoachService(ai, rules), "欠定义", 1),
            new PracticeForm(new PracticeService(ai, rules), "欠定义"),
            new ManualDiagnosisForm(rules, new DiagnosisService(rules), new AiHintService(rules, ai)),
            new DashboardForm(new LearningAnalytics(Path.Combine(AppContext.BaseDirectory, "empty-test-log.txt")))
        };
        foreach (var form in forms)
        {
            using (form)
            {
                form.ShowInTaskbar = false; form.Opacity = 0; form.Show(); Application.DoEvents();
                var original = form.Size;
                Console.WriteLine($"{form.Name} {form.DeviceDpi} {form.ClientSize} {form.AutoScrollMinSize} scroll {form.VerticalScroll.Visible}");
                foreach (var a in form.Controls.OfType<Button>())
                {
                    foreach (var b in form.Controls.OfType<Button>())
                        if (a != b && a.Bounds.IntersectsWith(b.Bounds)) throw new Exception($"overlap {a.Text} {b.Text}");
                    if (TextRenderer.MeasureText(a.Text,a.Font).Width > a.Width) throw new Exception(a.Text);
                }
                if (form is Form1 or DashboardForm or ManualDiagnosisForm)
                {
                    using var preview = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(preview, new Rectangle(Point.Empty, form.Size));
                    preview.Save(form.GetType().Name + "-compact.png");
                }
                if (form is Form1 main)
                {
                    typeof(Form1).GetMethod("LoadDemoTasks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(main, null);
                    Application.DoEvents();
                    using var demo = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(demo, new Rectangle(Point.Empty, form.Size));
                    demo.Save("demo-compact.png"); RecheckTests.Run(main);
                    var grid = main.Controls.OfType<DataGridView>().Single();
                    int count = grid.RowCount;
                    var toggle = main.Controls.OfType<Button>().Single(b => b.Text == "悬浮精简");
                    var before = main.Bounds;
                    var result = main.Controls.OfType<RichTextBox>().Single();
                    string saved = result.Text;
                    toggle.PerformClick();
                    Application.DoEvents();
                    if (!main.TopMost || toggle.Text != "返回主界面" || main.Width >= before.Width) throw new Exception("floating");
                    using var floating = new Bitmap(main.Width, main.Height);
                    main.DrawToBitmap(floating, new Rectangle(Point.Empty, main.Size));
                    floating.Save("floating.png");
                    foreach (var (caption, expected) in new[] {
                        ("专项练习", typeof(PracticeForm)), ("AI 教练", typeof(CoachForm)), ("工程咨询", typeof(ConsultForm)) })
                    {
                        var entry = main.Controls.OfType<Button>().Single(b => b.Visible && b.Enabled && b.Text == caption);
                        bool opened = false;
                        main.BeginInvoke(new Action(() =>
                        {
                            var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Modal);
                            opened = dialog?.GetType() == expected && dialog.Owner == main;
                            dialog?.Close();
                        }));
                        entry.PerformClick();
                        if (!opened || !main.TopMost || !main.Enabled) throw new Exception(caption);
                        Console.WriteLine("PASS floating dialog " + caption);
                    }
                    main.Size = main.MinimumSize;
                    foreach (var a in main.Controls.OfType<Button>().Where(b => b.Visible))
                    {
                        if (!main.ClientRectangle.Contains(a.Bounds) || TextRenderer.MeasureText(a.Text,a.Font).Width > a.Width)
                            throw new Exception(a.Text);
                        foreach (Control b in main.Controls)
                            if (a != b && b.Visible && a.Bounds.IntersectsWith(b.Bounds)) throw new Exception("floating overlap");
                    }
                    typeof(Form1).GetMethod("Form1_KeyDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(main, new object[] { main, new KeyEventArgs(Keys.F2) });
                    Application.DoEvents();
                    if (main.TopMost || main.Bounds != before || result.Text != saved || grid.RowCount != count)
                        throw new Exception($"restore {before} {main.Bounds}");
                    Console.WriteLine("PASS floating, minimum size, F2 restore and content");
                    typeof(Form1).GetMethod("Form1_KeyDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .Invoke(main, new object[] { main, new KeyEventArgs(Keys.F1) });
                    var guide = main.Controls.OfType<RichTextBox>().Single();
                    foreach (string topic in new[] { "开始诊断", "分级提示", "自动复检", "专项练习", "AI 教练", "工程咨询", "提示来源" })
                        if (!guide.Text.Contains(topic)) throw new Exception(topic);
                    if (grid.RowCount != count || guide.GetPositionFromCharIndex(0).Y < 0) throw new Exception("F1");
                    guide.Select(guide.TextLength, 0);
                    guide.ScrollToCaret();
                    if (guide.GetPositionFromCharIndex(guide.TextLength - 1).Y >= guide.ClientSize.Height) throw new Exception("scroll");
                    Console.WriteLine("PASS welcome, F1, results retained, scroll");
                }
                form.Size = form.MinimumSize;
                var canvas = form.AutoScrollMinSize;
                if (canvas.IsEmpty) throw new Exception("Missing scroll range");
                foreach (var control in form.Controls.OfType<Button>())
                {
                    if (control.Right > canvas.Width || control.Bottom > canvas.Height)
                        throw new Exception($"Unreachable button {control.Text}");
                }
                form.Size = new Size(original.Width * 2, original.Height + 200);
                form.Size = original;
                if (form is DashboardForm)
                {
                    for (int i = 0; i < 8; i++)
                        form.Width = original.Width + i * 47;
                    using var snapshot = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(snapshot, form.ClientRectangle);
                    snapshot.Save("dashboard-check.png");
                }
                form.PerformLayout();
                var named = Descendants(form).OfType<Button>().ToArray();
                var scroll = form.Controls.OfType<Panel>().Any(p => p.AutoScroll);
                foreach (var c in named)
                {
                    var relative = form.PointToClient(c.PointToScreen(Point.Empty));
                    if (relative.X + c.Width > form.DisplayRectangle.Width || relative.Y + c.Height > form.DisplayRectangle.Height)
                        throw new Exception($"{form.GetType().Name}: {c.Text} clipped");
                }
                Console.WriteLine($"{form.GetType().Name}: layout passed");
            }
        }
    }
    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
