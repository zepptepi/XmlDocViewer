using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using XmlDocViewer.Core.Documents;
using XmlDocViewer.Core.Layout;

namespace XmlDocViewer.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Скрытый режим самопроверки (используется при тестировании сборки): не показывает окно,
        // проверяет загрузку, вёрстку, отрисовку страниц WPF, сериализацию страниц пагинатора печати
        // в XPS (формат очереди печати, без отправки принтеру) и экспорт PDF.
        if (e.Args.Length >= 3 && e.Args[0] == "--self-test")
        {
            int code;
            try { code = RunSelfTest(e.Args[1], e.Args[2]); }
            catch (Exception ex) { WriteReport(e.Args[2], "FAIL exception: " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine); code = 2; }
            Shutdown(code);
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;

        // Аргументы командной строки: путь к файлу (в т. ч. при открытии через контекстное меню Windows / ассоциацию).
        string? file = null;
        for (int i = 0; i < e.Args.Length; i++)
        {
            var a = e.Args[i];
            if (a.Length == 0) continue;
            if (a.StartsWith("--", StringComparison.Ordinal)) continue;
            file = a;
            break;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        if (!string.IsNullOrEmpty(file))
        {
            // Открываем после загрузки окна, чтобы ошибки отображались уже в интерфейсе.
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => window.OpenFromShell(file)));
        }
    }

    private static int RunSelfTest(string inputPath, string pdfPath)
    {
        var sb = new StringBuilder();
        var doc = DocumentLoader.LoadFile(inputPath);
        if (!doc.Success || doc.Form == null)
        {
            WriteReport(pdfPath, "FAIL load: " + doc.Message + Environment.NewLine);
            return 1;
        }
        sb.AppendLine("load: OK; type=" + doc.DisplayType + "; version=" + doc.DisplayVersion);

        var engine = new LayoutEngine();
        var layout = engine.Layout(doc.Form);
        sb.AppendLine("layout: OK; pages=" + layout.PageCount + "; plainTextChars=" + layout.PlainText.Length);
        if (layout.PageCount < 1) { WriteReport(pdfPath, sb.AppendLine("FAIL: no pages").ToString()); return 1; }

        // Отрисовка каждой страницы через WPF (тот же визуальный элемент используется на экране и при печати).
        for (int i = 0; i < layout.Pages.Count; i++)
        {
            var page = layout.Pages[i];
            var visual = new PageVisual(page);
            var size = new Size(page.Width * 96.0 / 72.0, page.Height * 96.0 / 72.0);
            visual.Measure(size);
            visual.Arrange(new Rect(size));
            visual.UpdateLayout();
            int w = (int)Math.Ceiling(size.Width), h = (int)Math.Ceiling(size.Height);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var pixels = new byte[w * h * 4];
            rtb.CopyPixels(pixels, w * 4, 0);
            int ink = 0;
            for (int p = 0; p < pixels.Length; p += 4)
            {
                // Непрозрачные пиксели, отличные от белого фона страницы.
                if (pixels[p + 3] > 200 && (pixels[p] < 245 || pixels[p + 1] < 245 || pixels[p + 2] < 245)) ink++;
            }
            sb.AppendLine($"page {i + 1}: {w}x{h}px, nonWhitePixels={ink}");
            if (ink < 500) { WriteReport(pdfPath, sb.AppendLine("FAIL: page renders (almost) empty").ToString()); return 1; }
        }

        // Пагинатор печати (тот же, что передаётся в PrintDialog.PrintDocument):
        // проверяем реальную сериализацию страниц в XPS-документ (формат очереди печати), не отправляя задание принтеру.
        var paginator = new MainWindow.DocumentPaginatorAdapter(layout, doc.FileName, 1, layout.PageCount);
        if (paginator.PageCount != layout.PageCount) { WriteReport(pdfPath, sb.AppendLine("FAIL: paginator PageCount").ToString()); return 1; }
        var dp = paginator.GetPage(0);
        if (dp.Visual is not DrawingVisual) { WriteReport(pdfPath, sb.AppendLine("FAIL: paginator page visual").ToString()); return 1; }
        sb.AppendLine($"print paginator: OK; visual={dp.Visual.GetType().Name}; pageSize={paginator.PageSize.Width:0.##}x{paginator.PageSize.Height:0.##} DIP");
        string xpsPath = pdfPath + ".check.xps";
        int pagesWithContent = 0, pagesChecked = 0;
        try
        {
            if (File.Exists(xpsPath)) File.Delete(xpsPath);
            using (var xps = new XpsDocument(xpsPath, FileAccess.ReadWrite))
            {
                var writer = XpsDocument.CreateXpsDocumentWriter(xps);
                writer.Write(paginator);
            }
            using (var pkg = Package.Open(xpsPath, FileMode.Open, FileAccess.Read))
            {
                int pageNo = 0;
                foreach (var part in pkg.GetParts())
                {
                    var uri = part.Uri.ToString();
                    if (!uri.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase)) continue;
                    pagesChecked++;
                    string xml;
                    using (var sr = new StreamReader(part.GetStream())) xml = sr.ReadToEnd();
                    int glyphs = Regex.Matches(xml, "<Glyphs").Count;
                    int paths = Regex.Matches(xml, "<Path").Count;
                    var mw = Regex.Match(xml, "Width=\"([0-9.]+)\"");
                    var mh = Regex.Match(xml, "Height=\"([0-9.]+)\"");
                    bool ok = glyphs > 0 && paths > 0;
                    if (ok) pagesWithContent++;
                    if (pageNo == 0)
                    {
                        double wv = mw.Success ? double.Parse(mw.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
                        double hv = mh.Success ? double.Parse(mh.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
                        double expW = layout.Pages[0].Width * 96.0 / 72.0, expH = layout.Pages[0].Height * 96.0 / 72.0;
                        bool sizeOk = Math.Abs(wv - expW) < 0.1 && Math.Abs(hv - expH) < 0.1;
                        sb.AppendLine($"xps page 1: glyphs={glyphs}; paths={paths}; size={wv:0.##}x{hv:0.##} DIP; sizeMatchesLayout={sizeOk}");
                        if (!sizeOk) { WriteReport(pdfPath, sb.AppendLine("FAIL: XPS page size mismatch").ToString()); return 1; }
                    }
                    pageNo++;
                }
            }
            sb.AppendLine($"xps serialization: {pagesChecked} page(s), with content: {pagesWithContent}");
            if (pagesChecked != layout.PageCount || pagesWithContent != layout.PageCount)
            {
                WriteReport(pdfPath, sb.AppendLine("FAIL: XPS pages are empty or missing").ToString());
                return 1;
            }
        }
        finally
        {
            try { if (File.Exists(xpsPath)) File.Delete(xpsPath); } catch (IOException) { }
        }

        // Экспорт PDF.
        using (var fs = new FileStream(pdfPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            LayoutEngine.WritePdf(layout, fs);
            fs.Flush(true);
        }
        var pdfInfo = new FileInfo(pdfPath);
        sb.AppendLine("pdf: OK; bytes=" + pdfInfo.Length);
        sb.AppendLine("RESULT: PASS");
        WriteReport(pdfPath, sb.ToString());
        return 0;
    }

    private static void WriteReport(string pdfPath, string text)
    {
        try { File.WriteAllText(pdfPath + ".report.txt", text, new UTF8Encoding(false)); }
        catch (IOException) { }
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Не показываем содержимое документа в сообщениях об ошибках.
        MessageBox.Show(
            "Произошла непредвиденная ошибка приложения. " + (e.Exception.GetType().Name) + ". Попробуйте открыть файл ещё раз.",
            "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
