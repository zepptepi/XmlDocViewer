using System.Globalization;
using System.Text;
using XmlDocViewer.Core.Formatting;
using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Pdf;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfSharp.Fonts;

namespace XmlDocViewer.Core.Layout;

/// <summary>
/// Вёрстка печатной формы (PrintForm) в страницы A4 с абсолютным позиционированием.
/// Использует метрики системных шрифтов Times New Roman (с засечками) и Arial (без засечек),
/// поэтому одинаково подходит для отображения в WPF и для экспорта в PDF.
/// </summary>
public sealed class LayoutEngine
{
    private const double MarginLeft = 24;
    private const double MarginRight = 24;
    private const double MarginTop = 26;
    private const double MarginBottom = 30;
    private const double FooterY = 812;
    private const double UsableWidth = LayoutDocument.PageWidth - MarginLeft - MarginRight;
    private const double BodyTop = MarginTop;
    // Нижняя граница основной области: выше линии колонтитула (FooterY - 10) с запасом.
    private const double BodyBottom = FooterY - 20;

    private readonly TtfFont _serif;
    private readonly TtfFont _serifBold;
    private readonly TtfFont _sans;
    private readonly TtfFont _sansBold;

    public LayoutEngine()
    {
        _serif = Load("times.ttf", "Times New Roman");
        _serifBold = Load("timesbd.ttf", "Times New Roman");
        _sans = Load("arial.ttf", "Arial");
        _sansBold = Load("arialbd.ttf", "Arial");
    }

