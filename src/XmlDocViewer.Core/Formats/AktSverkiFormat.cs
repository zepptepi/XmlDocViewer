using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма акта сверки взаимных расчётов (формат 972_01/972_02, версия 5.01).</summary>
public sealed class AktSverkiFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "akt-sverki-972";
    public string DisplayName => "Акт сверки взаимных расчётов";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        if (doc == null) return false;
        if (id.Knd == "1110333") return true; // ответ получателя (акт сверки)
        return doc.Child("СвДокКрАкт") != null || (doc.Child("ТаблАкт") != null && id.Knd == "1110332");
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        if (id.Knd == "1110333")
            return doc.Child("ИдИнфОтпр") != null && doc.Child("ТаблАкт") != null && doc.Child("Подписант") != null;
        var sv = doc.Child("СвДокКрАкт");
        return sv != null && sv.Child("СвОтпр") != null && sv.Child("СвПол") != null && doc.Child("ТаблАкт") != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var root = c.Root;
        var isOtvet = c.Root.Attr("ПризнРазн") != null || c.Root.Child("Документ")?.Attr("КНД") == "1110333";
        var form = c.Form;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");

        if (isOtvet) BuildOtvet(c, form, root, doc, version, knd);
        else BuildOtprav(c, form, root, doc, version, knd);

        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static void BuildOtprav(FormatContext c, PrintForm form, XmlElem root, XmlElem doc, string? version, string? knd)
    {
        var dateInf = H.AN(c, doc, "ДатаИнфОтпр");
        var vremInf = H.AN(c, doc, "ВрИнфОтпр");
        var dateNach = H.AN(c, doc, "ДатаНачПер");
        var dateOk = H.AN(c, doc, "ДатаОкПер");
        var nomAkt = H.AN(c, doc, "НомерАкт");

        var sv = H.Kid(c, doc, "СвДокКрАкт") ?? throw new FormatException("В документе отсутствует блок «СвДокКрАкт».");
        var kodOkv = H.AN(c, sv, "КодОКВ");
        var otpr = Participants.Read(c, H.Kid(c, sv, "СвОтпр"));
        var pol = Participants.Read(c, H.Kid(c, sv, "СвПол"));

        form.Title = "Акт сверки взаимных расчётов" + (nomAkt != null ? " № " + nomAkt : "") + (dateNach != null || dateOk != null ? " за период " + (dateNach ?? "—") + " — " + (dateOk ?? "—") : "");
        form.Subtitle = "Печатная форма акта сверки взаимных расчётов";
        form.FormCaption = $"Акт сверки взаимных расчётов, формат {version}";

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        Blocks.RN(req, "Номер акта", nomAkt);
        Blocks.RN(req, "Период: с", dateNach);
        Blocks.RN(req, "по", dateOk);
        Blocks.RN(req, "Код валюты (КодОКВ)", kodOkv);
        req.Items.Add(new Requisite("Отправитель (СвОтпр)", otpr != null ? Torg12Format.PartyLine(otpr) : Formatting.Fmt.Empty));
        req.Items.Add(new Requisite("Получатель (СвПол)", pol != null ? Torg12Format.PartyLine(pol) : Formatting.Fmt.Empty));
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        form.Blocks.Add(req);

        var tabl = H.Kid(c, doc, "ТаблАкт") ?? throw new FormatException("В документе отсутствует таблица «ТаблАкт».");
        var totals = ReadTotals(c, tabl);
        form.Blocks.Add(TotalsBlock("Итоги по акту (ТаблАкт)", totals));

        var tb = new TableBlock
        {
            Title = "Содержание акта сверки (договоры, документы, операции)",
            FontSize = 7.5,
            EmptyText = "Данные о договорах и операциях в акте отсутствуют.",
        };
        tb.Columns.Add(new TableColumn { Header = "Договор / документ / операция", Weight = 5.6 });
        tb.Columns.Add(new TableColumn { Header = "Сальдо начальное, дебет", Weight = 1.1, Align = TextAlign.Right });
        tb.Columns.Add(new TableColumn { Header = "Сальдо начальное, кредит", Weight = 1.1, Align = TextAlign.Right });
        tb.Columns.Add(new TableColumn { Header = "Обороты, дебет", Weight = 1.1, Align = TextAlign.Right });
        tb.Columns.Add(new TableColumn { Header = "Обороты, кредит", Weight = 1.1, Align = TextAlign.Right });
        tb.Columns.Add(new TableColumn { Header = "Сальдо конечное, дебет", Weight = 1.1, Align = TextAlign.Right });
        tb.Columns.Add(new TableColumn { Header = "Сальдо конечное, кредит", Weight = 1.1, Align = TextAlign.Right });

        foreach (var dog in H.Kids(c, tabl, "ДогСв"))
        {
            var idDog = H.AN(c, dog, "ИдДог");
            var opis = H.AN(c, dog, "ОписТипДог");
            var nomDog = H.AN(c, dog, "НомДог");
            var datDog = H.AN(c, dog, "ДатаДог");
            var head = "Договор: " + Common.NonEmpty(opis, nomDog != null ? "№ " + nomDog : null, datDog != null ? "от " + datDog : null, idDog != null ? "ид. " + idDog : null);
            tb.Rows.Add(HeaderRow(head, ReadTotals(c, dog)));
            foreach (var dk in H.Kids(c, dog, "ДокСв"))
            {
                var naim = H.AN(c, dk, "НаимДок");
                var nom = H.AN(c, dk, "НомДок");
                var dat = H.AN(c, dk, "ДатаДок");
                var idDok = H.AN(c, dk, "ИдДок");
                var dop = H.AN(c, dk, "ДопИнф");
                var dtxt = "  Документ: " + Common.NonEmpty(naim, nom != null ? "№ " + nom : null, dat != null ? "от " + dat : null, idDok != null ? "ид. " + idDok : null, dop);
                tb.Rows.Add(new TableRow { Cells = { new TableCell(dtxt, 7, bold: false) } });
                foreach (var op in H.Kids(c, dk, "СвОпер"))
                {
                    var r = new TableRow();
                    var nomStr = H.AN(c, op, "НомСтр");
                    var d = H.AN(c, op, "ДатаОпер");
                    var n = H.AN(c, op, "НаимОпер");
                    r.Cells.Add(Blocks.C("    " + nomStr + ". " + (d ?? "") + " " + (n ?? "")));
                    r.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, op, "СумДебет")), align: TextAlign.Right));
                    r.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, op, "СумКредит")), align: TextAlign.Right));
                    r.Cells.Add(new TableCell("", 4));
                    tb.Rows.Add(r);
                }
            }
        }
        form.Blocks.Add(tb);

        // Подписанты (один или несколько).
        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, doc, "Подписант"))
        {
            var s = Signers.ReadWithFio(c, e);
            s.Details.Add("Область полномочий / статус подписанта: " + Formatting.Fmt.OrDash(H.AN(c, e, "СтатПодп")));
            signers.Add(s);
        }
        KschfFormat.AddSignersTable(form, signers);

        Blocks.AddPartyExtra(c, "Отправитель", otpr);
        Blocks.AddPartyExtra(c, "Получатель", pol);
    }

    private static void BuildOtvet(FormatContext c, PrintForm form, XmlElem root, XmlElem doc, string? version, string? knd)
    {
        var dateInf = H.AN(c, doc, "ДатаИнфПол");
        var vremInf = H.AN(c, doc, "ВрИнфПол");
        var priznRazn = H.AN(c, root, "ПризнРазн");
        // ИдИнфОтпр.
        string? idFile = null, datFile = null, vremFile = null;
        var epCount = 0;
        var idEl = H.Kid(c, doc, "ИдИнфОтпр");
        if (idEl != null)
        {
            idFile = H.AN(c, idEl, "ИдФайлИнфОтпр");
            datFile = H.AN(c, idEl, "ДатФайлИнфОтпр");
            vremFile = H.AN(c, idEl, "ВрФайлИнфОтпр");
            foreach (var ep in H.Kids(c, idEl, "ЭП")) { epCount++; H.T(c, ep); }
        }

        form.Title = "Акт сверки взаимных расчётов (ответ получателя)";
        form.Subtitle = "Печатная форма ответа получателя на акт сверки взаимных расчётов";
        form.FormCaption = $"Ответ получателя на акт сверки, формат {version}";

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.3);
        Blocks.RN(req, "Признак наличия разногласий (ПризнРазн)", priznRazn);
        if (idFile != null || datFile != null || vremFile != null)
            req.Items.Add(new Requisite("Идентификатор файла-акта отправителя (ИдИнфОтпр)", Common.NonEmpty(idFile != null ? "ИдФайлИнфОтпр: " + idFile : null, datFile != null ? "дата " + datFile : null, vremFile != null ? "время " + vremFile : null) ?? Formatting.Fmt.Empty));
        if (epCount > 0) req.Items.Add(new Requisite("Электронная подпись (ЭП)", $"в файле присутствует {epCount} элемент(ов) ЭП; содержимое подписи в печатной форме не воспроизводится"));
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        form.Blocks.Add(req);

        var tabl = H.Kid(c, doc, "ТаблАкт");
        if (tabl != null)
        {
            form.Blocks.Add(TotalsBlock("Итоги по акту (ТаблАкт)", ReadTotals(c, tabl, includeRash: true)));
            var tb = new TableBlock
            {
                Title = "Содержание акта сверки (с учётом разногласий получателя)",
                FontSize = 7.5,
                EmptyText = "Данные о договорах и операциях в акте отсутствуют.",
            };
            tb.Columns.Add(new TableColumn { Header = "Договор / документ / операция", Weight = 5.0 });
            tb.Columns.Add(new TableColumn { Header = "Сальдо нач., дебет", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Сальдо нач., кредит", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Оборот, дебет", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Оборот, кредит", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Сальдо конеч., дебет", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Сальдо конеч., кредит", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Итог расхождений, дебет", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Итог расхождений, кредит", Weight = 1.05, Align = TextAlign.Right });
            tb.Columns.Add(new TableColumn { Header = "Доп. инф.", Weight = 1.4 });

            foreach (var dog in H.Kids(c, tabl, "ДогСв"))
            {
                var head = "Договор: " + Common.NonEmpty(H.AN(c, dog, "ОписТипДог"), H.AN(c, dog, "НомДог") is { } nd ? "№ " + nd : null, H.AN(c, dog, "ДатаДог") is { } dd ? "от " + dd : null, H.AN(c, dog, "ИдДог") is { } id ? "ид. " + id : null);
                tb.Rows.Add(HeaderRowRash(head, ReadTotals(c, dog, includeRash: true), H.AN(c, dog, "ДопИнф"), 10));
                foreach (var dk in H.Kids(c, dog, "ДокСв"))
                {
                    var dtxt = "  Документ: " + Common.NonEmpty(H.AN(c, dk, "НаимДок"), H.AN(c, dk, "НомДок") is { } n1 ? "№ " + n1 : null, H.AN(c, dk, "ДатаДок") is { } d1 ? "от " + d1 : null, H.AN(c, dk, "ИдДок") is { } i1 ? "ид. " + i1 : null, H.AN(c, dk, "ДопИнф"));
                    var rr = new TableRow { Cells = { new TableCell(dtxt, 9) } };
                    var rash = H.AN(c, dk, "ИтогоРасх");
                    if (rash != null) rr.Cells.Add(Blocks.C("Расхождение: " + Formatting.Fmt.Money(rash)));
                    else rr.Cells.Add(Blocks.C(""));
                    tb.Rows.Add(rr);
                    foreach (var op in H.Kids(c, dk, "СвОпер"))
                    {
                        var r = new TableRow();
                        r.Cells.Add(Blocks.C("    " + (H.AN(c, op, "НомСтр") ?? "") + ". " + (H.AN(c, op, "ДатаОпер") ?? "") + " " + (H.AN(c, op, "НаимОпер") ?? "")));
                        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, op, "СумДебет")), align: TextAlign.Right));
                        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, op, "СумКредит")), align: TextAlign.Right));
                        r.Cells.Add(new TableCell("", 7));
                        r.Cells.Add(Blocks.C(H.AN(c, op, "ДопИнф") ?? ""));
                        tb.Rows.Add(r);
                    }
                }
            }
            form.Blocks.Add(tb);
        }

        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, doc, "Подписант"))
        {
            var s = Signers.ReadWithFio(c, e);
            s.Details.Add("Область полномочий / статус подписанта: " + Formatting.Fmt.OrDash(H.AN(c, e, "СтатПодп")));
            signers.Add(s);
        }
        KschfFormat.AddSignersTable(form, signers);
    }

    private sealed class Totals
    {
        public string? NachDeb, NachKred, OborDeb, OborKred, KonDeb, KonKred, RashDeb, RashKred, Dop;
    }

    private static Totals ReadTotals(FormatContext c, XmlElem e, bool includeRash = false)
    {
        var t = new Totals
        {
            NachDeb = H.AN(c, e, "СальдоНачДеб"),
            NachKred = H.AN(c, e, "СальдоНачКр"),
            OborDeb = H.AN(c, e, "ОборотДеб"),
            OborKred = H.AN(c, e, "ОборотКр"),
            KonDeb = H.AN(c, e, "СальдоКонДеб"),
            KonKred = H.AN(c, e, "СальдоКонКр"),
            Dop = H.AN(c, e, "ДопИнф"),
        };
        if (includeRash)
        {
            t.RashDeb = H.AN(c, e, "ИтогоРасхДеб");
            t.RashKred = H.AN(c, e, "ИтогоРасхКр");
        }
        return t;
    }

    private static RequisitesBlock TotalsBlock(string title, Totals t)
    {
        var b = Blocks.Req(title, boxed: true, fontSize: 9.0, labelWidth: 0.4);
        Blocks.R(b, "Сальдо начальное, дебет", Formatting.Fmt.Money(t.NachDeb));
        Blocks.R(b, "Сальдо начальное, кредит", Formatting.Fmt.Money(t.NachKred));
        Blocks.R(b, "Обороты за период, дебет", Formatting.Fmt.Money(t.OborDeb));
        Blocks.R(b, "Обороты за период, кредит", Formatting.Fmt.Money(t.OborKred));
        Blocks.R(b, "Сальдо конечное, дебет", Formatting.Fmt.Money(t.KonDeb));
        Blocks.R(b, "Сальдо конечное, кредит", Formatting.Fmt.Money(t.KonKred));
        if (t.RashDeb != null) Blocks.RN(b, "Итого расхождений, дебет", Formatting.Fmt.Money(t.RashDeb));
        if (t.RashKred != null) Blocks.RN(b, "Итого расхождений, кредит", Formatting.Fmt.Money(t.RashKred));
        if (t.Dop != null) Blocks.RN(b, "Дополнительная информация", t.Dop);
        return b;
    }

    private static TableRow HeaderRow(string title, Totals t)
    {
        var r = new TableRow { Bold = true, IsTotal = true };
        r.Cells.Add(Blocks.C(title, bold: true));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.NachDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.NachKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.OborDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.OborKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.KonDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.KonKred), bold: true, align: TextAlign.Right));
        return r;
    }

    private static TableRow HeaderRowRash(string title, Totals t, string? dop, int cols)
    {
        var r = new TableRow { Bold = true, IsTotal = true };
        r.Cells.Add(Blocks.C(title, bold: true));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.NachDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.NachKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.OborDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.OborKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.KonDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.KonKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.RashDeb), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(Formatting.Fmt.Money(t.RashKred), bold: true, align: TextAlign.Right));
        r.Cells.Add(Blocks.C(dop ?? ""));
        return r;
    }
}
