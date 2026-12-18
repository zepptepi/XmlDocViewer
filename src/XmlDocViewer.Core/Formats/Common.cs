using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Общие построители блоков печатной формы для отечественных форматов ФНС.</summary>
public static class Common
{
    /// <summary>Полное ФИО из элемента ФИОТип (атрибуты Фамилия, Имя, Отчество).</summary>
    public static string? FioFull(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        var fam = H.AN(c, e, "Фамилия");
        var name = H.AN(c, e, "Имя");
        var otch = H.AN(c, e, "Отчество");
        var parts = new List<string>();
        if (fam != null) parts.Add(fam);
        if (name != null) parts.Add(name);
        if (otch != null) parts.Add(otch);
        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    public static string? FioFullFromAttrs(FormatContext c, XmlElem e)
    {
        var fam = H.AN(c, e, "Фамилия");
        var name = H.AN(c, e, "Имя");
        var otch = H.AN(c, e, "Отчество");
        var parts = new List<string>();
        if (fam != null) parts.Add(fam);
        if (name != null) parts.Add(name);
        if (otch != null) parts.Add(otch);
        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    /// <summary>Отображает элемент ФИО (атрибуты помечаются использованными).</summary>
    public static string? TakeFio(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        e.ConsumedElement = true;
        return FioFull(c, e);
    }

    public static string? Letter(string? code)
    {
        return code switch
        {
            "1" => "1",
            "2" => "2",
            "3" => "3",
            "4" => "4",
            "5" => "5",
            "6" => "6",
            null or "" => null,
            _ => code,
        };
    }

    /// <summary>Форматирует строку вида «Фамилия И.О.» из элемента ФИО. Если элемента нет — null.</summary>
    public static string? FioShort(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        return Formatting.Fmt.FioShort(H.AN(c, e, "Фамилия"), H.AN(c, e, "Имя"), H.AN(c, e, "Отчество"));
    }

    /// <summary>Адрес по элементу Адрес (АдресТип / АдрРФ / АдрГАР / АдрИнф).</summary>
    public static string? Address(FormatContext c, XmlElem? addr)
    {
        if (addr == null) return null;
        addr.ConsumedElement = true;
        var parts = new List<string>();
        if (H.AN(c, addr, "ГЛНМеста") != null)
            parts.Add("ГЛН: " + H.AN(c, addr, "ГЛНМеста"));
        foreach (var ch in addr.Children)
        {
            switch (ch.Name)
            {
                case "АдрРФ":
                {
                    ch.ConsumedElement = true;
                    var s = AddressRf(c, ch);
                    if (s != null) parts.Add(s);
                    break;
                }
                case "АдрИнф":
                {
                    ch.ConsumedElement = true;
                    var s = AddressInf(c, ch);
                    if (s != null) parts.Add(s);
                    break;
                }
                case "АдрГАР":
                {
                    ch.ConsumedElement = true;
                    var s = AddressGar(c, ch);
                    if (s != null) parts.Add(s);
                    break;
                }
                case "КодГАР":
                {
                    ch.ConsumedElement = true;
                    var v = H.T(c, ch);
                    if (v != null) parts.Add("Код ГАР: " + v);
                    break;
                }
                case "АдрИно":
                {
                    ch.ConsumedElement = true;
                    var s = AddressInf(c, ch);
                    if (s != null) parts.Add(s);
                    break;
                }
                case "АдрРус":
                case "АдрЛат":
                {
                    ch.ConsumedElement = true;
                    var v = H.T(c, ch);
                    if (v != null) parts.Add(v);
                    break;
                }
            }
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string WithPrefix(string value, string shortPrefix, string fullWord, string abbrev)
    {
        var t = value.TrimStart();
        var low = t.ToLowerInvariant();
        if (low.StartsWith(fullWord, StringComparison.Ordinal) || low.StartsWith(abbrev, StringComparison.Ordinal)) return t;
        return shortPrefix + " " + t;
    }

    private static string? AddressRf(FormatContext c, XmlElem e)
    {
        var sb = new List<string>();
        var idx = H.AN(c, e, "Индекс"); if (idx != null) sb.Add(idx);
        var reg = H.AN(c, e, "НаимРегион");
        var regCode = H.AN(c, e, "КодРегион");
        if (regCode != null) sb.Add("код региона " + regCode);
        if (reg != null) sb.Add(reg);
        var rayon = H.AN(c, e, "Район"); if (rayon != null) sb.Add(rayon);
        var city = H.AN(c, e, "Город"); if (city != null) sb.Add(city);
        var np = H.AN(c, e, "НаселПункт"); if (np != null) sb.Add(np);
        var ul = H.AN(c, e, "Улица"); if (ul != null) sb.Add(ul);
        var dom = H.AN(c, e, "Дом"); if (dom != null) sb.Add(WithPrefix(dom, "д.", "дом", "д"));
        var korp = H.AN(c, e, "Корпус"); if (korp != null) sb.Add(WithPrefix(korp, "корп.", "корпус", "корп"));
        var kv = H.AN(c, e, "Кварт"); if (kv != null) sb.Add(WithPrefix(kv, "кв.", "квартира", "кв"));
        var other = H.AN(c, e, "ИныеСвед"); if (other != null) sb.Add(other);
        return sb.Count == 0 ? null : string.Join(", ", sb);
    }

    private static string? AddressInf(FormatContext c, XmlElem e)
    {
        var parts = new List<string>();
        var country = H.AN(c, e, "НаимСтран"); if (country != null) parts.Add(country);
        var code = H.AN(c, e, "КодСтр"); if (code != null) parts.Add("код страны " + code);
        var text = H.AN(c, e, "АдрТекст"); if (text != null) parts.Add(text);
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string? AddressGar(FormatContext c, XmlElem e)
    {
        var parts = new List<string>();
        var idx = H.AN(c, e, "Индекс"); if (idx != null) parts.Add(idx);
        var id = H.AN(c, e, "ИдНом"); if (id != null) parts.Add("ид. № " + id);
        foreach (var ch in e.Children)
        {
            switch (ch.Name)
            {
                case "Регион": { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) parts.Add("регион " + v); break; }
                case "НаимРегион": { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) parts.Add(v); break; }
                case "КодРегион": { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) parts.Add("код региона " + v); break; }
                case "МуниципРайон":
                case "ГородСелПоселен":
                case "НаселенПункт":
                case "ЭлПланСтруктур":
                case "ЭлУлДорСети":
                {
                    ch.ConsumedElement = true;
                    var nam = H.AN(c, ch, "Наим"); if (nam != null) parts.Add(nam);
                    var vid = H.AN(c, ch, "Вид"); if (vid != null) parts.Add("(" + vid + ")");
                    var tip = H.AN(c, ch, "Тип"); if (tip != null) parts.Add("(" + tip + ")");
                    var kod = H.AN(c, ch, "ВидКод"); if (kod != null) parts.Add("код " + kod);
                    break;
                }
                case "ЗемелУчасток": { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) parts.Add("земельный участок " + v); break; }
                case "Здание":
                {
                    ch.ConsumedElement = true;
                    var nom = H.AN(c, ch, "Номер"); var tip = H.AN(c, ch, "Тип");
                    if (nom != null) parts.Add((tip == "двлд" ? "д. " : "здание ") + nom);
                    break;
                }
                case "ПомещЗдания":
                {
                    ch.ConsumedElement = true;
                    var nom = H.AN(c, ch, "Номер"); var tip = H.AN(c, ch, "Тип");
                    if (nom != null) parts.Add("помещение " + nom + (tip != null ? " (" + tip + ")" : ""));
                    break;
                }
                case "ПомещКвартиры":
                {
                    ch.ConsumedElement = true;
                    var nom = H.AN(c, ch, "Номер"); var tip = H.AN(c, ch, "Тип");
                    if (nom != null) parts.Add((tip == "кв" ? "кв. " : "помещение ") + nom);
                    break;
                }
                default:
                {
                    // Неизвестный дочерний элемент адреса ГАР — не теряем, выводим как есть.
                    ch.ConsumedElement = true;
                    var v = H.T(c, ch);
                    if (v != null) parts.Add(ch.Name + ": " + v);
                    break;
                }
            }
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>Банковские реквизиты участника (БанкРекв): «р/с …, банк …, БИК …, к/с …».</summary>
    public static string? BankRequisites(FormatContext c, XmlElem? bank)
    {
        if (bank == null) return null;
        bank.ConsumedElement = true;
        var parts = new List<string>();
        var rs = H.AN(c, bank, "НомерСчета"); if (rs != null) parts.Add("Счёт: " + rs);
        var inn = H.AN(c, bank, "ИННЮЛ"); if (inn != null) parts.Add("ИНН: " + inn);
        var kpp = H.AN(c, bank, "КПП"); if (kpp != null) parts.Add("КПП: " + kpp);
        var swift = H.AN(c, bank, "SWIFTКод"); if (swift != null) parts.Add("SWIFT: " + swift);
        // БанкРекв в формах 5.01/5.02/5.03 (кроме ЧЕТОП): вложенный элемент СвБанк.
        var svBank = bank.Child("СвБанк");
        if (svBank != null)
        {
            svBank.ConsumedElement = true;
            var nb = H.AN(c, svBank, "НаимБанк"); if (nb != null) parts.Add("Банк: " + nb);
            var bik = H.AN(c, svBank, "БИК"); if (bik != null) parts.Add("БИК: " + bik);
            var ks = H.AN(c, svBank, "КорСчет"); if (ks != null) parts.Add("Кор. счёт: " + ks);
        }
        // ЧЕТОП: атрибуты прямо в БанкРекв.
        var nb2 = H.AN(c, bank, "НаимБанк"); if (nb2 != null) parts.Add("Банк: " + nb2);
        var bik2 = H.AN(c, bank, "БИК"); if (bik2 != null) parts.Add("БИК: " + bik2);
        var ks2 = H.AN(c, bank, "КорСчет"); if (ks2 != null) parts.Add("Кор. счёт: " + ks2);
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>Контактные данные участника (КонтактТип).</summary>
    public static string? Contact(FormatContext c, XmlElem? k)
    {
        if (k == null) return null;
        k.ConsumedElement = true;
        var parts = new List<string>();
        var tel = H.AN(c, k, "Тлф"); if (tel != null) parts.Add("тел. " + tel);
        var mail = H.AN(c, k, "ЭлПочта"); if (mail != null) parts.Add("эл. почта " + mail);
        var other = H.AN(c, k, "ИнКонт"); if (other != null) parts.Add(other);
        foreach (var ch in k.Children)
        {
            ch.ConsumedElement = true;
            var v = H.T(c, ch);
            if (v == null) continue;
            parts.Add(ch.Name switch { "Тлф" => "тел. " + v, "ЭлПочта" => "эл. почта " + v, _ => ch.Name + ": " + v });
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>Денежное значение из элемента СумНДСТип / СумАкцизТип / СумНДСТип(УКД).</summary>
    public static string? SumChoice(FormatContext c, XmlElem? e, bool money = true)
    {
        if (e == null) return null;
        e.ConsumedElement = true;
        foreach (var ch in e.Children)
        {
            ch.ConsumedElement = true;
            var v = H.T(c, ch);
            if (ch.Name is "СумНал" or "СумНДС" or "СумАкциз")
                return v == null ? "" : (money ? Formatting.Fmt.Money(v) : v);
            if (ch.Name is "БезНДС" or "БезАкциз" or "ДефНДС")
                return v ?? "";
        }
        return null;
    }

    /// <summary>Пары «Идентиф — Значен» из элементов ТекстИнфТип.</summary>
    public static List<string> TextInfos(FormatContext c, XmlElem parent, string childName)
    {
        var list = new List<string>();
        foreach (var ch in parent.Children)
        {
            if (ch.Name != childName) continue;
            ch.ConsumedElement = true;
            var id = H.AN(c, ch, "Идентиф");
            var val = H.AN(c, ch, "Значен");
            if (id != null && val != null) list.Add(id + ": " + val);
            else if (val != null) list.Add(val);
            else if (id != null) list.Add(id);
        }
        return list;
    }

    /// <summary>Документ-реквизит (РеквДокТип в 5.02/5.03, 003): «НаимДок № … от …» + прочие атрибуты.</summary>
    public static string? RkvDoc(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        e.ConsumedElement = true;
        var parts = new List<string>();
        var nam = H.AN(c, e, "РеквНаимДок"); if (nam != null) parts.Add(nam);
        var num = H.AN(c, e, "РеквНомерДок"); if (num != null) parts.Add("№ " + num);
        var dat = H.AN(c, e, "РеквДатаДок"); if (dat != null) parts.Add("от " + dat);
        var extraKeys = new[] { "РеквИдФайлДок", "РеквИдДок", "РИдСистХранД", "РеквУРЛСистДок", "РеквДопСведДок" };
        foreach (var k in extraKeys)
        {
            var v = H.AN(c, e, k);
            if (v != null) parts.Add(LabelOf(k) + ": " + v);
        }
        foreach (var ch in e.Children)
        {
            if (ch.Name == "РеквИдРекСост")
            {
                ch.ConsumedElement = true;
                parts.Add("Реквизиты составителя: " + RekvId(c, ch));
            }
        }
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string RekvId(FormatContext c, XmlElem e)
    {
        var parts = new List<string>();
        foreach (var ch in e.Children)
        {
            ch.ConsumedElement = true;
            var v = H.T(c, ch);
            if (ch.Name == "ДаннИно")
            {
                var nam = H.AN(c, ch, "Наим"); var id = H.AN(c, ch, "Идентиф");
                parts.Add(string.Join(", ", new[] { nam, id }.Where(s => s != null)));
            }
            else if (v != null) parts.Add(v);
        }
        return string.Join(", ", parts);
    }

    /// <summary>Основание (ОснованиеТип в 5.01 и др.): «НаимОсн № НомОсн от ДатаОсн».</summary>
    public static string? Osnovanie(FormatContext c, XmlElem? e)
    {
        if (e == null) return null;
        e.ConsumedElement = true;
        var parts = new List<string>();
        var nam = H.AN(c, e, "НаимОсн"); if (nam != null) parts.Add(nam);
        var num = H.AN(c, e, "НомОсн"); if (num != null) parts.Add("№ " + num);
        var dat = H.AN(c, e, "ДатаОсн"); if (dat != null) parts.Add("от " + dat);
        var dop = H.AN(c, e, "ДопСвОсн"); if (dop != null) parts.Add(dop);
        var ident = H.AN(c, e, "ИдентОсн"); if (ident != null) parts.Add("ИдентОсн: " + ident);
        var idfile = H.AN(c, e, "ИдФайлОсн"); if (idfile != null) parts.Add("ИдФайлОсн: " + idfile);
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>Русская подпись к имени атрибута/элемента (из словаря XSD; при отсутствии — само имя).</summary>
    public static string LabelOf(string name)
    {
        return Labels.TryGet(name, out var v) ? v : name;
    }

    /// <summary>Добавляет в ExtraKnown реквизиты с указанной подписью, если значение не пустое.</summary>
    public static void AddKnown(FormatContext c, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) c.ExtraKnown.Add(new Requisite(label, value!));
    }

    public static string? NonEmpty(params string?[] parts)
    {
        var list = parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).ToList();
        return list.Count == 0 ? null : string.Join(", ", list);
    }
}
