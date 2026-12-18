using XmlDocViewer.Core.Model;

namespace XmlDocViewer.Core.Layout;

public enum DrawKind
{
    Rect,
    Line,
    Text,
}

/// <summary>Графический примитив на странице. Координаты в пунктах (1/72 дюйма) от верхнего левого угла страницы.</summary>
public sealed class DrawItem
{
    public DrawKind Kind { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double W { get; init; }
    public double H { get; init; }
    /// <summary>Текст (для DrawKind.Text).</summary>
    public string Text { get; init; } = "";
    /// <summary>Семейство шрифта: serif (Times New Roman) или sans (Arial).</summary>
    public bool Sans { get; init; }
    public bool Bold { get; init; }
    public double FontSize { get; init; }
    /// <summary>Ширина области текста (для выравнивания); при 0 используется W.</summary>
    public double BoxWidth { get; init; }
    public TextAlign Align { get; init; } = TextAlign.Left;
    public double Gray { get; init; }
    public double LineWidth { get; init; } = 0.5;
    public bool IsLinkLike { get; init; }
}

/// <summary>Страница сформированного печатного представления.</summary>
public sealed class LayoutPage
{
    public double Width { get; init; }
    public double Height { get; init; }
    public List<DrawItem> Items { get; } = new();
}

/// <summary>Полностью свёрстанный документ: набор страниц с абсолютно позиционированными элементами.</summary>
public sealed class LayoutDocument
{
    public const double PageWidth = 595.28;   // A4, 210 мм
    public const double PageHeight = 841.89;  // A4, 297 мм
    public List<LayoutPage> Pages { get; } = new();
    /// <summary>Текстовое содержимое документа (для копирования и поиска) — без служебных колонтитулов.</summary>
    public string PlainText { get; set; } = "";
    public int PageCount => Pages.Count;
}
