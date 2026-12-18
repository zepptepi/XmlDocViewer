using System.Text;
using System.Xml.Linq;

namespace XmlDocViewer.Tests;

/// <summary>
/// Инструмент разработчика: выгружает компактное описание XSD-схем ФНС (структура, обязательность, перечисления)
/// в текстовый файл для анализа. Используется только при разработке (режим --dump-xsd), в поставку схемы не входят.
/// </summary>
public static class XsdDump
{
    private static readonly string[] SchemaFiles =
    {
        "ON_NSCHFDOPPR_1_997_01_05_01_04.xsd",
        "ON_NSCHFDOPPR_1_997_01_05_02_02.xsd",
        "ON_NSCHFDOPPR_1_997_01_05_03_05.xsd",
        "ON_KORSCHFDOPPR_1_996_01_05_02_01.xsd",
        "ON_NKORSCHFDOPPR_1_996_03_05_01_06.xsd",
        "DP_TOVTORGPR_1_992_01_05_02_02.xsd",
        "DP_REZRUISP_1_990_01_05_02_02.xsd",
        "ON_AKTSVEROTP_1_972_01_05_01_01.xsd",
        "ON_AKTSVERPOL_1_972_02_05_01_01.xsd",
        "ON_CHETOP_1_998_01_05_01_04.xsd",
        "ON_DOVEL_1_885_00_05_01_01.xsd",
        "ON_DOVEL_1_885_00_05_02_01.xsd",
        "ON_DOVEL_1_885_00_05_03_01.xsd",
    };

    /// <summary>
    /// Сверка исходного кода обработчиков с официальными XSD: находит обращения к элементам/атрибутам,
    /// которых нет в схемах, и атрибуты схем, ни разу не прочитанные обработчиками (кандидаты в «прочие элементы»).
    /// </summary>
    public static void Analyze(string xsdDir, string formatsDir, string outFile)
    {
        var allEl = new HashSet<string>();
        var allAt = new HashSet<string>();
        var pairs = new HashSet<string>(); // "Parent/@Attr"
        var paths = new HashSet<string>();
        foreach (var file in SchemaFiles)
        {
            var path = Path.Combine(xsdDir, file);
            if (!File.Exists(path)) continue;
            var doc = XDocument.Load(path);
            var root = doc.Root!;
            foreach (var e in root.Descendants().Where(e => e.Name.LocalName is "element" or "attribute"))
            {
                var n = e.Attribute("name")?.Value;
                if (n == null) continue;
                if (e.Name.LocalName == "element") allEl.Add(n); else allAt.Add(n);
                var parent = e.Parent;
                while (parent != null && parent.Name.LocalName is not ("element" or "complexType" or "attribute")) parent = parent.Parent;
                // Для атрибутов ищем ближайший элемент-владелец.
                if (e.Name.LocalName == "attribute")
                {
                    var owner = e.Parent;
                    while (owner != null && owner.Name.LocalName != "element") owner = owner.Parent;
                    if (owner?.Attribute("name") != null)
                    {
                        pairs.Add(owner.Attribute("name")!.Value + "/@" + n);
                        paths.Add(file + ":" + owner.Attribute("name")!.Value + "/@" + n);
                    }
                }
            }
            var types = root.Elements().Where(e => e.Name.LocalName == "complexType" && e.Attribute("name") != null).ToDictionary(e => e.Attribute("name")!.Value, e => e);
            foreach (var el in root.Elements().Where(e => e.Name.LocalName == "element" && e.Attribute("name") != null))
                CollectPaths(el, "", types, pairs, paths, file, new HashSet<string>());
        }

        // Имена, встречающиеся в коде обработчиков.
        var used = new HashSet<string>();
        var elRef = new System.Text.RegularExpressions.Regex("(?:H\\.(?:AN?|T|Kids?|Skip|MarkKids|MarkAttrs)\\([^,\r\n]+,[^,\r\n]+,\\s*|H\\.SkipKids\\([^,\r\n]+,\\s*|\\.Attr\\(|\\.Child\\(|\\.ChildrenNamed\\(|\\.ChildValue\\(|\\.HasAttr\\(|\\.HasChild\\()\"([^\"\r\n]+)\"");
        foreach (var f in Directory.GetFiles(formatsDir, "*.cs"))
        {
            var t = File.ReadAllText(f);
            foreach (System.Text.RegularExpressions.Match m in elRef.Matches(t)) used.Add(m.Groups[1].Value);
        }

        var sb = new StringBuilder();
        sb.AppendLine("== Имена в коде, отсутствующие в схемах ==");
        foreach (var u in used.Where(u => !allEl.Contains(u) && !allAt.Contains(u)).OrderBy(x => x)) sb.AppendLine("  " + u);
        sb.AppendLine();
        sb.AppendLine("== Атрибуты схем (родитель/@атрибут), не встречающиеся как строки в коде обработчиков (кандидаты в необработанные) ==");
        foreach (var p in pairs.OrderBy(x => x))
        {
            var attr = p[(p.IndexOf("/@", StringComparison.Ordinal) + 2)..];
            if (!used.Contains(attr)) sb.AppendLine("  " + p);
        }
        sb.AppendLine();
        sb.AppendLine("== Элементы схем, не встречающиеся как строки в коде ==");
        foreach (var e in allEl.Where(e => !used.Contains(e)).OrderBy(x => x)) sb.AppendLine("  " + e);
        File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
    }

