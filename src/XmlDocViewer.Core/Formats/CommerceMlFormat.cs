using XmlDocViewer.Core.Formatting;
using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Документ 1С в формате CommerceML 2.x (корневой элемент «КоммерческаяИнформация»).</summary>
public sealed class CommerceMlFormat : IDocumentFormat
{
    public string Id => "1c-commerceml";
    public string DisplayName => "Документ 1С (CommerceML)";

    public IReadOnlyList<string> SupportedVersions { get; } =
        Enumerable.Range(0, 16).Select(i => $"2.{i:00}").ToArray();

    public bool CanHandle(DocumentIdentity id)
    {
        return id.RootKey == "CommerceML:КоммерческаяИнформация" && id.Document != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");

        string? ChildText(XmlElem parent, string name)
        {
            var e = H.Kid(c, parent, name);
            return e == null ? null : H.T(c, e);
        }

        string? JoinSpace(params string?[] parts)
        {
            var xs = parts
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim())
                .ToArray();
            return xs.Length == 0 ? null : string.Join(" ", xs);
        }

        string? ReadProductTaxes(XmlElem product)
        {
            var taxesEl = H.Kid(c, product, "Налоги");
            if (taxesEl == null) return null;
            var lines = new List<string>();
            foreach (var n in H.Kids(c, taxesEl, "Налог"))
            {
                var nm = ChildText(n, "Наименование");
                var rate = ChildText(n, "Ставка");
                var sum = ChildText(n, "Сумма");
                var uch = ChildText(n, "УчтеноВСумме");
                var parts = new List<string>();
                if (nm != null) parts.Add(nm);
                if (rate != null) parts.Add("ставка " + rate);
                if (sum != null) parts.Add("сумма " + Fmt.Money(sum));
                if (uch != null) parts.Add("учтено в сумме: " + uch);
                if (parts.Count > 0) lines.Add(string.Join(", ", parts));
            }
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        string? ReadAccount(XmlElem acc)
        {
            var number = ChildText(acc, "НомерСчета");
            var bank = H.Kid(c, acc, "Банк");
            string? bankName = null, bik = null, corr = null, bankCorrText = null;
            if (bank != null)
            {
                bankName = ChildText(bank, "Наименование");
                bik = ChildText(bank, "БИК");
                corr = ChildText(bank, "СчетКорреспондентский");
                var bc = H.Kid(c, bank, "БанкКорреспондент");
                if (bc != null)
                {
                    bankCorrText = H.T(c, bc);
                    if (bankCorrText == null)
                    {
                        var bcName = ChildText(bc, "Наименование");
                        var bcBik = ChildText(bc, "БИК");
                        var bcCorr = ChildText(bc, "СчетКорреспондентский");
                        bankCorrText = Common.NonEmpty(bcName, bcBik, bcCorr);
                    }
                }
            }
            return Common.NonEmpty(
                number != null ? "счёт " + number : null,
                bankName != null ? "банк " + bankName : null,
                bik != null ? "БИК " + bik : null,
                corr != null ? "корр. счёт " + corr : null,
                bankCorrText != null ? "банк-корреспондент: " + bankCorrText : null);
        }

        var version = H.AN(c, root, "ВерсияСхемы");
        var formed = H.AN(c, root, "ДатаФормирования");
        // Служебный атрибут xsi:type дублирует имя корневого элемента и не требует отдельного вывода.
        foreach (var a in root.Attributes)
        {
            if (a.Namespace == "http://www.w3.org/2001/XMLSchema-instance" && a.Name == "type")
                root.ConsumedAttributes!.Add(a.Name);
        }

        var docId = ChildText(doc, "Ид");
        var nom = ChildText(doc, "Номер");
        var date = ChildText(doc, "Дата");
        var operation = ChildText(doc, "ХозОперация");
        var role = ChildText(doc, "Роль");
        var currency = ChildText(doc, "Валюта");
        var rate = ChildText(doc, "Курс");
        var docSum = ChildText(doc, "Сумма");
        var dueDate = ChildText(doc, "СрокПлатежа");

        var title = "Документ 1С (CommerceML)";
        if (nom != null || date != null)
            title += (nom != null ? " № " + nom : "") + (date != null ? " от " + date : "");
        form.Title = title;
        form.Subtitle = "Печатная форма документа CommerceML";
        form.FormCaption = version != null
            ? $"Документ 1С (CommerceML), формат {version}"
            : "Документ 1С (CommerceML)";

        // Основные реквизиты документа.
        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.32);
        Blocks.RN(header, "Номер", nom);
        Blocks.RN(header, "Дата", date);
        Blocks.RN(header, "Хозяйственная операция", operation);
        Blocks.RN(header, "Роль", role);
        Blocks.RN(header, "Ид", docId);
        Blocks.RN(header, "Валюта", currency);
        Blocks.RN(header, "Курс", rate);
        Blocks.RN(header, "Сумма", docSum != null ? Fmt.Money(docSum) : null);
        if (docSum != null && HasKnownCurrency(currency))
        {
            var words = RussianWords.AmountInWords(docSum, currency);
            if (words.Length > 0) Blocks.RN(header, "Сумма прописью", words);
        }
        Blocks.RN(header, "Срок платежа", dueDate);
        Blocks.RN(header, "Дата формирования", formed);
        Blocks.RN(header, "Версия схемы", version);
        form.Blocks.Add(header);

