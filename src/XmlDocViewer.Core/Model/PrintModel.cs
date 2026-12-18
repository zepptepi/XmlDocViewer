namespace XmlDocViewer.Core.Model;

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Реквизит печатной формы: подпись и значение (без подстановки отсутствующих данных).</summary>
public sealed class Requisite
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public string? Note { get; init; }

    public Requisite() { }

    public Requisite(string label, string value, string? note = null)
    {
        Label = label;
        Value = value;
        Note = note;
    }
}

public abstract class DocBlock
{
    public string? Title { get; set; }
}

/// <summary>Блок реквизитов: таблица «подпись — значение».</summary>
public sealed class RequisitesBlock : DocBlock
{
    public bool Boxed { get; set; } = true;
    public double FontSize { get; set; } = 9.5;
    /// <summary>Доля ширины колонки подписи (0..1).</summary>
    public double LabelWidth { get; set; } = 0.34;
    public List<Requisite> Items { get; } = new();
}

public sealed class TableColumn
{
    public string Header { get; init; } = "";
    public double Weight { get; init; } = 1;
    public TextAlign Align { get; init; } = TextAlign.Left;
}

public sealed class TableCell
{
    public string Text { get; init; } = "";
    public int ColSpan { get; init; } = 1;
    public bool Bold { get; init; }
    public bool Muted { get; init; }
    public TextAlign? Align { get; init; }
    public bool NoWrap { get; init; }

    public TableCell() { }

    public TableCell(string text, int colSpan = 1, bool bold = false, TextAlign? align = null, bool muted = false, bool noWrap = false)
    {
        Text = text;
        ColSpan = colSpan;
        Bold = bold;
        Align = align;
        Muted = muted;
        NoWrap = noWrap;
    }
}

public sealed class TableRow
{
    public List<TableCell> Cells { get; } = new();
    public bool Bold { get; set; }
    public bool IsTotal { get; set; }
}

/// <summary>Табличный блок печатной формы (таблица товаров, подписанты и т. п.).</summary>
public sealed class TableBlock : DocBlock
{
    public string? Note { get; set; }
    public double FontSize { get; set; } = 8.5;
    public List<TableColumn> Columns { get; } = new();
    public List<TableRow> Rows { get; } = new();
    public List<TableRow> FooterRows { get; } = new();
    /// <summary>Показывать строку «нет данных», если строк нет (например, уведомление без таблицы).</summary>
    public string? EmptyText { get; set; }
}

/// <summary>Строка подписи: должность, подпись, ФИО.</summary>
public sealed class SignatureLine
{
    public string Role { get; init; } = "";
    public string? Position { get; init; }
    public string? Name { get; init; }
    public string? Basis { get; init; }
}

public sealed class SignatureLinesBlock : DocBlock
{
    public List<SignatureLine> Lines { get; } = new();
}

public sealed class NoteBlock : DocBlock
{
    public string Text { get; set; } = "";
    public bool IsWarning { get; set; }
}

/// <summary>Сформированная печатная форма документа.</summary>
public sealed class PrintForm
{
    /// <summary>Заголовок формы (например, «Счёт-фактура № 123 от 01.02.2026»).</summary>
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    /// <summary>Краткое обозначение документа для копирования (тип и версия формата).</summary>
    public string? FormCaption { get; set; }
    public List<DocBlock> Blocks { get; } = new();
    /// <summary>Реквизиты, не вошедшие в основную форму, и служебные сведения файла.</summary>
    public List<Requisite> ExtraItems { get; } = new();
    /// <summary>Дополнительные сведения, извлечённые из известных структур (банковские реквизиты и т. п.).</summary>
    public List<Requisite> ExtraKnownItems { get; } = new();
    public List<string> Warnings { get; } = new();

    public IEnumerable<Requisite> MainRequisites()
    {
        foreach (var b in Blocks)
        {
            switch (b)
            {
                case RequisitesBlock rb:
                    foreach (var r in rb.Items) yield return r;
                    break;
                case TableBlock tb:
                    foreach (var r in tb.Rows.Concat(tb.FooterRows))
                    {
                        var text = string.Join(" | ", r.Cells.Select(c => c.Text).Where(t => t.Length > 0));
                        if (text.Length > 0) yield return new Requisite(tb.Title ?? "Строка таблицы", text);
                    }
                    break;
                case SignatureLinesBlock sb:
                    foreach (var l in sb.Lines)
                    {
                        var parts = new List<string>();
                        if (!string.IsNullOrEmpty(l.Position)) parts.Add(l.Position!);
                        if (!string.IsNullOrEmpty(l.Name)) parts.Add(l.Name!);
                        if (!string.IsNullOrEmpty(l.Basis)) parts.Add(l.Basis!);
                        yield return new Requisite(l.Role, string.Join(", ", parts));
                    }
                    break;
            }
        }
    }

    public IEnumerable<Requisite> AllRequisites()
    {
        foreach (var r in MainRequisites()) yield return r;
        foreach (var r in ExtraKnownItems) yield return r;
        foreach (var r in ExtraItems) yield return r;
    }
}
