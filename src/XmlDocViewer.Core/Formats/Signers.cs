using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Подписант: должность, ФИО, полномочия, доверенность.</summary>
public sealed class Signer
{
    public string? Position { get; set; }
    public string? Fio { get; set; }
    public string? Org { get; set; }
    public string? Inn { get; set; }
    public string? Kind { get; set; } // ФЛ / ИП / ЮЛ
    public string? Basis { get; set; } // ОснПолн
    public string? Other { get; set; } // ИныеСвед, ДопСведПодп
    public List<string> Details { get; } = new();

    public string Display
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Position)) parts.Add(Position!.Trim());
            if (!string.IsNullOrWhiteSpace(Fio)) parts.Add(Fio!.Trim());
            if (!string.IsNullOrWhiteSpace(Org)) parts.Add(Org!.Trim());
            return string.Join(", ", parts);
        }
    }

    public IEnumerable<Requisite> ToRequisites(string role)
    {
        if (!string.IsNullOrWhiteSpace(Position)) yield return new Requisite(role + ": должность", Position!);
        if (!string.IsNullOrWhiteSpace(Fio)) yield return new Requisite(role + ": ФИО", Fio!);
        if (!string.IsNullOrWhiteSpace(Org)) yield return new Requisite(role + ": организация", Org!);
        if (!string.IsNullOrWhiteSpace(Inn)) yield return new Requisite(role + ": ИНН", Inn!);
        if (!string.IsNullOrWhiteSpace(Kind)) yield return new Requisite(role + ": вид лица", Kind!);
        if (!string.IsNullOrWhiteSpace(Basis)) yield return new Requisite(role + ": основание полномочий", Basis!);
        if (!string.IsNullOrWhiteSpace(Other)) yield return new Requisite(role + ": иные сведения", Other!);
        foreach (var d in Details) yield return new Requisite(role + ": сведения", d);
    }
}

/// <summary>Разбор блоков подписантов в разных версиях форматов ФНС.</summary>
public static class Signers
{
    /// <summary>Подписант форматов 5.02/5.03 (УПД, УКД, ответы покупателя и т. п.).</summary>
    public static Signer ReadV5(FormatContext c, XmlElem e)
    {
        e.ConsumedElement = true;
        var s = new Signer();
        s.Position = H.AN(c, e, "Должн");
        var tip = H.AN(c, e, "ТипПодпис");
        var dp = H.AN(c, e, "ДатаПодДок");
        var sp = H.AN(c, e, "СпосПодтПолном");
        var ds = H.AN(c, e, "ДопСведПодп");
        if (tip != null) s.Details.Add("Тип подписи: " + tip);
        if (dp != null) s.Details.Add("Дата подписания: " + dp);
        if (sp != null) s.Details.Add("Способ подтверждения полномочий: " + sp);
        if (ds != null) s.Details.Add("Дополнительные сведения о подписи: " + ds);
        s.Fio = Common.TakeFio(c, e.Child("ФИО"));
        foreach (var ch in e.Children)
        {
            switch (ch.Name)
            {
                case "ФИО": break;
                case "СвДоверЭл":
                {
                    ch.ConsumedElement = true;
                    var parts = new List<string>();
                    var nom = H.AN(c, ch, "НомДовер"); if (nom != null) parts.Add("№ " + nom);
                    var dat = H.AN(c, ch, "ДатаВыдДовер"); if (dat != null) parts.Add("от " + dat);
                    var vn = H.AN(c, ch, "ВнНомДовер"); if (vn != null) parts.Add("внутр. № " + vn);
                    var vr = H.AN(c, ch, "ДатаВнРегДовер"); if (vr != null) parts.Add("дата внутр. рег. " + vr);
                    var isx = H.AN(c, ch, "ИдСистХран"); if (isx != null) parts.Add("ИдСистХран: " + isx);
                    var url = H.AN(c, ch, "УРЛСист"); if (url != null) parts.Add("УРЛСист: " + url);
                    if (parts.Count > 0) s.Details.Add("Электронная доверенность (машиночитаемая): " + string.Join(", ", parts));
                    break;
                }
                case "СвДоверБум":
                {
                    ch.ConsumedElement = true;
                    var parts = new List<string>();
                    var dat = H.AN(c, ch, "ДатаВыдДовер"); if (dat != null) parts.Add("от " + dat);
                    var vn = H.AN(c, ch, "ВнНомДовер"); if (vn != null) parts.Add("внутр. № " + vn);
                    var sv = H.AN(c, ch, "СвИдДовер"); if (sv != null) parts.Add("свидетельство: " + sv);
                    var fio = Common.TakeFio(c, ch.Child("ФИО"));
                    if (fio != null) parts.Add("ФИО: " + fio);
                    if (parts.Count > 0) s.Details.Add("Бумажная доверенность: " + string.Join(", ", parts));
                    break;
                }
                default:
                    s.Details.Add(Participants.DescribeElement(c, ch));
                    break;
            }
        }
        return s;
    }