    private static void CollectPaths(XElement el, string parentPath, Dictionary<string, XElement> types, HashSet<string> pairs, HashSet<string> paths, string file, HashSet<string> stack)
    {
        var name = el.Attribute("name")?.Value;
        if (name == null) return;
        var typeName = el.Attribute("type")?.Value;
        var ct = el.Elements().FirstOrDefault(e => e.Name.LocalName == "complexType");
        bool pop = false;
        if (ct == null && typeName != null && types.TryGetValue(typeName, out var named) && stack.Add(name + ":" + typeName))
        {
            ct = named;
            pop = true;
        }
        if (ct != null)
        {
            foreach (var a in ct.Descendants().Where(e => e.Name.LocalName == "attribute" && e.Ancestors().FirstOrDefault(x => x.Name.LocalName == "complexType") == ct))
            {
                var an = a.Attribute("name")?.Value;
                if (an != null)
                {
                    pairs.Add(name + "/@" + an);
                    paths.Add(file + ":" + name + "/@" + an);
                }
            }
            foreach (var ch in ct.Descendants().Where(e => e.Name.LocalName == "element" && e.Attribute("name") != null && e.Ancestors().FirstOrDefault(x => x.Name.LocalName == "complexType") == ct))
            {
                CollectPaths(ch, name, types, pairs, paths, file, stack);
            }
            if (pop) stack.Remove(name + ":" + typeName);
        }
    }

    public static void Dump(string xsdDir, string outFile)
    {
        var sb = new StringBuilder();
        var files = SchemaFiles;
        foreach (var f in files)
        {
            var path = Path.Combine(xsdDir, f);
            if (!File.Exists(path)) { sb.AppendLine("### MISSING " + f); continue; }
            var doc = XDocument.Load(path);
            sb.AppendLine("################################################################");
            sb.AppendLine("### " + f);
            sb.AppendLine("################################################################");
            var root = doc.Root!;
            var types = new Dictionary<string, XElement>();
            foreach (var ct in root.Elements().Where(e => e.Name.LocalName == "complexType" && e.Attribute("name") != null))
                types[ct.Attribute("name")!.Value] = ct;
            var simpleTypes = new Dictionary<string, XElement>();
            foreach (var st in root.Elements().Where(e => e.Name.LocalName == "simpleType" && e.Attribute("name") != null))
                simpleTypes[st.Attribute("name")!.Value] = st;
            foreach (var el in root.Elements().Where(e => e.Name.LocalName == "element" && e.Attribute("name") != null))
            {
                DumpElement(el, 0, sb, types, simpleTypes, new HashSet<string>());
            }
            sb.AppendLine();
        }
        File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
    }

