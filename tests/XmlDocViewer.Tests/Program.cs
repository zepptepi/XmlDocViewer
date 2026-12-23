using System.Text;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Tests;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length >= 4 && args[0] == "--measure")
        {
            var eng = new XmlDocViewer.Core.Layout.LayoutEngine();
            double size = double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
            bool bold = args[3] == "b";
            var outp = new StringBuilder();
            foreach (var s in (args.Length >= 5 ? args[4] : "").Split('|'))
                outp.AppendLine(eng.Measure(s, size, bold, true).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "  " + s);
            File.WriteAllText(args[1], outp.ToString(), new UTF8Encoding(false));
            return 0;
        }
        if (args.Length >= 3 && args[0] == "--plain")
        {
            var d = Tests.Load(FormMap[args[2]]());
            var lay = new XmlDocViewer.Core.Layout.LayoutEngine().Layout(d.Form!);
            File.WriteAllText(args[1], lay.PlainText, new UTF8Encoding(false));
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--dump-xsd")
        {
            XsdDump.Dump(args[1], args.Length >= 3 ? args[2] : "xsd_dump.txt");
            return 0;
        }
        if (args.Length >= 3 && args[0] == "--analyze-xsd")
        {
            XsdDump.Analyze(args[1], args[2], args.Length >= 4 ? args[3] : "xsd_analysis.txt");
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--write-samples")
        {
            Directory.CreateDirectory(args[1]);
            var map = new (string Name, string Xml)[]
            {
                ("upd503.xml", Samples.Upd503()), ("upd503_scf.xml", Samples.Upd503(full: false)), ("upd502.xml", Samples.Upd502()), ("upd501.xml", Samples.Upd501()),
                ("kschf502.xml", Samples.Kschf502()), ("ukd501.xml", Samples.Ukd501()), ("torg12.xml", Samples.Torg12()), ("aktrab.xml", Samples.AktRab()),
                ("aktsverki.xml", Samples.AktSverkiOtp()), ("schet.xml", Samples.Schet()), ("mcd501.xml", Samples.Mcd501()), ("mcd503.xml", Samples.Mcd503()),
                ("mcd503_peredov.xml", Samples.Mcd503(peredov: true)), ("buyer.xml", Samples.BuyerResponse997()), ("mcd002.xml", Samples.Mcd002()),
                ("simplified.xml", Samples.SimplifiedUpd()), ("commerceml.xml", Samples.CommerceMl()), ("bad.xml", Samples.MalformedXml()), ("updbig.xml", Samples.UpdBig(120)),
            };
            foreach (var (name, xml) in map)
            {
                var bytes = Samples.ToBytes(xml, "windows-1251");
                try { XmlLoader.LoadBytes(bytes); File.WriteAllBytes(Path.Combine(args[1], name), bytes); }
                catch (XmlLoadException ex) { File.WriteAllText(Path.Combine(args[1], "ERR_" + name + ".txt"), ex.Kind + ": " + ex.Message); File.WriteAllText(Path.Combine(args[1], name + ".raw.txt"), xml, new UTF8Encoding(false)); }
            }
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--render-pdf")
        {
            Directory.CreateDirectory(args[1]);
            var keys = (args.Length >= 3 ? args[2] : "upd503,upd501,upd502,updscf,kschf,ukd501,torg12,aktrab,aktsverki,schet,mcd501,mcd503,mcd503p,simplified,updbig").Split(',');
            foreach (var key in keys)
            {
                var doc = Tests.Load(FormMap[key]());
                if (!doc.Success) { Console.WriteLine("SKIP " + key + ": " + doc.Message); continue; }
                var layout = new XmlDocViewer.Core.Layout.LayoutEngine().Layout(doc.Form!);
                using var fs = File.Create(Path.Combine(args[1], key + ".pdf"));
                XmlDocViewer.Core.Layout.LayoutEngine.WritePdf(layout, fs);
                Console.WriteLine(key + ": " + layout.PageCount + " стр.");
            }
            return 0;
        }
        if (args.Length >= 3 && args[0] == "--dump-form")
        {
            var map = FormMap;
            var sb = new StringBuilder();
            foreach (var key in args[2].Split(','))
            {
                var doc = Tests.Load(map[key]());
                sb.AppendLine("##### " + key + " Success=" + doc.Success + " Type=" + doc.DisplayType + " Ver=" + doc.DisplayVersion + " Kind=" + doc.Detection?.Kind);
                sb.AppendLine("Message=" + doc.Message);
                if (doc.Form != null) sb.AppendLine(Tests.FormText(doc.Form));
            }
            File.WriteAllText(args[1], sb.ToString(), new UTF8Encoding(false));
            return 0;
        }        string report = args.Length >= 1 && !args[0].StartsWith("--", StringComparison.Ordinal)
            ? args[0]
            : Path.Combine(FindRepoRoot(), "tests", "results.txt");
        if (args.Length >= 2 && args[0] == "--report") report = args[1];
        return Tests.Run(report);
    }

    private static readonly Dictionary<string, Func<string>> FormMap = new()
    {
        ["upd503"] = () => Samples.Upd503(), ["upd501"] = () => Samples.Upd501(), ["upd502"] = () => Samples.Upd502(), ["kschf"] = () => Samples.Kschf502(), ["ukd501"] = () => Samples.Ukd501(),
        ["torg12"] = () => Samples.Torg12(), ["aktrab"] = () => Samples.AktRab(), ["aktsverki"] = () => Samples.AktSverkiOtp(), ["schet"] = () => Samples.Schet(),
        ["mcd501"] = () => Samples.Mcd501(), ["mcd503"] = () => Samples.Mcd503(), ["mcd503p"] = () => Samples.Mcd503(true), ["simplified"] = () => Samples.SimplifiedUpd(),
        ["buyer"] = () => Samples.BuyerResponse997(), ["mcd002"] = () => Samples.Mcd002(), ["updbig"] = () => Samples.UpdBig(120), ["updscf"] = () => Samples.Upd503(false),
        ["commerceml"] = () => Samples.CommerceMl(),
        ["unknown"] = () => Samples.UnknownXml(), ["notxml"] = () => Samples.NotXml(), ["ukd"] = () => Samples.Ukd501(),
        ["upd503unk"] = () => Samples.Upd503().Replace("ОКПО=\"12345678\" КодОПФ=\"12300\"", "ОКПО=\"12345678\" КодОПФ=\"12300\" НеизвАтр=\"значение-участника-555\""),
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "XmlDocViewer.sln")) || Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }
}
