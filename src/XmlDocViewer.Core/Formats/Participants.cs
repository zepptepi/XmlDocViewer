using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Представление участника факта хозяйственной жизни (продавец, покупатель, грузоотправитель и т. п.).</summary>
public sealed class Party
{
    public string? Name { get; set; }
    public string? Inn { get; set; }
    public string? Kpp { get; set; }
    public string? Ogrn { get; set; }
    public string? Ogrnip { get; set; }
    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }
    public string? Ident { get; set; }
    public string? Fio { get; set; }
    public string? Address { get; set; }
    public string? Bank { get; set; }
    public string? Contact { get; set; }
    public string? OgrnipDate { get; set; }
    public string? Registration { get; set; } // СвГосРегИП / СвГосРегИПВыдДов
    public string? Status { get; set; }      // ИдСтатЛ / ИдСтат
    public string? Other { get; set; }       // ИныеСвед
    public string? Snils { get; set; }
    public string? Position { get; set; }
    public string? BankName { get; set; }
    public string? BankBik { get; set; }
    public string? BankKor { get; set; }
    public string? BankAccount { get; set; }
    public string? BankSwift { get; set; }
    public XmlElem? BankRaw { get; set; }
    public List<string> Extra { get; } = new();

    /// <summary>Наименование для печати: организация, ФИО ИП/физлица или иностранная организация.</summary>
    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Name)) return Name!.Trim();
            if (!string.IsNullOrWhiteSpace(Fio)) return Fio!.Trim();
            if (!string.IsNullOrWhiteSpace(Ident)) return Ident!.Trim();
            return "";
        }
    }

    /// <summary>«ИНН/КПП» (как в графах 2б/6б счёта-фактуры).</summary>
    public string InnKpp
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Inn)) parts.Add("ИНН " + Inn!.Trim());
            if (!string.IsNullOrWhiteSpace(Kpp)) parts.Add("КПП " + Kpp!.Trim());
            return string.Join(", ", parts);
        }
    }

    public string InnOnly => string.IsNullOrWhiteSpace(Inn) ? "" : "ИНН " + Inn!.Trim();

    /// <summary>Подробное описание участника (банк, контакт, ОКПО и т. п.) — только для справочного блока под формой.</summary>
    public IEnumerable<Requisite> ToExtraRequisites(string role)
    {
        if (!string.IsNullOrWhiteSpace(Ogrn)) yield return new Requisite("Банк / реквизиты: " + role, "ОГРН " + Ogrn);
        if (!string.IsNullOrWhiteSpace(Ogrnip)) yield return new Requisite("Банк / реквизиты: " + role, "ОГРНИП " + Ogrnip);
        if (!string.IsNullOrWhiteSpace(OgrnipDate)) yield return new Requisite("Реквизиты участника: " + role, "дата ОГРНИП " + OgrnipDate + (Ogrnip != null ? " (ОГРНИП " + Ogrnip + ")" : ""));
        if (!string.IsNullOrWhiteSpace(Snils)) yield return new Requisite("Реквизиты участника: " + role, "СНИЛС " + Snils);
        if (!string.IsNullOrWhiteSpace(Status)) yield return new Requisite("Реквизиты участника: " + role, "статус " + Status);
        if (!string.IsNullOrWhiteSpace(Registration)) yield return new Requisite("Реквизиты участника: " + role, "регистрация " + Registration);
        if (!string.IsNullOrWhiteSpace(CountryName) || !string.IsNullOrWhiteSpace(CountryCode))
            yield return new Requisite("Реквизиты участника: " + role, "страна " + string.Join(" ", new[] { CountryName, CountryCode == null ? null : "(" + CountryCode + ")" }.Where(x => !string.IsNullOrWhiteSpace(x))));
        if (!string.IsNullOrWhiteSpace(Ident)) yield return new Requisite("Реквизиты участника: " + role, "идентификатор " + Ident);
        if (!string.IsNullOrWhiteSpace(Other)) yield return new Requisite("Реквизиты участника: " + role, "иные сведения: " + Other);
        if (!string.IsNullOrWhiteSpace(Bank)) yield return new Requisite("Банковские реквизиты: " + role, Bank!);
        if (!string.IsNullOrWhiteSpace(Contact)) yield return new Requisite("Контактные данные: " + role, Contact!);
        foreach (var x in Extra) yield return new Requisite("Иные сведения об участнике: " + role, x);
    }
}