    private static TtfFont Load(string file, string family)
    {
        var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var path = Path.Combine(dir, file);
        if (File.Exists(path))
        {
            try { return TtfFont.Load(path, false, family); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        // Резервный вариант, если стандартный шрифт Windows недоступен.
        foreach (var alt in new[] { "arial.ttf", "segoeui.ttf", "tahoma.ttf" })
        {
            var p = Path.Combine(dir, alt);
            if (!File.Exists(p)) continue;
            try { return TtfFont.Load(p, false, family); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        throw new InvalidOperationException("Не найден системный шрифт для формирования печатной формы (" + family + ").");
    }

    private TtfFont Font(bool sans, bool bold) => sans ? (bold ? _sansBold : _sans) : (bold ? _serifBold : _serif);

    public double Measure(string text, double fontSize, bool bold = false, bool sans = false)
        => Font(sans, bold).Measure(text, fontSize);

    private sealed class Writer
    {
        public LayoutPage Page = null!;
        public double Y;
        public int PageNo;
        public bool Any;
        public readonly StringBuilder Text = new();
    }

    private sealed class ColumnLayout
    {
        public double X;
        public double Width;
        public TableColumn Column = null!;
    }

    private enum BoxKind { None, Full, Top, Bottom }

    public LayoutDocument Layout(PrintForm form)
    {
        var doc = new LayoutDocument();
        _currentDoc = doc;
        var w = new Writer();
        NewPage(w, doc);

        // Заголовок.
        if (!string.IsNullOrWhiteSpace(form.Title))
        {
            WriteText(w, form.Title.Trim(), 12.5, bold: true, sans: true, align: TextAlign.Center, width: UsableWidth);
            w.Y += 2;
        }
        if (!string.IsNullOrWhiteSpace(form.Subtitle))
        {
            WriteText(w, form.Subtitle!.Trim(), 8.5, bold: false, sans: true, align: TextAlign.Center, width: UsableWidth, gray: 0.25);
            w.Y += 1.5;
        }
        if (!string.IsNullOrWhiteSpace(form.FormCaption))
        {
            WriteText(w, form.FormCaption!.Trim(), 8.5, bold: false, sans: true, align: TextAlign.Center, width: UsableWidth, gray: 0.25);
            w.Y += 2;
        }
        if (!string.IsNullOrWhiteSpace(form.Title) || !string.IsNullOrWhiteSpace(form.Subtitle) || !string.IsNullOrWhiteSpace(form.FormCaption))
        {
            w.Y += 4;
        }

        foreach (var block in form.Blocks)
        {
            switch (block)
            {
                case RequisitesBlock rb:
                    LayoutRequisites(w, doc, rb);
                    break;
                case TableBlock tb:
                    LayoutTable(w, doc, tb);
                    break;
                case SignatureLinesBlock sb:
                    LayoutSignatures(w, doc, sb);
                    break;
                case NoteBlock nb:
                    LayoutNote(w, doc, nb);
                    break;
            }
        }

        if (form.ExtraKnownItems.Count > 0)
            LayoutRequisiteList(w, doc, "Дополнительные сведения, содержащиеся в документе", form.ExtraKnownItems, 8.0);
        if (form.ExtraItems.Count > 0)
            LayoutRequisiteList(w, doc, "Прочие элементы файла (не вошедшие в основную печатную форму)", form.ExtraItems, 7.6);

        // Предупреждения и примечание о статусе документа.
        foreach (var warn in form.Warnings)
        {
            LayoutNote(w, doc, new NoteBlock { Text = warn, IsWarning = true });
        }

        // Колонтитулы: номер страницы и краткое название.
        string footerLeft = form.Title;
        if (footerLeft.Length > 95) footerLeft = footerLeft[..95] + "…";
        for (int i = 0; i < doc.Pages.Count; i++)
        {
            var page = doc.Pages[i];
            if (i > 0)
            {
                page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = MarginLeft, Y = FooterY - 1, Text = footerLeft, Sans = true, FontSize = 7.0, BoxWidth = UsableWidth - 70, Align = TextAlign.Left, Gray = 0.35 });
            }
            page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = MarginLeft, Y = FooterY - 1, Text = $"Стр. {i + 1} из {doc.Pages.Count}", Sans = true, FontSize = 7.0, BoxWidth = UsableWidth, Align = TextAlign.Right, Gray = 0.35 });
            page.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = FooterY - 10, W = MarginLeft + UsableWidth, H = FooterY - 10, LineWidth = 0.4, Gray = 0.6 });
        }
        doc.PlainText = w.Text.ToString().Replace('\u00A0', ' ').Replace('\u202F', ' ');
        _currentDoc = null;
        return doc;
    }

    private static void NewPage(Writer w, LayoutDocument doc)
    {
        w.Page = new LayoutPage { Width = LayoutDocument.PageWidth, Height = LayoutDocument.PageHeight };
        doc.Pages.Add(w.Page);
        w.PageNo++;
        w.Y = BodyTop;
        w.Any = false;
    }

    private static bool NeedSpace(Writer w, LayoutDocument doc, double height)
    {
        if (w.Y + height <= BodyBottom) return false;
        NewPage(w, doc);
        return true;
    }

    private static void EnsureSpace(Writer w, LayoutDocument doc, double height)
    {
        if (w.Y + height > BodyBottom) NewPage(w, doc);
    }

    // ---------------------------------------------------------------- Текст

    /// <summary>Разбивает текст на строки по ширине (с переносом по словам; слишком длинные слова — посимвольно).</summary>
    public List<string> WrapText(string text, double fontSize, bool bold, bool sans, double width)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var font = Font(sans, bold);
        foreach (var para in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var p = para.Replace('\t', ' ');
            if (p.Length == 0) { lines.Add(""); continue; }
            if (font.Measure(p, fontSize) <= width) { lines.Add(p); continue; }
            var words = p.Split(' ');
            var current = new StringBuilder();
            double curW = 0;
            foreach (var word in words)
            {
                double spaceW = current.Length > 0 ? font.Measure(" ", fontSize) : 0;
                double wordW = font.Measure(word, fontSize);
                if (current.Length > 0 && curW + spaceW + wordW <= width)
                {
                    current.Append(' ').Append(word);
                    curW += spaceW + wordW;
                    continue;
                }
                if (current.Length > 0)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    curW = 0;
                }
                if (wordW <= width)
                {
                    current.Append(word);
                    curW = wordW;
                    continue;
                }
                // Слово длиннее строки — переносим посимвольно.
                var part = new StringBuilder();
                double partW = 0;
                foreach (var r in word.EnumerateRunes())
                {
                    var s = r.ToString();
                    double cw = font.Measure(s, fontSize);
                    if (part.Length > 0 && partW + cw > width)
                    {
                        lines.Add(part.ToString());
                        part.Clear();
                        partW = 0;
                    }
                    part.Append(s);
                    partW += cw;
                }
                if (part.Length > 0)
                {
                    current.Append(part);
                    curW = partW;
                }
            }
            if (current.Length > 0) lines.Add(current.ToString());
        }
        return lines;
    }

    /// <summary>Допустимые места переноса в русском/латинском слове (для заголовков таблиц).</summary>
    private static List<string> Syllables(string word)
    {
        var res = new List<string>();
        int len = word.Length;
        if (len <= 5)
        {
            res.Add(word);
            return res;
        }
        int start = 0;
        for (int k = 2; k <= len - 3; k++)
        {
            char a = word[k - 1], b = word[k], c = word[k + 1];
            if (!char.IsLetter(a) || !char.IsLetter(b)) continue;
            bool aV = IsVowel(a), bV = IsVowel(b);
            bool breakHere = false;
            if (aV && !bV && IsVowel(c)) breakHere = true;                 // Ко|личество, Стои|мость
            else if (!aV && !bV && IsVowel(c) && IsVowel(word[k - 2])) breakHere = true; // Циф|ровой
            if (breakHere)
            {
                res.Add(word.Substring(start, k - start));
                start = k;
            }
        }
        res.Add(word.Substring(start));
        return res;
    }

    private static bool IsVowel(char c) => "аеёиоуыэюяaeiouyАЕЁИОУЫЭЮЯAEIOUY".IndexOf(c) >= 0;

    /// <summary>Перенос текста заголовка таблицы (шрифт без засечек, с переносами слов по слогам).</summary>
    private List<string> WrapHeaderText(string text, double fontSize, double width)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var font = _sansBold;
        double spaceW = font.Measure(" ", fontSize);

        // Страховка: слишком широкая строка делится посимвольно.
        void AddLine(List<string> target, string line)
        {
            if (line.Length == 0) return;
            if (font.Measure(line, fontSize) <= width) { target.Add(line); return; }
            var chunk = new StringBuilder();
            foreach (var r in line.EnumerateRunes())
            {
                string s = r.ToString();
                if (chunk.Length > 0 && font.Measure(chunk.ToString() + s, fontSize) > width) { target.Add(chunk.ToString().TrimEnd()); chunk.Clear(); }
                chunk.Append(s);
            }
            if (chunk.Length > 0) target.Add(chunk.ToString().TrimEnd());
        }

        foreach (var para in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var p = para.Trim();
            if (p.Length == 0) { lines.Add(""); continue; }
            if (font.Measure(p, fontSize) <= width) { lines.Add(p); continue; }
            var words = p.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var current = new StringBuilder();
            double curW = 0;
            void Flush() { if (current.Length > 0) { AddLine(lines, current.ToString()); current.Clear(); curW = 0; } }

            foreach (var word in words)
            {
                double wordW = font.Measure(word, fontSize);
                if (wordW <= width)
                {
                    if (current.Length == 0) { current.Append(word); curW = wordW; }
                    else if (curW + spaceW + wordW <= width) { current.Append(' ').Append(word); curW += spaceW + wordW; }
                    else { Flush(); current.Append(word); curW = wordW; }
                    continue;
                }
                // Слово шире колонки: переносим по слогам (каждый не последний слог — с дефисом).
                Flush();
                var syll = Syllables(word);
                var part = new StringBuilder();
                void FlushPart() { if (part.Length > 0) { AddLine(lines, part.ToString()); part.Clear(); } }
                for (int si = 0; si < syll.Count; si++)
                {
                    string syl = syll[si];
                    bool lastSyl = si == syll.Count - 1;
                    string piece = lastSyl ? syl : syl + "-";
                    if (font.Measure(piece, fontSize) <= width)
                    {
                        if (part.Length > 0 && font.Measure(part + piece, fontSize) > width) FlushPart();
                        part.Append(piece);
                    }
                    else
                    {
                        // Слог не помещается даже с дефисом — посимвольно.
                        FlushPart();
                        var chunk = new StringBuilder();
                        foreach (var r in syl.EnumerateRunes())
                        {
                            string s = r.ToString();
                            if (chunk.Length > 0 && font.Measure(chunk + s, fontSize) > width) { AddLine(lines, chunk.ToString()); chunk.Clear(); }
                            chunk.Append(s);
                        }
                        if (chunk.Length > 0)
                        {
                            string tail = lastSyl ? chunk.ToString() : chunk + "-";
                            if (font.Measure(tail, fontSize) <= width) { part.Append(tail); if (!lastSyl) FlushPart(); }
                            else AddLine(lines, chunk.ToString());
                        }
                    }
                }
                FlushPart();
            }
            Flush();
        }
        return lines;
    }

    private double LineHeight(double fontSize, bool sans, bool bold) => Math.Round(fontSize * Font(sans, bold).LineHeightEm * 0.96, 2);

    /// <summary>Пишет абзац текста с переносом; возвращает количество строк. Y увеличивается на высоту текста.</summary>
    private double WriteParagraph(Writer w, LayoutDocument doc, string text, double fontSize, bool bold, bool sans, double x, double width, TextAlign align = TextAlign.Left, double gray = 0, double lineHeightFactor = 1.0)
    {
        var lines = WrapText(text, fontSize, bold, sans, width);
        double lh = LineHeight(fontSize, sans, bold) * lineHeightFactor;
        var font = Font(sans, bold);
        double ascent = fontSize * font.AscentEm * 0.96;
        foreach (var line in lines)
        {
            EnsureSpace(w, doc, lh);
            w.Page.Items.Add(new DrawItem
            {
                Kind = DrawKind.Text, X = x, Y = w.Y + ascent, Text = line, Sans = sans, Bold = bold,
                FontSize = fontSize, BoxWidth = width, Align = align, Gray = gray,
            });
            if (line.Length > 0) w.Text.Append(line).Append('\n');
            w.Y += lh;
            w.Any = true;
        }
        return lines.Count * lh;
    }

    private double WriteText(Writer w, string text, double fontSize, bool bold, bool sans, TextAlign align, double width, double gray = 0, double x = MarginLeft)
    {
        return WriteParagraph(w, _currentDoc!, text, fontSize, bold, sans, x, width, align, gray);
    }

    // Вспомогательная ссылка на документ для WriteText (устанавливается в Layout).
    [ThreadStatic] private static LayoutDocument? _currentDoc;

    // ---------------------------------------------------------------- Реквизиты

    private void LayoutRequisites(Writer w, LayoutDocument doc, RequisitesBlock rb)
    {
        double fs = Math.Clamp(rb.FontSize, 6.5, 14);
        double lh = LineHeight(fs, false, false);
        double pad = 3.0;
        double labelW = Math.Round(UsableWidth * Math.Clamp(rb.LabelWidth, 0.1, 0.8));
        double valueW = UsableWidth - labelW;
        const double cellPad = 3.0;

        if (!string.IsNullOrWhiteSpace(rb.Title))
        {
            EnsureSpace(w, doc, lh + 12);
            w.Y += 5;
            WriteText(w, rb.Title!, fs + 1.2, bold: true, sans: true, align: TextAlign.Left, width: UsableWidth);
            w.Y += 1.5;
        }
        else
        {
            w.Y += 3;
        }

        if (rb.Items.Count == 0) return;

        // Разбиваем на строки: одиночные и пары «метка: значение».
        var rows = new List<(Requisite? Left, Requisite? Right)>();
        int i = 0;
        while (i < rb.Items.Count)
        {
            var a = rb.Items[i];
            double aLen = a.Value.Length;
            if (i + 1 < rb.Items.Count && aLen <= 55 && rb.Items[i + 1].Value.Length <= 55)
            {
                rows.Add((a, rb.Items[i + 1]));
                i += 2;
            }
            else
            {
                rows.Add((a, null));
                i++;
            }
        }

        foreach (var (left, right) in rows)
        {
            if (right == null)
            {
                var lLines = WrapText(left!.Label, fs, bold: false, sans: false, labelW - 2 * cellPad);
                var vLines = WrapText(left.Value, fs, bold: false, sans: false, valueW - 2 * cellPad);
                double h = Math.Max(lLines.Count, vLines.Count) * lh + 2 * pad;
                if (h > BodyBottom - BodyTop) h = BodyBottom - BodyTop;
                EnsureSpace(w, doc, h);
                DrawReqCell(w, doc, MarginLeft, w.Y, labelW, h, lLines, fs, lh, bold: false, gray: 0.12, fillGray: rb.Boxed ? 0.955 : (double?)null);
                DrawReqCell(w, doc, MarginLeft + labelW, w.Y, valueW, h, vLines, fs, lh, bold: false);
                if (rb.Boxed) DrawBox(w, MarginLeft, w.Y, UsableWidth, h, BoxKind.Full, 0.55);
                w.Y += h;
                w.Any = true;
            }
            else
            {
                double halfW = UsableWidth / 2;
                double lw1 = Math.Round(halfW * Math.Clamp(rb.LabelWidth * 2, 0.2, 1.2));
                if (lw1 > halfW - 20) lw1 = halfW - 20;
                double vw1 = halfW - lw1;
                double lw2 = lw1, vw2 = vw1;
                var l1 = WrapText(left!.Label, fs, false, false, lw1 - 2 * cellPad);
                var v1 = WrapText(left.Value, fs, false, false, vw1 - 2 * cellPad);
                var l2 = WrapText(right.Label, fs, false, false, lw2 - 2 * cellPad);
                var v2 = WrapText(right.Value, fs, false, false, vw2 - 2 * cellPad);
                double h = Math.Max(Math.Max(l1.Count, v1.Count), Math.Max(l2.Count, v2.Count)) * lh + 2 * pad;
                if (h > BodyBottom - BodyTop) h = BodyBottom - BodyTop;
                EnsureSpace(w, doc, h);
                double x2 = MarginLeft + halfW;
                DrawReqCell(w, doc, MarginLeft, w.Y, lw1, h, l1, fs, lh, false, 0.12, rb.Boxed ? 0.955 : null);
                DrawReqCell(w, doc, MarginLeft + lw1, w.Y, vw1, h, v1, fs, lh, false);
                DrawReqCell(w, doc, x2, w.Y, lw2, h, l2, fs, lh, false, 0.12, rb.Boxed ? 0.955 : null);
                DrawReqCell(w, doc, x2 + lw2, w.Y, vw2, h, v2, fs, lh, false);
                if (rb.Boxed)
                {
                    DrawBox(w, MarginLeft, w.Y, halfW, h, BoxKind.Full, 0.55);
                    DrawBox(w, x2, w.Y, halfW, h, BoxKind.Full, 0.55);
                }
                w.Y += h;
                w.Any = true;
            }
        }
        w.Y += 4;
    }

    private void DrawReqCell(Writer w, LayoutDocument doc, double x, double y, double width, double height, List<string> lines, double fs, double lh, bool bold, double gray = 0, double? fillGray = null)
    {
        const double cellPad = 3.0;
        if (fillGray != null)
        {
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = x, Y = y, W = width, H = height, Gray = fillGray.Value });
        }
        var font = Font(false, bold);
        double ascent = fs * font.AscentEm * 0.96;
        double ty = y + 3.0 + ascent;
        foreach (var line in lines)
        {
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = x + cellPad, Y = ty, Text = line, Sans = false, Bold = bold, FontSize = fs, BoxWidth = width - 2 * cellPad, Align = TextAlign.Left, Gray = gray });
            if (line.Length > 0) w.Text.Append(line).Append('\n');
            ty += lh;
        }
    }

    private enum BorderKind { None, Top, Bottom, Left, Right }

    private static void DrawBox(Writer w, double x, double y, double width, double height, BoxKind kind, double gray, double lw = 0.5)
    {
        var p = w.Page;
        switch (kind)
        {
            case BoxKind.Full:
                p.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = x, Y = y, W = width, H = height, Gray = -1, LineWidth = lw, Text = "stroke" });
                break;
            case BoxKind.Top:
                p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = x, Y = y, W = x + width, H = y, LineWidth = lw, Gray = gray });
                break;
            case BoxKind.Bottom:
                p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = x, Y = y + height, W = x + width, H = y + height, LineWidth = lw, Gray = gray });
                break;
        }
    }

    private void LayoutRequisiteList(Writer w, LayoutDocument doc, string title, List<Requisite> items, double fs)
    {
        double lh = LineHeight(fs, false, false);
        // Заголовок списка реквизитов не отрывается от таблицы (должен поместиться хотя бы с одной строкой).
        w.Y += 8;
        EnsureSpace(w, doc, LineHeight(fs + 1.4, true, true) + 2 + lh * 2 + 6);
        WriteText(w, title, fs + 1.4, bold: true, sans: true, align: TextAlign.Left, width: UsableWidth);
        w.Y += 2;
        var tbl = new TableBlock { FontSize = fs, EmptyText = "Нет данных." };
        tbl.Columns.Add(new TableColumn { Header = "Реквизит", Weight = 0.42 });
        tbl.Columns.Add(new TableColumn { Header = "Значение", Weight = 0.58 });
        foreach (var it in items)
        {
            var row = new TableRow();
            var label = it.Note != null && !string.IsNullOrWhiteSpace(it.Note) ? it.Label + " (" + it.Note + ")" : it.Label;
            row.Cells.Add(new TableCell(label, bold: true));
            row.Cells.Add(new TableCell(it.Value));
            tbl.Rows.Add(row);
        }
        LayoutTable(w, doc, tbl, fsOverride: fs);
        w.Y += 4;
    }

    private void LayoutNote(Writer w, LayoutDocument doc, NoteBlock nb)
    {
        if (string.IsNullOrWhiteSpace(nb.Text)) return;
        double fs = 7.8;
        double lh = LineHeight(fs, true, false);
        var lines = WrapText(nb.Text, fs, false, true, UsableWidth - 12);
        double h = lines.Count * lh + 7;
        w.Y += 5;
        EnsureSpace(w, doc, h + 6);
        double top = w.Y;
        w.Page.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = MarginLeft, Y = top, W = UsableWidth, H = h, Gray = nb.IsWarning ? 0.94 : 0.965 });
        w.Page.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = top, W = MarginLeft, H = top + h, LineWidth = 1.6, Gray = nb.IsWarning ? 0.3 : 0.5 });
        double ty = top + 3.5;
        foreach (var line in lines)
        {
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = MarginLeft + 6, Y = ty + fs * _sans.AscentEm * 0.96, Text = line, Sans = true, FontSize = fs, BoxWidth = UsableWidth - 12, Align = TextAlign.Left, Gray = 0.12 });
            if (line.Length > 0) w.Text.Append(line).Append('\n');
            ty += lh;
        }
        w.Y = top + h + 3;
    }

    // ---------------------------------------------------------------- Таблицы

    private void LayoutTable(Writer w, LayoutDocument doc, TableBlock tb, double? fsOverride = null)
    {
        // Заголовок и примечание таблицы пишутся непосредственно перед шапкой (после проверки,
        // что шапка поместится вместе с первой строкой), чтобы заголовок не оставался внизу страницы один.
        bool hasTitle = !string.IsNullOrWhiteSpace(tb.Title);
        const double tfs = 9.0;
        double titleH = hasTitle ? LineHeight(tfs, true, true) + 7 : 4;
        double fs = fsOverride ?? Math.Clamp(tb.FontSize, 5.0, 12.0);
        double nfs = Math.Min(fs, 7.5);
        double nlh = LineHeight(nfs, true, false);
        List<string>? noteLines = null;
        double noteTotalH = 0;
        if (!string.IsNullOrWhiteSpace(tb.Note))
        {
            noteLines = WrapText(tb.Note!, nfs, false, true, UsableWidth);
            noteTotalH = noteLines.Count * nlh + 5;
        }

        if (tb.Columns.Count == 0)
        {
            if (hasTitle) { w.Y += 6; WriteText(w, tb.Title!, tfs, bold: true, sans: true, align: TextAlign.Left, width: UsableWidth); w.Y += 1; } else w.Y += 4;
            if (!string.IsNullOrWhiteSpace(tb.EmptyText)) WriteText(w, tb.EmptyText!, fs, false, true, TextAlign.Left, UsableWidth, 0.3);
            w.Y += 4;
            return;
        }

        // Ширины колонок.
        double totalWeight = tb.Columns.Sum(c => Math.Max(0.01, c.Weight));
        double minCol = Math.Min(22.0, UsableWidth / tb.Columns.Count);
        var cols = new List<ColumnLayout>();
        double x = MarginLeft;
        double used = 0;
        for (int i = 0; i < tb.Columns.Count; i++)
        {
            double cw = i == tb.Columns.Count - 1 ? UsableWidth - used : Math.Round(UsableWidth * Math.Max(0.01, tb.Columns[i].Weight) / totalWeight, 2);
            if (cw < minCol) cw = minCol;
            cols.Add(new ColumnLayout { X = x, Width = cw, Column = tb.Columns[i] });
            x += cw;
            used += cw;
        }
        // Если из-за минимума сумма превысила ширину — пропорционально сжимаем.
        double sumW = cols.Sum(c => c.Width);
        if (sumW > UsableWidth + 0.01)
        {
            double k = UsableWidth / sumW;
            double cx = MarginLeft;
            foreach (var c in cols) { c.Width = Math.Round(c.Width * k, 2); c.X = cx; cx += c.Width; }
            cols[^1].Width = MarginLeft + UsableWidth - cols[^1].X;
        }

        // Для плотных таблиц (много колонок) уменьшаем внутренние отступы ячеек.
        bool dense = cols.Count > 14;
        double padX = dense ? 1.6 : 2.2;
        double padY = dense ? 1.3 : 1.6;
        double lh = LineHeight(fs, false, false);
        double ascent = fs * _serif.AscentEm * 0.96;
        double[] orig = cols.Select(c => c.Width).ToArray();

        // Числовые/кодовые значения (суммы, коды, ставки) не должны разрываться посередине.
        bool IsTokenLike(string s)
        {
            if (s.Length == 0 || s.Length > 22 || s.Contains('\n')) return false;
            bool hasDigit = false;
            foreach (char ch in s)
            {
                if (char.IsDigit(ch)) { hasDigit = true; continue; }
                if (ch is ' ' or '\u00A0' or ',' or '.' or '%' or '-' or '+' or '/' or '№') continue;
                if (char.IsLetter(ch) && s.Length <= 8) continue; // короткие коды вроде «ПРТ-0001»
                return false;
            }
            return hasDigit;
        }

        // Заголовки таблиц переносятся по словам и слогам; чтобы дефисные переносы были осмысленными,
        // ширину колонки подбираем так, чтобы слова заголовка (кроме самых длинных) не разрывались.
        double[] origFull = orig;
        double[] NeedHeaderOnly(double curFs)
        {
            var need = new double[cols.Count];
            for (int i = 0; i < cols.Count; i++)
            {
                double maxWord = 0;
                foreach (var word in (tb.Columns[i].Header ?? "").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    maxWord = Math.Max(maxWord, _sansBold.Measure(word, curFs));
                need[i] = maxWord + 2 * padX;
            }
            return need;
        }
        // Суммарная потребность заголовков не должна превышать разумную долю ширины (иначе таблица станет слишком высокой).
        {
            var hdr = NeedHeaderOnly(fs);
            // Ограничиваем вклад каждой колонки: не шире orig[i] и не более чем в 1.6 раза от исходной ширины.
            for (int i = 0; i < cols.Count; i++) hdr[i] = Math.Min(hdr[i], Math.Max(origFull[i] * 1.6, minCol + 2 * padX));
            double hdrSum = hdr.Sum();
            double budget = UsableWidth * (dense ? 0.72 : 0.80);
            if (hdrSum > budget)
            {
                double k = budget / hdrSum;
                for (int i = 0; i < cols.Count; i++) hdr[i] *= k;
            }
            // Ширина колонки — не меньше потребности заголовка (в пределах бюджета), но с учётом исходных весов.
            for (int i = 0; i < cols.Count; i++) orig[i] = Math.Max(orig[i], hdr[i]);
        }

        // Минимальные желаемые ширины при шрифте curFs: заголовки и числовые/кодовые значения (не разрываются).
        double[] NeedAt(double curFs)
        {
            var tokenNeed = new double[cols.Count];
            void Scan(TableRow r)
            {
                int col = 0;
                foreach (var cell in r.Cells)
                {
                    int span = Math.Clamp(cell.ColSpan, 1, Math.Max(1, cols.Count - col));
                    if (span == 1 && col < cols.Count && !string.IsNullOrEmpty(cell.Text))
                    {
                        string t = cell.Text!.Trim();
                        if (IsTokenLike(t))
                        {
                            double tw = _serif.Measure(t, curFs) + 2 * padX;
                            if (tw > tokenNeed[col]) tokenNeed[col] = tw;
                        }
                    }
                    col += span;
                }
            }
            foreach (var r in tb.Rows) Scan(r);
            foreach (var r in tb.FooterRows) Scan(r);
            var hdr = NeedHeaderOnly(curFs);
            var need = new double[cols.Count];
            for (int i = 0; i < cols.Count; i++)
            {
                // Заголовок: не более исходной (уже расширенной под заголовки) ширины; слишком длинные слова переносятся.
                double hdrNeed = Math.Min(hdr[i], orig[i]);
                double floor = Math.Max(minCol, orig[i] * 0.7);
                need[i] = Math.Max(floor, Math.Max(hdrNeed, tokenNeed[i]));
            }
            return need;
        }

        double dataFs = fs;
        double[] needCol = NeedAt(dataFs);
        // Если минимально необходимые ширины не помещаются — уменьшаем шрифт таблицы (до 6 pt).
        while (needCol.Sum() > UsableWidth + 0.01 && dataFs > 6.01)
        {
            dataFs = Math.Max(6.0, dataFs - 0.25);
            needCol = NeedAt(dataFs);
        }
        // Итоговые ширины: если минимальные потребности помещаются — остаток распределяется
        // пропорционально исходным весам; иначе — пропорциональное сжатие.
        // Сумма ширин в точности равна UsableWidth (без накопления ошибок округления).
        var target = new double[cols.Count];
        double needSum = needCol.Sum();
        if (needSum <= UsableWidth)
        {
            double rest = UsableWidth - needSum;
            double origSum = orig.Sum();
            for (int i = 0; i < cols.Count; i++)
                target[i] = needCol[i] + (origSum > 0 ? rest * orig[i] / origSum : rest / cols.Count);
        }
        else
        {
            for (int i = 0; i < cols.Count; i++) target[i] = needCol[i] * UsableWidth / needSum;
        }
        {
            double accX = MarginLeft;
            for (int i = 0; i < cols.Count; i++)
            {
                cols[i].X = accX;
                cols[i].Width = i == cols.Count - 1 ? MarginLeft + UsableWidth - accX : target[i];
                accX += cols[i].Width;
            }
        }
        double fsData = dataFs;
        double lhData = LineHeight(fsData, false, false);
        double ascentData = fsData * _serif.AscentEm * 0.96;
        double lhHeader = LineHeight(fsData, true, true);
        double headerAscent = fsData * _sansBold.AscentEm * 0.96;
        _ = lh; _ = ascent;

        List<List<string>> WrapRow(TableRow row)
        {
            var result = new List<List<string>>();
            int col = 0;
            foreach (var cell in row.Cells)
            {
                int span = Math.Clamp(cell.ColSpan, 1, Math.Max(1, cols.Count - col));
                double cw = 0;
                for (int k = 0; k < span && col + k < cols.Count; k++) cw += cols[col + k].Width;
                var lines = WrapText(cell.Text ?? "", fsData, row.Bold || cell.Bold, false, Math.Max(4, cw - 2 * padX));
                if (lines.Count == 0) lines.Add("");
                result.Add(lines);
                col += span;
            }
            return result;
        }

        double RowHeight(List<List<string>> wrapped, TableRow row)
        {
            int maxLines = 1;
            foreach (var cellLines in wrapped) maxLines = Math.Max(maxLines, cellLines.Count);
            return maxLines * lhData + 2 * padY;
        }

        void DrawRow(TableRow row, List<List<string>> wrapped, double top, double height, bool header, bool total)
        {
            var p = w.Page;
            if (header)
            {
                p.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = MarginLeft, Y = top, W = UsableWidth, H = height, Gray = 0.92 });
            }
            else if (total || row.IsTotal)
            {
                p.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = MarginLeft, Y = top, W = UsableWidth, H = height, Gray = 0.965 });
            }
            // Горизонтальные линии.
            p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = top, W = MarginLeft + UsableWidth, H = top, LineWidth = 0.45, Gray = 0.25 });
            p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = top + height, W = MarginLeft + UsableWidth, H = top + height, LineWidth = 0.45, Gray = 0.25 });
            // Вертикальные линии и текст.
            int col = 0;
            int ci = 0;
            foreach (var rowCell in row.Cells)
            {
                if (ci >= wrapped.Count) break;
                if (col >= cols.Count) break;
                int span = Math.Clamp(rowCell.ColSpan, 1, cols.Count - col);
                double cx = cols[col].X;
                double cw = 0;
                for (int k = 0; k < span && col + k < cols.Count; k++) cw += cols[col + k].Width;
                p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = cx, Y = top, W = cx, H = top + height, LineWidth = 0.45, Gray = 0.25 });
                if (col + span >= cols.Count)
                {
                    p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = cx + cw, Y = top, W = cx + cw, H = top + height, LineWidth = 0.45, Gray = 0.25 });
                }
                var cell = rowCell;
                bool bold = header || row.Bold || cell.Bold || total;
                var align = cell.Align ?? (header ? TextAlign.Center : (col < cols.Count ? cols[Math.Min(col, cols.Count - 1)].Column.Align : TextAlign.Left));
                var lines = wrapped[ci];
                double ty = top + padY + ascentData;
                foreach (var line in lines)
                {
                    p.Items.Add(new DrawItem
                    {
                        Kind = DrawKind.Text, X = cx + padX, Y = ty, Text = line, Sans = false, Bold = bold, FontSize = fsData,
                        BoxWidth = Math.Max(4, cw - 2 * padX), Align = align, Gray = 0,
                    });
                    if (line.Length > 0) w.Text.Append(line).Append('\t');
                    ty += lhData;
                }
                if (lines.Any(l => l.Length > 0)) w.Text.Append('\n');
                col += span;
                ci++;
            }
        }

        // Заголовок таблицы (повторяется на каждой странице); переносится шрифтом без засечек.
        var headerRow = new TableRow { Bold = true };
        foreach (var c in tb.Columns) headerRow.Cells.Add(new TableCell(c.Header ?? "", align: TextAlign.Center));
        var headerWrapped = new List<List<string>>();
        {
            int hc = 0;
            foreach (var c in tb.Columns)
            {
                double hw = cols[hc].Width - 2 * padX;
                var hl = WrapHeaderText(c.Header ?? "", fsData, Math.Max(4, hw));
                if (hl.Count == 0) hl.Add("");
                headerWrapped.Add(hl);
                hc++;
            }
        }
        int headerLines = headerWrapped.Count == 0 ? 1 : headerWrapped.Max(l => l.Count);
        double headerH = headerLines * lhHeader + 2 * padY;
        if (headerH > (BodyBottom - BodyTop) * 0.6) headerH = (BodyBottom - BodyTop) * 0.6;
        // Если шапка таблицы выше отведённого максимума (много колонок с длинными заголовками) —
        // уменьшаем шрифт шапки (и данных вместе с ним), пока она не поместится.
        while (headerH > (BodyBottom - BodyTop) * 0.6 && fsData > 4.5)
        {
            fsData = Math.Max(4.5, fsData - 0.25);
            lhData = LineHeight(fsData, false, false);
            ascentData = fsData * _serif.AscentEm * 0.96;
            lhHeader = LineHeight(fsData, true, true);
            headerAscent = fsData * _sansBold.AscentEm * 0.96;
            headerWrapped.Clear();
            for (int hc2 = 0; hc2 < cols.Count; hc2++)
            {
                var hl2 = WrapHeaderText(tb.Columns[hc2].Header ?? "", fsData, Math.Max(4, cols[hc2].Width - 2 * padX));
                if (hl2.Count == 0) hl2.Add("");
                headerWrapped.Add(hl2);
            }
            headerLines = headerWrapped.Max(l => l.Count);
            headerH = headerLines * lhHeader + 2 * padY;
        }

        // Отрисовка заголовка (без засечек, полужирный).
        void DrawHeaderRow(double top, double height)
        {
            var p = w.Page;
            p.Items.Add(new DrawItem { Kind = DrawKind.Rect, X = MarginLeft, Y = top, W = UsableWidth, H = height, Gray = 0.92 });
            p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = top, W = MarginLeft + UsableWidth, H = top, LineWidth = 0.45, Gray = 0.25 });
            p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = top + height, W = MarginLeft + UsableWidth, H = top + height, LineWidth = 0.45, Gray = 0.25 });
            double totalHdr = 0;
            foreach (var hl in headerWrapped) totalHdr += hl.Count * lhHeader;
            double usedHdr = headerLines * lhHeader;
            double extra = Math.Max(0, (height - 2 * padY - usedHdr) / 2);
            for (int i = 0; i < cols.Count; i++)
            {
                double cx = cols[i].X, cw = cols[i].Width;
                p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = cx, Y = top, W = cx, H = top + height, LineWidth = 0.45, Gray = 0.25 });
                if (i == cols.Count - 1)
                    p.Items.Add(new DrawItem { Kind = DrawKind.Line, X = cx + cw, Y = top, W = cx + cw, H = top + height, LineWidth = 0.45, Gray = 0.25 });
                var hl = headerWrapped[i];
                double ty = top + padY + extra + headerAscent;
                foreach (var line in hl)
                {
                    p.Items.Add(new DrawItem
                    {
                        Kind = DrawKind.Text, X = cx + padX, Y = ty, Text = line, Sans = true, Bold = true, FontSize = fsData,
                        BoxWidth = Math.Max(4, cw - 2 * padX), Align = TextAlign.Center, Gray = 0,
                    });
                    ty += lhHeader;
                }
            }
            foreach (var hl in headerWrapped)
                w.Text.Append(string.Join(" ", hl.Where(x => x.Length > 0))).Append('\t');
            w.Text.Append('\n');
            w.Y = top + height;
            w.Any = true;
        }

        // Оценка: поместится ли заголовок таблицы вместе с первой строкой данных (или итогами/текстом пустой таблицы).
        double firstDataH;
        if (tb.Rows.Count > 0)
        {
            var firstRow = tb.Rows[0];
            firstDataH = RowHeight(WrapRow(firstRow), firstRow);
        }
        else if (tb.FooterRows.Count > 0)
        {
            firstDataH = RowHeight(WrapRow(tb.FooterRows[0]), tb.FooterRows[0]);
        }
        else
        {
            firstDataH = lh * 2 + 2 * padY;
        }
        // Не оставляем заголовок таблицы «висеть» внизу страницы без данных:
        // заголовок + примечание + шапка + первая строка должны поместиться на одной странице.
        EnsureSpace(w, doc, titleH + noteTotalH + headerH + firstDataH);
        if (hasTitle)
        {
            w.Y += 6;
            WriteText(w, tb.Title!, tfs, bold: true, sans: true, align: TextAlign.Left, width: UsableWidth);
            w.Y += 1;
        }
        else
        {
            w.Y += 4;
        }
        if (noteLines != null)
        {
            foreach (var line in noteLines)
            {
                w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = MarginLeft, Y = w.Y + nfs * _sans.AscentEm * 0.96, Text = line, Sans = true, FontSize = nfs, BoxWidth = UsableWidth, Align = TextAlign.Left, Gray = 0.3 });
                w.Text.Append(line).Append('\n');
                w.Y += nlh;
            }
            w.Y += 1;
        }
        // DrawHeaderRow сам сдвигает w.Y на высоту шапки.
        DrawHeaderRow(w.Y, headerH);

        if (tb.Rows.Count == 0 && tb.FooterRows.Count == 0 && !string.IsNullOrWhiteSpace(tb.EmptyText))
        {
            double efs = Math.Min(fs + 0.5, 9.0);
            var lines = WrapText(tb.EmptyText!, efs, false, true, UsableWidth - 2 * padX);
            double elh = LineHeight(efs, true, false);
            double eh = lines.Count * elh + 2 * padY;
            EnsureSpace(w, doc, eh);
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Line, X = MarginLeft, Y = w.Y, W = MarginLeft + UsableWidth, H = w.Y, LineWidth = 0.45, Gray = 0.25 });
            double ey = w.Y + padY + efs * _sans.AscentEm * 0.96;
            foreach (var line in lines)
            {
                w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = MarginLeft + padX, Y = ey, Text = line, Sans = true, FontSize = efs, BoxWidth = UsableWidth - 2 * padX, Align = TextAlign.Left, Gray = 0.3 });
                w.Text.Append(line).Append('\n');
                ey += elh;
            }
            w.Y += eh;
            DrawBox(w, MarginLeft, w.Y, UsableWidth, 0, BoxKind.Bottom, 0.25, 0.45);
            w.Y += 4;
            return;
        }

        foreach (var row in tb.Rows)
        {
            var wrapped = WrapRow(row);
            double rh = RowHeight(wrapped, row);
            if (w.Y + rh > BodyBottom)
            {
                // Перенос на новую страницу с повтором заголовка.
                NewPage(w, doc);
                DrawHeaderRow(w.Y, headerH);
            }
            DrawRow(row, wrapped, w.Y, rh, header: false, total: row.IsTotal);
            w.Y += rh;
            w.Any = true;
        }

        // Итоговые строки (не разрываются от последней строки таблицы).
        if (tb.FooterRows.Count > 0)
        {
            var footWrapped = tb.FooterRows.Select(r => (Row: r, Wrapped: WrapRow(r), Height: RowHeight(WrapRow(r), r))).ToList();
            double totalH = footWrapped.Sum(f => f.Height);
            if (w.Y + totalH > BodyBottom)
            {
                NewPage(w, doc);
                DrawHeaderRow(w.Y, headerH);
            }
            foreach (var (row, wrapped, rh) in footWrapped)
            {
                if (w.Y + rh > BodyBottom)
                {
                    NewPage(w, doc);
                    DrawHeaderRow(w.Y, headerH);
                }
                DrawRow(row, wrapped, w.Y, rh, header: false, total: true);
                w.Y += rh;
            }
        }
        w.Y += 5;
    }

    // ---------------------------------------------------------------- Подписи

    private void LayoutSignatures(Writer w, LayoutDocument doc, SignatureLinesBlock sb)
    {
        double fs = 9.0;
        double lh = LineHeight(fs, false, false);
        if (!string.IsNullOrWhiteSpace(sb.Title))
        {
            EnsureSpace(w, doc, lh * 2 + 14);
            w.Y += 6;
            WriteText(w, sb.Title!, 9.5, bold: true, sans: true, align: TextAlign.Left, width: UsableWidth);
            w.Y += 2;
        }
        else
        {
            w.Y += 5;
        }
        const double posW = 250, nameW = 190;
        foreach (var line in sb.Lines)
        {
            double x = MarginLeft;
            var posLines = WrapText(line.Position ?? "", fs, false, false, posW - 8);
            var nameLines = WrapText(line.Name ?? "", fs, false, false, UsableWidth - posW - nameW - 10);
            var basisLines = string.IsNullOrWhiteSpace(line.Basis) ? new List<string>() : WrapText(line.Basis, 7.6, false, true, UsableWidth);
            double h = Math.Max(1, Math.Max(posLines.Count, nameLines.Count)) * lh + 2;
            EnsureSpace(w, doc, h + (basisLines.Count > 0 ? basisLines.Count * LineHeight(7.6, true, false) + 3 : 0) + 3);
            // Роль.
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = x, Y = w.Y + fs * _serif.AscentEm * 0.96, Text = line.Role, Sans = true, Bold = true, FontSize = 7.8, BoxWidth = UsableWidth, Align = TextAlign.Left, Gray = 0.25 });
            w.Text.Append(line.Role).Append('\n');
            w.Y += LineHeight(7.8, true, true) + 1;
            double top = w.Y;
            // Должность.
            double ty = top + fs * _serif.AscentEm * 0.96;
            foreach (var l in posLines) { w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = x, Y = ty, Text = l, Sans = false, FontSize = fs, BoxWidth = posW - 8, Align = TextAlign.Left }); w.Text.Append(l).Append('\n'); ty += lh; }
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Line, X = x, Y = top + h, W = x + posW - 8, H = top + h, LineWidth = 0.5, Gray = 0.2 });
            // Подпись (место).
            double sx = x + posW;
            w.Page.Items.Add(new DrawItem { Kind = DrawKind.Line, X = sx, Y = top + h, W = sx + 90, H = top + h, LineWidth = 0.5, Gray = 0.2 });
            // ФИО.
            double nx = sx + 96;
            ty = top + fs * _serif.AscentEm * 0.96;
            foreach (var l in nameLines) { w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = nx, Y = ty, Text = l, Sans = false, FontSize = fs, BoxWidth = UsableWidth - posW - 96, Align = TextAlign.Left }); w.Text.Append(l).Append('\n'); ty += lh; }
            w.Y = top + h + 2;
            if (basisLines.Count > 0)
            {
                double bfs = 7.6, blh = LineHeight(bfs, true, false);
                foreach (var l in basisLines)
                {
                    w.Page.Items.Add(new DrawItem { Kind = DrawKind.Text, X = x, Y = w.Y + bfs * _sans.AscentEm * 0.96, Text = l, Sans = true, FontSize = bfs, BoxWidth = UsableWidth, Align = TextAlign.Left, Gray = 0.25 });
                    w.Text.Append(l).Append('\n');
                    w.Y += blh;
                }
            }
            w.Y += 4;
            w.Any = true;
        }
        w.Y += 3;
    }

    // ---------------------------------------------------------------- Отрисовка в PDF (PDFsharp 6.2.4, MIT)

    /// <summary>
    /// Записывает свёрстанный документ в PDF-поток. Использует PDFsharp 6.2.4 (MIT) в режиме Core:
    /// шрифты TrueType встраиваются подмножествами с Unicode-кодированием (Type0 / CIDFontType2),
    /// потоки сжимаются (Flate). Шрифты берутся только из системного каталога Windows.
    /// </summary>
    public static void WritePdf(LayoutDocument layout, Stream output)
    {
        // Резолвер шрифтов: только системный каталог шрифтов Windows (никаких сетевых загрузок).
        if (GlobalFontSettings.FontResolver is not SystemFontResolver)
            GlobalFontSettings.FontResolver = new SystemFontResolver();

        var fontOptions = new XPdfFontOptions(PdfFontEncoding.Unicode, PdfFontEmbedding.TryComputeSubset);
        // Шрифт PDFsharp создаётся для конкретного размера (в пунктах); кэшируем по начертанию и кеглю.
        var fonts = new Dictionary<(bool Sans, bool Bold, double Size), XFont>();

        XFont GetFont(bool sans, bool bold, double size)
        {
            double rounded = Math.Round(Math.Clamp(size, 1, 200), 2);
            var key = (sans, bold, rounded);
            if (fonts.TryGetValue(key, out var cached)) return cached;
            string family = sans ? "Arial" : "Times New Roman";
            var style = bold ? XFontStyleEx.Bold : XFontStyleEx.Regular;
            var created = new XFont(family, rounded, style, fontOptions);
            fonts[key] = created;
            return created;
        }

        using var doc = new PdfDocument();
        doc.Info.Creator = "XmlDocViewer";
        doc.Info.Title = "";
        doc.Info.Author = "";
        doc.Info.Subject = "";
        doc.Info.Keywords = "";

        foreach (var page in layout.Pages)
        {
            var pdfPage = doc.AddPage();
            pdfPage.Width = XUnit.FromPoint(page.Width);
            pdfPage.Height = XUnit.FromPoint(page.Height);
            using var gfx = XGraphics.FromPdfPage(pdfPage);

            foreach (var it in page.Items)
            {
                switch (it.Kind)
                {
                    case DrawKind.Rect:
                        if (it.Text == "stroke")
                        {
                            // Контур прямоугольника (серый 0.35, как в печатной форме).
                            var pen = new XPen(GrayColor(0.35), it.LineWidth <= 0 ? 0.5 : it.LineWidth);
                            gfx.DrawRectangle(pen, it.X, it.Y, it.W, it.H);
                        }
                        else
                        {
                            gfx.DrawRectangle(GrayBrush(it.Gray), it.X, it.Y, it.W, it.H);
                        }
                        break;
                    case DrawKind.Line:
                        gfx.DrawLine(new XPen(GrayColor(it.Gray), it.LineWidth <= 0 ? 0.5 : it.LineWidth), it.X, it.Y, it.W, it.H);
                        break;
                    case DrawKind.Text:
                        if (string.IsNullOrEmpty(it.Text)) break;
                        var font = GetFont(it.Sans, it.Bold, it.FontSize);
                        double tw = gfx.MeasureString(it.Text, font).Width;
                        double box = it.BoxWidth > 0 ? it.BoxWidth : it.W;
                        double tx = it.Align switch
                        {
                            TextAlign.Center => it.X + Math.Max(0, (box - tw) / 2),
                            TextAlign.Right => it.X + Math.Max(0, box - tw),
                            _ => it.X,
                        };
                        // В LayoutEngine Y — базовая линия текста (от верхнего края страницы).
                        gfx.DrawString(it.Text, font, GrayBrush(it.Gray), tx, it.Y, XStringFormats.BaseLineLeft);
                        break;
                }
            }
        }

        // Используем PdfDocument.Save(Stream, closeStream: false), чтобы вызывающий код управлял потоком.
        doc.Save(output, false);
    }

    private static XColor GrayColor(double gray)
    {
        int v = (int)Math.Round(Math.Clamp(gray, 0, 1) * 255);
        return XColor.FromArgb(v, v, v);
    }

    private static XBrush GrayBrush(double gray) => new XSolidBrush(GrayColor(gray));

    /// <summary>
    /// Резолвер шрифтов PDFsharp: загружает только файлы TrueType из системного каталога шрифтов Windows.
    /// Никаких загрузок из сети или из каталога документа не выполняется.
    /// </summary>
    private sealed class SystemFontResolver : IFontResolver
    {
        private static readonly byte[] Empty = Array.Empty<byte>();

        private static string FontDir => Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        public static string FaceName(string family, bool bold)
        {
            string? file = family switch
            {
                "Times New Roman" => bold ? "timesbd.ttf" : "times.ttf",
                "Arial" => bold ? "arialbd.ttf" : "arial.ttf",
                _ => null,
            };
            if (file is null) return family + "|" + (bold ? "b" : "r");
            string path = Path.Combine(FontDir, file);
            if (!File.Exists(path) && bold)
            {
                // Жирное начертание отсутствует — используем обычное.
                return FaceName(family, false);
            }
            return path;
        }

        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            if (familyName != "Times New Roman" && familyName != "Arial") return null;
            if (isItalic) return null;
            return new FontResolverInfo(FaceName(familyName, isBold));
        }

        public byte[]? GetFont(string faceName)
        {
            // faceName — абсолютный путь к файлу шрифта из системного каталога (см. FaceName).
            try
            {
                if (string.IsNullOrEmpty(faceName) || !Path.IsPathRooted(faceName) || !File.Exists(faceName)) return null;
                string full = Path.GetFullPath(faceName);
                string dir = Path.GetFullPath(FontDir);
                if (!full.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) return null;
                return File.ReadAllBytes(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }
    }
}
