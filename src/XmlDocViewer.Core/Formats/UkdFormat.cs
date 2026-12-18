using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма универсального корректировочного документа (УКД, формат 996_03, версия 5.01).</summary>
public sealed class UkdFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "ukd-996-03";
    public string DisplayName => "Универсальный корректировочный документ (УКД)";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        return doc != null && doc.Child("СвКСчФ") != null && (id.Knd == "1115133" || doc.Child("ТаблКСчФ") != null);
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        var sv = doc.Child("СвКСчФ");
        return sv != null && sv.Child("СвПрод") != null && sv.Child("СвПокуп") != null && doc.Child("ТаблКСчФ") != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");
        var func = H.AN(c, doc, "Функция");
        var poFact = H.AN(c, doc, "ПоФактХЖ");
        var naimDokOpr = H.AN(c, doc, "НаимДокОпр");
        var dateInf = H.AN(c, doc, "ДатаИнфПр");
        var vremInf = H.AN(c, doc, "ВремИнфПр");
        var naimekSub = H.AN(c, doc, "НаимЭконСубСост");
        var osnDover = H.AN(c, doc, "ОснДоверОргСост");

        var svUch = H.Kid(c, root, "СвУчДокОбор");
        string? edoParts = null;
        if (svUch != null)
        {
            var ids = new List<string>();
            var io = H.AN(c, svUch, "ИдОтпр"); if (io != null) ids.Add("ИдОтпр: " + io);
            var ip = H.AN(c, svUch, "ИдПол"); if (ip != null) ids.Add("ИдПол: " + ip);
            var oe = H.Kid(c, svUch, "СвОЭДОтпр");
            if (oe != null) ids.Add("Оператор ЭДО: " + Common.NonEmpty(H.AN(c, oe, "НаимОрг"), H.AN(c, oe, "ИННЮЛ") is { } i ? "ИНН " + i : null, H.AN(c, oe, "ИдЭДО") is { } e ? "ИдЭДО " + e : null));
            edoParts = ids.Count > 0 ? string.Join("; ", ids) : null;
        }

        var sv = H.Kid(c, doc, "СвКСчФ") ?? throw new FormatException("В документе отсутствует элемент «СвКСчФ».");
        var nomKSch = H.AN(c, sv, "НомерКСчФ");
        var datKSch = H.AN(c, sv, "ДатаКСчФ");
        var kodOkv = H.AN(c, sv, "КодОКВ");

        var schfParts = new List<string>();
        foreach (var sch in H.Kids(c, sv, "СчФ"))
        {
            var nom = H.AN(c, sch, "НомерСчФ");
            var dat = H.AN(c, sch, "ДатаСчФ");
            var s = "№ " + Formatting.Fmt.OrDash(nom) + " от " + Formatting.Fmt.OrDash(dat);
            foreach (var ispr in H.Kids(c, sch, "ИспрСчФ"))
                s += " (исправление № " + Formatting.Fmt.OrDash(H.AN(c, ispr, "НомИспрСчФ")) + " от " + Formatting.Fmt.OrDash(H.AN(c, ispr, "ДатаИспрСчФ")) + ")";
            schfParts.Add(s);
        }
        var isprK = H.Kid(c, sv, "ИспрКСчФ");
        string? isprStr = isprK != null ? "№ " + Formatting.Fmt.OrDash(H.AN(c, isprK, "НомИспрКСчФ")) + " от " + Formatting.Fmt.OrDash(H.AN(c, isprK, "ДатаИспрКСчФ")) : null;

        var prod = Participants.Read(c, H.Kid(c, sv, "СвПрод"));
        var buyer = Participants.Read(c, H.Kid(c, sv, "СвПокуп"));
        var dop = H.Kid(c, sv, "ДопСвФХЖ1");
        string? idGosKon = null, naimOkv = null, kursVal = null;
        if (dop != null)
        {
            idGosKon = H.AN(c, dop, "ИдГосКон");
            naimOkv = H.AN(c, dop, "НаимОКВ");
            kursVal = H.AN(c, dop, "КурсВал");
        }
        var inf1 = new List<string>();
        var infEl = H.Kid(c, sv, "ИнфПолФХЖ1");
        if (infEl != null)
        {
            var idf = H.AN(c, infEl, "ИдФайлИнфПол"); if (idf != null) inf1.Add("ИдФайлИнфПол: " + idf);
            inf1.AddRange(Common.TextInfos(c, infEl, "ТекстИнф"));
        }

        var typeDoc = func switch
        {
            "КСЧФ" => "Универсальный корректировочный документ (УКД)",
            "КСЧФДИС" => "Универсальный корректировочный документ (УКД), включающий корректировочный счёт-фактуру",
            "ДИС" => "Документ об изменении стоимости (УКД)",
            "СвИСРК" => "Информация продавца о получении (принятии) УКД",
            "СвИСЗК" => "Информация продавца об уточнении УКД",
            null => "Универсальный корректировочный документ (УКД)",
            _ => func,
        };

        form.Title = typeDoc + (nomKSch != null ? " № " + nomKSch + (datKSch != null ? " от " + datKSch : "") : "");
        form.Subtitle = "Печатная форма универсального корректировочного документа";
        form.FormCaption = $"{typeDoc}, формат {version}";

        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.27);
        Blocks.RN(header, "Корректировочный документ (счёт-фактура) №", nomKSch);
        Blocks.RN(header, "от", datKSch);
        Blocks.RN(header, "Исправление №", isprStr);
        Blocks.R(header, "Тип документа", typeDoc);
        if (func != null) Blocks.R(header, "Функция (Функция)", func);
        Blocks.RN(header, "Наименование документа (НаимДокОпр)", naimDokOpr);
        Blocks.RN(header, "Наименование документа по факту хозяйственной жизни (ПоФактХЖ)", poFact);
        form.Blocks.Add(header);

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        Blocks.R(req, "Счёт-фактура, к которому составлен корректировочный документ (1)", schfParts.Count > 0 ? string.Join("; ", schfParts) : null);
        Blocks.R(req, "Продавец (2)", prod != null ? Formatting.Fmt.OrDash(prod.DisplayName) : null);
        Blocks.R(req, "Адрес (2а)", prod?.Address);
        Blocks.R(req, "ИНН/КПП продавца (2б)", prod != null ? Formatting.Fmt.OrDash(prod.InnKpp) : null);
        Blocks.R(req, "Покупатель (6)", buyer != null ? Formatting.Fmt.OrDash(buyer.DisplayName) : null);
        Blocks.R(req, "Адрес (6а)", buyer?.Address);
        Blocks.R(req, "ИНН/КПП покупателя (6б)", buyer != null ? Formatting.Fmt.OrDash(buyer.InnKpp) : null);
        Blocks.R(req, "Валюта: наименование, код (7)", Common.NonEmpty(naimOkv, kodOkv != null ? "код " + kodOkv : null, kursVal != null ? "курс " + kursVal : null));
        Blocks.R(req, "Идентификатор государственного контракта, договора (соглашения) (8)", idGosKon);
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (edoParts != null) Blocks.RN(req, "Сведения об ЭДО", edoParts);
        if (naimekSub != null) Blocks.RN(req, "Составитель документа (НаимЭконСубСост)", naimekSub);
        if (osnDover != null) Blocks.RN(req, "Основание полномочий составителя (ОснДоверОргСост)", osnDover);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        if (inf1.Count > 0) Blocks.RN(req, "Информация продавца (ИнфПолФХЖ1)", string.Join("; ", inf1));
        form.Blocks.Add(req);

        // Таблица УКД.
        var table = H.Kid(c, doc, "ТаблКСчФ") ?? throw new FormatException("В документе отсутствует таблица «ТаблКСчФ».");
        var t = new TableBlock { Title = "Таблица универсального корректировочного документа", FontSize = 6.8, EmptyText = "Таблица товаров в документе отсутствует." };
        void Col(string h, double w, TextAlign a = TextAlign.Left) => t.Columns.Add(new TableColumn { Header = h, Weight = w, Align = a });
        Col("1\n№ п/п", 0.5, TextAlign.Center);
        Col("1а\nНаименование товара (описание работ, услуг), имущественного права", 2.6);
        Col("2\nКод ед. изм. до / после", 0.85, TextAlign.Center);
        Col("3\nКоличество до изменения", 0.95, TextAlign.Right);
        Col("4\nКоличество после изменения", 0.95, TextAlign.Right);
        Col("5\nЦена за ед. до изменения", 1.0, TextAlign.Right);
        Col("6\nЦена за ед. после изменения", 1.0, TextAlign.Right);
        Col("7\nСтоимость без налога — до изменения", 1.15, TextAlign.Right);
        Col("8\nСтоимость без налога — после изменения", 1.15, TextAlign.Right);
        Col("9\nСтоимость без налога — увеличение", 1.1, TextAlign.Right);
        Col("10\nСтоимость без налога — уменьшение", 1.1, TextAlign.Right);
        Col("11\nСумма акциза — до изменения", 0.85, TextAlign.Right);
        Col("12\nСумма акциза — после изменения", 0.85, TextAlign.Right);
        Col("13\nСумма акциза — увеличение", 0.85, TextAlign.Right);
        Col("14\nСумма акциза — уменьшение", 0.85, TextAlign.Right);
        Col("15\nНалоговая ставка до изменения", 0.8, TextAlign.Center);
        Col("16\nНалоговая ставка после изменения", 0.8, TextAlign.Center);
        Col("17\nСумма налога — до изменения", 0.95, TextAlign.Right);
        Col("18\nСумма налога — после изменения", 0.95, TextAlign.Right);
        Col("19\nСумма налога — увеличение", 0.95, TextAlign.Right);
        Col("20\nСумма налога — уменьшение", 0.95, TextAlign.Right);
        Col("21\nСтоимость с налогом — до изменения", 1.05, TextAlign.Right);
        Col("22\nСтоимость с налогом — после изменения", 1.05, TextAlign.Right);
        Col("23\nСтоимость с налогом — увеличение", 1.0, TextAlign.Right);
        Col("24\nСтоимость с налогом — уменьшение", 1.0, TextAlign.Right);

        var extraRows = new List<(string Nom, string Naim, List<string> Lines)>();
        foreach (var st in H.Kids(c, table, "СведТов"))
        {
            var row = new TableRow();
            var nomStr = H.AN(c, st, "НомСтр");
            var porNom = H.AN(c, st, "ПорНомТовВСЧФ");
            var naim = H.AN(c, st, "НаимТов");
            var okeiDo = H.AN(c, st, "ОКЕИ_ТовДо");
            var okeiPos = H.AN(c, st, "ОКЕИ_ТовПосле");
            var kolDo = H.AN(c, st, "КолТовДо");
            var kolPos = H.AN(c, st, "КолТовПосле");
            var cenaDo = H.AN(c, st, "ЦенаТовДо");
            var cenaPos = H.AN(c, st, "ЦенаТовПосле");
            var nalDo = H.AN(c, st, "НалСтДо");
            var nalPos = H.AN(c, st, "НалСтПосле");

            var stBez = H.Kid(c, st, "СтТовБезНДС");
            string? bezDo = null, bezPos = null, bezUvel = null, bezUm = null;
            if (stBez != null)
            {
                bezDo = H.AN(c, stBez, "СтоимДоИзм");
                bezPos = H.AN(c, stBez, "СтоимПослеИзм");
                bezUvel = H.AN(c, stBez, "СтоимУвел");
                bezUm = H.AN(c, stBez, "СтоимУм");
            }
            var stUch = H.Kid(c, st, "СтТовУчНал");
            string? uchDo = null, uchPos = null, uchUvel = null, uchUm = null;
            if (stUch != null)
            {
                uchDo = H.AN(c, stUch, "СтоимДоИзм");
                uchPos = H.AN(c, stUch, "СтоимПослеИзм");
                uchUvel = H.AN(c, stUch, "СтоимУвел");
                uchUm = H.AN(c, stUch, "СтоимУм");
            }
            var akcDo = Common.SumChoice(c, H.Kid(c, st, "АкцизДо"));
            var akcPos = Common.SumChoice(c, H.Kid(c, st, "АкцизПосле"));
            DiffSum(c, H.Kid(c, st, "АкцизРазн"), out var akcUvel, out var akcUm);
            var ndsDo = Common.SumChoice(c, H.Kid(c, st, "СумНалДо"));
            var ndsPos = Common.SumChoice(c, H.Kid(c, st, "СумНалПосле"));
            DiffSum(c, H.Kid(c, st, "СумНалРазн"), out var ndsUvel, out var ndsUm);

            var extra = new List<string>();
            void AddEx(string? v, string n) { if (!string.IsNullOrWhiteSpace(v)) extra.Add(n + ": " + v); }
            var dopt = H.Kid(c, st, "ДопСведТов");
            if (dopt != null)
            {
                AddEx(H.AN(c, dopt, "ХарактерТов"), "Характер");
                AddEx(H.AN(c, dopt, "СортТов"), "Сорт");
                AddEx(H.AN(c, dopt, "АртикулТов"), "Артикул");
                AddEx(H.AN(c, dopt, "КодТов"), "Код");
                AddEx(H.AN(c, dopt, "НаимЕдИзмДо"), "Ед. изм. до");
                AddEx(H.AN(c, dopt, "НаимЕдИзмПосле"), "Ед. изм. после");
                AddEx(H.AN(c, dopt, "КодВидТов"), "Код вида товара");
            }
            foreach (var inf in H.Kids(c, st, "ИнфПолФХЖ2"))
            {
                var id = H.AN(c, inf, "Идентиф");
                var z = H.AN(c, inf, "Значен");
                if (id != null || z != null) extra.Add(Common.NonEmpty(id, z) ?? "");
            }
            // Прослеживаемость и средства идентификации (до/после).
            foreach (var pr in H.Kids(c, st, "СведПрослеж"))
            {
                var pp = new List<string>();
                AddEx(H.AN(c, pr, "НомТовПрослеж"), "НомТовПрослеж");
                AddEx(H.AN(c, pr, "ЕдИзмПрослеж"), "ЕдИзмПрослеж");
                AddEx(H.AN(c, pr, "ДопПрослеж"), "ДопПрослеж");
                var izm = H.Kid(c, pr, "ИзмКолЕдПТ");
                if (izm != null)
                {
                    var doKol = H.AN(c, izm, "КолТовЕдПТДо");
                    var posKol = H.AN(c, izm, "КолТовЕдПТПосле");
                    string? uvel = null, um = null;
                    foreach (var ch in izm.Children)
                    {
                        ch.ConsumedElement = true;
                        var v = H.T(c, ch);
                        if (ch.Name == "КолТовЕдПТУвел") uvel = v;
                        else if (ch.Name == "КолТовЕдПТУм") um = v;
                        else if (v != null) pp.Add(ch.Name + ": " + v);
                    }
                    pp.Add($"кол-во до: {Formatting.Fmt.Qty(doKol)}, после: {Formatting.Fmt.Qty(posKol)}");
                    if (uvel != null) pp.Add("увеличено на " + Formatting.Fmt.Qty(uvel));
                    if (um != null) pp.Add("уменьшено на " + Formatting.Fmt.Qty(um));
                }
                if (pp.Count > 0) extra.Add("Прослеживаемость: " + string.Join(", ", pp));
            }
            foreach (var nm in H.Kids(c, st, "НомСредИдентТовДо")) AddIdent(extra, c, nm, "Средства идентификации (до): ");
            foreach (var nm in H.Kids(c, st, "НомСредИдентТовПосле")) AddIdent(extra, c, nm, "Средства идентификации (после): ");

            row.Cells.Add(Blocks.C(porNom != null ? (nomStr ?? "") + "\n(в СЧФ: " + porNom + ")" : (nomStr ?? ""), align: TextAlign.Center));
            row.Cells.Add(Blocks.C(naim ?? ""));
            row.Cells.Add(Blocks.C(Common.NonEmpty(okeiDo, okeiPos) ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(kolDo), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(kolPos), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Price(cenaDo), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Price(cenaPos), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(bezDo), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(bezPos), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(bezUvel), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(bezUm), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(akcDo ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(akcPos ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(akcUvel ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(akcUm ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(nalDo ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(nalPos ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(ndsDo ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(ndsPos ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(ndsUvel ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(ndsUm ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(uchDo), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(uchPos), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(uchUvel), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(uchUm), align: TextAlign.Right));
            t.Rows.Add(row);
            if (extra.Count > 0) extraRows.Add((nomStr ?? "", naim ?? "", extra));
        }

        void AddTotal(string label, XmlElem? all)
        {
            if (all == null) return;
            var row = new TableRow { IsTotal = true, Bold = true };
            row.Cells.Add(new TableCell(label, colSpan: 7, bold: true));
            row.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, all, "СтТовБезНДСВсего")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true, colSpan: 5));
            row.Cells.Add(new TableCell(Common.SumChoice(c, H.Kid(c, all, "СумНал")) ?? "", bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("", bold: true, colSpan: 2));
            row.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, all, "СтТовУчНалВсего")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("", bold: true, colSpan: 3));
            t.FooterRows.Add(row);
        }
        AddTotal("Всего увеличение стоимости (9)", H.Kid(c, table, "ВсегоУвел"));
        AddTotal("Всего уменьшение стоимости (10)", H.Kid(c, table, "ВсегоУм"));
        form.Blocks.Add(t);

        if (extraRows.Count > 0)
        {
            var et = new TableBlock
            {
                Title = "Дополнительные сведения о товарах (характеристики, прослеживаемость, средства идентификации)",
                FontSize = 8.0,
            };
            et.Columns.Add(new TableColumn { Header = "№ строки", Weight = 0.6, Align = TextAlign.Center });
            et.Columns.Add(new TableColumn { Header = "Наименование товара (описание работ, услуг)", Weight = 2.6 });
            et.Columns.Add(new TableColumn { Header = "Дополнительные сведения", Weight = 3.8 });
            foreach (var (nom, naim, lines) in extraRows)
            {
                var er = new TableRow();
                er.Cells.Add(Blocks.C(nom, align: TextAlign.Center));
                er.Cells.Add(Blocks.C(naim));
                er.Cells.Add(Blocks.C(string.Join("\n", lines)));
                et.Rows.Add(er);
            }
            form.Blocks.Add(et);
        }

        // СодФХЖ3.
        var sod = H.Kid(c, doc, "СодФХЖ3");
        if (sod != null)
        {
            var blk = Blocks.Req("Сведения об изменении стоимости (СодФХЖ3)", boxed: true, fontSize: 9.0, labelWidth: 0.36);
            Blocks.RN(blk, "Содержание операции (СодОпер)", H.AN(c, sod, "СодОпер"));
            Blocks.RN(blk, "Иные сведения об изменении стоимости (ИныеСвИзмСтоим)", H.AN(c, sod, "ИныеСвИзмСтоим"));
            Blocks.RN(blk, "Дата направления (ДатаНапр)", H.AN(c, sod, "ДатаНапр"));
            var perParts = new List<string>();
            foreach (var e in H.Kids(c, sod, "ПередатДокум"))
            {
                var s = Common.Osnovanie(c, e);
                if (s != null) perParts.Add(s);
            }
            Blocks.RN(blk, "Передаточный документ (ПередатДокум)", perParts.Count > 0 ? string.Join("; ", perParts) : null);
            var osnParts = new List<string>();
            foreach (var e in H.Kids(c, sod, "ДокумОснКор"))
            {
                var s = Common.Osnovanie(c, e);
                if (s != null) osnParts.Add(s);
            }
            Blocks.RN(blk, "Документ — основание корректировки (ДокумОснКор)", osnParts.Count > 0 ? string.Join("; ", osnParts) : null);
            if (blk.Items.Count > 0) form.Blocks.Add(blk);
        }

        // Подписанты.
        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, doc, "Подписант"))
        {
            if (e.HasChild("ФЛ") || e.HasChild("ИП") || e.HasChild("ЮЛ")) signers.Add(Signers.ReadV501(c, e));
            else signers.Add(Signers.ReadWithFio(c, e));
        }
        KschfFormat.AddSignersTable(form, signers);

        Blocks.AddPartyExtra(c, "Продавец", prod);
        Blocks.AddPartyExtra(c, "Покупатель", buyer);
        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static void DiffSum(FormatContext c, XmlElem? e, out string? uvel, out string? um)
    {
        uvel = null; um = null;
        if (e == null) return;
        e.ConsumedElement = true;
        foreach (var ch in e.Children)
        {
            ch.ConsumedElement = true;
            var v = H.T(c, ch);
            var m = v != null ? Formatting.Fmt.Money(v) : null;
            if (ch.Name == "СумУвел") uvel = m;
            else if (ch.Name == "СумУм") um = m;
        }
    }

    private static void AddIdent(List<string> extra, FormatContext c, XmlElem nm, string prefix)
    {
        var kiz = new List<string>();
        var upak = new List<string>();
        foreach (var ch in nm.Children)
        {
            if (ch.Name == "КИЗ") { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) kiz.Add(v); }
            else if (ch.Name == "НомУпак") { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) upak.Add(v); }
        }
        var idTrans = H.AN(c, nm, "ИдентТрансУпак");
        var parts = new List<string>();
        if (kiz.Count > 0) parts.Add("КИЗ: " + string.Join(", ", kiz));
        if (upak.Count > 0) parts.Add("НомУпак: " + string.Join(", ", upak));
        if (idTrans != null) parts.Add("ИдентТрансУпак: " + idTrans);
        if (parts.Count > 0) extra.Add(prefix + string.Join("; ", parts));
    }
}
