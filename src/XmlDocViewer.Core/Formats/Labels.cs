using System.Reflection;
using System.Text.Json;

namespace XmlDocViewer.Core.Formats;

/// <summary>Словарь пояснений к именам реквизитов, извлечённых из официальных XSD-схем ФНС (doc annotation).</summary>
public static class Labels
{
    private static readonly Dictionary<string, string> Map = Load();

    private static Dictionary<string, string> Load()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var s = asm.GetManifestResourceStream("XmlDocViewer.Core.labels.json");
            if (s == null) return new Dictionary<string, string>(StringComparer.Ordinal);
            var d = JsonSerializer.Deserialize<Dictionary<string, string>>(s);
            return d == null ? new(StringComparer.Ordinal) : new(d, StringComparer.Ordinal);
        }
        catch (Exception)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    public static bool TryGet(string name, out string value) => Map.TryGetValue(name, out value!);

    public static string Of(string name) => Map.TryGetValue(name, out var v) ? v : name;

    public static int Count => Map.Count;
}
