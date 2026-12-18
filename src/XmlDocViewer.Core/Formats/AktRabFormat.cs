using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма акта выполненных работ (формат 990_01, версии 5.01/5.02).</summary>
public sealed class AktRabFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "akt-rab-990-01";
    public string DisplayName => "Акт выполненных работ";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01", "5.02" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        return doc != null && doc.Child("СвДокПРУ") != null;
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        var s = doc.Child("СвДокПРУ");
        return s != null && s.Child("ИдентДок") != null && s.Child("СодФХЖ1") != null && s.Child("СодФХЖ1")!.Child("ОписРабот") != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");
        var dateInf = H.AN(c, doc, "ДатаИнфИсп");
        var vremInf = H.AN(c, doc, "ВремИнфИсп");
        var naimekSub = H.AN(c, doc, "НаимЭконСубСост");
        var osnDover = H.AN(c, doc, "ОснДоверОргСост");

        var svUch = H.Kid(c, root, "СвУчДокОбор");
        var edo = new List<string>();
        if (svUch != null)
        {
            var io = H.AN(c, svUch, "ИдОтпр"); if (io != null) edo.Add("ИдОтпр: " + io);
            var ip = H.AN(c, svUch, "ИдПол"); if (ip != null) edo.Add("ИдПол: " + ip);
            var oe = H.Kid(c, svUch, "СвОЭДОтпр");
            if (oe != null) edo.Add("Оператор ЭДО: " + Common.NonEmpty(H.AN(c, oe, "НаимОрг"), H.AN(c, oe, "ИННЮЛ") is { } i ? "ИНН " + i : null, H.AN(c, oe, "ИдЭДО") is { } e ? "ИдЭДО " + e : null));
        }

        var s = H.Kid(c, doc, "СвДокПРУ") ?? throw new FormatException("В документе отсутствует блок «СвДокПРУ».");
        var naimDok = H.Kid(c, s, "НаимДок");
        string? poFact = null, naimDokOpr = null;
        if (naimDok != null) { poFact = H.AN(c, naimDok, "ПоФактХЖ"); naimDokOpr = H.AN(c, naimDok, "НаимДокОпр"); }
        var ident = H.Kid(c, s, "ИдентДок");
        string? nomDok = null, datDok = null;
        if (ident != null) { nomDok = H.AN(c, ident, "НомДокПРУ"); datDok = H.AN(c, ident, "ДатаДокПРУ"); }
        var ispr = H.Kid(c, s, "ИспрДокПРУ");
        string? nomIspr = null, datIspr = null;
        if (ispr != null) { nomIspr = H.AN(c, ispr, "НомИспрДокПРУ"); datIspr = H.AN(c, ispr, "ДатаИспрДокПРУ"); }
        var den = H.Kid(c, s, "ДенИзм");
        string? kodOkv = null, naimOkv = null, kurs = null;
        if (den != null) { kodOkv = H.AN(c, den, "КодОКВ"); naimOkv = H.AN(c, den, "НаимОКВ"); kurs = H.AN(c, den, "КурсВал"); }

        var s1 = H.Kid(c, s, "СодФХЖ1") ?? throw new FormatException("В документе отсутствует блок «СодФХЖ1».");
        var zag = H.Kid(c, s1, "ЗагСодОпер");
        string? zagText = zag != null ? H.T(c, zag) : null;
        var ispoln = Participants.Read(c, H.Kid(c, s1, "Исполнитель"));
        var zakaz = Participants.Read(c, H.Kid(c, s1, "Заказчик"));
        var osnParts = new List<string>();
        foreach (var e in H.Kids(c, s1, "Основание")) { var o = Common.Osnovanie(c, e); if (o != null) osnParts.Add(o); }
        var igoEl = H.Kid(c, s1, "ИдГосКон");
        var idGosKon = igoEl != null ? H.T(c, igoEl) : null;
        var vidOperEl = H.Kid(c, s1, "ВидОперации");
        var vidOper = vidOperEl != null ? H.T(c, vidOperEl) : null;
        var inf1 = new List<string>();
        var infEl = H.Kid(c, s1, "ИнфПолФХЖ1");
        if (infEl != null)
        {
            var idf = H.AN(c, infEl, "ИдФайлИнфПол"); if (idf != null) inf1.Add("ИдФайлИнфПол: " + idf);
            inf1.AddRange(Common.TextInfos(c, infEl, "ТекстИнф"));
        }

        var typeDoc = "Акт выполненных работ";
        form.Title = typeDoc + (nomDok != null ? " № " + nomDok + (datDok != null ? " от " + datDok : "") : "");
        form.Subtitle = "Печатная форма акта выполненных работ (сдачи-приёмки)";
        form.FormCaption = $"{typeDoc}, формат {version}";

        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
        Blocks.RN(header, "Акт №", nomDok);
        Blocks.RN(header, "от", datDok);
        if (nomIspr != null || datIspr != null) header.Items.Add(new Requisite("Исправление", "№ " + Formatting.Fmt.OrDash(nomIspr) + " от " + Formatting.Fmt.OrDash(datIspr)));
        Blocks.RN(header, "Содержание операции (ЗагСодОпер)", zagText);
        Blocks.RN(header, "Наименование документа (НаимДокОпр)", naimDokOpr);
        Blocks.RN(header, "Наименование документа по факту хозяйственной жизни (ПоФактХЖ)", poFact);
        form.Blocks.Add(header);

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        Blocks.R(req, "Исполнитель", ispoln != null ? Torg12Format.PartyLine(ispoln) : null);
        Blocks.R(req, "Заказчик", zakaz != null ? Torg12Format.PartyLine(zakaz) : null);
        Blocks.R(req, "Основание", osnParts.Count > 0 ? string.Join("; ", osnParts) : null);
        Blocks.R(req, "Валюта", Common.NonEmpty(naimOkv, kodOkv != null ? "код " + kodOkv : null, kurs != null ? "курс " + kurs : null));
        if (idGosKon != null) Blocks.RN(req, "Идентификатор государственного контракта", idGosKon);
        if (vidOper != null) Blocks.RN(req, "Вид операции", vidOper);
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (naimekSub != null) Blocks.RN(req, "Составитель документа (НаимЭконСубСост)", naimekSub);
        if (osnDover != null) Blocks.RN(req, "Основание полномочий составителя (ОснДоверОргСост)", osnDover);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        if (edo.Count > 0) Blocks.RN(req, "Сведения об ЭДО", string.Join("; ", edo));
        if (inf1.Count > 0) Blocks.RN(req, "Дополнительная информация (ИнфПолФХЖ1)", string.Join("; ", inf1));
        form.Blocks.Add(req);

        // Таблицы работ (ОписРабот может быть несколько).
        int idx = 0;
        foreach (var op in H.Kids(c, s1, "ОписРабот"))
        {
            idx++;
            var nach = H.AN(c, op, "НачРабот");
            var kon = H.AN(c, op, "КонРабот");
            var stBezIt = H.AN(c, op, "СтБезНДСИт");
            var sumNdsIt = H.AN(c, op, "СумНДСИт");
            var stUchIt = H.AN(c, op, "СтУчНДСИт");

            var t = new TableBlock { Title = "Перечень выполненных работ" + (idx > 1 ? " (раздел " + idx + ")" : ""), FontSize = 7.5, EmptyText = "Строки работ отсутствуют." };
            void Col(string h, double w, TextAlign a = TextAlign.Left) => t.Columns.Add(new TableColumn { Header = h, Weight = w, Align = a });
            Col("№", 0.4, TextAlign.Center);
            Col("Наименование работ (описание)", 3.2);
            Col("Ед. изм.", 0.9, TextAlign.Center);
            Col("Код ОКЕИ", 0.55, TextAlign.Center);
            Col("Цена", 0.9, TextAlign.Right);
            Col("Количество", 0.9, TextAlign.Right);
            Col("Стоимость без НДС", 1.15, TextAlign.Right);
            Col("Налоговая ставка", 0.8, TextAlign.Center);
            Col("Сумма НДС", 1.0, TextAlign.Right);
            Col("Стоимость с НДС", 1.15, TextAlign.Right);
            Col("Кор. счёт (дебет)", 0.8, TextAlign.Center);
            Col("Кор. счёт (кредит)", 0.8, TextAlign.Center);

            foreach (var rab in H.Kids(c, op, "Работа"))
            {
                var row = new TableRow();
                row.Cells.Add(Blocks.C(H.AN(c, rab, "Номер") ?? "", align: TextAlign.Center));
                var name = H.AN(c, rab, "НаимРабот") ?? "";
                var desc = H.Kid(c, rab, "Описание");
                if (desc != null)
                {
                    var d = H.T(c, desc);
                    if (d != null) name += (name.Length > 0 ? "\n" : "") + d;
                }
                foreach (var inf in Common.TextInfos(c, rab, "ИнфПолеОписРабот")) name += "\n" + inf;
                row.Cells.Add(Blocks.C(name));
                row.Cells.Add(Blocks.C(H.AN(c, rab, "НаимЕдИзм") ?? "", align: TextAlign.Center));
                row.Cells.Add(Blocks.C(H.AN(c, rab, "ОКЕИ") ?? "", align: TextAlign.Center));
                row.Cells.Add(Blocks.C(Formatting.Fmt.Price(H.AN(c, rab, "Цена")), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(H.AN(c, rab, "Количество")), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, rab, "СтоимБезНДС")), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(H.AN(c, rab, "НалСт") ?? "", align: TextAlign.Center));
                row.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, rab, "СумНДС")), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(Formatting.Fmt.Money(H.AN(c, rab, "СтоимУчНДС")), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(H.AN(c, rab, "КоррСчДебет") ?? "", align: TextAlign.Center));
                row.Cells.Add(Blocks.C(H.AN(c, rab, "КоррСчКредит") ?? "", align: TextAlign.Center));
                t.Rows.Add(row);
            }

            var total = new TableRow { IsTotal = true, Bold = true };
            total.Cells.Add(new TableCell("Итого", colSpan: 6, bold: true));
            total.Cells.Add(new TableCell(Formatting.Fmt.Money(stBezIt), bold: true, align: TextAlign.Right));
            total.Cells.Add(new TableCell("Х", bold: true, align: TextAlign.Center));
            total.Cells.Add(new TableCell(Formatting.Fmt.Money(sumNdsIt), bold: true, align: TextAlign.Right));
            total.Cells.Add(new TableCell(Formatting.Fmt.Money(stUchIt), bold: true, align: TextAlign.Right));
            total.Cells.Add(new TableCell("", bold: true, colSpan: 2));
            t.FooterRows.Add(total);
            if (nach != null || kon != null)
                t.Note = "Период выполнения работ: " + (nach ?? "—") + " — " + (kon ?? "—");
            form.Blocks.Add(t);
        }

        // СодФХЖ2.
        var s2 = H.Kid(c, s, "СодФХЖ2");
        if (s2 != null)
        {
            var sodOper = H.AN(c, s2, "СодОпер");
            var datePer = H.AN(c, s2, "ДатаПер");
            var pereVeshEl = H.Kid(c, s2, "СвПерВещи");
            var inf2 = Common.TextInfos(c, s2, "ИнфПолФХЖ2");
            if (sodOper != null || datePer != null || pereVeshEl != null || inf2.Count > 0)
            {
                var blk = Blocks.Req("Сведения о передаче результата работ (СодФХЖ2)", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                Blocks.RN(blk, "Содержание операции (СодОпер)", sodOper);
                Blocks.RN(blk, "Дата передачи (ДатаПер)", datePer);
                if (pereVeshEl != null)
                {
                    var pv = Common.NonEmpty(H.AN(c, pereVeshEl, "СвПерВещ"), H.AN(c, pereVeshEl, "ДатаПерВещ") is { } d ? "дата " + d : null);
                    Blocks.RN(blk, "Сведения о передаче вещей (СвПерВещи)", pv);
                }
                if (inf2.Count > 0) Blocks.RN(blk, "Иные сведения (ИнфПолФХЖ2)", string.Join("; ", inf2));
                if (blk.Items.Count > 0) form.Blocks.Add(blk);
            }
        }

        // Подписанты.
        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, s, "Подписант"))
        {
            if (e.HasChild("ФЛ") || e.HasChild("ИП") || e.HasChild("ЮЛ")) signers.Add(Signers.ReadV501(c, e, "ОснПолнПодп"));
            else signers.Add(Signers.ReadWithFio(c, e));
        }
        KschfFormat.AddSignersTable(form, signers);

        Blocks.AddPartyExtra(c, "Исполнитель", ispoln);
        Blocks.AddPartyExtra(c, "Заказчик", zakaz);
        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }
}
