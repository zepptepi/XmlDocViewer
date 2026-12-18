using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace XmlDocViewer.Core.Xml;

public enum XmlLoadErrorKind
{
    FileNotFound,
    FileUnreadable,
    FileTooLarge,
    EncodingUnsupported,
    EncodingInvalid,
    MalformedXml,
    DtdProhibited,
    DocumentTooComplex,
    EmptyDocument,
}

/// <summary>Ошибка безопасной загрузки XML с понятным пользователю сообщением.</summary>
public sealed class XmlLoadException : Exception
{
    public XmlLoadErrorKind Kind { get; }
    /// <summary>Декодированный исходный текст (заполняется для ошибок разбора XML, чтобы показать его пользователю).</summary>
    public string? DecodedText { get; init; }

    public XmlLoadException(XmlLoadErrorKind kind, string message, Exception? inner = null)
        : base(message, inner)
    {
        Kind = kind;
    }
}

/// <summary>Ограничения сложности обрабатываемого документа.</summary>
public sealed class XmlLoadLimits
{
    /// <summary>Максимальный размер файла в байтах (32 МиБ).</summary>
    public long MaxFileBytes { get; init; } = 32L * 1024 * 1024;
    /// <summary>Максимальное количество символов в декодированном документе (24 млн).</summary>
    public long MaxCharactersInDocument { get; init; } = 24_000_000;
    /// <summary>Максимальная глубина вложенности элементов.</summary>
    public int MaxDepth { get; init; } = 32;
    /// <summary>Максимальное количество элементов.</summary>
    public int MaxElements { get; init; } = 1_500_000;
    /// <summary>Максимальное количество атрибутов в одном элементе.</summary>
    public int MaxAttributesPerElement { get; init; } = 128;
    /// <summary>Максимальная длина значения одного атрибута.</summary>
    public int MaxAttributeValueLength { get; init; } = 32_768;
    /// <summary>Максимальная суммарная длина текстовых узлов (символов).</summary>
    public long MaxTotalTextChars { get; init; } = 24_000_000;

    public static XmlLoadLimits Default { get; } = new();
}

/// <summary>Результат безопасной загрузки XML.</summary>
public sealed class LoadedXml
{
    public required XmlElem Root { get; init; }
    /// <summary>Декодированный исходный текст (без BOM). Не изменяется.</summary>
    public required string Text { get; init; }
    /// <summary>Фактически использованная кодировка (UTF-8, Windows-1251, UTF-16).</summary>
    public required string EncodingName { get; init; }
    /// <summary>Кодировка, объявленная в XML-декларации (если была).</summary>
    public string? DeclaredEncoding { get; init; }
    public long FileSize { get; init; }
    public int ElementCount { get; init; }
    public int AttributeCount { get; init; }
    public int MaxDepthReached { get; init; }
}

/// <summary>
/// Безопасный загрузчик XML. Документ считается недоверенным:
/// DTD и сущности запрещены, внешние ресурсы не загружаются, размер и сложность ограничены.
/// Исходный файл открывается только для чтения.
/// </summary>
public static class XmlLoader
{
    private const string MsgDtd = "Документ содержит описание типа документа (DTD). Обработка DTD и сущностей запрещена в целях безопасности.";
    private const string MsgMalformed = "Файл не является корректным XML-документом (возможно, файл повреждён или имеет неверную структуру).";
    private const string MsgTooComplex = "Документ слишком большой или сложный для обработки.";

