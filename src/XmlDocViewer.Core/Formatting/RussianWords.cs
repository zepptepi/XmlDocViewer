using System.Text.RegularExpressions;

namespace XmlDocViewer.Core.Formatting;

/// <summary>Склонение числительных и сумма прописью (для счёта на оплату и др. форм, где это предусмотрено).</summary>
public static class RussianWords
{
    private static readonly Regex Clean = new(@"[^а-яё]", RegexOptions.Compiled);
    private static readonly Regex MultiSpace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Сумма прописью: «Одна тысяча двести тридцать четыре рубля 56 копеек».</summary>
    public static string AmountInWords(string? rawNumber, string? currencyName = null)
    {
        if (string.IsNullOrWhiteSpace(rawNumber)) return "";
        if (!decimal.TryParse(rawNumber.Trim().Replace(',', '.'), System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            return "";
        if (value < 0 || value > 9_999_999_999_999_999m) return "";

        var rounded = decimal.Round(value, 2, MidpointRounding.AwayFromZero);
        long whole = (long)decimal.Truncate(rounded);
        int frac = (int)((rounded - whole) * 100m);

        var currency = (currencyName ?? "").Trim().ToLowerInvariant();
        bool isUsd = currency.Contains("доллар") || currency == "usd";
        bool isEur = currency.Contains("евро") || currency == "eur";
        string rubWord = isUsd ? Plural(whole, "доллар", "доллара", "долларов")
            : isEur ? "евро"
            : Plural(whole, "рубль", "рубля", "рублей");
        string kopWord = isUsd ? Plural(frac, "цент", "цента", "центов")
            : isEur ? "центов"
            : Plural(frac, "копейка", "копейки", "копеек");

        var words = new List<string>();
        AppendTriple(words, (int)(whole / 1_000_000_000_000L), false, "триллион", "триллиона", "триллионов");
        AppendTriple(words, (int)(whole / 1_000_000_000L % 1000), false, "миллиард", "миллиарда", "миллиардов");
        AppendTriple(words, (int)(whole / 1_000_000L % 1000), false, "миллион", "миллиона", "миллионов");
        AppendTriple(words, (int)(whole / 1000L % 1000), true, "тысяча", "тысячи", "тысяч");
        if (whole % 1000 != 0 || whole == 0) AppendTriple(words, (int)(whole % 1000), false, null, null, null);

        var text = string.Join(' ', words);
        if (text.Length > 0) text = char.ToUpperInvariant(text[0]) + text[1..];
        return $"{text} {rubWord} {frac:00} {kopWord}";
    }

    private static void AppendTriple(List<string> words, int n, bool feminine, string? w1, string? w2, string? w5)
    {
        if (n == 0) return;
        int h = n / 100, rem = n % 100, t = rem / 10, u = rem % 10;
        if (h > 0) words.Add(Hundreds[h]);
        if (rem >= 10 && rem <= 19) words.Add(Teens[rem - 10]);
        else
        {
            if (t > 0) words.Add(Tens[t]);
            if (u > 0) words.Add(feminine && u <= 2 ? (u == 1 ? "одна" : "две") : Units[u]);
        }
        if (w1 != null) words.Add(Plural(n, w1, w2!, w5!));
    }

    private static readonly string[] Units = { "", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять" };
    private static readonly string[] Teens = { "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать" };
    private static readonly string[] Tens = { "", "", "двадцать", "тридцать", "сорок", "пятьдесят", "шестьдесят", "семьдесят", "восемьдесят", "девяносто" };
    private static readonly string[] Hundreds = { "", "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот", "семьсот", "восемьсот", "девятьсот" };

    /// <summary>Выбор формы существительного по числу (1 рубль, 2 рубля, 5 рублей).</summary>
    public static string Plural(long n, string form1, string form2, string form5)
    {
        long abs = Math.Abs(n) % 100;
        if (abs >= 11 && abs <= 19) return form5;
        long u = abs % 10;
        if (u == 1) return form1;
        if (u >= 2 && u <= 4) return form2;
        return form5;
    }
}
