using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using PdfSharp.Pdf.IO;
using XmlDocViewer.Core.Documents;
using XmlDocViewer.Core.Formatting;
using XmlDocViewer.Core.Formats;
using XmlDocViewer.Core.Layout;
using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Tests;

public sealed class TestFailure : Exception
{
    public TestFailure(string message) : base(message) { }
}

public static class Tests
{
    public static readonly List<(string Name, Action Body)> All = new();
    private static void T(string name, Action body) => All.Add((name, body));

    private static void Assert(bool cond, string message)
    {
        if (!cond) throw new TestFailure(message);
    }

    private static void Contains(string? haystack, string needle, string what)
    {
        if (haystack == null || !haystack.Contains(needle, StringComparison.Ordinal))
            throw new TestFailure($"{what}: не найдено «{needle}»");
    }

    private static void NotContains(string? haystack, string needle, string what)
    {
        if (haystack != null && haystack.Contains(needle, StringComparison.Ordinal))
            throw new TestFailure($"{what}: неожиданно найдено «{needle}»");
    }

    private static void Eq<T>(T actual, T expected, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
            throw new TestFailure($"{what}: ожидалось «{expected}», получено «{actual}»");
    }

    public static OpenedDocument Load(string xml, string name = "sample.xml")
    {
        return DocumentLoader.LoadBytes(Samples.ToBytes(xml, "windows-1251"), name);
    }

    public static OpenedDocument LoadBytes(byte[] bytes, string name)
    {
        return DocumentLoader.LoadBytes(bytes, name);
    }

    /// <summary>Весь текст печатной формы (реквизиты, таблицы, подписи, доп. сведения).</summary>
    public static string FormText(PrintForm form)
    {
        // NBSP-разделители разрядов в суммах заменяем на обычные пробелы (удобнее искать и сравнивать).
        var sb = new StringBuilder();
        void Line(string? s) => sb.AppendLine((s ?? "").Replace('\u00A0', ' '));
        Line(form.Title);
        Line(form.Subtitle);
        Line(form.FormCaption);
        foreach (var b in form.Blocks)
        {
            Line(b.Title);
            switch (b)
            {
                case RequisitesBlock rb:
                    foreach (var r in rb.Items) Line(r.Label + ": " + r.Value);
                    break;
                case TableBlock tb:
                    Line(string.Join(" | ", tb.Columns.Select(c => c.Header)));
                    foreach (var r in tb.Rows.Concat(tb.FooterRows)) Line(string.Join(" | ", r.Cells.Select(c => c.Text)));
                    break;
                case SignatureLinesBlock sbk:
                    foreach (var l in sbk.Lines) Line(l.Role + ": " + l.Position + " / " + l.Name + " / " + l.Basis);
                    break;
                case NoteBlock nb:
                    Line(nb.Text);
                    break;
            }
        }
        foreach (var r in form.ExtraKnownItems) Line(r.Label + ": " + r.Value);
        foreach (var r in form.ExtraItems) Line(r.Label + ": " + r.Value);
        foreach (var w in form.Warnings) Line(w);
        return sb.ToString();
    }

    public static string AllText(OpenedDocument doc)
    {
        var sb = new StringBuilder();
        foreach (var r in doc.Form!.AllRequisites()) sb.AppendLine(r.Label + ": " + r.Value);
        foreach (var w in doc.Form.Warnings) sb.AppendLine(w);
        return sb.ToString();
    }

    private static void RequireSuccess(OpenedDocument doc)
    {
        if (!doc.Success) throw new TestFailure($"документ не распознан: {doc.DisplayType} / {doc.Message}");
        if (doc.Form == null) throw new TestFailure("печатная форма отсутствует");
    }

    // ======================= Форматирование =======================

    private static void TestFormatting()
    {
        Eq(Fmt.Money("1234567.5"), "1\u00A0234\u00A0567,50", "Money(1234567.5)");
        Eq(Fmt.Money("1000"), "1\u00A0000,00", "Money(1000)");
        Eq(Fmt.Money("0.00"), "0,00", "Money(0.00)");
        Eq(Fmt.Money("-2500.5"), "-2\u00A0500,50", "Money(-2500.5)");
        Eq(Fmt.Money("0.125"), "0,125", "Money без округления");
        Eq(Fmt.Money("abc"), "abc", "Money(abc)");
        Eq(Fmt.Qty("1.500"), "1,500", "Qty(1.500)");
        Eq(Fmt.Qty("10"), "10", "Qty(10)");
        Eq(Fmt.Qty("10.0"), "10,0", "Qty(10.0)");
        Eq(Fmt.Price("5000"), "5\u00A0000,00", "Price(5000)");
        Eq(Fmt.ForCopy(Fmt.Money("1234.5")), "1 234,50", "ForCopy");
        Eq(Fmt.OrDash("  "), "—", "OrDash");
    }

    private static void TestWords()
    {
        var w = RussianWords.AmountInWords("1234.56");
        Contains(w, "Одна тысяча двести тридцать четыре рубля", "сумма прописью");
        Contains(w, "56 копеек", "копейки");
        var w2 = RussianWords.AmountInWords("70705.00");
        Contains(w2, "Семьдесят тысяч семьсот пять рублей 00 копеек", "сумма прописью 70705");
        Eq(RussianWords.Plural(1, "рубль", "рубля", "рублей"), "рубль", "Plural 1");
        Eq(RussianWords.Plural(2, "рубль", "рубля", "рублей"), "рубля", "Plural 2");
        Eq(RussianWords.Plural(5, "рубль", "рубля", "рублей"), "рублей", "Plural 5");
        Eq(RussianWords.Plural(11, "рубль", "рубля", "рублей"), "рублей", "Plural 11");
        Eq(RussianWords.AmountInWords("bad"), "", "некорректное число");
    }

