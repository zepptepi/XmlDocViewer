using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Сбор «прочих элементов» — данных XML, не вошедших в основную печатную форму (ничего не теряется).</summary>
public static class Residual
{
    public static List<Requisite> Collect(XmlElem root)
    {
        var list = new List<Requisite>();
        Walk(root, root.Name, list);
        return list;
    }

    private static void Walk(XmlElem e, string path, List<Requisite> list)
    {
        // Атрибуты, не отмеченные как использованные.
        foreach (var a in e.Attributes)
        {
            if (e.ConsumedAttributes != null && e.ConsumedAttributes.Contains(a.Name)) continue;
            if (a.Namespace.Length != 0)
            {
                list.Add(new Requisite(path + " / @" + a.Name, a.Value, "пространство имён: " + a.Namespace));
                continue;
            }
            var note = Labels.TryGet(a.Name, out var ru) ? ru : null;
            list.Add(new Requisite(path + " / @" + a.Name, a.Value, note));
        }

        // Текст элемента, не отмеченный как использованный.
        if (!e.ConsumedText && e.Text != null && !string.IsNullOrWhiteSpace(e.Text))
        {
            var note = Labels.TryGet(e.Name, out var ru) ? ru : null;
            list.Add(new Requisite(path, e.Text.Trim(), note));
        }

        // Обходим всех потомков, даже внутри уже обработанных контейнеров:
        // если обработчик отметил контейнер использованным, но не прочитал
        // часть вложенных атрибутов/элементов, они не должны теряться.
        foreach (var ch in e.Children)
        {
            Walk(ch, path + " / " + ch.Name, list);
        }
    }
}

/// <summary>Вспомогательные операции над блоками печатной формы.</summary>
public static class Blocks
{
    public static RequisitesBlock Req(string? title = null, bool boxed = true, double fontSize = 9.5, double labelWidth = 0.36)
    {
        return new RequisitesBlock { Title = title, Boxed = boxed, FontSize = fontSize, LabelWidth = labelWidth };
    }

    /// <summary>Добавляет реквизит формы; отсутствующее значение отображается как «—».</summary>
    public static void R(RequisitesBlock b, string label, string? value)
    {
        b.Items.Add(new Requisite(label, string.IsNullOrWhiteSpace(value) ? Formatting.Fmt.Empty : value.Trim()));
    }

    /// <summary>Добавляет реквизит, только если значение присутствует.</summary>
    public static void RN(RequisitesBlock b, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) b.Items.Add(new Requisite(label, value.Trim()));
    }

    public static TableBlock Table(string? title, double fontSize = 8.0)
    {
        return new TableBlock { Title = title, FontSize = fontSize };
    }

    public static TableRow Row(bool bold, params TableCell[] cells)
    {
        var r = new TableRow { Bold = bold };
        r.Cells.AddRange(cells);
        return r;
    }

    public static TableCell C(string? text, int colSpan = 1, bool bold = false, TextAlign? align = null, bool noWrap = false)
    {
        return new TableCell(text ?? "", colSpan, bold, align, muted: false, noWrap: noWrap);
    }

    public static void SignatureBlock(PrintForm form, string title, List<Signer> signers)
    {
        var blk = new SignatureLinesBlock { Title = title };
        int i = 0;
        foreach (var s in signers)
        {
            i++;
            var details = new List<string>();
            if (!string.IsNullOrWhiteSpace(s.Org)) details.Add(s.Org!);
            if (!string.IsNullOrWhiteSpace(s.Inn)) details.Add("ИНН " + s.Inn);
            if (!string.IsNullOrWhiteSpace(s.Kind)) details.Add("вид лица: " + s.Kind);
            if (!string.IsNullOrWhiteSpace(s.Basis)) details.Add("основание полномочий: " + s.Basis);
            if (!string.IsNullOrWhiteSpace(s.Other)) details.Add(s.Other!);
            details.AddRange(s.Details);
            blk.Lines.Add(new SignatureLine
            {
                Role = "Подписант " + i,
                Position = s.Position,
                Name = !string.IsNullOrWhiteSpace(s.Fio) ? s.Fio : s.Org,
                Basis = details.Count > 0 ? string.Join("; ", details) : null,
            });
        }
        if (blk.Lines.Count > 0) form.Blocks.Add(blk);
    }

    public static void AddPartyExtra(FormatContext c, string role, Party? p)
    {
        if (p == null) return;
        foreach (var r in p.ToExtraRequisites(role))
            c.ExtraKnown.Add(r);
    }
}
