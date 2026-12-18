using XmlDocViewer.Core.Formats;
using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Documents;

/// <summary>Результат открытия файла: либо печатная форма, либо сообщение об ошибке/неподдерживаемом формате.</summary>
public sealed class OpenedDocument
{
    public bool Success { get; init; }
    public string FilePath { get; init; } = "";
    public string FileName => Path.GetFileName(FilePath);
    public LoadedXml? Xml { get; init; }
    public DetectionResult? Detection { get; init; }
    public PrintForm? Form { get; init; }
    /// <summary>Отображаемое название типа документа.</summary>
    public string DisplayType { get; init; } = "—";
    public string? DisplayVersion { get; init; }
    /// <summary>Понятное пользователю сообщение (для ошибок и предупреждений).</summary>
    public string? Message { get; init; }
    /// <summary>Декодированный исходный текст для вкладки «Исходный XML» (в т. ч. для файлов, не являющихся XML).</summary>
    public string? SourceText { get; init; }
    public bool HasSourceXml => SourceText != null;
}

/// <summary>Высокоуровневая загрузка документа: безопасное чтение XML, определение формата, построение печатной формы.</summary>
public static class DocumentLoader
{
    public const string Disclaimer = "Печатное представление документа сформировано по данным XML и не является проверкой его юридической значимости или подлинности электронной подписи.";

    public static OpenedDocument LoadFile(string path, XmlLoadLimits? limits = null)
    {
        LoadedXml xml;
        try
        {
            xml = XmlLoader.LoadFile(path, limits);
        }
        catch (XmlLoadException ex) when (ex.Kind == XmlLoadErrorKind.MalformedXml)
        {
            var rawBytes = SafeReadBytes(path);
            var raw = ex.DecodedText ?? (rawBytes != null ? XmlLoader.TryDecodeLenient(rawBytes) : null);
            if (raw != null && !raw.TrimStart().StartsWith('<'))
            {
                return new OpenedDocument
                {
                    Success = false,
                    FilePath = path,
                    SourceText = raw,
                    Detection = DocumentDetector.NotXmlResult(),
                    DisplayType = "Не является XML-документом",
                    Message = "Файл не является XML-документом (не содержит разметки XML). Исходный текст доступен на вкладке «Исходный XML».",
                };
            }
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                SourceText = raw,
                DisplayType = "Повреждённый XML",
                Message = ex.Message,
            };
        }
        catch (XmlLoadException ex)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                DisplayType = "Файл не открыт",
                Message = ex.Message,
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                DisplayType = "Файл не открыт",
                Message = "Не удалось открыть файл: " + ex.Message,
            };
        }
        return LoadLoaded(xml, path);
    }

    public static OpenedDocument LoadBytes(byte[] bytes, string displayName, XmlLoadLimits? limits = null)
    {
        LoadedXml xml;
        try
        {
            xml = XmlLoader.LoadBytes(bytes, limits);
        }
        catch (XmlLoadException ex) when (ex.Kind == XmlLoadErrorKind.MalformedXml)
        {
            // Файл не является корректным XML: обычный текст показываем на вкладке «Исходный XML»
            // с пояснением, повреждённый XML — с сообщением об ошибке.
            var raw = ex.DecodedText ?? XmlLoader.TryDecodeLenient(bytes);
            if (raw != null && !raw.TrimStart().StartsWith('<'))
            {
                return new OpenedDocument
                {
                    Success = false,
                    FilePath = displayName,
                    SourceText = raw,
                    Detection = DocumentDetector.NotXmlResult(),
                    DisplayType = "Не является XML-документом",
                    Message = "Файл не является XML-документом (не содержит разметки XML). Исходный текст доступен на вкладке «Исходный XML».",
                };
            }
            return new OpenedDocument
            {
                Success = false,
                FilePath = displayName,
                SourceText = raw,
                DisplayType = "Повреждённый XML",
                Message = ex.Message,
            };
        }
        catch (XmlLoadException ex)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = displayName,
                DisplayType = "Файл не открыт",
                Message = ex.Message,
            };
        }
        return LoadLoaded(xml, displayName);
    }

    /// <summary>Повторное чтение файла только для показа исходного текста повреждённого/не-XML файла (только чтение, с ограничением размера).</summary>
    private static byte[]? SafeReadBytes(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length <= 0 || fi.Length > 4 * 1024 * 1024) return null;
            return File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static OpenedDocument LoadLoaded(LoadedXml xml, string path)
    {
        DetectionResult det;
        try
        {
            det = DocumentDetector.Detect(xml);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                Xml = xml,
                SourceText = xml.Text,
                DisplayType = "Ошибка обработки",
                Message = "При анализе структуры документа произошла ошибка: " + ex.Message,
            };
        }

        if (det.Kind != FormatMatchKind.Supported || det.Handler == null)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                Xml = xml,
                SourceText = xml.Text,
                Detection = det,
                DisplayType = det.DisplayType,
                DisplayVersion = det.DisplayVersion,
                Message = det.Message ?? "Формат документа не поддерживается.",
            };
        }

        try
        {
            var form = det.Handler.Build(new FormatContext { Root = xml.Root, Form = new PrintForm() });
            form.Warnings.Insert(0, Disclaimer);
            return new OpenedDocument
            {
                Success = true,
                FilePath = path,
                Xml = xml,
                SourceText = xml.Text,
                Detection = det,
                Form = form,
                DisplayType = det.DisplayType,
                DisplayVersion = det.DisplayVersion,
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new OpenedDocument
            {
                Success = false,
                FilePath = path,
                Xml = xml,
                SourceText = xml.Text,
                Detection = det,
                DisplayType = det.DisplayType,
                DisplayVersion = det.DisplayVersion,
                Message = "Документ распознан, но при формировании печатной формы обнаружена неполная или неожиданная структура: " + ex.Message + " Исходный XML доступен на вкладке «Исходный XML».",
            };
        }
    }
}