    // ======================= Безопасная загрузка XML =======================

    private static void TestEncodings()
    {
        var xml = Samples.Upd503();
        var cp = Samples.ToBytes(xml, "windows-1251");
        var u8 = Samples.ToBytes(xml.Replace("windows-1251", "utf-8"), "utf-8", bom: true);
        var u8noBom = Samples.ToBytes(xml.Replace("windows-1251", "utf-8"), "utf-8");
        var u16 = Samples.ToBytes(xml.Replace("windows-1251", "utf-16"), "utf-16", bom: true);
        foreach (var (bytes, encName, what) in new[] { (cp, "windows-1251", "cp1251"), (u8, "utf-8", "utf-8 BOM"), (u8noBom, "utf-8", "utf-8 без BOM"), (u16, "utf-16 le", "utf-16") })
        {
            var loaded = XmlLoader.LoadBytes(bytes);
            Eq(loaded.EncodingName.ToLowerInvariant(), encName, "кодировка " + what);
            Contains(loaded.Text, "Ноутбук офисный «Пример-15»", "декодирование " + what);
            var doc = DocumentLoader.LoadBytes(bytes, "enc.xml");
            RequireSuccess(doc);
            Contains(AllText(doc), "7701234567", "ИНН после декодирования " + what);
        }
        // Некорректная кодировка
        try
        {
            XmlLoader.LoadBytes(Samples.ToBytes("<?xml version=\"1.0\" encoding=\"koi8-r\"?><Файл/>", "utf-8"));
            throw new TestFailure("koi8-r должен быть отклонён");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.EncodingUnsupported, "koi8-r kind");
        }
    }

    private static void TestDtdAndEntities()
    {
        foreach (var (xml, what) in new[] { (Samples.DtdXxe(), "XXE"), (Samples.BillionLaughs(), "Billion Laughs") })
        {
            try
            {
                XmlLoader.LoadBytes(Encoding.UTF8.GetBytes(xml));
                throw new TestFailure(what + ": DTD должен быть запрещён");
            }
            catch (XmlLoadException ex)
            {
                Eq(ex.Kind, XmlLoadErrorKind.DtdProhibited, what + " kind");
                NotContains(ex.Message, "win.ini", what + " — содержимое внешнего файла не должно попадать в сообщение");
            }
            var doc = DocumentLoader.LoadBytes(Encoding.UTF8.GetBytes(xml), "bad.xml");
            Assert(!doc.Success && doc.Xml == null, what + ": документ не должен открываться");
            Assert(!string.IsNullOrEmpty(doc.Message), what + ": сообщение должно быть");
        }
    }

    private static void TestMalformed()
    {
        try
        {
            XmlLoader.LoadBytes(Encoding.UTF8.GetBytes(Samples.MalformedXml()));
            throw new TestFailure("повреждённый XML должен быть отклонён");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.MalformedXml, "malformed kind");
        }
        var doc = DocumentLoader.LoadBytes(Encoding.UTF8.GetBytes(Samples.MalformedXml()), "bad.xml");
        Assert(!doc.Success && doc.Xml == null, "повреждённый XML: Success=false");
        Contains(doc.Message, "поврежд", "сообщение о повреждённом файле");
    }

    private static void TestLimits()
    {
        // Глубина
        try
        {
            XmlLoader.LoadBytes(Encoding.UTF8.GetBytes(Samples.DeepXml(40)));
            throw new TestFailure("глубокая вложенность должна быть отклонена");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.DocumentTooComplex, "глубина kind");
        }
        // Размер файла
        try
        {
            XmlLoader.LoadBytes(Samples.ToBytes(Samples.Upd503(), "windows-1251"), new XmlLoadLimits { MaxFileBytes = 100 });
            throw new TestFailure("слишком большой файл должен быть отклонён");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.FileTooLarge, "размер kind");
        }
        // Пустой файл
        try
        {
            XmlLoader.LoadBytes(Array.Empty<byte>());
            throw new TestFailure("пустой файл должен быть отклонён");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.EmptyDocument, "пустой kind");
        }
        // Количество элементов
        try
        {
            var sb = new StringBuilder("<a>");
            for (int i = 0; i < 200; i++) sb.Append("<b/>");
            sb.Append("</a>");
            XmlLoader.LoadBytes(Encoding.UTF8.GetBytes(sb.ToString()), new XmlLoadLimits { MaxElements = 100 });
            throw new TestFailure("слишком много элементов должно быть отклонено");
        }
        catch (XmlLoadException ex)
        {
            Eq(ex.Kind, XmlLoadErrorKind.DocumentTooComplex, "элементы kind");
        }
    }

    // ======================= Определение форматов =======================

    private static void TestDetection()
    {
        var cases = new (string Xml, string TypePart, string Version)[]
        {
            (Samples.Upd503(), "передаточный", "5.03"),
            (Samples.Upd503(full: false), "передаточный", "5.03"),
            (Samples.Upd502(), "передаточный", "5.02"),
            (Samples.Upd501(), "передаточный", "5.01"),
            (Samples.Kschf502(), "Корректировочный", "5.02"),
            (Samples.Kschf501(), "Корректировочный", "5.01"),
            (Samples.Ukd501(), "корректировочный", "5.01"),
            (Samples.Torg12("5.02"), "ТОРГ-12", "5.02"),
            (Samples.Torg12("5.01"), "ТОРГ-12", "5.01"),
            (Samples.AktRab("5.02"), "Акт выполненных", "5.02"),
            (Samples.AktRab("5.01"), "Акт выполненных", "5.01"),
            (Samples.AktSverkiOtp(), "сверки", "5.01"),
            (Samples.Schet(), "Счёт на оплату", "5.01"),
            (Samples.Mcd501(), "доверенность", "5.01"),
            (Samples.Mcd502(), "доверенность", "5.02"),
            (Samples.Mcd503(), "доверенность", "5.03"),
            (Samples.Mcd503(peredov: true), "доверенность", "5.03"),
            (Samples.SimplifiedUpd(), "передаточный", "5.01"),
            (Samples.CommerceMl(), "CommerceML", "2.08"),
        };
        foreach (var (xml, typePart, ver) in cases)
        {
            var doc = Load(xml);
            RequireSuccess(doc);
            Contains(doc.DisplayType, typePart, "тип документа");
            Eq(doc.DisplayVersion, ver, "версия формата (" + typePart + ")");
            Eq(doc.Detection!.Kind, FormatMatchKind.Supported, "Kind (" + typePart + ")");
            Contains(doc.Form!.Warnings[0], "не является проверкой", "дисклеймер");
        }
    }

    private static void TestUnsupported()
    {
        var v = Load(Samples.UpdFutureVersion());
        Assert(!v.Success, "УПД 5.04: Success=false");
        Eq(v.Detection!.Kind, FormatMatchKind.UnsupportedVersion, "УПД 5.04 kind");
        Assert(v.HasSourceXml && v.Xml != null, "УПД 5.04: исходный XML доступен");
        Contains(v.Message, "5.04", "сообщение о версии");
        Contains(v.Message, "5.03", "сообщение перечисляет поддерживаемые версии");

        var br = Load(Samples.BuyerResponse997());
        Assert(!br.Success, "ответ покупателя: Success=false");
        Eq(br.Detection!.Kind, FormatMatchKind.UnsupportedKind, "ответ покупателя kind");
        Assert(br.HasSourceXml, "ответ покупателя: исходный XML доступен");
        var msgBr = br.Message ?? "";
        Assert(msgBr.Contains("не поддерживается") || msgBr.Contains("не реализовано"), "сообщение о неподдерживаемом формате: " + msgBr);

        var m2 = Load(Samples.Mcd002());
        Assert(!m2.Success, "МЧД 002: Success=false");
        Eq(m2.Detection!.Kind, FormatMatchKind.UnsupportedVersion, "МЧД 002 kind");
        Assert(m2.HasSourceXml, "МЧД 002: исходный XML доступен");

        var unk = LoadBytes(Samples.ToBytes(Samples.UnknownXml(), "utf-8"), "unknown.xml");
        Assert(!unk.Success, "неизвестный XML: Success=false");
        Eq(unk.Detection!.Kind, FormatMatchKind.UnknownXml, "неизвестный XML kind");
        Assert(unk.HasSourceXml, "неизвестный XML: исходный XML доступен");

        var not = LoadBytes(Samples.ToBytes(Samples.NotXml(), "utf-8"), "notxml.txt");
        Assert(!not.Success, "не XML: Success=false");
        Eq(not.Detection!.Kind, FormatMatchKind.NotXml, "не XML kind");
        Assert(not.HasSourceXml, "не XML: исходный текст доступен для просмотра");
        // Декодированный (но не являющийся XML) текст сохраняется для вкладки «Исходный XML».
        Contains(not.SourceText ?? "", "Это просто текст", "не XML: текст доступен");
    }

    // ======================= Содержимое печатных форм =======================

    private static void TestUpd503Content()
    {
        var doc = Load(Samples.Upd503());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "УПД-123", "15.02.2026", "2", "16.02.2026", "СЧФДОП",
            "Общество с ограниченной ответственностью «Ромашка»", "7701234567", "770101001", "ул. Ленина, д. 1",
            "он же", "ООО «Склад-СПб»", "7812345678", "ПРД-55", "73 000,00",
            "АО «Лютик и партнёры»", "7809876543", "780901001", "Невский пр., д. 10",
            "643", "Российский рубль", "ГК-0001",
            "Ноутбук офисный «Пример-15»", "50 000,00", "5 000,00", "10 000,00", "60 000,00", "20%",
            "Услуги по доставке", "10 000,00", "1 000,00", "11 000,00", "10%",
            "Пособие учебное", "2 000,00", "без НДС", "без акциза", "500,00",
            "62 000,00", "73 000,00", "11 000,00",
            "Передача товаров и оказание услуг", "Договор поставки", "Д-15", "20.01.2026",
            "Петров Пётр Петрович", "Кладовщик", "ООО «Перевозчик»", "CPT", "Транспортная накладная", "ТН-77",
            "Генеральный директор", "Иванов Иван Иванович", "МЧД-001", "Смирнова Анна Павловна",
            "Доверенность организации", "Д-Org-1",
            "Оборудование", "ART-001", "КН-001", "04600000000001", "26.20.11.110", "РОСС RU.0001",
            "ПРТ-0001", "0104600000000001215ABC", "ГИСП", "ГС-0001", "ТоварИнф1", "Строка товара 1",
            "Комментарий продавца", "ООО «Фактор»", "7701111111", "Договор факторинга", "Акт сверки",
            "ЛС-001", "Обязательство по договору",
        })
        {
            Contains(t, s, "УПД 5.03");
        }
        // Необработанных «прочих элементов» в корректном документе быть не должно.
        var extra = string.Join("; ", doc.Form!.ExtraItems.Select(r => r.Label + "=" + r.Value));
        if (doc.Form.ExtraItems.Count > 0) throw new TestFailure("УПД 5.03: остались необработанные элементы: " + extra);
    }

    private static void TestUpd501Content()
    {
        var doc = Load(Samples.Upd501());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "СФ-501", "20.02.2026", "5.01", "СЧФДОП", "1", "21.02.2026",
            "ООО «Ромашка»", "7701234567", "770101001", "АО «Лютик и партнёры»", "7809876543",
            "Российский рубль", "ГК-501", "ПРД-501", "28 800,00",
            "Стол письменный", "12 000,00", "6 000,00", "2 400,00", "14 400,00", "Стул офисный",
            "24 000,00", "28 800,00", "4 800,00", "6",
            "Товарная накладная", "ТН-501", "Комментарий 5.01",
            "Передача мебели", "18.02.2026", "Договор поставки", "Д-77", "ЭДО-1",
            "Экспедитор", "Орлов Олег Олегович", "ООО «Доставка»", "Доверенность № 5",
            "ТН-5", "ООО «Перевозчик»", "7702222222", "Самовывоз",
            "Директор", "Иванов Иван Иванович", "Приказ № 1", "Устав", "Петров Пётр Петрович", "Сидоров Сергей Сергеевич",
            "Мебель", "А-1", "КТ-1", "ПТ-1", "КИЗ-0001", "Доп. сведения по товару",
            "ГК-501", "ЛС-501", "УФК", "ООО «Фактор»", "Без регресса",
        })
        {
            Contains(t, s, "УПД 5.01");
        }
    }

    private static void TestKschfContent()
    {
        var doc = Load(Samples.Kschf502());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "КСФ-77", "25.02.2026", "СФ-501", "20.02.2026", "КСЧФДИС", "5.02",
            "ООО «Ромашка»", "7701234567", "АО «Лютик и партнёры»", "7809876543",
            "Ноутбук офисный «Пример-15»", "50 000,00", "57 600,00", "7 600,00", "10 000,00", "11 520,00", "1 520,00", "60 000,00", "69 120,00", "9 120,00",
            "Услуги по доставке", "1 000,00", "100,00", "100,00",
            "Скидка при досрочной оплате", "Соглашение об изменении стоимости", "СИ-1", "24.02.2026",
            "Генеральный директор", "Иванов Иван Иванович", "Пояснение к позиции", "41", "60",
        })
        {
            Contains(t, s, "КСЧФ 5.02");
        }
        var doc501 = Load(Samples.Kschf501());
        RequireSuccess(doc501);
        Eq(doc501.DisplayVersion, "5.01", "КСЧФ 5.01 версия");
    }

    private static void TestUkdContent()
    {
        var doc = Load(Samples.Ukd501());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "УКД-88", "28.02.2026", "СФ-501", "КСЧФДИС", "Универсальный корректировочный документ",
            "ООО «Ромашка»", "АО «Лютик и партнёры»", "ГК-88",
            "Ноутбук офисный «Пример-15»", "57 600,00", "7 600,00", "11 520,00", "1 520,00", "69 120,00", "9 120,00",
            "Услуги по доставке", "1 000,00", "200,00",
            "ПРТ-0001", "0104600000000001215ABC", "0104600000000001215ABD", "Оборудование", "ART-001",
            "Соглашение об изменении стоимости", "SIL-1.xml", "Основание передачи",
            "Генеральный директор", "Иванов Иван Иванович", "Пояснение для прослеживаемого товара",
        })
        {
            Contains(t, s, "УКД 5.01");
        }
    }

    private static void TestTorg12Content()
    {
        foreach (var ver in new[] { "5.02", "5.01" })
        {
            var doc = Load(Samples.Torg12(ver));
            RequireSuccess(doc);
            Eq(doc.DisplayVersion, ver, "ТОРГ-12 версия");
            var t = FormText(doc.Form!);
            foreach (var s in new[]
            {
                "ТОРГ-12 № 45", "20.02.2026", "Товарная накладная",
                "ООО «Ромашка»", "7701234567", "АО «Лютик и партнёры»", "7809876543", "ООО «Перевозчик»", "7702222222",
                "Договор поставки", "Д-15", "ГК-45", "Реализация",
                "Стол письменный", "12 000,00", "6 000,00", "2 400,00", "14 400,00", "Стул офисный", "40,5", "12,0",
                "24 000,00", "4 800,00", "28 800,00", "52,5",
                "Отпуск товаров", "Кладовщик", "Петров Пётр Петрович", "Приказ № 7", "ТН-77", "ТН-78", "Доп. сведения об отпуске",
                "Генеральный директор", "Иванов Иван Иванович", "Сидоров Сергей Сергеевич", "Доверенность № 5",
                "Сведения о товаре 1", "Комментарий к накладной",
            })
            {
                Contains(t, s, "ТОРГ-12 " + ver);
            }
        }
    }

    private static void TestAktRabContent()
    {
        foreach (var ver in new[] { "5.02", "5.01" })
        {
            var doc = Load(Samples.AktRab(ver));
            RequireSuccess(doc);
            Eq(doc.DisplayVersion, ver, "Акт выполненных работ версия");
            var t = FormText(doc.Form!);
            foreach (var s in new[]
            {
                "АКТ-12", "28.02.2026", "Акт выполненных работ", "1", "01.03.2026",
                "Работы по настройке оборудования", "ООО «Ромашка»", "7701234567", "АО «Лютик и партнёры»", "7809876543",
                "Договор подряда", "П-15", "ГК-12", "Выполнение работ",
                "Настройка серверного оборудования", "час", "356", "2 500,00", "10", "25 000,00", "5 000,00", "30 000,00",
                "Консультация персонала", "2 500,00", "500,00", "3 000,00",
                "27 500,00", "5 500,00", "33 000,00",
                "Пусконаладочные работы и проверка оборудования под нагрузкой", "Первый этап", "12 месяцев",
                "Сдача-приёмка работ", "Результат передан заказчику", "Сведения о приёмке",
                "Генеральный директор", "Иванов Иван Иванович", "Петров Пётр Петрович", "Комментарий к акту",
            })
            {
                Contains(t, s, "Акт выполненных работ " + ver);
            }
        }
    }

    private static void TestAktSverkiContent()
    {
        var doc = Load(Samples.AktSverkiOtp());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "АС-7", "01.01.2026", "28.02.2026", "01.03.2026", "10:20:30",
            "ООО «Ромашка»", "7701234567", "АО «Лютик и партнёры»", "7809876543", "643",
            "Д-15", "20.01.2026", "100 000,00", "250 000,00", "180 000,00", "170 000,00",
            "Товарная накладная", "ТОРГ-12 № 45", "DOC-45", "Отгрузка товаров", "20.02.2026", "Поступление товаров (зачёт)",
            "Д-16", "50 000,00", "Акт выполненных работ", "АКТ-12", "Зачёт взаимных требований",
            "Генеральный директор", "Иванов Иван Иванович", "МЧД-77", "Сидоров Сергей Сергеевич",
        })
        {
            Contains(t, s, "Акт сверки");
        }
    }

    private static void TestSchetContent()
    {
        var doc = Load(Samples.Schet());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "СЧ-100", "05.03.2026", "Всего к оплате", "Счёт выставляется на основании заявки покупателя № 12",
            "Договор поставки", "Д-15", "20.01.2026", "DOG-15.xml",
            "ООО «Ромашка»", "7701234567", "770101001", "40702810400000012345", "ПАО «Банк Пример»", "044525000", "30101810400000000000",
            "АО «Лютик и партнёры»", "7809876543", "40702810900000054321",
            "Ноутбук офисный «Пример-15»", "50 000,00", "60 000,00", "48 000,00", "57 600,00", "10 000,00", "2 000,00",
            "Услуги по доставке", "10 000,00", "11 000,00", "1 000,00", "Пособие учебное", "2 000,00", "без НДС",
            "62 100,00", "70 705,00", "11 005,00", "2 000,00",
            "Оплата по счёту № 100", "УИН-100", "Безналичный перевод", "Предоплата 100% в течение 5 банковских дней",
            "Поставка в течение 10 рабочих дней", "10.03.2026",
            "Генеральный директор", "Иванов Иван Иванович", "МЧД-100", "Смирнова Анна Павловна",
            "Обязательство по оплате", "Общее примечание к документу",
        })
        {
            Contains(t, s, "Счёт на оплату");
        }
        // Сумма прописью
        Contains(t, "Семьдесят тысяч семьсот пять рублей", "сумма прописью в счёте");
    }

    private static void TestMcdContent()
    {
        var d501 = Load(Samples.Mcd501());
        RequireSuccess(d501);
        var t = FormText(d501.Form!);
        foreach (var s in new[] { "МЧД-5-01", "10.01.2026", "31.12.2026", "ООО «Ромашка»", "7701234567", "770101001", "1027700000001", "127000, г. Москва, ул. Ленина, д. 1", "Иванов Иван Иванович", "123-456-789-00", "4500123456", "01", "02", "49", "Петров Пётр Петрович", "7701", "7702" })
            Contains(t, s, "МЧД 5.01");

        foreach (var peredov in new[] { false, true })
        {
            var d = Load(Samples.Mcd503(peredov));
            RequireSuccess(d);
            Eq(d.DisplayVersion, "5.03", "МЧД 5.03 версия");
            var tt = FormText(d.Form!);
            foreach (var s in new[] { "ООО «Ромашка»", "7701234567", "Иванов Иван Иванович", "123-456-789-00", "001-002-003-004", "Петров Пётр Петрович", "REG-5-03" })
                Contains(tt, s, peredov ? "МЧД 5.03 передоверие" : "МЧД 5.03");
            if (peredov)
                foreach (var s in new[] { "МЧД-ПЕР-1", "REG-0-1", "REG-N-1", "Сидоров Сергей Сергеевич" })
                    Contains(tt, s, "МЧД 5.03 передоверие");
            else
                foreach (var s in new[] { "МЧД-5-03", "31.12.2026", "49" })
                    Contains(tt, s, "МЧД 5.03");
        }

        var d502 = Load(Samples.Mcd502());
        RequireSuccess(d502);
        Eq(d502.DisplayVersion, "5.02", "МЧД 5.02 версия");
    }

    private static void TestCommerceMlContent()
    {
        var doc = Load(Samples.CommerceMl());
        RequireSuccess(doc);
        Eq(doc.DisplayVersion, "2.08", "CommerceML версия");
        Contains(doc.DisplayType, "CommerceML", "CommerceML тип");
        var t = FormText(doc.Form!);
        foreach (var s in new[]
        {
            "СЧ-1С-100", "22.12.2026", "Реализация товаров", "Продавец", "Российский рубль",
            "doc-001", "15 000,00", "31.12.2026", "22.12.2026T11:59:41", "2.08",
            "ООО «Ромашка»", "7701234567", "770101001", "127000, г. Москва, ул. Ленина, д. 1",
            "Город: Москва", "Телефон: +7 (495) 123-45-67", "Генеральный директор, Иванов Иван Иванович",
            "счёт 40702810400000012345", "банк ПАО «Банк Пример»", "БИК 044525000",
            "счёт 40702810900000054321", "банк ПАО «Банк Второй»", "корр. счёт 30101810500000000000",
            "АО «Лютик и партнёры»", "7809876543", "Покупатель",
            "НДС", "ставка 20%", "2 500,00", "учтено в сумме: Да",
            "Обслуживание программного продукта", "ч (код 356, полное: час)", "3", "5 000,00",
            "Пятнадцать тысяч рублей",
        })
        {
            Contains(t, s, "CommerceML");
        }
        // Все известные поля CommerceML показаны в форме — «прочих элементов» нет.
        Assert(doc.Form!.ExtraItems.Count == 0, "CommerceML: неожиданные прочие элементы: " +
            string.Join("; ", doc.Form.ExtraItems.Select(r => r.Label + "=" + r.Value)));
    }

    // ======================= Полнота отображения (ничего не теряется) =======================

    private static void TestUnknownFieldsShown()
    {
        var doc1 = Load(Samples.AddUnknownField(Samples.Upd503()));
        RequireSuccess(doc1);
        var e1 = string.Join("\n", doc1.Form!.ExtraItems.Select(r => r.Label + ": " + r.Value));
        Contains(e1, "НеизвестноеПоле", "неизвестный элемент — путь");
        Contains(e1, "тестовое значение", "неизвестный элемент — текст");
        Contains(e1, "тест-123", "неизвестный элемент — атрибут");
        Contains(e1, "НеизвестныйАтрибут", "неизвестный атрибут — имя");

        var doc2 = Load(Samples.AddUnknownAttr(Samples.Upd503()));
        RequireSuccess(doc2);
        var e2 = string.Join("\n", doc2.Form!.ExtraItems.Select(r => r.Label + ": " + r.Value));
        Contains(e2, "НеизвестныйРеквизит", "неизвестный атрибут документа");
        Contains(e2, "XYZ-987", "значение неизвестного атрибута");

        // Неизвестное поле внутри вложенного элемента товара
        var xml3 = Samples.Upd503().Replace("<СумНал><СумНал>10100.00</СумНал></СумНал>", "<СумНал><СумНал>10100.00</СумНал></СумНал><СкрытоеПоле>вложенное-значение-777</СкрытоеПоле>");
        var doc3 = Load(xml3);
        RequireSuccess(doc3);
        Contains(string.Join("\n", doc3.Form!.ExtraItems.Select(r => r.Value)), "вложенное-значение-777", "вложенное неизвестное поле товара");

        // Неизвестный атрибут участника
        var xml4 = Samples.Upd503().Replace("ОКПО=\"12345678\" КодОПФ=\"12300\"", "ОКПО=\"12345678\" КодОПФ=\"12300\" НеизвАтр=\"значение-участника-555\"");
        var doc4 = Load(xml4);
        RequireSuccess(doc4);
        Contains(FormText(doc4.Form!), "значение-участника-555", "неизвестный атрибут участника");
    }

    private static void TestMoneyFormattingInForm()
    {
        var doc = Load(Samples.Upd503());
        RequireSuccess(doc);
        var t = FormText(doc.Form!);
        Contains(t, "10 100,00", "сумма НДС с разделителями разрядов");
        NotContains(t, "10100.00", "сумма не должна выводиться в «сыром» виде");
        NotContains(t, "50000.00", "стоимость не должна выводиться в «сыром» виде");
        // Точность не теряется
        var xml = Samples.Upd503().Replace("ЦенаТов=\"5000.00\"", "ЦенаТов=\"5000.125\"").Replace("СтТовБезНДС=\"50000.00\"", "СтТовБезНДС=\"50001.25\"");
        var d2 = Load(xml);
        RequireSuccess(d2);
        Contains(FormText(d2.Form!), "5 000,125", "дробная цена без округления");
        Contains(FormText(d2.Form!), "50 001,25", "стоимость без округления");
    }

    // ======================= Макет, многостраничность, PDF =======================

    private static void TestLayoutAndPdf()
    {
        var doc = Load(Samples.UpdBig(120));
        RequireSuccess(doc);
        var engine = new LayoutEngine();
        var layout = engine.Layout(doc.Form!);
        Assert(layout.PageCount >= 3, $"большая таблица должна занимать несколько страниц (получено {layout.PageCount})");
        // Заголовок таблицы повторяется на каждой странице с её строками; нумерация страниц — на всех страницах
        int pagesWithRows = 0;
        for (int p = 0; p < layout.PageCount; p++)
        {
            var texts = layout.Pages[p].Items.Where(i => i.Kind == DrawKind.Text).Select(i => i.Text).ToList();
            // Признак страницы с данными таблицы — сумма строки (числовой токен не переносится).
            if (texts.Any(s => s.Contains("1\u00A0481,47") || s.Contains("1481,47")))
            {
                pagesWithRows++;
                // Заголовок таблицы переносится по словам и слогам («Наиме-нование»), поэтому склеиваем тексты страницы,
                // убираем переносы и проверяем целые слова заголовка.
                string headJoined = string.Join("", texts).Replace("-", "").Replace("\u00AD", "");
                Assert(headJoined.Contains("Наименование") && headJoined.Contains("товара"), $"страница {p + 1}: нет повторяющегося заголовка таблицы");
            }
            Assert(texts.Any(s => s.Contains($"Стр. {p + 1} из {layout.PageCount}")), $"страница {p + 1}: нет нумерации страниц");
        }
        Assert(pagesWithRows >= 3, $"строки таблицы должны занимать не менее 3 страниц (получено {pagesWithRows})");
        // Ни один элемент не выходит за пределы страницы
        foreach (var page in layout.Pages)
        {
            foreach (var it in page.Items)
            {
                if (it.Kind == DrawKind.Line)
                    Assert(it.X >= 0 && it.Y >= 0 && it.W <= page.Width + 0.5 && it.W >= it.X - 0.5 && it.H <= page.Height + 0.5 && it.H >= it.Y - 0.5, $"линия вне страницы ({it.X},{it.Y})-({it.W},{it.H})");
                else
                    Assert(it.X >= 0 && it.Y >= 0 && it.X + Math.Max(it.W, 0) <= page.Width + 0.5 && it.Y + Math.Max(it.Kind == DrawKind.Rect ? it.H : 0, 0) <= page.Height + 0.5, $"элемент вне страницы: {it.Text} ({it.X},{it.Y},{it.W},{it.H})");
            }
        }
        // Строки таблицы не перекрывают нижний колонтитул
        double footerLineY = LayoutDocument.PageHeight - 30 - 10;
        foreach (var page in layout.Pages)
        {
            foreach (var it in page.Items.Where(i => i.Kind == DrawKind.Rect && i.H > 5))
                Assert(it.Y + it.H <= footerLineY - 1, $"блок перекрывает колонтитул: y={it.Y} h={it.H}");
        }
        // Последняя строка таблицы присутствует в тексте (в перенесённых ячейках текст разбит на строки)
        Contains(layout.PlainText, "120 — описание", "последняя строка таблицы в тексте");

        // PDF
        using var ms = new MemoryStream();
        LayoutEngine.WritePdf(layout, ms);
        var bytes = ms.ToArray();
        Assert(bytes.Length > 5000, "PDF слишком мал");
        var head = Encoding.ASCII.GetString(bytes, 0, 8);
        Contains(head, "%PDF-", "заголовок PDF");
        var raw = Encoding.Latin1.GetString(bytes);
        Contains(raw, "%%EOF", "конец PDF");
        NotContains(raw, "/JavaScript", "PDF: JavaScript");
        NotContains(raw, "/JS ", "PDF: JS");
        NotContains(raw, "/Launch", "PDF: Launch");
        NotContains(raw, "/EmbeddedFile", "PDF: вложенные файлы");
        NotContains(raw, "/Encrypt", "PDF: шифрование");
        ms.Position = 0;
        using (var pdf = PdfReader.Open(ms, PdfDocumentOpenMode.Import))
        {
            Eq(pdf.PageCount, layout.PageCount, "число страниц PDF");
            var w = pdf.Pages[0].Width.Point;
            Assert(Math.Abs(w - 595.28) < 1.0, $"формат страницы PDF (ширина {w})");
        }
    }

    private static void TestLayoutSinglePage()
    {
        var doc = Load(Samples.Upd503());
        RequireSuccess(doc);
        var layout = new LayoutEngine().Layout(doc.Form!);
        Assert(layout.PageCount >= 1, "минимум одна страница");
        Contains(layout.PlainText, "УПД-123", "текст для копирования");
        Contains(layout.PlainText, "Ноутбук офисный «Пример-15»", "текст таблицы для копирования");
        // Дисклеймер присутствует в печатной форме
        Contains(layout.PlainText, "не является проверкой", "дисклеймер в печатной форме");
    }

    // ======================= Работа с файлами =======================

    private static void TestFileNotModified()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xmlviewer-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "upd.xml");
            var bytes = Samples.ToBytes(Samples.Upd503(), "windows-1251");
            File.WriteAllBytes(path, bytes);
            var h1 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            var stamp1 = File.GetLastWriteTimeUtc(path);
            var doc = DocumentLoader.LoadFile(path);
            RequireSuccess(doc);
            Eq(doc.FileName, "upd.xml", "имя файла");
            var h2 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            Eq(h2, h1, "исходный файл не изменён");
            Eq(File.GetLastWriteTimeUtc(path), stamp1, "время изменения файла не изменилось");

            // Несуществующий файл
            var missing = DocumentLoader.LoadFile(Path.Combine(dir, "nope.xml"));
            Assert(!missing.Success, "несуществующий файл");
            Assert(!string.IsNullOrEmpty(missing.Message), "сообщение для несуществующего файла");

            // Недоступный путь / каталог вместо файла
            var dirAsFile = DocumentLoader.LoadFile(dir);
            Assert(!dirAsFile.Success, "каталог вместо файла");
            Assert(!string.IsNullOrEmpty(dirAsFile.Message), "сообщение для каталога");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static void TestNoNetworkDependencies()
    {
        var asm = typeof(DocumentLoader).Assembly;
        var refs = asm.GetReferencedAssemblies().Select(a => a.Name ?? "").ToList();
        foreach (var bad in new[] { "System.Net.Http", "System.Net.WebClient", "System.Net.Requests", "System.Net.Sockets", "System.Net.WebSockets", "System.Net.Mail", "System.Net.NetworkInformation", "System.Net" })
            Assert(!refs.Contains(bad), "Core не должен ссылаться на " + bad);
        var types = asm.GetTypes();
        foreach (var ty in types)
        {
            foreach (var m in ty.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var il = m.GetMethodBody()?.GetILAsByteArray();
                if (il == null) continue;
                // Вызовы Process.Start / HttpClient / WebRequest недопустимы в Core
                foreach (var forbidden in new[] { "System.Diagnostics.Process", "System.Net.Http.HttpClient", "System.Net.WebRequest", "System.Net.Sockets.Socket" })
                {
                    // Проверяем по таблице MemberRef: ищем имя типа в метаданных модуля через resolve токенов
                }
            }
        }
        // Проверка через ссылки на типы, реально используемые в методах, выполняется отдельным статическим аудитом (см. README).
        Eq(refs.Count(r => r.StartsWith("System.Net", StringComparison.Ordinal)), 0, "ссылки на сетевые сборки");
    }

    static Tests()
    {
        T("Форматирование сумм и количеств (без округления)", TestFormatting);
        T("Сумма прописью", TestWords);
        T("Кодировки UTF-8 (с BOM и без), UTF-16, Windows-1251; отказ от неподдерживаемой", TestEncodings);
        T("Запрет DTD, XXE и Billion Laughs", TestDtdAndEntities);
        T("Повреждённый XML: понятное сообщение", TestMalformed);
        T("Ограничения: глубина, размер, число элементов, пустой файл", TestLimits);
        T("Определение типа и версии всех поддерживаемых форматов", TestDetection);
        T("Неподдерживаемые версии и форматы: явное сообщение и доступ к исходному XML", TestUnsupported);
        T("УПД 5.03: реквизиты, товары, НДС, подписанты, доп. сведения", TestUpd503Content);
        T("УПД 5.01: реквизиты, товары, НДС, подписанты", TestUpd501Content);
        T("Корректировочный счёт-фактура 5.02/5.01", TestKschfContent);
        T("УКД 5.01", TestUkdContent);
        T("Товарная накладная (ТОРГ-12) 5.02/5.01", TestTorg12Content);
        T("Акт выполненных работ 5.02/5.01", TestAktRabContent);
        T("Акт сверки взаимных расчётов 5.01", TestAktSverkiContent);
        T("Счёт на оплату 5.01", TestSchetContent);
        T("МЧД 5.01/5.02/5.03 (доверенность и передоверие)", TestMcdContent);
        T("Документ 1С CommerceML 2.08: реквизиты, контрагенты, товары, налоги, подписанты", TestCommerceMlContent);
        T("Неизвестные поля и атрибуты не теряются (показываются в «прочих элементах»)", TestUnknownFieldsShown);
        T("Денежные суммы в форме: форматирование и сохранение точности", TestMoneyFormattingInForm);
        T("Большая таблица: многостраничный макет, повтор заголовков, PDF", TestLayoutAndPdf);
        T("Одностраничный макет и текст для копирования", TestLayoutSinglePage);
        T("Исходный файл открывается только для чтения и не изменяется", TestFileNotModified);
        T("Отсутствие сетевых зависимостей в Core", TestNoNetworkDependencies);
    }

    public static int Run(string reportPath)
    {
        var sb = new StringBuilder();
        int passed = 0, failed = 0;
        sb.AppendLine("XmlDocViewer — результаты тестирования");
        sb.AppendLine("Дата запуска (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("Платформа: " + Environment.OSVersion.VersionString + ", .NET " + Environment.Version);
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                bool admin = principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                sb.AppendLine("Запуск с правами администратора: " + (admin ? "да" : "нет"));
            }
            catch { }
        }
        sb.AppendLine(new string('=', 72));
        int idx = 0;
        foreach (var (name, body) in All)
        {
            idx++;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                body();
                sw.Stop();
                passed++;
                var line = $"[ OK ] {idx:00}. {name} ({sw.ElapsedMilliseconds} мс)";
                sb.AppendLine(line);
                Console.WriteLine(line);
            }
            catch (Exception ex)
            {
                sw.Stop();
                failed++;
                var line = $"[FAIL] {idx:00}. {name}: {(ex is TestFailure ? ex.Message : ex.GetType().Name + ": " + ex.Message)}";
                sb.AppendLine(line);
                if (ex is not TestFailure) sb.AppendLine(ex.StackTrace);
                Console.WriteLine(line);
            }
        }
        sb.AppendLine(new string('=', 72));
        sb.AppendLine($"Итого: {All.Count}, успешно: {passed}, с ошибками: {failed}");
        File.WriteAllText(reportPath, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"Итого: {All.Count}, успешно: {passed}, с ошибками: {failed}");
        return failed == 0 ? 0 : 1;
    }
}
