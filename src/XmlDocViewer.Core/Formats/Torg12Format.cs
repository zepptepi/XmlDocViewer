using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма товарной накладной (ТОРГ-12, формат 992_01, версии 5.01/5.02).</summary>
public sealed class Torg12Format : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "torg12-992-01";
    public string DisplayName => "Товарная накладная (ТОРГ-12)";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01", "5.02" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        return doc != null && (doc.Child("СвДокПТПрКроме") != null || doc.Child("СвДокПТПр") != null);
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        var root = doc.Child("СвДокПТПрКроме") ?? doc.Child("СвДокПТПр");
        if (root == null) return false;
        var inner = root.Child("СвДокПТПр") ?? root;
        // По XSD блоки СодФХЖ2/СодФХЖ3 — дети элемента Документ (на одном уровне со СвДокПТПрКроме).
        var s2 = doc.Child("СодФХЖ2") ?? inner.Child("СодФХЖ2");
        return inner.Child("СодФХЖ1") != null && s2 != null && s2.Child("СвТов") != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");
        var dateInf = H.AN(c, doc, "ДатаИнфПр");
        var vremInf = H.AN(c, doc, "ВремИнфПр");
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

        var outer = H.Kid(c, doc, "СвДокПТПрКроме");
        var inner = outer != null ? H.Kid(c, outer, "СвДокПТПр") : H.Kid(c, doc, "СвДокПТПр");
        if (inner == null) throw new FormatException("В документе отсутствуют сведения о товарной накладной (СвДокПТПр).");

        var naimDok = H.Kid(c, inner, "НаимДок");
        string? poFact = null, naimDokOpr = null;
        if (naimDok != null) { poFact = H.AN(c, naimDok, "ПоФактХЖ"); naimDokOpr = H.AN(c, naimDok, "НаимДокОпр"); }
        var ident = H.Kid(c, inner, "ИдентДок");
        string? nomDok = null, datDok = null;
        if (ident != null) { nomDok = H.AN(c, ident, "НомДокПТ"); datDok = H.AN(c, ident, "ДатаДокПТ"); }
        var ispr = H.Kid(c, inner, "ИспрДокПТ");
        string? nomIspr = null, datIspr = null;
        if (ispr != null) { nomIspr = H.AN(c, ispr, "НомИспрДокПТ"); datIspr = H.AN(c, ispr, "ДатаИспрДокПТ"); }
        var den = H.Kid(c, inner, "ДенИзм");
        string? kodOkv = null, naimOkv = null, kurs = null;
        if (den != null) { kodOkv = H.AN(c, den, "КодОКВ"); naimOkv = H.AN(c, den, "НаимОКВ"); kurs = H.AN(c, den, "КурсВал"); }

        var s1 = H.Kid(c, inner, "СодФХЖ1") ?? throw new FormatException("В документе отсутствует блок «СодФХЖ1».");
        var gruzOtp = Participants.Read(c, H.Kid(c, s1, "ГрузОтпр"));
        var gruzPol = Participants.Read(c, H.Kid(c, s1, "ГрузПолуч"));
        var prod = Participants.Read(c, H.Kid(c, s1, "Продавец"));
        var buyer = Participants.Read(c, H.Kid(c, s1, "Покупатель"));
        var perev = Participants.Read(c, H.Kid(c, s1, "Перевозчик"));
        var osnParts = new List<string>();
        foreach (var e in H.Kids(c, s1, "Основание")) { var s = Common.Osnovanie(c, e); if (s != null) osnParts.Add(s); }
        var igoEl = H.Kid(c, s1, "ИдГосКон");
        var idGosKon = igoEl != null ? H.T(c, igoEl) : H.AN(c, s1, "ИдГосКон");
        var vidOper = H.AN(c, s1, "ВидОперации");
        var inf1 = new List<string>();
        var infEl = H.Kid(c, s1, "ИнфПолФХЖ1");
        if (infEl != null)
        {
            var idf = H.AN(c, infEl, "ИдФайлИнфПол"); if (idf != null) inf1.Add("ИдФайлИнфПол: " + idf);
            inf1.AddRange(Common.TextInfos(c, infEl, "ТекстИнф"));
        }

        var typeDoc = "Товарная накладная (ТОРГ-12)";
        form.Title = typeDoc + (nomDok != null ? " № " + nomDok + (datDok != null ? " от " + datDok : "") : "");
        form.Subtitle = "Печатная форма товарной накладной (ТОРГ-12)";
        form.FormCaption = $"{typeDoc}, формат {version}";

        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
        Blocks.RN(header, "Товарная накладная №", nomDok);
        Blocks.RN(header, "от", datDok);
        if (nomIspr != null || datIspr != null) header.Items.Add(new Requisite("Исправление", "№ " + Formatting.Fmt.OrDash(nomIspr) + " от " + Formatting.Fmt.OrDash(datIspr)));
        form.Blocks.Add(header);

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        Blocks.R(req, "Грузоотправитель (3)", gruzOtp != null ? PartyLine(gruzOtp) : null);
        Blocks.R(req, "Грузополучатель (4)", gruzPol != null ? PartyLine(gruzPol) : null);
        Blocks.R(req, "Поставщик (Продавец) (2)", prod != null ? PartyLine(prod) : null);
        Blocks.R(req, "Плательщик (Покупатель) (6)", buyer != null ? PartyLine(buyer) : null);
        Blocks.R(req, "Основание (5)", osnParts.Count > 0 ? string.Join("; ", osnParts) : null);
        var val = Common.NonEmpty(naimOkv, kodOkv != null ? "код " + kodOkv : null, kurs != null ? "курс " + kurs : null);
        Blocks.R(req, "Валюта (7)", val);
        if (perev != null) Blocks.RN(req, "Перевозчик (8)", PartyLine(perev));
        if (idGosKon != null) Blocks.RN(req, "Идентификатор государственного контракта (9)", idGosKon);
        if (vidOper != null) Blocks.RN(req, "Вид операции (10)", vidOper);
        if (poFact != null) Blocks.RN(req, "Наименование документа по факту хозяйственной жизни (ПоФактХЖ)", poFact);
        if (naimDokOpr != null) Blocks.RN(req, "Наименование документа, определённое организацией (НаимДокОпр)", naimDokOpr);
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (naimekSub != null) Blocks.RN(req, "Составитель документа (НаимЭконСубСост)", naimekSub);
        if (osnDover != null) Blocks.RN(req, "Основание полномочий составителя (ОснДоверОргСост)", osnDover);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        if (edo.Count > 0) Blocks.RN(req, "Сведения об ЭДО", string.Join("; ", edo));
        if (inf1.Count > 0) Blocks.RN(req, "Информация продавца (ИнфПолФХЖ1)", string.Join("; ", inf1));
        form.Blocks.Add(req);

        // Таблица товаров ТОРГ-12.
        var s2 = H.Kid(c, doc, "СодФХЖ2") ?? H.Kid(c, inner, "СодФХЖ2") ?? throw new FormatException("В документе отсутствует блок «СодФХЖ2».");
        var t = new TableBlock { Title = "Товары (СодФХЖ2)", FontSize = 7.0, EmptyText = "Строки таблицы товаров отсутствуют." };
        void Col(string h, double w, TextAlign a = TextAlign.Left) => t.Columns.Add(new TableColumn { Header = h, Weight = w, Align = a });
        Col("1\n№ п/п", 0.4, TextAlign.Center);
        Col("2\nНаименование товара (характеристика)", 3.0);
        Col("2а\nСорт", 0.55);
        Col("2б\nАртикул", 0.8);
        Col("2в\nКод товара", 0.8);
        Col("3\nЕд. изм. — наименование", 0.9, TextAlign.Center);
        Col("3\nКод по ОКЕИ", 0.5, TextAlign.Center);
        Col("4\nВид упаковки", 0.9, TextAlign.Center);
        Col("5\nМесто", 0.7);
        Col("6\nКол-во мест", 0.6, TextAlign.Right);
        Col("7\nМасса брутто", 0.7, TextAlign.Right);
        Col("8\nКоличество (масса нетто)", 0.9, TextAlign.Right);
        Col("9\nЦена", 0.9, TextAlign.Right);
        Col("10\nСтоимость без НДС", 1.15, TextAlign.Right);
        Col("11\nНалоговая ставка", 0.75, TextAlign.Center);
        Col("12\nСумма НДС", 1.0, TextAlign.Right);
        Col("13\nСтоимость с НДС", 1.15, TextAlign.Right);
        Col("14\nКор. счёт (дебет)", 0.8, TextAlign.Center);
        Col("15\nКор. счёт (кредит)", 0.8, TextAlign.Center);
        Col("16\nДоп. сведения", 1.3);

        foreach (var tv in H.Kids(c, s2, "СвТов"))
        {
            var row = new TableRow();
            var nomTov = H.AN(c, tv, "НомТов");
            var naim = H.AN(c, tv, "НаимТов");
            var har = H.AN(c, tv, "ХарактерТов");
            var sort = H.AN(c, tv, "СортТов");
            var art = H.AN(c, tv, "АртикулТов");
            var kod = H.AN(c, tv, "КодТов");
            var ed = H.AN(c, tv, "НаимЕдИзм");
            var okei = H.AN(c, tv, "ОКЕИ_Тов");
            var upak = H.AN(c, tv, "ВидУпак");
            var mesto = H.AN(c, tv, "Место");
            var kolMest = H.AN(c, tv, "КолМест");
            var brutto = H.AN(c, tv, "Брутто");
            var netto = H.AN(c, tv, "НеттоПередано");
            var cena = H.AN(c, tv, "Цена");
            var stBez = H.AN(c, tv, "СтБезНДС");
            var nalSt = H.AN(c, tv, "НалСт");
            var sumNds = H.AN(c, tv, "СумНДС");
            var stUch = H.AN(c, tv, "СтУчНДС");
            var deb = H.AN(c, tv, "КорСчДебет");
            var kred = H.AN(c, tv, "КорСчКредит");
            var dop = new List<string>();
            void AddEx(string? v, string n) { if (!string.IsNullOrWhiteSpace(v)) dop.Add(n + ": " + v); }
            AddEx(H.AN(c, tv, "НадлОтп"), "Заказанное количество (надлежит отпустить)");
            foreach (var inf in Common.TextInfos(c, tv, "ИнфПолФХЖ2")) dop.Add(inf);

            row.Cells.Add(Blocks.C(nomTov ?? "", align: TextAlign.Center));
            var nm = naim ?? "";
            if (!string.IsNullOrWhiteSpace(har)) nm += (nm.Length > 0 ? "\n" : "") + "Характеристика: " + har;
            row.Cells.Add(Blocks.C(nm));
            row.Cells.Add(Blocks.C(sort ?? ""));
            row.Cells.Add(Blocks.C(art ?? ""));
            row.Cells.Add(Blocks.C(kod ?? ""));
            row.Cells.Add(Blocks.C(ed ?? ""));
            row.Cells.Add(Blocks.C(okei ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(upak ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(mesto ?? ""));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(kolMest), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(brutto), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(netto), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Price(cena), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(stBez), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(nalSt ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(sumNds), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(stUch), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(deb ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(kred ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(string.Join("\n", dop)));
            t.Rows.Add(row);
        }
        var vsego = H.Kid(c, s2, "Всего");
        if (vsego != null)
        {
            var row = new TableRow { IsTotal = true, Bold = true };
            row.Cells.Add(new TableCell("Всего", colSpan: 5, bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell(Formatting.Fmt.Qty(H.AN(c, vsego, "КолМестВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell(Formatting.Fmt.Qty(H.AN(c, vsego, "БруттоВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell(Formatting.Fmt.Qty(H.AN(c, vsego, "НеттоВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("", bold: true));
            row.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, vsego, "СтБезНДСВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("Х", bold: true, align: TextAlign.Center));
            row.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, vsego, "СумНДСВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, vsego, "СтУчНДСВс")), bold: true, align: TextAlign.Right));
            row.Cells.Add(new TableCell("", bold: true, colSpan: 5));
            t.FooterRows.Add(row);
        }
        form.Blocks.Add(t);

        // СодФХЖ3.
        var s3 = H.Kid(c, doc, "СодФХЖ3") ?? H.Kid(c, inner, "СодФХЖ3");
        if (s3 != null)
        {
            var blk = Blocks.Req("Сведения об отпуске товаров (СодФХЖ3)", boxed: true, fontSize: 9.0, labelWidth: 0.32);
            Blocks.RN(blk, "Содержание операции (СодОпер)", H.AN(c, s3, "СодОпер"));
            Blocks.RN(blk, "Дата отпуска (ДатаОтпуск)", H.AN(c, s3, "ДатаОтпуск"));
            Blocks.RN(blk, "Количество приложений (КолПрил)", H.AN(c, s3, "КолПрил"));
            var lico = H.Kid(c, s3, "СвЛицОтпГруз");
            if (lico != null) blk.Items.Add(new Requisite("Лицо, отпустившее груз (СвЛицОтпГруз)", LicoText(c, lico)));
            var tnParts = new List<string>();
            foreach (var tn in H.Kids(c, s3, "ТранНакл")) tnParts.Add("№ " + Formatting.Fmt.OrDash(H.AN(c, tn, "НомТранНакл")) + " от " + Formatting.Fmt.OrDash(H.AN(c, tn, "ДатаТранНакл")));
            if (tnParts.Count > 0) blk.Items.Add(new Requisite("Транспортные накладные (ТранНакл)", string.Join("; ", tnParts)));
            var inf3 = Common.TextInfos(c, s3, "ИнфПолФХЖ3");
            if (inf3.Count > 0) blk.Items.Add(new Requisite("Иные сведения (ИнфПолФХЖ3)", string.Join("; ", inf3)));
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
        Blocks.AddPartyExtra(c, "Грузоотправитель", gruzOtp);
        Blocks.AddPartyExtra(c, "Грузополучатель", gruzPol);
        Blocks.AddPartyExtra(c, "Перевозчик", perev);
        foreach (var ch in inner.Children)
        {
            if (ch.ConsumedElement) continue;
            // Неизвестные элементы верхнего уровня СвДокПТПр оставляем в «прочих элементах» (Residual).
        }
        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    internal static string LicoText(FormatContext c, XmlElem lico)
    {
        lico.ConsumedElement = true;
        var parts = new List<string>();
        foreach (var ch in lico.Children)
        {
            lico.ConsumedElement = true;
            switch (ch.Name)
            {
                case "РабОргПрод":
                case "РабОргПок":
                {
                    ch.ConsumedElement = true;
                    var fio = Common.TakeFio(c, ch.Child("ФИО"));
                    var dol = H.AN(c, ch, "Должность"); var osn = H.AN(c, ch, "ОснПолн"); var ino = H.AN(c, ch, "ИныеСвед");
                    parts.Add(Common.NonEmpty(dol, fio, osn != null ? "основание: " + osn : null, ino) ?? "");
                    break;
                }
                case "ИнЛицо":
                {
                    ch.ConsumedElement = true;
                    foreach (var ch2 in ch.Children)
                    {
                        ch2.ConsumedElement = true;
                        if (ch2.Name is "ПредОргПер" or "ПредОргПрин")
                        {
                            var fio = Common.TakeFio(c, ch2.Child("ФИО"));
                            var dol = H.AN(c, ch2, "Должность");
                            var org = H.AN(c, ch2, "НаимОргПер") ?? H.AN(c, ch2, "НаимОргПрин");
                            var inn = H.AN(c, ch2, "ИННЮЛПер") ?? H.AN(c, ch2, "ИННОргПрин");
                            var d1 = H.AN(c, ch2, "ОснДоверОргПер") ?? H.AN(c, ch2, "ОснДоверОргПрин");
                            var d2 = H.AN(c, ch2, "ОснПолнПредПер") ?? H.AN(c, ch2, "ОснПолнПредПрин");
                            parts.Add(Common.NonEmpty(dol, fio, org, inn != null ? "ИНН " + inn : null, d1 != null ? "доверенность: " + d1 : null, d2 != null ? "полномочия: " + d2 : null) ?? "");
                        }
                        else if (ch2.Name is "ФЛПер" or "ФЛПрин" or "ФЛ")
                        {
                            var fio = Common.TakeFio(c, ch2.Child("ФИО"));
                            var inn = H.AN(c, ch2, "ИННФЛПер") ?? H.AN(c, ch2, "ИННФЛПрин") ?? H.AN(c, ch2, "ИННФЛ");
                            var dv = H.AN(c, ch2, "ОснДоверФЛ") ?? H.AN(c, ch2, "ОснДоверФЛПер");
                            var ino = H.AN(c, ch2, "ИныеСвед");
                            parts.Add(Common.NonEmpty(fio, inn != null ? "ИНН " + inn : null, dv != null ? "доверенность: " + dv : null, ino) ?? "");
                        }
                        else
                        {
                            parts.Add(Participants.DescribeElement(c, ch2));
                        }
                    }
                    break;
                }
                default:
                    parts.Add(Participants.DescribeElement(c, ch));
                    break;
            }
        }
        return string.Join("; ", parts.Where(p => p.Length > 0));
    }

    internal static string PartyLine(Party p)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.DisplayName)) parts.Add(p.DisplayName);
        if (!string.IsNullOrWhiteSpace(p.InnKpp)) parts.Add(p.InnKpp);
        if (!string.IsNullOrWhiteSpace(p.Ogrn)) parts.Add("ОГРН " + p.Ogrn);
        if (!string.IsNullOrWhiteSpace(p.Registration)) parts.Add("ОГРНИП " + p.Registration);
        if (!string.IsNullOrWhiteSpace(p.CountryName)) parts.Add(p.CountryName! + (p.CountryCode != null ? " (" + p.CountryCode + ")" : ""));
        if (!string.IsNullOrWhiteSpace(p.Address)) parts.Add(p.Address!);
        if (!string.IsNullOrWhiteSpace(p.Ident)) parts.Add("идентификатор " + p.Ident);
        return string.Join(", ", parts);
    }
}