    private static void DumpElement(XElement el, int indent, StringBuilder sb, Dictionary<string, XElement> types, Dictionary<string, XElement> simpleTypes, HashSet<string> stack)
    {
        string pad = new(' ', indent * 2);
        string name = el.Attribute("name")?.Value ?? "?";
        string? type = el.Attribute("type")?.Value;
        string occ = "";
        if (el.Attribute("minOccurs") != null || el.Attribute("maxOccurs") != null)
            occ = $" [{el.Attribute("minOccurs")?.Value ?? "1"}..{el.Attribute("maxOccurs")?.Value ?? "1"}]";
        var doc = el.Elements().Where(e => e.Name.LocalName == "annotation").SelectMany(a => a.Elements().Where(x => x.Name.LocalName == "documentation")).Select(x => x.Value.Trim()).FirstOrDefault();
        sb.Append(pad).Append(name).Append(occ);
        if (type != null) sb.Append(" : ").Append(type);
        if (!string.IsNullOrEmpty(doc)) sb.Append("  // ").Append(doc.Replace("\r", " ").Replace("\n", " "));
        sb.AppendLine();
        var ct = el.Elements().FirstOrDefault(e => e.Name.LocalName == "complexType");
        if (ct == null && type != null && types.TryGetValue(type, out var named) && stack.Add(type))
        {
            ct = named;
            sb.Append(pad).AppendLine("  {type " + type + "}");
        }
        else if (ct != null)
        {
            // inline
        }
        if (ct != null)
        {
            DumpComplex(ct, indent + 1, sb, types, simpleTypes, stack);
            if (type != null) stack.Remove(type);
        }
        var st = el.Elements().FirstOrDefault(e => e.Name.LocalName == "simpleType");
        if (st != null) DumpSimple(st, indent + 1, sb);
        else if (type != null && simpleTypes.TryGetValue(type, out var nst)) DumpSimple(nst, indent + 1, sb);
    }

    private static void DumpSimple(XElement st, int indent, StringBuilder sb)
    {
        string pad = new(' ', indent * 2);
        foreach (var r in st.Descendants().Where(e => e.Name.LocalName == "restriction" || e.Name.LocalName == "enumeration"))
        {
            if (r.Name.LocalName == "restriction")
            {
                var b = r.Attribute("base")?.Value;
                sb.Append(pad).Append("base=").AppendLine(b ?? "");
            }
            else
            {
                sb.Append(pad).Append("enum ").AppendLine(r.Attribute("value")?.Value);
            }
        }
        foreach (var r in st.Descendants().Where(e => e.Name.LocalName is "pattern" or "minLength" or "maxLength" or "totalDigits" or "fractionDigits" or "minInclusive" or "maxInclusive"))
        {
            var v = r.Attribute("value")?.Value;
            if (r.Name.LocalName == "pattern" && (v?.Length ?? 0) > 40) continue; // длинные регулярные выражения пропускаем
            sb.Append(pad).Append(r.Name.LocalName).Append('=').AppendLine(v ?? "");
        }
    }

