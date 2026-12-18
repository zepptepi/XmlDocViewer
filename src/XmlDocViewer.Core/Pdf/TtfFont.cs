using System.Buffers.Binary;
using System.Text;

namespace XmlDocViewer.Core.Pdf;

/// <summary>
/// Минимальный анализ TrueType-шрифта: метрики, таблица символов (cmap), ширины глифов.
/// Используется для измерения текста при вёрстке и для встраивания шрифта в PDF.
/// </summary>
public sealed class TtfFont
{
    private readonly Dictionary<uint, int> _cmap = new();
    private readonly Dictionary<int, uint> _gidToUnicode = new();
    private readonly ushort[] _advances;
    private readonly ushort _defaultAdvance = 1000;
    private readonly byte[] _data;

    public string Family { get; }
    public string PostScriptName { get; }
    public string FilePath { get; }
    public bool Bold { get; }
    public int UnitsPerEm { get; }
    public int AscentUnits { get; }
    public int DescentUnits { get; }   // положительное значение
    public int LineGapUnits { get; }
    public int CapHeightUnits { get; }
    public int XMin { get; }
    public int YMin { get; }
    public int XMax { get; }
    public int YMax { get; }
    public int NumGlyphs { get; }
    public bool IsSerif { get; }
    public byte[] RawData => _data;

    public double AscentEm => AscentUnits / (double)UnitsPerEm;
    public double DescentEm => DescentUnits / (double)UnitsPerEm;
    public double LineGapEm => LineGapUnits / (double)UnitsPerEm;
    public double LineHeightEm => (AscentUnits + DescentUnits + Math.Max(0, LineGapUnits)) / (double)UnitsPerEm;