    private static readonly Regex DeclEncodingRegex = new(
        "^\\s*<\\?xml\\s[^>]*?encoding\\s*=\\s*[\"']([A-Za-z][A-Za-z0-9._\\-]*)[\"']",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DoctypeRegex = new(
        "<!DOCTYPE", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static XmlLoader()
    {
        // Windows-1251 и другие однобайтовые кодировки.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Открывает и разбирает файл только для чтения.</summary>
    public static LoadedXml LoadFile(string path, XmlLoadLimits? limits = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new XmlLoadException(XmlLoadErrorKind.FileNotFound, "Не указан путь к файлу.");
        limits ??= XmlLoadLimits.Default;

        FileStream fs;
        try
        {
            fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (FileNotFoundException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.FileNotFound, "Файл не найден.");
        }
        catch (DirectoryNotFoundException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.FileNotFound, "Файл не найден.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.FileUnreadable, "Нет прав на чтение файла.");
        }
        catch (IOException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.FileUnreadable, "Не удалось открыть файл для чтения (файл занят или недоступен).");
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.FileNotFound, "Некорректный путь к файлу.", ex);
        }

        using (fs)
        {
            long len = fs.Length;
            if (len == 0)
                throw new XmlLoadException(XmlLoadErrorKind.EmptyDocument, "Файл пуст.");
            if (len > limits.MaxFileBytes)
                throw new XmlLoadException(XmlLoadErrorKind.FileTooLarge,
                    $"Размер файла превышает допустимый предел ({limits.MaxFileBytes / (1024 * 1024)} МБ).");

            var bytes = new byte[len];
            try
            {
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            catch (IOException ex)
            {
                throw new XmlLoadException(XmlLoadErrorKind.FileUnreadable, "Не удалось прочитать файл.", ex);
            }
            return LoadBytes(bytes, limits);
        }
    }

    /// <summary>Декодирует и разбирает XML из массива байтов.</summary>
    public static LoadedXml LoadBytes(byte[] bytes, XmlLoadLimits? limits = null)
    {
        limits ??= XmlLoadLimits.Default;
        if (bytes == null || bytes.Length == 0)
            throw new XmlLoadException(XmlLoadErrorKind.EmptyDocument, "Файл пуст.");
        if (bytes.LongLength > limits.MaxFileBytes)
            throw new XmlLoadException(XmlLoadErrorKind.FileTooLarge,
                $"Размер файла превышает допустимый предел ({limits.MaxFileBytes / (1024 * 1024)} МБ).");

        var (text, encodingName, declared) = Decode(bytes, limits.MaxCharactersInDocument);
        var root = Parse(text, encodingName, limits, out int elementCount, out int attrCount, out int maxDepth);

        return new LoadedXml
        {
            Root = root,
            Text = text,
            EncodingName = encodingName,
            DeclaredEncoding = declared,
            FileSize = bytes.LongLength,
            ElementCount = elementCount,
            AttributeCount = attrCount,
            MaxDepthReached = maxDepth,
        };
    }

    private static (string Text, string EncodingName, string? Declared) Decode(byte[] bytes, long maxChars)
    {
        Encoding enc;
        int offset = 0;
        string name;
        string? declared = null;

        if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF ||
            bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
        {
            throw new XmlLoadException(XmlLoadErrorKind.EncodingUnsupported, "Кодировка UTF-32 не поддерживается. Допустимы UTF-8 и Windows-1251.");
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            enc = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            offset = 3;
            name = "UTF-8";
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            enc = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
            offset = 2;
            name = "UTF-16 LE";
        }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            enc = new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
            offset = 2;
            name = "UTF-16 BE";
        }
        else
        {
            // Без BOM: кодировка определяется по XML-декларации (ограниченный ASCII-совместимый префикс).
            int prefixLen = Math.Min(bytes.Length, 512);
            var prefix = Encoding.Latin1.GetString(bytes, 0, prefixLen);
            declared = TryGetDeclaredEncoding(prefix);
            if (declared == null)
            {
                enc = new UTF8Encoding(false, throwOnInvalidBytes: true);
                name = "UTF-8";
            }
            else
            {
                switch (declared.ToUpperInvariant())
                {
                    case "UTF-8":
                    case "UTF8":
                        enc = new UTF8Encoding(false, throwOnInvalidBytes: true);
                        name = "UTF-8";
                        break;
                    case "WINDOWS-1251":
                    case "CP1251":
                    case "CP-1251":
                    case "WIN-1251":
                        enc = Encoding.GetEncoding(1251, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                        name = "Windows-1251";
                        break;
                    default:
                        throw new XmlLoadException(XmlLoadErrorKind.EncodingUnsupported,
                            $"Кодировка «{declared}» не поддерживается. Допустимы UTF-8 и Windows-1251.");
                }
            }
        }

        if ((long)(bytes.Length - offset) > maxChars * 4)
            throw new XmlLoadException(XmlLoadErrorKind.FileTooLarge, MsgTooComplex);

        string text;
        try
        {
            text = enc.GetString(bytes, offset, bytes.Length - offset);
        }
        catch (DecoderFallbackException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.EncodingInvalid,
                $"Не удалось декодировать файл в кодировке {name}: файл повреждён или объявленная кодировка не соответствует содержимому.");
        }

        var info = enc.GetEncodingName();
        if (text.Length > 0 && text[0] == '\uFEFF') text = text[1..];
        if (text.Length > maxChars)
            throw new XmlLoadException(XmlLoadErrorKind.FileTooLarge, MsgTooComplex);
        if (text.AsSpan().Trim().Length == 0)
            throw new XmlLoadException(XmlLoadErrorKind.EmptyDocument, "Файл не содержит данных XML.");
        return (text, name, declared ?? info);
    }

    private static string? TryGetDeclaredEncoding(string prefix)
    {
        if (prefix.Length == 0 || prefix[0] != '<') return null;
        // Декларация должна находиться в самом начале документа.
        if (!prefix.StartsWith("<?xml", StringComparison.Ordinal)) return null;
        if (prefix.Length > 5)
        {
            char c = prefix[5];
            if (c != ' ' && c != '\t' && c != '\r' && c != '\n') return null;
        }
        var m = DeclEncodingRegex.Match(prefix);
        return m.Success ? m.Groups[1].Value : null;
    }

    private static XmlElem Parse(string text, string encodingName, XmlLoadLimits limits,
        out int elementCount, out int attrCount, out int maxDepth)
    {
        // Строковое чтение уже декодированного текста: XmlReader не выполняет никакого ввода-вывода.
        using var sr = new StringReader(text);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,   // DTD и сущности запрещены
            XmlResolver = null,                        // внешние ресурсы не загружаются
            MaxCharactersInDocument = limits.MaxCharactersInDocument,
            MaxCharactersFromEntities = 1024,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = false,
            CheckCharacters = true,
            ConformanceLevel = ConformanceLevel.Document,
            ValidationType = ValidationType.None,
            CloseInput = true,
        };

        XmlElem? root = null;
        var stack = new Stack<XmlElem>();
        long totalText = 0;
        int elements = 0, attrs = 0, maxDepthSeen = 0;

        try
        {
            using var reader = XmlReader.Create(sr, settings);
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                    {
                        int depth = stack.Count + 1;
                        if (depth > limits.MaxDepth)
                            throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex,
                                $"Превышена допустимая глубина вложенности элементов ({limits.MaxDepth}).");
                        if (++elements > limits.MaxElements)
                            throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex, MsgTooComplex);
                        if (depth > maxDepthSeen) maxDepthSeen = depth;

                        var el = new XmlElem(reader.LocalName, reader.NamespaceURI);
                        if (reader.HasAttributes)
                        {
                            int count = reader.AttributeCount;
                            if (count > limits.MaxAttributesPerElement)
                                throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex,
                                    "Превышено допустимое количество атрибутов в одном элементе.");
                            for (int i = 0; i < count; i++)
                            {
                                reader.MoveToAttribute(i);
                                string ns = reader.NamespaceURI;
                                if (ns == "http://www.w3.org/2000/xmlns/") continue;
                                string val = reader.Value;
                                if (val.Length > limits.MaxAttributeValueLength)
                                    throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex,
                                        "Превышена допустимая длина значения атрибута.");
                                if (++attrs > limits.MaxElements * 4L)
                                    throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex, MsgTooComplex);
                                el.Attributes.Add(new XmlAttr(reader.LocalName, val, ns));
                            }
                            reader.MoveToElement();
                        }

                        if (stack.Count == 0)
                        {
                            root = el;
                        }
                        else
                        {
                            var parent = stack.Peek();
                            el.Parent = parent;
                            parent.Children.Add(el);
                        }

                        if (!reader.IsEmptyElement) stack.Push(el);
                        break;
                    }
                    case XmlNodeType.EndElement:
                        if (stack.Count == 0)
                            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed);
                        stack.Pop();
                        break;
                    case XmlNodeType.Text:
                    case XmlNodeType.CDATA:
                    case XmlNodeType.Whitespace:
                    case XmlNodeType.SignificantWhitespace:
                    case XmlNodeType.EntityReference:
                    {
                        if (stack.Count == 0)
                        {
                            if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.EntityReference)
                            {
                                var v = reader.Value;
                                if (!string.IsNullOrWhiteSpace(v))
                                    throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed);
                            }
                            break;
                        }
                        var cur = stack.Peek();
                        string val = reader.Value;
                        if (reader.NodeType == XmlNodeType.EntityReference)
                            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed);
                        totalText += val.Length;
                        if (totalText > limits.MaxTotalTextChars)
                            throw new XmlLoadException(XmlLoadErrorKind.DocumentTooComplex, MsgTooComplex);
                        if (cur.Text == null) cur.Text = val;
                        else cur.Text += val;
                        break;
                    }
                    default:
                        // XmlDeclaration, Comment, ProcessingInstruction, DocumentType — пропускаются.
                        break;
                }
            }
        }
        catch (XmlLoadException)
        {
            throw;
        }
        catch (XmlException ex)
        {
            bool hasDoctype = text.Contains("<!DOCTYPE", StringComparison.Ordinal);
            if (hasDoctype && (ex.Message.Contains("DTD", StringComparison.OrdinalIgnoreCase) ||
                               ex.Message.Contains("DOCTYPE", StringComparison.OrdinalIgnoreCase)))
            {
                throw new XmlLoadException(XmlLoadErrorKind.DtdProhibited, MsgDtd, ex);
            }
            if (hasDoctype && !LooksLikeMalformedWithoutDoctype(text))
            {
                throw new XmlLoadException(XmlLoadErrorKind.DtdProhibited, MsgDtd, ex);
            }
            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml,
                $"{MsgMalformed} Строка {ex.LineNumber}, позиция {ex.LinePosition}.", ex) { DecodedText = text };
        }
        catch (InvalidOperationException)
        {
            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed) { DecodedText = text };
        }

        if (root == null)
            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed) { DecodedText = text };
        if (stack.Count != 0)
            throw new XmlLoadException(XmlLoadErrorKind.MalformedXml, MsgMalformed) { DecodedText = text };

        elementCount = elements;
        attrCount = attrs;
        maxDepth = maxDepthSeen;
        return root;
    }

    /// <summary>
    /// Мягкое декодирование для показа пользователю файла, не являющегося корректным XML:
    /// UTF-8 (с BOM или без), UTF-16 (с BOM), Windows-1251. Никогда не выбрасывает исключений.
    /// </summary>
    public static string? TryDecodeLenient(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;
        try
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            int prefixLen = Math.Min(bytes.Length, 512);
            var declared = TryGetDeclaredEncoding(Encoding.Latin1.GetString(bytes, 0, prefixLen))?.ToUpperInvariant();
            if (declared is "WINDOWS-1251" or "CP1251" or "CP-1251" or "WIN-1251")
                return Encoding.GetEncoding(1251).GetString(bytes);
            if (declared is "UTF-16" or "UTF-16LE")
                return Encoding.Unicode.GetString(bytes);
            if (declared is "UTF-16BE")
                return Encoding.BigEndianUnicode.GetString(bytes);
            // UTF-8: при наличии ошибок декодирования пробуем Windows-1251 (типично для русских текстовых файлов).
            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(1251).GetString(bytes);
            }
        }
        catch
        {
            return null;
        }
    }

    // Грубая эвристика: документ с <!DOCTYPE, который не удалось разобрать, почти наверняка отклонён из-за DTD.
    private static bool LooksLikeMalformedWithoutDoctype(string text) => false;

    private static string GetEncodingName(this Encoding enc) => enc.WebName;
}