/// <summary>Разбор структур участников (УчастникТип / СвПродПокТип / СвФЛТип и т. п.) в разных версиях форматов.</summary>
public static class Participants
{
    /// <summary>Читает элемент участника (любой из вариантов XSD) и помечает прочитанное использованным.</summary>
    public static Party? Read(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        e.ConsumedElement = true;
        var p = new Party();

        foreach (var ch in e.Children)
        {
            switch (ch.Name)
            {
                case "ИдСв":
                    ch.ConsumedElement = true;
                    ReadIdSv(c, ch, p);
                    break;
                case "СвЮЛ":
                case "СвЮЛУч":
                    ch.ConsumedElement = true;
                    ReadYul(c, ch, p);
                    break;
                case "СвИП":
                    ch.ConsumedElement = true;
                    ReadIp(c, ch, p);
                    break;
                case "СвФЛ":
                case "СвФЛУч":
                case "СвФЛУчастФХЖ":
                    ch.ConsumedElement = true;
                    ReadFl(c, ch, p);
                    break;
                case "СвИнНеУч":
                    ch.ConsumedElement = true;
                    ReadInNeu(c, ch, p);
                    break;
                case "СвОрг":
                    ch.ConsumedElement = true;
                    ReadOrgChoice(c, ch, p);
                    break;
                case "СвЮЛЕИО":
                case "СвРукОП":
                    ch.ConsumedElement = true;
                    ReadFl(c, ch, p);
                    break;
                case "Адрес":
                    p.Address = Common.Address(c, ch);
                    break;
                case "БанкРекв":
                    p.BankRaw = ch;
                    p.Bank = Common.BankRequisites(c, ch);
                    p.BankAccount = ch.Attr("НомерСчета");
                    p.BankName = ch.Attr("НаимБанк");
                    p.BankBik = ch.Attr("БИК");
                    p.BankKor = ch.Attr("КорСчет");
                    p.BankSwift = ch.Attr("SWIFTКод");
                    var svb = ch.Child("СвБанк");
                    if (svb != null)
                    {
                        p.BankName ??= svb.Attr("НаимБанк");
                        p.BankBik ??= svb.Attr("БИК");
                        p.BankKor ??= svb.Attr("КорСчет");
                    }
                    break;
                case "Контакт":
                    p.Contact = Common.Contact(c, ch);
                    break;
                case "СвГосРегИП":
                {
                    var v = H.T(c, ch);
                    if (v != null) { if (p.Registration == null) p.Registration = v; else p.Extra.Add("СвГосРегИП: " + v); }
                    break;
                }
                case "СвГосРегИПВыдДов":
                {
                    var v = H.T(c, ch);
                    if (v != null) { if (p.Registration == null) p.Registration = v; else p.Extra.Add("СвГосРегИПВыдДов: " + v); }
                    break;
                }
                case "СвРосОрг":
                case "СвИнОрг":
                {
                    ch.ConsumedElement = true;
                    ReadOrgAttrs(c, ch, p);
                    break;
                }
                case "СвДоверЭл":
                case "СвДоверБум":
                    // Доверенности подписанта обрабатываются отдельно в блоках подписантов.
                    break;
                default:
                    // Неизвестные дочерние элементы участника не теряем.
                    p.Extra.Add(DescribeElement(c, ch));
                    break;
            }
        }

        // Атрибуты участника (ОКПО, СтруктПодр, ИнфДляУчаст, КраткНазв, СокрНаим, КодОПФ, ПолнНаимОПФ и т. д.).
        foreach (var a in e.Attributes.ToList())
        {
            if (a.Namespace.Length != 0) continue;
            var v = H.AN(c, e, a.Name);
            if (v == null) continue;
            switch (a.Name)
            {
                case "ОКПО": p.Extra.Add("ОКПО: " + v); break;
                case "КраткНазв": p.Extra.Add("Краткое наименование: " + v); break;
                case "СокрНаим": p.Extra.Add("Сокращённое наименование: " + v); break;
                case "СтруктПодр": p.Extra.Add("Структурное подразделение: " + v); break;
                case "ИнфДляУчаст": p.Extra.Add("Иные сведения: " + v); break;
                case "КодОПФ": p.Extra.Add("Код ОПФ: " + v); break;
                case "ПолнНаимОПФ": p.Extra.Add("Полное наименование ОПФ: " + v); break;
                default: p.Extra.Add(a.Name + ": " + v); break;
            }
        }
        return p;
    }

