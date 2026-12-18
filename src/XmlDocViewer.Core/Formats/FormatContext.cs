using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Контекст обработки документа: печатная форма и отметки об использованных данных.</summary>
public sealed class FormatContext
{
    public required XmlElem Root { get; init; }
    public required PrintForm Form { get; init; }
    public List<Requisite> ExtraKnown => Form.ExtraKnownItems;
}

/// <summary>Вспомогательные операции чтения XML с отметкой об использовании (для контроля «прочих элементов»).</summary>
public static class H
{
    public static string? A(FormatContext c, XmlElem e, string name)
    {
        var v = e.Attr(name);
        if (v != null) e.ConsumedAttributes!.Add(name);
        return v;
    }

    /// <summary>Значение атрибута без пробелов по краям; пустая строка → null.</summary>
    public static string? AN(FormatContext c, XmlElem e, string name)
    {
        var v = A(c, e, name);
        if (v == null) return null;
        v = v.Trim();
        return v.Length == 0 ? null : v;
    }

    public static string? T(FormatContext c, XmlElem e)
    {
        e.ConsumedText = true;
        if (e.Text == null) return null;
        var v = e.Text.Trim();
        return v.Length == 0 ? null : v;
    }

    public static List<XmlElem> Kids(FormatContext c, XmlElem e, string name)
    {
        var list = new List<XmlElem>();
        foreach (var ch in e.Children)
        {
            if (ch.Name == name)
            {
                ch.ConsumedElement = true;
                list.Add(ch);
            }
        }
        return list;
    }

    public static XmlElem? Kid(FormatContext c, XmlElem e, string name)
    {
        foreach (var ch in e.Children)
        {
            if (ch.Name == name)
            {
                ch.ConsumedElement = true;
                return ch;
            }
        }
        return null;
    }

    /// <summary>Помечает элементы как показанные в другом месте формы (не попадут в «прочие»).</summary>
    public static void MarkKids(XmlElem e, params string[] names)
    {
        foreach (var ch in e.Children)
        {
            if (names.Contains(ch.Name)) ch.ConsumedElement = true;
        }
    }

    /// <summary>Помечает атрибуты как показанные в другом месте формы.</summary>
    public static void MarkAttrs(XmlElem e, params string[] names)
    {
        foreach (var n in names) e.ConsumedAttributes!.Add(n);
    }

    /// <summary>Помечает все атрибуты элемента использованными (например, после вывода полным дампом).</summary>
    public static void MarkAllAttrs(XmlElem e)
    {
        foreach (var a in e.Attributes) e.ConsumedAttributes!.Add(a.Name);
    }

    /// <summary>Читает и помечает атрибут как использованный (без возврата значения).</summary>
    public static void Skip(FormatContext c, XmlElem e, params string[] names)
    {
        foreach (var n in names)
        {
            if (e.HasAttr(n)) e.ConsumedAttributes!.Add(n);
        }
    }

    /// <summary>Читает и помечает дочерние элементы как использованные (без возврата значения).</summary>
    public static void SkipKids(XmlElem e, params string[] names)
    {
        MarkKids(e, names);
    }
}
