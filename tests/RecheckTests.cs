#nullable enable
using SWAIAssistant;
using System.Reflection;

static class RecheckTests
{
    public static void Run(Form1 form)
    {
        var doc = new FakeDoc();
        var grid = form.Controls.OfType<DataGridView>().Single();
        var status = form.Controls.OfType<StatusStrip>().Single().Items[0];
        var box = form.Controls.OfType<RichTextBox>().Single();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var method = typeof(Form1).GetMethod("CheckDocument", flags)!;
        void Scan(bool first = false, bool auto = false, Func<object?>? active = null)
            => method.Invoke(form, new object[] { first, auto, active ?? (() => doc) });
        void Assert(bool ok, string name)
        {
            if (!ok) throw new Exception(name + " " + status.Text);
            Console.WriteLine("PASS " + name);
        }
        Scan(true);
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("自动复检"), "baseline sketch + fillet");
        Scan(auto:true);
        Assert(doc.Scans == 1, "unchanged stamp");
        typeof(Form1).GetMethod("DgvTasks_CellClick", flags)!.Invoke(form, new object[]{grid,new DataGridViewCellEventArgs(0,1)});
        doc.State = 3; doc.Stamp++;
        Scan(auto:true);
        Assert(grid.RowCount == 2, "debounce");
        Scan(auto:true);
        Assert(grid.RowCount == 1 && box.Text.Contains("草图欠定义") && (status.Text ?? "").Contains("仍存在 1")
            && !form.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("L1")).Enabled, "resolved selected sketch");
        doc.State = 4; doc.Stamp++;
        Scan();
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("新增 1"), "manual new issue");
        using var image = new Bitmap(form.Width,form.Height);
        form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));
        image.Save("recheck-compact.png");
        doc.Stamp++;
        Scan(auto:true); Scan(auto:true);
        Assert(grid.Rows.Cast<DataGridViewRow>().All(row=>Equals(row.Cells[1].Value,"仍存在")), "new becomes persistent");
        Scan(active:()=>null);
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("暂时"), "lost connection");
        Scan(active:()=>new FakeDoc());
        Assert((status.Text ?? "").Contains("切换模型"), "document switch");
        doc.Config = "B"; Scan();
        Assert((status.Text ?? "").Contains("配置已变化"), "configuration switch");
        doc.Config = "A"; doc.Broken = true; Scan();
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("读取不完整"), "failed sketch read");
        doc.Broken = false; doc.WrongOk = false; Scan();
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("读取不完整"), "failed feature list");
        doc.WrongOk = true; doc.State = 3; doc.Count = 0;
        int call = 0;
        Scan(active:()=> ++call == 1 ? doc : null);
        Assert(grid.RowCount == 2 && (status.Text ?? "").Contains("扫描期间"), "switch during scan");
        Scan(auto:true); Scan(auto:true);
        Assert(grid.RowCount == 0 && (status.Text ?? "").Contains("已消失 2"), "resume clean");
        doc.Stamp = null; doc.State = 2; Scan(auto:true);
        Assert(grid.RowCount == 0 && (status.Text ?? "").Contains("F6"), "missing stamp");
        Scan();
        Assert(grid.RowCount == 1, "manual fallback");
    }
}
public class FakeDoc
{
    public int State = 2, Scans, Count = 1;
    public int? Stamp = 1;
    public bool Broken, WrongOk = true;
    public string Config = "A";
    public object ConfigurationManager => this;
    public object ActiveConfiguration => new { Name = Config };
    public int? GetUpdateStamp() => Stamp;
    public object Extension => this;
    public int GetWhatsWrongCount() { Scans++; return Count; }
    public bool GetWhatsWrong(out object features,out object codes,out object warnings)
    {
        features = new object[]{new Fillet()}; codes = new[]{1}; warnings = new[]{false}; return WrongOk;
    }
    public object FirstFeature() => this;
    public string Name => "草图1";
    public string GetTypeName2() => "ProfileFeature";
    public object GetSpecificFeature2() => this;
    public int GetConstrainedStatus() => Broken ? throw new Exception() : State;
    public object? GetNextFeature() => null;
}
public class Fillet
{
    public string Name => "圆角1";
    public string GetTypeName2() => "Fillet";
}