    private static void ReadIdSv(FormatContext c, XmlElem idSv, Party p)
    {
        foreach (var ch in idSv.Children)
        {
            ch.ConsumedElement = true;
            switch (ch.Name)
            {
                case "СвИП": ReadIp(c, ch, p); break;
                case "СвЮЛУч":
                case "СвЮЛ": ReadYul(c, ch, p); break;
                case "СвИнНеУч": ReadInNeu(c, ch, p); break;
                case "СвФЛ":
                case "СвФЛУч":
                case "СвФЛУчастФХЖ": ReadFl(c, ch, p); break;
                case "СвОрг": ReadOrgChoice(c, ch, p); break;
                default:
                    var v = H.T(c, ch);
                    if (v != null) p.Extra.Add(ch.Name + ": " + v);
                    break;
            }
        }
    }

    private static void ReadOrgChoice(FormatContext c, XmlElem e, Party p)
    {
        foreach (var ch in e.Children)
        {
            ch.ConsumedElement = true;
            switch (ch.Name)
            {
                case "СвЮЛ": ReadYul(c, ch, p); break;
                case "ИнОрг": ReadInOrg(c, ch, p); break;
                default:
                    var v = H.T(c, ch);
                    if (v != null) p.Extra.Add(ch.Name + ": " + v);
                    break;
            }
        }
    }

