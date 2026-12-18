namespace XmlDocViewer.Core.Formats;

public enum FormatMatchKind
{
    /// <summary>Файл не является XML / повреждён.</summary>
    NotXml,
    /// <summary>XML корректен, но не относится к известным электронным документам.</summary>
    UnknownXml,
    /// <summary>Тип документа распознан, но версия формата не поддерживается.</summary>
    UnsupportedVersion,
    /// <summary>Тип документа распознан, но его отображение в данной версии не реализовано.</summary>
    UnsupportedKind,
    /// <summary>Тип и версия поддерживаются, структура не соответствует ожидаемой.</summary>
    InvalidStructure,
    /// <summary>Документ поддерживается.</summary>
    Supported,
}

/// <summary>Определённый тип и версия документа.</summary>
public sealed class DocumentIdentity
{
    public required string RootName { get; init; }
    /// <summary>Каноническое имя корня (с учётом пространства имён).</summary>
    public required string RootKey { get; init; }
    public string? Version { get; init; }
    public string? Knd { get; init; }
    public string? Function { get; init; }
    public string? FormatName { get; init; }
    /// <summary>Корневой элемент XML.</summary>
    public required Xml.XmlElem Root { get; init; }
    public bool HasDocument => Document != null;
    /// <summary>Элемент «Документ» (для документов с корнем «Файл» и «Доверенность»).</summary>
    public Xml.XmlElem? Document { get; init; }
    public IDocumentFormat? Handler { get; init; }
    public bool HasDoctype => Root.Name == "Документ" && Root.Child("СвСчФакт") != null;
    public bool HasUpdContent => Document != null && (Document.Child("СвСчФакт") != null || Document.Child("ТаблСчФакт") != null);
}

public sealed class DetectionResult
{
    public required FormatMatchKind Kind { get; init; }
    public required DocumentIdentity Identity { get; init; }
    /// <summary>Понятное пользователю сообщение для неподдерживаемых/повреждённых документов.</summary>
    public string? Message { get; init; }
    public IDocumentFormat? Handler { get; init; }
    /// <summary>Отображаемое имя типа (для поддерживаемых) или распознанное описание.</summary>
    public string DisplayType => Handler?.DisplayName ?? Identity.FormatName ?? "Неизвестный XML-документ";
    public string? DisplayVersion => Handler != null ? Identity.Version : Identity.Version;
}
