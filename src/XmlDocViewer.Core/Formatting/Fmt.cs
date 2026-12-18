using System.Globalization;
using System.Text;

namespace XmlDocViewer.Core.Formatting;

/// <summary>
/// Безопасное форматирование значений для печатной формы.
/// Денежные суммы и количества форматируются без округления и без потери знаков;
/// нераспознанные значения выводятся как есть.
/// </summary>
public static class Fmt
{
    public const string Empty = "—";
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static string OrDash(string? s) => string.IsNullOrWhiteSpace(s) ? Empty : s;

    /// <summary>Денежная сумма: группировка разрядов, десятичная запятая, не менее 2 знаков после запятой.</summary>
    public static string Money(string? raw) => Number(raw, minFraction: 2);

    /// <summary>Число без группировки (количество, ставка и т. п.).</summary>
    public static string Qty(string? raw) => Number(raw, minFraction: 0);

    /// <summary>Цена/тариф: как денежная сумма (не менее 2 знаков), но без изменения точности.</summary>
    public static string Price(string? raw) => Number(raw, minFraction: 2);

    private static string Number(string? raw, int minFraction)
    {
        if (raw == null) return "";
        var s = raw.Trim();
        if (s.Length == 0) return "";
        if (!decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return raw;

        int fracDigits = minFraction;
        int dot = s.IndexOf('.');
        if (dot >= 0)
        {
            int rawFrac = s.Length - dot - 1;
            if (rawFrac > fracDigits) fracDigits = rawFrac;
        }
        if (fracDigits > 10) fracDigits = 10;

        // Округление не выполняется: decimal сохраняет все знаки исходного значения.
        // Денежные суммы группируются по разрядам неразрывным пробелом, чтобы «50 000,00»
        // не разрывалось между строками; обычные пробелы заменяются на NBSP только для сумм.
        var fmt = fracDigits == 0 ? "#,##0" : "#,##0." + new string('0', fracDigits);
        string formatted = value.ToString(fmt, Ru).Replace('\u202F', '\u00A0');
        if (minFraction == 2) return formatted;
        return formatted.Replace('\u00A0', ' ');
    }

    /// <summary>Для целей вёрстки: заменяет неразрывные пробелы на обычные (текст для копирования).</summary>
    public static string ForCopy(string s) => s.Replace('\u00A0', ' ');

    /// <summary>Краткое ФИО: «Фамилия И.О.»; при отсутствии частей — то, что есть.</summary>
    public static string FioShort(string? surname, string? name, string? patronymic)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(surname)) sb.Append(surname.Trim());
        if (!string.IsNullOrWhiteSpace(name))
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(name.Trim()[0]).Append('.');
        }
        if (!string.IsNullOrWhiteSpace(patronymic))
        {
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(patronymic.Trim()[0]).Append('.');
        }
        return sb.ToString();
    }
}