    private static void ReadYul(FormatContext c, XmlElem e, Party p)
    {
        p.Name = H.AN(c, e, "НаимОрг") ?? p.Name;
        p.Inn = H.AN(c, e, "ИННЮЛ") ?? p.Inn;
        p.Kpp = H.AN(c, e, "КПП") ?? p.Kpp;
        p.Ogrn = H.AN(c, e, "ОГРН") ?? p.Ogrn;
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            var v = H.AN(c, e, a.Name);
            if (v == null) continue;
            switch (a.Name)
            {
                case "НаимОрг": case "ИННЮЛ": case "КПП": case "ОГРН": break;
                default: p.Extra.Add(a.Name + ": " + v); break;
            }
        }
        foreach (var ch in e.Children) p.Extra.Add(DescribeElement(c, ch));
    }

    private static void ReadInOrg(FormatContext c, XmlElem e, Party p)
    {
        p.Name = H.AN(c, e, "НаимОрг") ?? p.Name;
        p.CountryName = H.AN(c, e, "Страна") ?? p.CountryName;
        p.Other = H.AN(c, e, "ИныеСвед") ?? p.Other;
        p.Extra.Add("Иностранная организация");
    }

    private static void ReadIp(FormatContext c, XmlElem e, Party p)
    {
        p.Fio = Common.TakeFio(c, e.Child("ФИО")) ?? p.Fio;
        p.Inn = H.AN(c, e, "ИННФЛ") ?? p.Inn;
        var reg = H.AN(c, e, "СвГосРегИП");
        if (reg != null) p.Registration = reg;
        p.Ogrnip = H.AN(c, e, "ОГРНИП") ?? p.Ogrnip;
        p.OgrnipDate = H.AN(c, e, "ДатаОГРНИП") ?? p.OgrnipDate;
        p.Other = H.AN(c, e, "ИныеСвед") ?? p.Other;
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            var v = H.AN(c, e, a.Name);
            if (v == null) continue;
            switch (a.Name)
            {
                case "ИННФЛ": case "СвГосРегИП": case "ОГРНИП": case "ДатаОГРНИП": case "ИныеСвед": case "ДефИННФЛ": break;
                default: p.Extra.Add(a.Name + ": " + v); break;
            }
        }
    }

    private static void ReadFl(FormatContext c, XmlElem e, Party p)
    {
        p.Fio = Common.TakeFio(c, e.Child("ФИО")) ?? p.Fio;
        p.Inn = H.AN(c, e, "ИННФЛ") ?? p.Inn;
        p.Snils = H.AN(c, e, "СНИЛС") ?? p.Snils;
        var reg = H.AN(c, e, "ГосРегИПВыдДов") ?? H.AN(c, e, "ГосРегИППодп");
        if (reg != null) p.Registration = reg;
        p.Ogrnip = H.AN(c, e, "ОГРНИП") ?? p.Ogrnip;
        p.Status = H.AN(c, e, "ИдСтатЛ") ?? H.AN(c, e, "ИдСтат") ?? p.Status;
        p.Other = H.AN(c, e, "ИныеСвед") ?? p.Other;
        var dolzh = H.AN(c, e, "Должн");
        if (dolzh != null) p.Position = dolzh;
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            var v = H.AN(c, e, a.Name);
            if (v == null) continue;
            switch (a.Name)
            {
                case "ИННФЛ": case "СНИЛС": case "ГосРегИПВыдДов": case "ГосРегИППодп": case "ОГРНИП": case "ИдСтатЛ": case "ИдСтат": case "ИныеСвед": case "Должн": break;
                default: p.Extra.Add(a.Name + ": " + v); break;
            }
        }
        foreach (var ch in e.Children)
        {
            if (ch.Name == "ФИО") continue;
            p.Extra.Add(DescribeElement(c, ch));
        }
    }

    private static void ReadInNeu(FormatContext c, XmlElem e, Party p)
    {
        p.Name = H.AN(c, e, "Наим") ?? p.Name;
        p.CountryCode = H.AN(c, e, "КодСтр") ?? p.CountryCode;
        p.CountryName = H.AN(c, e, "НаимСтран") ?? p.CountryName;
        p.Ident = H.AN(c, e, "Идентиф") ?? p.Ident;
        p.Status = H.AN(c, e, "ИдСтат") ?? p.Status;
        p.Other = H.AN(c, e, "ИныеСвед") ?? p.Other;
    }

    /// <summary>Организация в МЧД (СвОргТип / СведЮЛТип): НаимОрг, ИННЮЛ, КПП, ОГРН.</summary>
    public static void ReadOrgAttrs(FormatContext c, XmlElem e, Party p)
    {
        p.Name = H.AN(c, e, "НаимОрг") ?? p.Name;
        p.Inn = H.AN(c, e, "ИННЮЛ") ?? p.Inn;
        p.Kpp = H.AN(c, e, "КПП") ?? p.Kpp;
        p.Ogrn = H.AN(c, e, "ОГРН") ?? p.Ogrn;
    }

    /// <summary>Элемент «ФИО» (атрибуты) или вложенный текст — в строку.</summary>
    public static string? FioOf(FormatContext c, XmlElem parent)
    {
        var fio = parent.Child("ФИО");
        return fio != null ? Common.TakeFio(c, fio) : null;
    }

    /// <summary>Текстовое описание произвольного элемента (для «прочих» сведений).</summary>
    public static string DescribeElement(FormatContext c, XmlElem e)
    {
        e.ConsumedElement = true;
        var parts = new List<string>();
        if (e.Text != null && !string.IsNullOrWhiteSpace(e.Text))
        {
            e.ConsumedText = true;
            parts.Add(e.Text.Trim());
        }
        foreach (var a in e.Attributes)
        {
            if (a.Namespace.Length != 0) continue;
            e.ConsumedAttributes!.Add(a.Name);
            if (!string.IsNullOrWhiteSpace(a.Value)) parts.Add(Common.LabelOf(a.Name) + ": " + a.Value.Trim());
        }
        foreach (var ch in e.Children)
        {
            parts.Add(DescribeElement(c, ch));
        }
        return e.Name + (parts.Count > 0 ? " — " + string.Join(", ", parts) : "");
    }
}