    private static void DumpComplex(XElement ct, int indent, StringBuilder sb, Dictionary<string, XElement> types, Dictionary<string, XElement> simpleTypes, HashSet<string> stack)
    {
        string pad = new(' ', indent * 2);
        var content = ct.Elements().FirstOrDefault(e => e.Name.LocalName is "sequence" or "choice" or "all" or "simpleContent" or "complexContent");
        if (content == null) return;
        if (content.Name.LocalName is "simpleContent" or "complexContent")
        {
            var ext = content.Elements().FirstOrDefault(e => e.Name.LocalName is "extension" or "restriction");
            if (ext != null)
            {
                var baseName = ext.Attribute("base")?.Value;
                sb.Append(pad).Append("(").Append(content.Name.LocalName).Append(" base=").AppendLine(baseName + ")");
                if (baseName != null && types.TryGetValue(baseName, out var bt) && stack.Add("B:" + baseName))
                {
                    DumpComplex(bt, indent + 1, sb, types, simpleTypes, stack);
                    stack.Remove("B:" + baseName);
                }
                foreach (var a in ext.Elements().Where(e => e.Name.LocalName == "attribute")) DumpAttr(a, indent + 1, sb, simpleTypes);
                var inner = ext.Elements().FirstOrDefault(e => e.Name.LocalName is "sequence" or "choice" or "all");
                if (inner != null) DumpGroup(inner, indent + 1, sb, types, simpleTypes, stack);
            }
            return;
        }
        DumpGroup(content, indent, sb, types, simpleTypes, stack);
        foreach (var a in ct.Elements().Where(e => e.Name.LocalName == "attribute")) DumpAttr(a, indent, sb, simpleTypes);
        var anyAttr = ct.Elements().FirstOrDefault(e => e.Name.LocalName == "anyAttribute");
        if (anyAttr != null) sb.Append(pad).AppendLine("anyAttribute");
    }

    private static void DumpGroup(XElement group, int indent, StringBuilder sb, Dictionary<string, XElement> types, Dictionary<string, XElement> simpleTypes, HashSet<string> stack)
    {
        string pad = new(' ', indent * 2);
        string gname = group.Name.LocalName;
        string occ = "";
        if (group.Attribute("minOccurs") != null || group.Attribute("maxOccurs") != null)
            occ = $" [{group.Attribute("minOccurs")?.Value ?? "1"}..{group.Attribute("maxOccurs")?.Value ?? "1"}]";
        if (gname is "choice" or "all") sb.Append(pad).Append("<").Append(gname).Append(occ).AppendLine(">");
        else if (occ.Length > 0) sb.Append(pad).Append("<sequence").Append(occ).AppendLine(">");
        foreach (var ch in group.Elements())
        {
            if (ch.Name.LocalName == "element") DumpElement(ch, indent + (gname == "sequence" ? 0 : 1), sb, types, simpleTypes, stack);
            else if (ch.Name.LocalName is "sequence" or "choice" or "all") DumpGroup(ch, indent + 1, sb, types, simpleTypes, stack);
            else if (ch.Name.LocalName == "any") sb.Append(pad).AppendLine("any");
            else if (ch.Name.LocalName == "attribute") DumpAttr(ch, indent, sb, simpleTypes);
        }
    }

    private static void DumpAttr(XElement a, int indent, StringBuilder sb, Dictionary<string, XElement> simpleTypes)
    {
        string pad = new(' ', indent * 2);
        string name = a.Attribute("name")?.Value ?? a.Attribute("ref")?.Value ?? "?";
        string? type = a.Attribute("type")?.Value;
        string use = a.Attribute("use")?.Value ?? "optional";
        var doc = a.Elements().Where(e => e.Name.LocalName == "annotation").SelectMany(x => x.Elements().Where(y => y.Name.LocalName == "documentation")).Select(x => x.Value.Trim()).FirstOrDefault();
        sb.Append(pad).Append('@').Append(name).Append(" (").Append(use).Append(')');
        if (type != null) sb.Append(" : ").Append(type);
        if (!string.IsNullOrEmpty(doc)) sb.Append("  // ").Append(doc.Replace("\r", " ").Replace("\n", " "));
        sb.AppendLine();
        var st = a.Elements().FirstOrDefault(e => e.Name.LocalName == "simpleType");
        if (st != null) DumpSimple(st, indent + 1, sb);
        else if (type != null && simpleTypes.TryGetValue(type, out var nst)) DumpSimple(nst, indent + 1, sb);
    }
}
