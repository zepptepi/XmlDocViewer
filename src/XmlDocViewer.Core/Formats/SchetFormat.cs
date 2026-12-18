using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма счёта на оплату (формат 998_01, версия 5.01).</summary>
public sealed class SchetFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "schet-998-01";
    public string DisplayName => "Счёт на оплату";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        return doc != null && doc.Child("СодСч") != null;
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        var s = doc.Child("СодСч");
        return s != null && s.Child("СведТовЦенПок") != null && (doc.Child("СвПрод") != null || s.Child("СвПрод") != null);
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");
        var func = H.AN(c, doc, "Функция");
        var dateInf = H.AN(c, doc, "ДатаИнф");
        var vremInf = H.AN(c, doc, "ВрИнф");

        var sod = H.Kid(c, doc, "СодСч") ?? throw new FormatException("В документе отсутствует блок «СодСч».");
        // По схеме ФНС блоки ВсегоОпл, ДопСв, ДенИзм, участники и ВидОбяз являются
        // дочерними элементами «Документ»; допускаем и их размещение внутри «СодСч».
        XmlElem? DocKid(string name) => H.Kid(c, doc, name) ?? H.Kid(c, sod, name);
        var nomDok = H.AN(c, sod, "НомерДок");
        var datDok = H.AN(c, sod, "ДатаДок");
        var vsegoNaim = H.AN(c, sod, "ВсегоНаим");

        // Участники.
        var poluch = Participants.Read(c, DocKid("ПолучДнСр"));
        var plat = Participants.Read(c, DocKid("СвПлат"));
        var prod = Participants.Read(c, DocKid("СвПрод"));
        var buyer = Participants.Read(c, DocKid("СвПокуп"));
        var gruzOtp = Participants.Read(c, DocKid("ГрузОт"));
        var gruzPol = Participants.Read(c, DocKid("ГрузПолуч"));

        // Основания.
        var osnParts = new List<string>();
        foreach (var e in H.Kids(c, sod, "Основание"))
        {
            foreach (var ch in e.Children)
            {
                ch.ConsumedElement = true;
                if (ch.Name == "ОснРеквДок") { var s = Common.RkvDoc(c, ch); if (s != null) osnParts.Add(s); }
                else { var v = H.T(c, ch); if (v != null) osnParts.Add(v); }
            }
        }

        // Валюта.
        var den = DocKid("ДенИзм");
        string? naimOkv = null, kodVal = null, kurs = null;
        if (den != null)
        {
            naimOkv = H.AN(c, den, "НаимОКВ");
            foreach (var ch in den.Children)
            {
                ch.ConsumedElement = true;
                var v = H.T(c, ch);
                if (ch.Name == "КодОКВ") kodVal = v;
                else if (ch.Name == "УЕ") kodVal = "у.е.";
                else if (ch.Name == "КурсВал") kurs = v != null ? "курс " + v : null;
                else if (ch.Name == "ОпрУЕ") kurs = v != null ? "определение курса у.е.: " + v : null;
                else if (v != null) osnParts.Add(ch.Name + ": " + v);
            }
        }

        var typeDoc = func switch
        {
            "0" => "Счёт на оплату",
            "1" => "Счёт на оплату (корректировочный / изменённый)",
            null => "Счёт на оплату",
            _ => "Счёт на оплату (функция " + func + ")",
        };
        form.Title = typeDoc + (nomDok != null ? " № " + nomDok + (datDok != null ? " от " + datDok : "") : "");
        form.Subtitle = "Печатная форма счёта на оплату";
        form.FormCaption = $"{typeDoc}, формат {version}";

        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
        Blocks.RN(header, "Счёт на оплату №", nomDok);
        Blocks.RN(header, "от", datDok);
        Blocks.R(header, "Тип документа", typeDoc);
        form.Blocks.Add(header);

        // Банковские реквизиты получателя (продавца) — как в печатной форме счёта на оплату.
        if (prod?.BankRaw != null)
        {
            form.Blocks.Add(BuildBankBlock("Банковские реквизиты получателя платежа (продавца)", prod));
        }

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        Blocks.R(req, "Поставщик (Продавец)", prod != null ? Torg12Format.PartyLine(prod) : null);
        Blocks.R(req, "Покупатель", buyer != null ? Torg12Format.PartyLine(buyer) : null);
        if (plat != null) Blocks.RN(req, "Плательщик (СвПлат)", Torg12Format.PartyLine(plat));
        if (poluch != null) Blocks.RN(req, "Получатель денежных средств (ПолучДнСр)", Torg12Format.PartyLine(poluch));
        if (gruzOtp != null) Blocks.RN(req, "Грузоотправитель (ГрузОт)", Torg12Format.PartyLine(gruzOtp));
        if (gruzPol != null) Blocks.RN(req, "Грузополучатель (ГрузПолуч)", Torg12Format.PartyLine(gruzPol));
        Blocks.R(req, "Основание", osnParts.Count > 0 ? string.Join("; ", osnParts) : null);
        var val = Common.NonEmpty(naimOkv, kodVal, kurs);
        Blocks.R(req, "Валюта", val);
        if (knd != null) Blocks.RN(req, "КНД", knd);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        foreach (var vo in H.Kids(c, doc, "ВидОбяз"))
        {
            var s = Common.NonEmpty(H.AN(c, vo, "НаимВидОбязм"), H.AN(c, vo, "КодВидОбяз") is { } k ? "код " + k : null);
            if (s != null) req.Items.Add(new Requisite("Вид обязательства (ВидОбяз)", s));
        }
        form.Blocks.Add(req);

        // Таблица товаров.
        var t = new TableBlock { Title = "Товары (работы, услуги)", FontSize = 7.2, EmptyText = "Строки таблицы отсутствуют." };
        void Col(string h, double w, TextAlign a = TextAlign.Left) => t.Columns.Add(new TableColumn { Header = h, Weight = w, Align = a });
        Col("№ п/п", 0.45, TextAlign.Center);
        Col("Наименование товара (описание работ, услуг), характеристика, артикул, код", 4.0);
        Col("Ед. изм.", 0.85, TextAlign.Center);
        Col("Код по ОКЕИ", 0.55, TextAlign.Center);
        Col("Количество", 0.9, TextAlign.Right);
        Col("Цена", 1.0, TextAlign.Right);
        Col("Стоимость без налога — всего", 1.2, TextAlign.Right);
        Col("Стоимость с налогом — всего", 1.2, TextAlign.Right);
        Col("Скидка (сумма / процент)", 0.95, TextAlign.Right);
        Col("Налоговая ставка", 0.8, TextAlign.Center);
        Col("Сумма налога", 1.05, TextAlign.Right);

        foreach (var tv in H.Kids(c, sod, "СведТовЦенПок"))
        {
            var row = new TableRow();
            var nomStr = H.AN(c, tv, "НомСтр");
            var naim = H.AN(c, tv, "НаимТов");
            var kol = H.AN(c, tv, "КолТов");
            var okei = H.AN(c, tv, "ОКЕИТов");
            var ed = H.AN(c, tv, "НаимЕдИзм");
            var cena = H.AN(c, tv, "ЦенаТов");
            var stBez = H.AN(c, tv, "СтТовБезНДС");
            var stUch = H.AN(c, tv, "СтТовУчНал");
            var cenaBezSki = H.AN(c, tv, "ЦенаТовБезСки");
            var stBezBezSki = H.AN(c, tv, "СтТовБезНДССки");
            var stUchBezSki = H.AN(c, tv, "СтТовУчНалБезСки");

            string? nalSt = null;
            string? skidka = null;
            foreach (var ch in tv.Children)
            {
                if (ch.Name == "НалСт") { ch.ConsumedElement = true; nalSt = H.T(c, ch); }
                else if (ch.Name == "НалСтИн") { ch.ConsumedElement = true; nalSt = H.T(c, ch); }
                else if (ch.Name == "СумСки") { ch.ConsumedElement = true; skidka = "сумма " + Formatting.Fmt.Money(H.T(c, ch)); }
                else if (ch.Name == "ПроцентСки") { ch.ConsumedElement = true; skidka = H.T(c, ch) is { } p ? "процент " + p : null; }
            }
            var sumNal = Common.SumChoice(c, H.Kid(c, tv, "СумНал"));
            var sumNalBezSki = Common.SumChoice(c, H.Kid(c, tv, "СумНалБезСки"));
            if (sumNalBezSki != null) sumNalBezSki = sumNalBezSki.Length > 0 ? "без скидки: " + sumNalBezSki : "";

            var desc = new List<string>();
            if (!string.IsNullOrWhiteSpace(naim)) desc.Add(naim!);
            var dopt = H.Kid(c, tv, "ДопСведТов");
            if (dopt != null)
            {
                void Ad(string? v, string n) { if (!string.IsNullOrWhiteSpace(v)) desc.Add(n + ": " + v); }
                Ad(H.AN(c, dopt, "ХарактерТов"), "Характеристика");
                Ad(H.AN(c, dopt, "АртикулТов"), "Артикул");
                Ad(H.AN(c, dopt, "КодТов"), "Код");
                Ad(H.AN(c, dopt, "ПрТовРаб"), "Признак");
                Ad(H.AN(c, dopt, "ДопПризн"), "Доп. признак");
                Ad(H.AN(c, dopt, "КодПроисх"), "Код страны происхождения");
                Ad(H.AN(c, dopt, "КрНаимСтрПр"), "Краткое наименование страны");
                Ad(H.AN(c, dopt, "СортТов"), "Сорт");
                Ad(H.AN(c, dopt, "СерияТов"), "Серия");
                Ad(H.AN(c, dopt, "КодКат"), "Код каталога");
                Ad(H.AN(c, dopt, "КодВидТов"), "Код вида товара");
                foreach (var gs in H.Kids(c, dopt, "СвГосСист"))
                {
                    var ids = new List<string>();
                    foreach (var idEl in H.Kids(c, gs, "ИдНомУчетЕд")) { var v = H.T(c, idEl); if (v != null) ids.Add(v); }
                    var gsParts = Common.NonEmpty(H.AN(c, gs, "НаимГосСист"), H.AN(c, gs, "УчетЕд") is { } u ? "учётная единица " + u : null, (H.AN(c, gs, "ИнаяИнф") is { } ia ? "иная информация: " + ia : null), ids.Count > 0 ? "ид. номера: " + string.Join(", ", ids) : null);
                    if (gsParts != null) desc.Add("Государственная система: " + gsParts);
                }
            }
            foreach (var inf in H.Kids(c, tv, "ИнфПол"))
            {
                var idf = H.AN(c, inf, "ИдФайлИнфПол");
                var txt = Common.TextInfos(c, inf, "ТекстИнф");
                var s = Common.NonEmpty(idf != null ? "ИдФайлИнфПол: " + idf : null, txt.Count > 0 ? string.Join("; ", txt) : null);
                if (s != null) desc.Add(s);
            }

            row.Cells.Add(Blocks.C(nomStr ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(string.Join("\n", desc)));
            row.Cells.Add(Blocks.C(ed ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(okei ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(kol), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Price(cena), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(stBez), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(stUch), align: TextAlign.Right));
            var sk = skidka ?? "";
            if (skidka != null && (cenaBezSki != null || stBezBezSki != null || stUchBezSki != null))
            {
                var pp = new List<string> { sk };
                if (cenaBezSki != null) pp.Add("цена без скидки: " + Formatting.Fmt.Price(cenaBezSki));
                if (stBezBezSki != null) pp.Add("стоимость без НДС без скидки: " + Formatting.Fmt.Money(stBezBezSki));
                if (stUchBezSki != null) pp.Add("стоимость с НДС без скидки: " + Formatting.Fmt.Money(stUchBezSki));
                sk = string.Join("\n", pp);
            }
            row.Cells.Add(Blocks.C(sk, align: TextAlign.Right));
            row.Cells.Add(Blocks.C(nalSt ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(sumNal ?? "", align: TextAlign.Right));
            t.Rows.Add(row);
        }

        // Итоги.
        var vsego = DocKid("ВсегоОпл");
        if (vsego != null)
        {
            var total = new TableRow { IsTotal = true, Bold = true };
            total.Cells.Add(new TableCell("Всего к оплате", colSpan: 6, bold: true));
            total.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, vsego, "СтТовБезНДСВсего")), bold: true, align: TextAlign.Right));
            total.Cells.Add(new TableCell(Formatting.Fmt.Money(H.AN(c, vsego, "СтТовУчНалВсего")), bold: true, align: TextAlign.Right));
            var skVsego = H.AN(c, vsego, "СумСкиВсего");
            total.Cells.Add(new TableCell(skVsego != null ? Formatting.Fmt.Money(skVsego) : "", bold: true, align: TextAlign.Right));
            total.Cells.Add(new TableCell("Х", bold: true, align: TextAlign.Center));
            total.Cells.Add(new TableCell(Common.SumChoice(c, H.Kid(c, vsego, "СумНалВсего")) ?? "", bold: true, align: TextAlign.Right));
            t.FooterRows.Add(total);
        }
        form.Blocks.Add(t);

        // Итоговая информация.
        var tot = Blocks.Req("Итоги счёта", boxed: true, fontSize: 9.5, labelWidth: 0.35);
        if (vsego != null)
        {
            var itog = H.AN(c, vsego, "СтТовБезНДСВсего");
            var nds = Common.SumChoice(c, H.Kid(c, vsego, "СумНалВсего"));
            var vsegoSum = H.AN(c, vsego, "СтТовУчНалВсего");
            Blocks.RN(tot, "Итого (без налога)", itog != null ? Formatting.Fmt.Money(itog) : null);
            Blocks.RN(tot, "Сумма НДС", nds);
            Blocks.RN(tot, "Сумма скидки", H.AN(c, vsego, "СумСкиВсего") is { } skv ? Formatting.Fmt.Money(skv) : null);
            if (vsegoSum != null)
            {
                Blocks.RN(tot, "Всего к оплате", Formatting.Fmt.Money(vsegoSum));
                var words = Formatting.RussianWords.AmountInWords(vsegoSum, naimOkv);
                if (words.Length > 0) Blocks.RN(tot, "Сумма прописью", words);
            }
        }
        Blocks.RN(tot, "Всего наименований", vsegoNaim);
        if (tot.Items.Count > 0) form.Blocks.Add(tot);

        // Дополнительные сведения.
        var dopSv = DocKid("ДопСв");
        if (dopSv != null)
        {
            var blk = Blocks.Req("Дополнительные сведения по документу", boxed: true, fontSize: 9.0, labelWidth: 0.32);
            Blocks.RN(blk, "Дата начала поставки / оказания услуги (ДатаНачТов)", H.AN(c, dopSv, "ДатаНачТов"));
            Blocks.RN(blk, "Назначение платежа (НазнПл)", H.AN(c, dopSv, "НазнПл"));
            Blocks.RN(blk, "Уникальная информация для оплаты (УникИнф)", H.AN(c, dopSv, "УникИнф"));
            Blocks.RN(blk, "Способ оплаты (СпособОпл)", H.AN(c, dopSv, "СпособОпл"));
            foreach (var ch in dopSv.Children)
            {
                if (ch.Name == "ОгранОпДат") { ch.ConsumedElement = true; Blocks.RN(blk, "Ограничение по сроку оплаты (ОгранОпДат)", H.T(c, ch)); }
                else if (ch.Name == "ОгранОпДатВр") { ch.ConsumedElement = true; Blocks.RN(blk, "Ограничение по сроку оплаты (ОгранОпДатВр)", H.T(c, ch)); }
                else if (ch.Name == "УслОпл") { ch.ConsumedElement = true; Blocks.RN(blk, "Условия оплаты (УслОпл)", H.T(c, ch)); }
                else if (ch.Name == "УслОказПост") { ch.ConsumedElement = true; Blocks.RN(blk, "Условия оказания услуги / поставки товара (УслОказПост)", H.T(c, ch)); }
                else if (ch.Name == "ИнфПол")
                {
                    ch.ConsumedElement = true;
                    var idf = H.AN(c, ch, "ИдФайлИнфПол");
                    var txt = Common.TextInfos(c, ch, "ТекстИнф");
                    var s = Common.NonEmpty(idf != null ? "ИдФайлИнфПол: " + idf : null, txt.Count > 0 ? string.Join("; ", txt) : null);
                    if (s != null) blk.Items.Add(new Requisite("Дополнительная информация (ИнфПол)", s));
                }
            }
            if (blk.Items.Count > 0) form.Blocks.Add(blk);
        }

        // Подписанты.
        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, doc, "Подписант")) signers.Add(Signers.ReadWithFio(c, e));
        KschfFormat.AddSignersTable(form, signers);

        // Информация верхнего уровня (ИнфПол).
        foreach (var inf in H.Kids(c, doc, "ИнфПол"))
        {
            var idf = H.AN(c, inf, "ИдФайлИнфПол");
            var txt = Common.TextInfos(c, inf, "ТекстИнф");
            var s = Common.NonEmpty(idf != null ? "ИдФайлИнфПол: " + idf : null, txt.Count > 0 ? string.Join("; ", txt) : null);
            if (s != null) form.ExtraKnownItems.Add(new Requisite("Дополнительная информация (ИнфПол)", s!));
        }

        // Дополнительные участники.
        if (buyer != null && !string.IsNullOrWhiteSpace(buyer.Address) && prod != null && string.Equals(buyer.Name, prod.Name, StringComparison.Ordinal))
            form.Warnings.Add("Наименование покупателя совпадает с наименованием продавца — проверьте корректность данных документа.");

        Blocks.AddPartyExtra(c, "Продавец", prod);
        Blocks.AddPartyExtra(c, "Покупатель", buyer);
        Blocks.AddPartyExtra(c, "Плательщик", plat);
        Blocks.AddPartyExtra(c, "Получатель денежных средств", poluch);
        Blocks.AddPartyExtra(c, "Грузоотправитель", gruzOtp);
        Blocks.AddPartyExtra(c, "Грузополучатель", gruzPol);
        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static RequisitesBlock BuildBankBlock(string title, Party prod)
    {
        var b = Blocks.Req(title, boxed: true, fontSize: 9.0, labelWidth: 0.36);
        Blocks.RN(b, "Банк получателя", prod.BankName);
        Blocks.RN(b, "БИК", prod.BankBik);
        Blocks.RN(b, "Корреспондентский счёт", prod.BankKor);
        Blocks.RN(b, "Расчётный счёт", prod.BankAccount);
        Blocks.RN(b, "ИНН", prod.Inn);
        Blocks.RN(b, "КПП", prod.Kpp);
        Blocks.RN(b, "Получатель", prod.Name);
        Blocks.RN(b, "ОГРН", prod.Ogrn);
        Blocks.RN(b, "SWIFT", prod.BankSwift);
        return b;
    }
}
