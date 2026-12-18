namespace XmlDocViewer.Core.Xml;

/// <summary>Атрибут XML-элемента.</summary>
public sealed class XmlAttr
{
    public string Name { get; }
    public string Value { get; }
    /// <summary>Непустое пространство имён атрибута (кроме объявления xmlns) или пустая строка.</summary>
    public string Namespace { get; }

    public XmlAttr(string name, string value, string ns = "")
    {
        Name = name;
        Value = value;
        Namespace = ns;
    }
}

/// <summary>
/// Узел упрощённой модели XML-документа. Строится только безопасным загрузчиком
/// <see cref="XmlLoader"/>; экземпляры создаются в одном потоке и затем доступны только для чтения.
/// </summary>
public sealed class XmlElem
{
    public string Name { get; }
    public string Namespace { get; }
    public XmlElem? Parent { get; internal set; }
    public List<XmlAttr> Attributes { get; } = new();
    public List<XmlElem> Children { get; } = new();
    /// <summary>Непосредственный текст элемента (без текста вложенных элементов) или null.</summary>
    public string? Text { get; internal set; }

    // Служебные отметки обработчика формата: что уже отображено в печатной форме.
    internal HashSet<string> ConsumedAttributes { get; } = new();
    internal bool ConsumedElement;
    internal bool ConsumedText;

    public XmlElem(string name, string ns = "")
    {
        Name = name;
        Namespace = ns;
    }

    public string? Attr(string name)
    {
        for (int i = 0; i < Attributes.Count; i++)
        {
            var a = Attributes[i];
            if (a.Namespace.Length == 0 && a.Name == name) return a.Value;
        }
        return null;
    }

    public bool HasAttr(string name) => Attr(name) != null;

    public XmlElem? Child(string name)
    {
        for (int i = 0; i < Children.Count; i++)
        {
            if (Children[i].Name == name) return Children[i];
        }
        return null;
    }

    public IEnumerable<XmlElem> ChildrenNamed(string name)
    {
        foreach (var c in Children)
        {
            if (c.Name == name) yield return c;
        }
    }

    public bool HasChild(string name) => Child(name) != null;

    /// <summary>Значение первого дочернего элемента с указанным именем (без обрезки; null, если элемента нет).</summary>
    public string? ChildValue(string name) => Child(name)?.Text;

    public IEnumerable<XmlElem> Descendants()
    {
        var stack = new Stack<XmlElem>();
        for (int i = Children.Count - 1; i >= 0; i--) stack.Push(Children[i]);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            yield return e;
            for (int i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
        }
    }
}
