using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма машиночитаемой доверенности (МЧД, формат 885_00, версии 5.01/5.02/5.03).</summary>
public sealed class McdFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "mchd-885";
    public string DisplayName => "Машиночитаемая доверенность (МЧД)";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01", "5.02", "5.03" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey == "Доверенность") return true;
        if (id.RootKey != "Файл") return false;
        var doc = id.Document;
        return doc != null && (doc.Child("СвДов") != null || doc.Child("Довер") != null || doc.Child("Передов") != null);
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (doc == null) return false;
        var knd = doc.Attr("КНД")?.Trim();
        bool looksDovel = doc.Child("СвДов") != null || doc.Child("Довер") != null || doc.Child("Передов") != null;
        return looksDovel && (knd == "1110310" || knd == null);
    }

    public PrintForm Build(FormatContext c)
    {
        var root = c.Root;
        var form = c.Form;
        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();
        var knd = H.AN(c, doc, "КНД");
        var kodNo = H.AN(c, doc, "КодНО");
        var regNom = H.AN(c, doc, "РегНомДовер");

        var fileReq = Blocks.Req("Файл обмена", boxed: true, fontSize: 8.5, labelWidth: 0.3);
        Blocks.RN(fileReq, "Идентификатор файла (ИдФайл)", H.AN(c, root, "ИдФайл"));
        Blocks.RN(fileReq, "Версия формата (ВерсФорм)", H.AN(c, root, "ВерсФорм"));
        Blocks.RN(fileReq, "Версия программы (ВерсПрог)", H.AN(c, root, "ВерсПрог"));
        Blocks.RN(fileReq, "КНД", knd);
        Blocks.RN(fileReq, "Код налогового органа (КодНО)", kodNo);
        Blocks.RN(fileReq, "Регистрационный номер доверенности (РегНомДовер)", regNom);
        form.ExtraKnownItems.AddRange(fileReq.Items);
        fileReq.Items.Clear();

        var dover = H.Kid(c, doc, "Довер");
        var peredov = H.Kid(c, doc, "Передов");
        var signerEl = H.Kid(c, doc, "Подписант");

        if (dover != null)
        {
            var svDov = H.Kid(c, dover, "СвДов") ?? throw new FormatException("В документе отсутствует блок «СвДов».");
            var nom = H.AN(c, svDov, "НомДовер");
            var dNach = H.AN(c, svDov, "ДатаНач");
            var dOkon = H.AN(c, svDov, "ДатаОкон");
            var proPered = H.AN(c, svDov, "ПрПередов");
            string? srok = null;
            string? dataOкон = dOkon;
            if (dataOкон == null)
            {
                // 5.01: срок действия может задаваться элементом СрокДейст.
                var sd = H.Kid(c, svDov, "СрокДейст");
                if (sd != null) srok = H.T(c, sd);
            }

            form.Title = "Машиночитаемая доверенность" + (nom != null ? " № " + nom + (dNach != null ? " от " + dNach : "") : "");
            form.Subtitle = "Печатное представление машиночитаемой доверенности (МЧД)";
            form.FormCaption = $"Машиночитаемая доверенность (МЧД), формат {version}";

            var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
            Blocks.RN(header, "Доверенность №", nom);
            Blocks.RN(header, "Дата выдачи (ДатаНач)", dNach);
            Blocks.RN(header, "Действует по (ДатаОкон)", dataOкон);
            Blocks.RN(header, "Срок действия (СрокДейст)", srok);
            Blocks.RN(header, "Возможность передоверия (ПрПередов)", proPered);
            if (regNom != null) Blocks.RN(header, "Регистрационный номер доверенности (РегНомДовер)", regNom);
            form.Blocks.Add(header);

            // КодНО, в которых действует доверенность.
            var codes = new List<string>();
            foreach (var kn in H.Kids(c, svDov, "КодНОДейст")) { var v = H.T(c, kn); if (v != null) codes.Add(v); }
            if (codes.Count > 0)
            {
                var b = Blocks.Req("Налоговые органы, в которых действует доверенность (КодНОДейст)", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("Коды налоговых органов", string.Join(", ", codes)));
                form.Blocks.Add(b);
            }

            // Доверитель.
            var doveritel = H.Kid(c, dover, "СвДоверит");
            form.Blocks.Add(BuildDoveritel(c, doveritel));

            // Представители.
            var predBlocks = new List<RequisitesBlock>();
            foreach (var up in H.Kids(c, dover, "СвУпПред")) predBlocks.Add(BuildPred(c, up, "Уполномоченный представитель"));
            form.Blocks.AddRange(predBlocks);

            // Полномочия.
            var poln = new RequisitesBlock { Title = "Полномочия представителя (ПрОблПолн)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
            var polCodes = new List<string>();
            foreach (var pe in H.Kids(c, dover, "ПрОблПолн")) { var v = H.T(c, pe); if (v != null) polCodes.Add(v); }
            if (polCodes.Count > 0) poln.Items.Add(new Requisite("Коды полномочий (ПрОблПолн)", string.Join(", ", polCodes)));
            if (poln.Items.Count > 0) form.Blocks.Add(poln);

            // Подписант.
            if (signerEl != null)
            {
                var fio = Common.TakeFio(c, signerEl);
                var b = Blocks.Req("Подписант", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("ФИО", Formatting.Fmt.OrDash(fio)));
                form.Blocks.Add(b);
            }
        }
        else if (peredov != null)
        {
            var svDovP = H.Kid(c, peredov, "СвДовП") ?? throw new FormatException("В документе отсутствует блок «СвДовП».");
            var nom = H.AN(c, svDovP, "НомДовер");
            var dNach = H.AN(c, svDovP, "ДатаНач");
            var dOkon = H.AN(c, svDovP, "ДатаОкон");
            var proPered = H.AN(c, svDovP, "ПрПередов");
            var regN = H.AN(c, svDovP, "РегНомДовN");

            form.Title = "Машиночитаемая доверенность (передоверие)" + (nom != null ? " № " + nom + (dNach != null ? " от " + dNach : "") : "");
            form.Subtitle = "Печатное представление машиночитаемой доверенности, выдаваемой в порядке передоверия";
            form.FormCaption = $"Машиночитаемая доверенность (передоверие), формат {version}";

            var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
            Blocks.RN(header, "Доверенность в порядке передоверия №", nom);
            Blocks.RN(header, "Дата выдачи (ДатаНач)", dNach);
            Blocks.RN(header, "Действует по (ДатаОкон)", dOkon);
            Blocks.RN(header, "Возможность передоверия (ПрПередов)", proPered);
            if (regNom != null) Blocks.RN(header, "Регистрационный номер доверенности (РегНомДовер)", regNom);
            if (regN != null) Blocks.RN(header, "Регистрационный номер (РегНомДовN)", regN);
            form.Blocks.Add(header);

            // Основная доверенность.
            var osn = H.Kid(c, svDovP, "СвОснДов");
            if (osn != null)
            {
                var b = BuildOsnDov(c, osn);
                form.Blocks.Add(b);
            }
            // Доверитель по основной доверенности (СвДоверщП).
            var doveritelP = H.Kid(c, svDovP, "СвДоверщП");
            if (doveritelP != null)
            {
                var b = new RequisitesBlock { Title = "Доверитель по основной доверенности (СвДоверщП)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
                foreach (var ch in doveritelP.Children)
                {
                    AddTree(b, c, ch, (ch.Name == "СвОрг" || ch.Name == "СвФЛ") ? Labels.Of(ch.Name) : ch.Name);
                }
                form.Blocks.Add(b);
            }

            var codes = new List<string>();
            foreach (var kn in H.Kids(c, svDovP, "КодНОДейст")) { var v = H.T(c, kn); if (v != null) codes.Add(v); }
            if (codes.Count > 0)
            {
                var b = Blocks.Req("Налоговые органы, в которых действует доверенность (КодНОДейст)", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("Коды налоговых органов", string.Join(", ", codes)));
                form.Blocks.Add(b);
            }

            var doveritel = H.Kid(c, peredov, "СвДоверщ");
            if (doveritel != null)
            {
                var b = new RequisitesBlock { Title = "Доверитель, выдающий доверенность в порядке передоверия (СвДоверщ)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
                foreach (var ch in doveritel.Children)
                {
                    AddTree(b, c, ch, (ch.Name == "СвОрг" || ch.Name == "СвФЛ") ? Labels.Of(ch.Name) : ch.Name);
                }
                form.Blocks.Add(b);
            }
            foreach (var up in H.Kids(c, peredov, "СвУпПред")) form.Blocks.Add(BuildPred(c, up, "Уполномоченный представитель"));
            var polCodes = new List<string>();
            foreach (var pe in H.Kids(c, peredov, "ПрОблПолн")) { var v = H.T(c, pe); if (v != null) polCodes.Add(v); }
            if (polCodes.Count > 0)
            {
                var poln = new RequisitesBlock { Title = "Полномочия представителя (ПрОблПолн)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
                poln.Items.Add(new Requisite("Коды полномочий (ПрОблПолн)", string.Join(", ", polCodes)));
                form.Blocks.Add(poln);
            }
            if (signerEl != null)
            {
                var fio = Common.TakeFio(c, signerEl);
                var b = Blocks.Req("Подписант", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("ФИО", Formatting.Fmt.OrDash(fio)));
                form.Blocks.Add(b);
            }
        }
        else if (doc.Child("СвДов") != null)
        {
            // Версия 5.01: сведения о доверенности размещены непосредственно в «Документ».
            var svDov = H.Kid(c, doc, "СвДов") ?? throw new FormatException("В документе отсутствует блок «СвДов».");
            var nom = H.AN(c, svDov, "НомДовер");
            var dNach = H.AN(c, svDov, "ДатаНач");
            var dOkon = H.AN(c, svDov, "ДатаОкон");
            string? srok = null;
            var srokEl = H.Kid(c, svDov, "СрокДейст");
            if (srokEl != null) srok = H.T(c, srokEl);

            form.Title = "Машиночитаемая доверенность" + (nom != null ? " № " + nom + (dNach != null ? " от " + dNach : "") : "");
            form.Subtitle = "Печатное представление машиночитаемой доверенности (МЧД)";
            form.FormCaption = $"Машиночитаемая доверенность (МЧД), формат {version}";

            var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.3);
            Blocks.RN(header, "Доверенность №", nom);
            Blocks.RN(header, "Дата выдачи (ДатаНач)", dNach);
            if (dOkon != null) Blocks.RN(header, "Дата окончания действия (ДатаОкон)", dOkon);
            if (srok != null) Blocks.RN(header, "Срок действия (СрокДейст)", srok);
            form.Blocks.Add(header);

            var codes = new List<string>();
            foreach (var kn in H.Kids(c, svDov, "КодНОДейст")) { var v = H.T(c, kn); if (v != null) codes.Add(v); }
            if (codes.Count > 0)
            {
                var b = Blocks.Req("Налоговые органы, в которых действует доверенность (КодНОДейст)", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("Коды налоговых органов", string.Join(", ", codes)));
                form.Blocks.Add(b);
            }

            form.Blocks.Add(BuildDoveritel(c, H.Kid(c, doc, "СвДоверит")));

            foreach (var up in H.Kids(c, doc, "СвУпПред")) form.Blocks.Add(BuildPred(c, up, "Уполномоченный представитель"));

            if (signerEl != null)
            {
                var fio = Common.TakeFio(c, signerEl);
                var b = Blocks.Req("Подписант", boxed: true, fontSize: 9.0, labelWidth: 0.3);
                b.Items.Add(new Requisite("ФИО", Formatting.Fmt.OrDash(fio)));
                form.Blocks.Add(b);
            }
        }
        else
        {
            throw new FormatException("В документе отсутствуют сведения о доверенности (Довер / Передов / СвДов).");
        }

        form.Warnings.Add("Печатное представление МЧД не является проверкой её юридической значимости и электронной подписи.");
        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static RequisitesBlock BuildOsnDov(FormatContext c, XmlElem osn)
    {
        var b = new RequisitesBlock { Title = "Доверенность, в порядке передоверия которой выдана данная доверенность (СвОснДов)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
        var reg = H.AN(c, osn, "РегНомДов0");
        if (reg != null) b.Items.Add(new Requisite("Регистрационный номер основной доверенности (РегНомДов0)", reg));
        var osnDov = H.Kid(c, osn, "СвДоверитОсн");
        if (osnDov != null)
        {
            foreach (var ch in osnDov.Children)
            {
                ch.ConsumedElement = true;
                AddTree(b, c, ch, ch.Name);
            }
        }
        return b;
    }

    private static RequisitesBlock BuildDoveritel(FormatContext c, XmlElem? sv)
    {
        var b = new RequisitesBlock { Title = "Доверитель (СвДоверит)", Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
        if (sv == null) return b;
        sv.ConsumedElement = true;
        foreach (var ch in sv.Children)
        {
            switch (ch.Name)
            {
                case "НПЮЛ":
                {
                    ch.ConsumedElement = true;
                    b.Items.Add(new Requisite("Вид доверителя", "Юридическое лицо (НПЮЛ)"));
                    Add(b, "Наименование организации", H.AN(c, ch, "НаимОрг"));
                    Add(b, "ИНН", H.AN(c, ch, "ИННЮЛ"));
                    Add(b, "КПП", H.AN(c, ch, "КПП"));
                    Add(b, "ОГРН", H.AN(c, ch, "ОГРН"));
                    foreach (var ch2 in ch.Children)
                    {
                        ch2.ConsumedElement = true;
                        if (ch2.Name == "АдрРФ") { Add(b, "Адрес", AddressDov(c, ch2)); }
                        else if (ch2.Name == "ЛицоБезДов") { AddTree(b, c, ch2, "Лицо, действующее без доверенности"); }
                        else AddTree(b, c, ch2, ch2.Name);
                    }
                    break;
                }
                case "ИО":
                {
                    ch.ConsumedElement = true;
                    b.Items.Add(new Requisite("Вид доверителя", "Иная организация (ИО)"));
                    Add(b, "Наименование", H.AN(c, ch, "НаимИО"));
                    Add(b, "ИНН", H.AN(c, ch, "ИННЮЛ"));
                    Add(b, "КПП", H.AN(c, ch, "КПП"));
                    Add(b, "Страна регистрации", H.AN(c, ch, "СтрРег"));
                    Add(b, "Наименование регистрирующего органа", H.AN(c, ch, "НаимРегОрг"));
                    Add(b, "Регистрационный номер", H.AN(c, ch, "РегНомер"));
                    Add(b, "Код налогоплательщика в стране регистрации", H.AN(c, ch, "КодНПРег"));
                    foreach (var ch2 in ch.Children)
                    {
                        ch2.ConsumedElement = true;
                        if (ch2.Name == "АдрСтрРег") { Add(b, "Адрес страны регистрации", AddressDov(c, ch2)); }
                        else if (ch2.Name == "СвРукОП")
                        {
                            var pp = new List<string>();
                            foreach (var a in ch2.Attributes) { if (a.Namespace.Length == 0) { pp.Add(Labels.Of(a.Name).Equals(a.Name) ? a.Name + ": " + a.Value : Labels.Of(a.Name) + ": " + a.Value); } }
                            ch2.ConsumedAttributes!.Clear();
                            foreach (var a in ch2.Attributes) ch2.ConsumedAttributes.Add(a.Name);
                            Add(b, "Руководитель (СвРукОП)", string.Join(", ", pp));
                        }
                        else AddTree(b, c, ch2, ch2.Name);
                    }
                    break;
                }
                case "НПФЛ":
                {
                    ch.ConsumedElement = true;
                    b.Items.Add(new Requisite("Вид доверителя", "Физическое лицо, в том числе индивидуальный предприниматель (НПФЛ)"));
                    AddTree(b, c, ch, "");
                    break;
                }
                default:
                    AddTree(b, c, ch, ch.Name);
                    break;
            }
        }
        return b;
    }

    private static RequisitesBlock BuildPred(FormatContext c, XmlElem up, string title)
    {
        var b = new RequisitesBlock { Title = title, Boxed = true, FontSize = 9.0, LabelWidth = 0.3 };
        up.ConsumedElement = true;
        var polCodes = new List<string>();
        void ProcessPred(XmlElem ch)
        {
            ch.ConsumedElement = true;
            if (ch.Name == "СвОрг")
            {
                AddOrg(b, c, ch);
            }
            else if (ch.Name == "СведФизЛ")
            {
                var fio = Common.TakeFio(c, ch.Child("ФИО"));
                Add(b, "ФИО", fio);
                foreach (var a in ch.Attributes)
                {
                    if (a.Namespace.Length == 0 && !string.IsNullOrWhiteSpace(a.Value) && a.Name != "НомЕРН")
                        b.Items.Add(new Requisite(Labels.Of(a.Name), a.Value));
                    if (a.Name == "НомЕРН" && !string.IsNullOrWhiteSpace(a.Value)) b.Items.Add(new Requisite("Номер ЕРН", a.Value));
                }
                ch.ConsumedAttributes!.Clear();
                foreach (var a in ch.Attributes) ch.ConsumedAttributes.Add(a.Name);
                foreach (var ch2 in ch.Children)
                {
                    if (ch2.Name == "ФИО") continue;
                    ch2.ConsumedElement = true;
                    if (ch2.Name == "УдЛичн") AddUdLichn(b, c, ch2);
                    else if (ch2.Name == "АдрМЖ" || ch2.Name == "АдрМЖФакт") AddTree(b, c, ch2, Labels.Of(ch2.Name));
                    else AddTree(b, c, ch2, Labels.Of(ch2.Name));
                }
            }
            else if (ch.Name == "СвФЛ")
            {
                // 5.01
                var fio = Common.TakeFio(c, ch.Child("ФИО"));
                Add(b, "ФИО", fio);
                AddTreeAttrs(b, c, ch);
            }
            else
            {
                AddTree(b, c, ch, Labels.Of(ch.Name));
            }
        }
        foreach (var ch in up.Children)
        {
            if (ch.Name == "ПрОблПолн")
            {
                ch.ConsumedElement = true;
                var v = H.T(c, ch);
                if (v != null) polCodes.Add(v);
            }
            else if (ch.Name == "СвПред")
            {
                // 5.01: сведения о представителе вложены в элемент «СвПред».
                ch.ConsumedElement = true;
                foreach (var pc in ch.Children) ProcessPred(pc);
            }
            else ProcessPred(ch);
        }
        if (polCodes.Count > 0) b.Items.Add(new Requisite("Коды полномочий (ПрОблПолн)", string.Join(", ", polCodes)));
        return b;
    }

    private static void AddUdLichn(RequisitesBlock b, FormatContext c, XmlElem ud)
    {
        var parts = new List<string>();
        var code = H.AN(c, ud, "КодВидДок");
        var ser = H.AN(c, ud, "СерНомДок");
        var dat = H.AN(c, ud, "ДатаДок");
        var vyd = H.AN(c, ud, "ВыдДок");
        var kv = H.AN(c, ud, "КодВыдДок");
        if (code != null) parts.Add("вид документа (код " + code + ")");
        if (ser != null) parts.Add("серия и номер: " + ser);
        if (dat != null) parts.Add("дата выдачи: " + dat);
        if (vyd != null) parts.Add("кем выдан: " + vyd);
        if (kv != null) parts.Add("код подразделения: " + kv);
        foreach (var ch in ud.Children) { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) parts.Add(Labels.Of(ch.Name) + ": " + v); }
        Add(b, "Документ, удостоверяющий личность (УдЛичн)", string.Join(", ", parts));
    }

    private static string? AddressDov(FormatContext c, XmlElem e)
    {
        var parts = new List<string>();
        foreach (var ch in e.Children)
        {
            ch.ConsumedElement = true;
            var v = H.T(c, ch);
            if (v != null) parts.Add(v);
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static void Add(RequisitesBlock b, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) b.Items.Add(new Requisite(label, value.Trim()));
    }

    private static void AddOrg(RequisitesBlock b, FormatContext c, XmlElem org)
    {
        org.ConsumedElement = true;
        Add(b, "Наименование организации", H.AN(c, org, "НаимОрг"));
        Add(b, "ИНН", H.AN(c, org, "ИННЮЛ"));
        Add(b, "КПП", H.AN(c, org, "КПП"));
        Add(b, "ОГРН", H.AN(c, org, "ОГРН"));
        foreach (var ch in org.Children)
        {
            ch.ConsumedElement = true;
            if (ch.Name == "ФИО") continue;
            AddTree(b, c, ch, Labels.Of(ch.Name));
        }
    }

    private static void AddTreeAttrs(RequisitesBlock b, FormatContext c, XmlElem e)
    {
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            e.ConsumedAttributes!.Add(a.Name);
            if (!string.IsNullOrWhiteSpace(a.Value)) b.Items.Add(new Requisite(Labels.Of(a.Name), a.Value.Trim()));
        }
    }

    /// <summary>Универсальное представление поддерева МЧД в виде реквизитов с русскими наименованиями.</summary>
    private static void AddTree(RequisitesBlock b, FormatContext c, XmlElem e, string? labelOverride)
    {
        e.ConsumedElement = true;
        if (e.Name == "ФИО")
        {
            var fio = Common.FioFull(c, e);
            Add(b, labelOverride ?? "ФИО", fio);
            return;
        }
        if (e.Name == "УдЛичн")
        {
            AddUdLichn(b, c, e);
            return;
        }
        if (e.Name is "АдрРФ" or "АдрСтрРег")
        {
            Add(b, labelOverride ?? "Адрес", AddressDov(c, e));
            return;
        }
        var prefix = string.IsNullOrEmpty(labelOverride) ? Labels.Of(e.Name) : labelOverride!;
        // Собственные атрибуты.
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            e.ConsumedAttributes!.Add(a.Name);
            if (string.IsNullOrWhiteSpace(a.Value)) continue;
            var lbl = prefix == "" ? Labels.Of(a.Name) : prefix + " — " + Labels.Of(a.Name);
            b.Items.Add(new Requisite(lbl, a.Value.Trim()));
        }
        // Текст.
        if (e.Text != null && !string.IsNullOrWhiteSpace(e.Text) && e.Children.Count == 0)
        {
            e.ConsumedText = true;
            Add(b, prefix, e.Text.Trim());
            return;
        }
        if (e.Text != null && !string.IsNullOrWhiteSpace(e.Text))
        {
            e.ConsumedText = true;
            Add(b, prefix, e.Text.Trim());
        }
        // Дочерние элементы.
        foreach (var ch in e.Children)
        {
            if (ch.Name == "ФИО")
            {
                var fio = Common.FioFull(c, ch);
                ch.ConsumedElement = true;
                Add(b, prefix + " — ФИО", fio);
            }
            else if (ch.Name == "УдЛичн")
            {
                AddUdLichn(b, c, ch);
            }
            else if (ch.Name is "АдрРФ" or "АдрСтрРег" or "АдрРус" or "АдрЛат")
            {
                ch.ConsumedElement = true;
                var parts = new List<string>();
                foreach (var ch2 in ch.Children) { ch2.ConsumedElement = true; var v = H.T(c, ch2); if (v != null) parts.Add(v); }
                Add(b, prefix + " — " + Labels.Of(ch.Name), parts.Count > 0 ? string.Join(", ", parts) : null);
            }
            else
            {
                AddTree(b, c, ch, ch.Name == "ЛицоБезДов" || ch.Name == "СвОрг" || ch.Name == "СвФЛ" ? Labels.Of(ch.Name) : (prefix == "" ? Labels.Of(ch.Name) : prefix + " — " + Labels.Of(ch.Name)));
            }
        }
    }
}