    /// <summary>Подписант форматов 5.01 (выбор ФЛ / ИП / ЮЛ).</summary>
    public static Signer ReadV501(FormatContext c, XmlElem e, string basisAttr = "ОснПолн")
    {
        e.ConsumedElement = true;
        var s = new Signer();
        var obl = H.AN(c, e, "ОблПолн");
        var st = H.AN(c, e, "Статус");
        var op = H.AN(c, e, basisAttr);
        var opOrg = H.AN(c, e, "ОснПолнОрг");
        if (obl != null) s.Details.Add("Область полномочий: " + obl);
        if (st != null) s.Details.Add("Статус: " + st);
        if (op != null) s.Basis = op;
        if (opOrg != null) s.Details.Add("Основание полномочий организации: " + opOrg);

        foreach (var ch in e.Children)
        {
            switch (ch.Name)
            {
                case "ФЛ":
                case "ИП":
                case "ЮЛ":
                {
                    ch.ConsumedElement = true;
                    s.Kind = ch.Name;
                    s.Fio = Common.TakeFio(c, ch.Child("ФИО"));
                    if (ch.Name == "ЮЛ")
                    {
                        s.Org = H.AN(c, ch, "НаимОрг");
                        s.Inn = H.AN(c, ch, "ИННЮЛ");
                        s.Position = H.AN(c, ch, "Должн") ?? s.Position;
                    }
                    else
                    {
                        s.Inn = H.AN(c, ch, "ИННФЛ") ?? s.Inn;
                        if (ch.Name == "ИП")
                        {
                            var reg = H.AN(c, ch, "СвГосРегИП");
                            if (reg != null) s.Details.Add("ОГРНИП: " + reg);
                        }
                    }
                    var other = H.AN(c, ch, "ИныеСвед");
                    if (other != null) s.Other = other;
                    break;
                }
                default:
                    s.Details.Add(Participants.DescribeElement(c, ch));
                    break;
            }
        }
        return s;
    }

    /// <summary>Подписант с отдельным ФИО и доверенностью (счёт на оплату, акт сверки, 5.02/5.03 без вида лица).</summary>
    public static Signer ReadWithFio(FormatContext c, XmlElem e)
    {
        e.ConsumedElement = true;
        var s = new Signer();
        s.Position = H.AN(c, e, "Должн");
        var tip = H.AN(c, e, "ТипПодпис");
        var dat = H.AN(c, e, "ДатаПодДок") ?? H.AN(c, e, "ДатаДок");
        var spos = H.AN(c, e, "СпосПодтПолном");
        var dop = H.AN(c, e, "ДопСведПодп");
        var stat = H.AN(c, e, "СтатПодп");
        var ids = H.AN(c, e, "ИдСистХран");
        if (tip != null) s.Details.Add("Тип подписи: " + tip);
        if (stat != null) s.Details.Add("Статус подписанта: " + stat);
        if (dat != null) s.Details.Add("Дата подписания: " + dat);
        if (spos != null) s.Details.Add("Способ подтверждения полномочий: " + spos);
        if (dop != null) s.Other = dop;
        if (ids != null) s.Details.Add("ИдСистХран: " + ids);
        s.Fio = Common.TakeFio(c, e.Child("ФИО"));
        foreach (var ch in e.Children)
        {
            switch (ch.Name)
            {
                case "ФИО": break;
                case "СвДоверЭл":
                case "СвДовер":
                {
                    ch.ConsumedElement = true;
                    var parts = new List<string>();
                    var nom = H.AN(c, ch, "НомДовер"); if (nom != null) parts.Add("№ " + nom);
                    var d1 = H.AN(c, ch, "ДатаВыдДовер") ?? H.AN(c, ch, "ДатаНач") ?? H.AN(c, ch, "ДатаДовер");
                    if (d1 != null) parts.Add("от " + d1);
                    var d2 = H.AN(c, ch, "ДатаВнРегДовер"); if (d2 != null) parts.Add("дата внутр. рег. " + d2);
                    var vn = H.AN(c, ch, "ВнНомДовер"); if (vn != null) parts.Add("внутр. № " + vn);
                    var isx = H.AN(c, ch, "ИдСистХран"); if (isx != null) parts.Add("ИдСистХран: " + isx);
                    var sg = H.AN(c, ch, "СведСистОтм"); if (sg != null) parts.Add("Сведения о системе отметок: " + sg);
                    var url = H.AN(c, ch, "УРЛСист"); if (url != null) parts.Add("УРЛСист: " + url);
                    if (parts.Count > 0) s.Details.Add("Доверенность: " + string.Join(", ", parts));
                    break;
                }
                case "СвДоверБум":
                {
                    ch.ConsumedElement = true;
                    var parts = new List<string>();
                    var dat2 = H.AN(c, ch, "ДатаВыдДовер") ?? H.AN(c, ch, "ДатаДовер");
                    if (dat2 != null) parts.Add("от " + dat2);
                    var vn = H.AN(c, ch, "ВнНомДовер"); if (vn != null) parts.Add("внутр. № " + vn);
                    var sv = H.AN(c, ch, "СвИдДовер"); if (sv != null) parts.Add("свидетельство: " + sv);
                    var fio = Common.TakeFio(c, ch.Child("ФИО"));
                    if (fio != null) parts.Add("ФИО: " + fio);
                    if (parts.Count > 0) s.Details.Add("Бумажная доверенность: " + string.Join(", ", parts));
                    break;
                }
                default:
                    s.Details.Add(Participants.DescribeElement(c, ch));
                    break;
            }
        }
        return s;
    }

    /// <summary>Список подписантов из контейнера Подписант.</summary>
    public static List<Signer> ReadAllV501(FormatContext c, XmlElem doc, string basisAttr = "ОснПолн")
    {
        var list = new List<Signer>();
        foreach (var ch in doc.Children)
        {
            if (ch.Name != "Подписант") continue;
            var el = ch;
            el.ConsumedElement = true;
            if (el.HasChild("ФЛ") || el.HasChild("ИП") || el.HasChild("ЮЛ"))
                list.Add(ReadV501(c, el, basisAttr));
            else
                list.Add(ReadWithFio(c, el));
        }
        return list;
    }
}