    private TtfFont(string path, byte[] data, string family, string psName, bool bold, bool serif)
    {
        FilePath = path;
        _data = data;
        Family = family;
        PostScriptName = psName;
        Bold = bold;
        IsSerif = serif;

        var tables = ReadTableDirectory(data);
        UnitsPerEm = 1000;
        AscentUnits = 800;
        DescentUnits = 200;
        LineGapUnits = 0;
        CapHeightUnits = 700;
        NumGlyphs = 1;

        if (tables.TryGetValue("head", out var head) && head.Offset + 54 <= data.Length)
        {
            UnitsPerEm = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(head.Offset + 18));
            if (UnitsPerEm == 0) UnitsPerEm = 1000;
            XMin = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(head.Offset + 36));
            YMin = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(head.Offset + 38));
            XMax = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(head.Offset + 40));
            YMax = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(head.Offset + 42));
        }
        if (tables.TryGetValue("hhea", out var hhea) && hhea.Offset + 36 <= data.Length)
        {
            var asc = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(hhea.Offset + 4));
            var desc = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(hhea.Offset + 6));
            var gap = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(hhea.Offset + 8));
            if (asc > 0) AscentUnits = asc;
            if (desc < 0) DescentUnits = -desc;
            if (gap > 0) LineGapUnits = gap;
        }
        if (tables.TryGetValue("OS/2", out var os2) && os2.Offset + 78 <= data.Length && os2.Length >= 78)
        {
            var cap = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(os2.Offset + 88 - 2));
            // sCapHeight находится по смещению 88 в OS/2 версии >= 2.
            if (os2.Length >= 90)
            {
                var c = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(os2.Offset + 88));
                if (c > 0) CapHeightUnits = c;
            }
            else if (cap > 0) CapHeightUnits = cap;
        }
        if (tables.TryGetValue("maxp", out var maxp) && maxp.Offset + 6 <= data.Length)
        {
            NumGlyphs = Math.Max(1, (int)BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(maxp.Offset + 4)));
        }

        _advances = new ushort[NumGlyphs];
        _defaultAdvance = (ushort)Math.Clamp(UnitsPerEm / 2, 200, 3000);
        if (tables.TryGetValue("hhea", out hhea) && tables.TryGetValue("hmtx", out var hmtx) && hmtx.Offset + 4 <= data.Length)
        {
            int numHMetrics = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(hhea.Offset + 34));
            numHMetrics = Math.Clamp(numHMetrics, 1, NumGlyphs);
            int last = (int)(UnitsPerEm / 2);
            for (int i = 0; i < NumGlyphs; i++)
            {
                if (i < numHMetrics)
                {
                    int off = hmtx.Offset + i * 4;
                    if (off + 2 <= data.Length)
                    {
                        last = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(off));
                    }
                }
                _advances[i] = (ushort)Math.Clamp(last, 0, 65535);
            }
            _defaultAdvance = _advances[0] > 0 ? _advances[0] : (ushort)Math.Clamp(UnitsPerEm / 2, 200, 3000);
        }
        else
        {
            Array.Fill(_advances, _defaultAdvance);
        }

        if (tables.TryGetValue("cmap", out var cmap))
        {
            ParseCmap(cmap.Offset, cmap.Length);
        }
        foreach (var (cp, gid) in _cmap)
        {
            if (gid != 0 && !_gidToUnicode.ContainsKey(gid)) _gidToUnicode[gid] = cp;
        }
    }

    private readonly record struct TableRecord(int Offset, int Length);

    private static Dictionary<string, TableRecord> ReadTableDirectory(byte[] data)
    {
        var result = new Dictionary<string, TableRecord>(StringComparer.Ordinal);
        if (data.Length < 12) return result;
        int numTables = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        for (int i = 0; i < numTables; i++)
        {
            int rec = 12 + i * 16;
            if (rec + 16 > data.Length) break;
            string tag = Encoding.ASCII.GetString(data, rec, 4);
            uint offset = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(rec + 8));
            uint length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(rec + 12));
            if (offset <= (uint)data.Length && offset + length <= (uint)data.Length)
            {
                result[tag] = new TableRecord((int)offset, (int)length);
            }
        }
        return result;
    }

    private void ParseCmap(int tableOffset, int tableLength)
    {
        if (tableLength < 4 || tableOffset + tableLength > _data.Length) return;
        int numTables = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(tableOffset + 2));
        int bestFormat12 = -1, bestFormat4 = -1, bestScore12 = -1, bestScore4 = -1;
        for (int i = 0; i < numTables; i++)
        {
            int rec = tableOffset + 4 + i * 8;
            if (rec + 8 > tableOffset + tableLength) break;
            int platform = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(rec));
            int encoding = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(rec + 2));
            uint rel = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(rec + 4));
            long subOff = (long)tableOffset + rel;
            if (subOff + 4 > _data.Length) continue;
            int format = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan((int)subOff));
            if (format == 12)
            {
                int score = platform == 3 && encoding == 10 ? 3 : (platform == 0 ? (encoding == 4 || encoding == 6 ? 2 : 1) : 0);
                if (score > bestScore12) { bestScore12 = score; bestFormat12 = (int)subOff; }
            }
            else if (format == 4)
            {
                int score = platform == 3 && encoding == 1 ? 3 : (platform == 0 ? (encoding == 3 ? 2 : 1) : 0);
                if (score > bestScore4) { bestScore4 = score; bestFormat4 = (int)subOff; }
            }
        }
        if (bestFormat12 >= 0) ParseCmapFormat12(bestFormat12);
        if (bestFormat4 >= 0) ParseCmapFormat4(bestFormat4);
    }

    private void ParseCmapFormat12(int off)
    {
        if (off + 16 > _data.Length) return;
        uint nGroups = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(off + 12));
        if (nGroups > 200_000) nGroups = 200_000;
        for (uint g = 0; g < nGroups; g++)
        {
            int p = off + 16 + (int)g * 12;
            if (p + 12 > _data.Length) break;
            uint start = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(p));
            uint end = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(p + 4));
            uint startGlyph = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(p + 8));
            if (end < start || end > 0x10FFFF) end = Math.Min(Math.Max(start, 0x10FFFFu), end);
            if (end - start > 0x20000) continue;
            for (uint cp = start; cp <= end; cp++)
            {
                uint gid = startGlyph + (cp - start);
                if (gid < (uint)NumGlyphs) _cmap[cp] = (int)gid;
                if (cp == end) break;
            }
        }
    }

    private void ParseCmapFormat4(int off)
    {
        if (off + 14 > _data.Length) return;
        int segCountX2 = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(off + 6));
        int segCount = segCountX2 / 2;
        if (segCount == 0 || segCount > 20000) return;
        int endBase = off + 14;
        int startBase = endBase + segCountX2 + 2;
        int deltaBase = startBase + segCountX2;
        int rangeBase = deltaBase + segCountX2;
        if (rangeBase + segCountX2 > _data.Length) return;
        for (int i = 0; i < segCount; i++)
        {
            int end = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(endBase + i * 2));
            int start = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(startBase + i * 2));
            short delta = BinaryPrimitives.ReadInt16BigEndian(_data.AsSpan(deltaBase + i * 2));
            int rangeOffset = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(rangeBase + i * 2));
            if (start > end) continue;
            for (int c = start; c <= end; c++)
            {
                if (c == 0xFFFF) break;
                int gid;
                if (rangeOffset == 0)
                {
                    gid = (c + delta) & 0xFFFF;
                }
                else
                {
                    int p = rangeBase + i * 2 + rangeOffset + (c - start) * 2;
                    if (p + 2 > _data.Length) continue;
                    int g = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(p));
                    gid = g == 0 ? 0 : (g + delta) & 0xFFFF;
                }
                if (gid >= 0 && gid < NumGlyphs && gid != 0 && !_cmap.ContainsKey((uint)c)) _cmap[(uint)c] = gid;
            }
        }
    }

    private static string ReadName(byte[] data, Dictionary<string, TableRecord> tables, int nameId, out string? fallback)
    {
        fallback = null;
        if (!tables.TryGetValue("name", out var name) || name.Offset + 6 > data.Length) return "";
        int count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(name.Offset + 2));
        int stringOffset = name.Offset + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(name.Offset + 4));
        string? win = null, mac = null;
        for (int i = 0; i < count; i++)
        {
            int rec = name.Offset + 6 + i * 12;
            if (rec + 12 > data.Length) break;
            int platform = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec));
            int encoding = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec + 2));
            int lang = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec + 4));
            int nid = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec + 6));
            int len = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec + 8));
            int off = stringOffset + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(rec + 10));
            if (nid != nameId || off + len > data.Length || len <= 0) continue;
            try
            {
                if (platform == 3 && encoding is 1 or 10 && (lang == 0x0409 || win == null))
                {
                    win = Encoding.BigEndianUnicode.GetString(data, off, len);
                }
                else if (platform == 1 && encoding == 0 && mac == null)
                {
                    mac = Encoding.Latin1.GetString(data, off, len);
                }
            }
            catch
            {
                // Повреждённая запись таблицы имён игнорируется.
            }
        }
        fallback = mac;
        return (win ?? mac ?? "").Trim('\0', ' ');
    }

    /// <summary>Загружает шрифт из файла (с кэшированием по пути и начертанию).</summary>
    public static TtfFont Load(string filePath, bool bold, string? family = null)
    {
        var data = File.ReadAllBytes(filePath);
        return Load(data, filePath, bold, family);
    }

    public static TtfFont Load(byte[] data, string filePath, bool bold, string? family = null)
    {
        var tables = ReadTableDirectory(data);
        var ps = ReadName(data, tables, 6, out var psFallback);
        if (string.IsNullOrWhiteSpace(ps)) ps = psFallback ?? "";
        var fam = ReadName(data, tables, 1, out var famFallback);
        if (string.IsNullOrWhiteSpace(fam)) fam = famFallback ?? family ?? "Font";
        family ??= fam;
        var cleanPs = new string((ps.Length > 0 ? ps : family).Where(ch => ch > 32 && ch < 127 && ch != '/' && ch != '+' && ch != '%' && ch != '(' && ch != ')' && ch != '<' && ch != '>' && ch != '[' && ch != ']').ToArray());
        if (cleanPs.Length == 0) cleanPs = "Font";
        bool serif = family.Contains("Times", StringComparison.OrdinalIgnoreCase) || family.Contains("Cambria", StringComparison.OrdinalIgnoreCase) || family.Contains("Georgia", StringComparison.OrdinalIgnoreCase);
        return new TtfFont(filePath, data, family, cleanPs, bold, serif);
    }

    public int GetGlyph(uint codePoint) => _cmap.TryGetValue(codePoint, out var gid) ? gid : 0;
    public bool HasGlyph(uint codePoint) => _cmap.ContainsKey(codePoint);
    public int GlyphCountMapped => _cmap.Count;
    public IEnumerable<KeyValuePair<uint, int>> Cmap => _cmap;
    public IReadOnlyDictionary<int, uint> GlyphToUnicode => _gidToUnicode;

    public double GetAdvanceEm(int glyphId)
    {
        if (glyphId < 0 || glyphId >= _advances.Length) return _defaultAdvance / (double)UnitsPerEm;
        var a = _advances[glyphId];
        return (a > 0 ? a : _defaultAdvance) / (double)UnitsPerEm;
    }

    public double Measure(string text, double fontSize)
    {
        double w = 0;
        foreach (var r in text.EnumerateRunes())
        {
            int gid = GetGlyph((uint)r.Value);
            w += GetAdvanceEm(gid);
        }
        return w * fontSize;
    }

    public int[] GetGlyphIds(string text)
    {
        var list = new List<int>(text.Length);
        foreach (var r in text.EnumerateRunes()) list.Add(GetGlyph((uint)r.Value));
        return list.ToArray();
    }
}