        // Контрагенты.
        var contractorsEl = H.Kid(c, doc, "Контрагенты");
        if (contractorsEl != null)
        {
            int idx = 0;
            foreach (var cont in H.Kids(c, contractorsEl, "Контрагент"))
            {
                idx++;
                var blk = Blocks.Req($"Контрагент {idx}", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                Blocks.RN(blk, "Роль", ChildText(cont, "Роль"));
                Blocks.RN(blk, "Наименование", ChildText(cont, "ОфициальноеНаименование"));
                Blocks.RN(blk, "ИНН", ChildText(cont, "ИНН"));
                Blocks.RN(blk, "КПП", ChildText(cont, "КПП"));
                Blocks.RN(blk, "Ид", ChildText(cont, "Ид"));

                var addrEl = H.Kid(c, cont, "Адрес");
                if (addrEl != null)
                {
                    Blocks.RN(blk, "Адрес", ChildText(addrEl, "Представление"));
                    var addrFields = new List<string>();
                    foreach (var ap in H.Kids(c, addrEl, "АдресноеПоле"))
                    {
                        var type = ChildText(ap, "Тип");
                        var val = ChildText(ap, "Значение");
                        var s = type != null && val != null ? type + ": " + val : Common.NonEmpty(type, val);
                        if (s != null) addrFields.Add(s);
                    }
                    if (addrFields.Count > 0) Blocks.RN(blk, "Адрес (поля)", string.Join("; ", addrFields));
                }

                var contactsEl = H.Kid(c, cont, "Контакты");
                if (contactsEl != null)
                {
                    var contacts = new List<string>();
                    foreach (var k in H.Kids(c, contactsEl, "Контакт"))
                    {
                        var type = ChildText(k, "Тип");
                        var val = ChildText(k, "Значение");
                        var s = type != null && val != null ? type + ": " + val : Common.NonEmpty(type, val);
                        if (s != null) contacts.Add(s);
                    }
                    if (contacts.Count > 0) Blocks.RN(blk, "Контакты", string.Join("; ", contacts));
                }

                var headEl = H.Kid(c, cont, "Руководитель");
                if (headEl != null)
                {
                    var pos = ChildText(headEl, "Должность");
                    var fam = ChildText(headEl, "Фамилия");
                    var nam = ChildText(headEl, "Имя");
                    var ot = ChildText(headEl, "Отчество");
                    var fio = JoinSpace(fam, nam, ot);
                    Blocks.RN(blk, "Руководитель", Common.NonEmpty(pos, fio));
                }

                var accounts = new List<string>();
                var accountsEl = H.Kid(c, cont, "РасчетныеСчета");
                if (accountsEl != null)
                {
                    foreach (var acc in H.Kids(c, accountsEl, "РасчетныйСчет"))
                    {
                        var s = ReadAccount(acc);
                        if (s != null) accounts.Add(s);
                    }
                }
                foreach (var acc in H.Kids(c, cont, "РасчетныйСчет"))
                {
                    var s = ReadAccount(acc);
                    if (s != null) accounts.Add(s);
                }
                for (int i = 0; i < accounts.Count; i++)
                    Blocks.RN(blk, accounts.Count == 1 ? "Расчётный счёт" : $"Расчётный счёт {i + 1}", accounts[i]);

                if (blk.Items.Count > 0) form.Blocks.Add(blk);
            }
        }

        // Налоги документа.
        var taxesEl = H.Kid(c, doc, "Налоги");
        if (taxesEl != null)
        {
            var taxList = H.Kids(c, taxesEl, "Налог");
            if (taxList.Count > 0)
            {
                var tt = Blocks.Table("Налоги документа", 8.0);
                tt.Columns.Add(new TableColumn { Header = "Наименование", Weight = 3.0 });
                tt.Columns.Add(new TableColumn { Header = "Ставка", Weight = 0.8, Align = TextAlign.Center });
                tt.Columns.Add(new TableColumn { Header = "Учтено в сумме", Weight = 1.3, Align = TextAlign.Center });
                tt.Columns.Add(new TableColumn { Header = "Сумма", Weight = 1.0, Align = TextAlign.Right });
                foreach (var n in taxList)
                {
                    var nm = ChildText(n, "Наименование");
                    var nRate = ChildText(n, "Ставка");
                    var uch = ChildText(n, "УчтеноВСумме");
                    var nSum = ChildText(n, "Сумма");
                    var row = new TableRow();
                    row.Cells.Add(Blocks.C(nm ?? ""));
                    row.Cells.Add(Blocks.C(nRate ?? "", align: TextAlign.Center));
                    row.Cells.Add(Blocks.C(uch ?? "", align: TextAlign.Center));
                    row.Cells.Add(Blocks.C(nSum != null ? Fmt.Money(nSum) : "", align: TextAlign.Right));
                    tt.Rows.Add(row);
                }
                form.Blocks.Add(tt);
            }
        }

        // Товары (работы, услуги).
        var goodsEl = H.Kid(c, doc, "Товары");
        if (goodsEl != null)
        {
            var items = H.Kids(c, goodsEl, "Товар");
            var gt = Blocks.Table("Товары (работы, услуги)", 7.8);
            gt.EmptyText = "Строки таблицы отсутствуют.";
            gt.Columns.Add(new TableColumn { Header = "№ п/п", Weight = 0.4, Align = TextAlign.Center });
            gt.Columns.Add(new TableColumn { Header = "Наименование", Weight = 3.4 });
            gt.Columns.Add(new TableColumn { Header = "Ед. изм.", Weight = 0.8, Align = TextAlign.Center });
            gt.Columns.Add(new TableColumn { Header = "Количество", Weight = 0.8, Align = TextAlign.Right });
            gt.Columns.Add(new TableColumn { Header = "Цена", Weight = 0.9, Align = TextAlign.Right });
            gt.Columns.Add(new TableColumn { Header = "Сумма", Weight = 1.0, Align = TextAlign.Right });
            gt.Columns.Add(new TableColumn { Header = "Налоги", Weight = 1.6 });

            int rowNo = 0;
            foreach (var tv in items)
            {
                rowNo++;
                var name = ChildText(tv, "Наименование");
                var desc = ChildText(tv, "Описание");
                var unitEl = H.Kid(c, tv, "БазоваяЕдиница");
                string? unitText = null;
                if (unitEl != null)
                {
                    var code = H.AN(c, unitEl, "Код");
                    var shortName = H.AN(c, unitEl, "НаименованиеКраткое");
                    var fullName = H.AN(c, unitEl, "НаименованиеПолное");
                    var intl = H.AN(c, unitEl, "МеждународноеСокращение");
                    var primary = shortName ?? fullName ?? (intl != null && intl != "-" ? intl : null);
                    var extras = new List<string>();
                    if (code != null) extras.Add("код " + code);
                    if (fullName != null && fullName != primary) extras.Add("полное: " + fullName);
                    if (intl != null && intl != "-" && intl != primary && intl != fullName) extras.Add("междунар.: " + intl);
                    if (primary != null)
                        unitText = extras.Count > 0 ? primary + " (" + string.Join(", ", extras) + ")" : primary;
                    else if (extras.Count > 0)
                        unitText = string.Join(", ", extras);
                }
                var price = ChildText(tv, "ЦенаЗаЕдиницу");
                var qty = ChildText(tv, "Количество");
                var rowSum = ChildText(tv, "Сумма");
                var prodTaxes = ReadProductTaxes(tv);

                var descParts = new List<string>();
                if (name != null) descParts.Add(name);
                if (desc != null && !string.Equals(desc, name, StringComparison.Ordinal)) descParts.Add(desc);

                var row = new TableRow();
                row.Cells.Add(Blocks.C(rowNo.ToString(), align: TextAlign.Center));
                row.Cells.Add(Blocks.C(string.Join("\n", descParts)));
                row.Cells.Add(Blocks.C(unitText ?? "", align: TextAlign.Center));
                row.Cells.Add(Blocks.C(Fmt.Qty(qty), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(Fmt.Price(price), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(Fmt.Money(rowSum), align: TextAlign.Right));
                row.Cells.Add(Blocks.C(prodTaxes ?? ""));
                gt.Rows.Add(row);
            }

            if (docSum != null)
            {
                var total = new TableRow { IsTotal = true, Bold = true };
                total.Cells.Add(new TableCell("Итого", colSpan: 5, bold: true, align: TextAlign.Right));
                total.Cells.Add(new TableCell(Fmt.Money(docSum), bold: true, align: TextAlign.Right));
                total.Cells.Add(new TableCell("", bold: true));
                gt.FooterRows.Add(total);
            }
            form.Blocks.Add(gt);
        }

        // Подписанты.
        var signersEl = H.Kid(c, doc, "Подписанты");
        if (signersEl != null)
        {
            var signers = new List<Signer>();
            foreach (var p in H.Kids(c, signersEl, "Подписант"))
            {
                var s = new Signer();
                s.Position = ChildText(p, "Должность");
                var fam = ChildText(p, "Фамилия");
                var nam = ChildText(p, "Имя");
                var ot = ChildText(p, "Отчество");
                s.Fio = JoinSpace(fam, nam, ot);
                signers.Add(s);
            }
            if (signers.Count > 0) Blocks.SignatureBlock(form, "Подписанты", signers);
        }

        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static bool HasKnownCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency)) return true;
        var c = currency.Trim().ToLowerInvariant();
        return c.Contains("руб") || c.Contains("доллар") || c.Contains("евро")
            || c is "643" or "840" or "978" or "rub" or "usd" or "eur";
    }
}
