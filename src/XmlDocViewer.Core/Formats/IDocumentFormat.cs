using XmlDocViewer.Core.Model;

namespace XmlDocViewer.Core.Formats;

/// <summary>Обработчик конкретного типа (и версий) документов.</summary>
public interface IDocumentFormat
{
    /// <summary>Уникальный идентификатор обработчика.</summary>
    string Id { get; }
    /// <summary>Человекочитаемое название типа документа для строки состояния.</summary>
    string DisplayName { get; }
    /// <summary>Поддерживаемые версии формата (для таблицы поддерживаемых форматов).</summary>
    IReadOnlyList<string> SupportedVersions { get; }

    /// <summary>Проверяет, применим ли обработчик к документу (по корню, ВерсФорм, КНД, Функция и структуре).</summary>
    bool CanHandle(DocumentIdentity identity);

    /// <summary>Формирует печатную форму. Исходное дерево XML не изменяется, кроме служебных отметок использования.</summary>
    PrintForm Build(FormatContext ctx);
}
