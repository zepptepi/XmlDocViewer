using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Определение типа и версии документа и выбор обработчика формата.</summary>
public static class DocumentDetector
{
    private static readonly List<IDocumentFormat> AllFormats = new()
    {
        new UpdFormat(),
        new KschfFormat(),
        new UkdFormat(),
        new Torg12Format(),
        new AktRabFormat(),
        new AktSverkiFormat(),
        new SchetFormat(),
        new McdFormat(),
        new CommerceMlFormat(),
    };

    public static IReadOnlyList<IDocumentFormat> Formats => AllFormats;

    public static DetectionResult Detect(LoadedXml loaded)
    {
        var root = loaded.Root;
        var identity = BuildIdentity(root);
        if (identity == null)
        {
            return new DetectionResult
            {
                Kind = FormatMatchKind.UnknownXml,
                Identity = new DocumentIdentity
                {
                    RootName = root.Name,
                    RootKey = root.Name,
                    Root = root,
                    FormatName = "Неизвестный XML-документ",
                },
                Message = $"Файл является корректным XML, но не относится к поддерживаемым электронным документам (корневой элемент «{root.Name}»).",
            };
        }

        foreach (var fmt in AllFormats)
        {
            if (!fmt.CanHandle(identity)) continue;
            if (identity.Version != null && !fmt.SupportedVersions.Contains(identity.Version))
            {
                return new DetectionResult
                {
                    Kind = FormatMatchKind.UnsupportedVersion,
                    Identity = identity,
                    Message = $"Документ «{fmt.DisplayName}» версии формата {identity.Version} не поддерживается. Поддерживаемые версии: {string.Join(", ", fmt.SupportedVersions)}.",
                };
            }
            if (fmt is IVersionedStructureCheck vc && !vc.StructureMatches(identity))
            {
                return new DetectionResult
                {
                    Kind = FormatMatchKind.InvalidStructure,
                    Identity = identity,
                    Handler = fmt,
                    Message = $"Документ распознан как «{fmt.DisplayName}» (версия {identity.Version}), но его структура не соответствует ожидаемому формату. Возможно, файл повреждён или сформирован с нарушениями.",
                };
            }
            return new DetectionResult
            {
                Kind = FormatMatchKind.Supported,
                Identity = identity,
                Handler = fmt,
            };
        }

        return new DetectionResult
        {
            Kind = FormatMatchKind.UnsupportedKind,
            Identity = identity,
            Message = identity.FormatName != null
                ? $"Тип документа «{identity.FormatName}»{(identity.Version != null ? $" (версия {identity.Version})" : "")} распознан, но его отображение в данной версии приложения не реализовано."
                : $"Тип документа не поддерживается (КНД {identity.Knd ?? "—"}{(identity.Version != null ? $", версия {identity.Version}" : "")}).",
        };
    }

    /// <summary>Результат для файла, который не является XML-документом.</summary>
    public static DetectionResult NotXmlResult() => new()
    {
        Kind = FormatMatchKind.NotXml,
        Identity = new DocumentIdentity { RootName = "", RootKey = "", Root = new XmlElem("") },
        Message = "Файл не является XML-документом.",
    };

    private static DocumentIdentity? BuildIdentity(XmlElem root)
    {
        // 1. Документы с корнем <Файл>.
        if (root.Name == "Файл" && root.Namespace.Length == 0)
        {
            var doc = root.Child("Документ");
            var ver = root.Attr("ВерсФорм")?.Trim();
            var knd = doc?.Attr("КНД")?.Trim();
            var func = doc?.Attr("Функция")?.Trim();
            string? fmtName = null;
            IDocumentFormat? candidate = null;

            if (doc != null)
            {
                if (doc.Child("СвСчФакт") != null || doc.Child("ТаблСчФакт") != null || doc.Child("СвПродПер") != null)
                {
                    fmtName = "Счёт-фактура / Универсальный передаточный документ (УПД)";
                    candidate = FormatOf<UpdFormat>();
                }
                else if (doc.Child("СвКСчФ") != null)
                {
                    // УКД (приказ 736, 996_03) и корректировочный счёт-фактура (996_01) различаются по КНД.
                    if (knd == "1115133")
                    {
                        fmtName = "Универсальный корректировочный документ (УКД)";
                        candidate = FormatOf<UkdFormat>();
                    }
                    else if (knd == "1115127")
                    {
                        fmtName = "Корректировочный счёт-фактура";
                        candidate = FormatOf<KschfFormat>();
                    }
                    else
                    {
                        fmtName = "Корректировочный счёт-фактура / УКД";
                        candidate = FormatOf<KschfFormat>();
                    }
                }
                else if (doc.Child("СвДокПТПрКроме") != null || doc.Child("СвДокПТПр") != null)
                {
                    fmtName = "Товарная накладная (ТОРГ-12)";
                    candidate = FormatOf<Torg12Format>();
                }
                else if (doc.Child("СвДокПРУ") != null)
                {
                    fmtName = "Акт выполненных работ";
                    candidate = FormatOf<AktRabFormat>();
                }
                else if (doc.Child("ТаблАкт") != null || doc.Child("СвДокКрАкт") != null)
                {
                    fmtName = "Акт сверки взаимных расчётов";
                    candidate = FormatOf<AktSverkiFormat>();
                }
                else if (doc.Child("СодСч") != null)
                {
                    fmtName = "Счёт на оплату";
                    candidate = FormatOf<SchetFormat>();
                }
                else if (doc.Child("СвДов") != null || doc.Child("Довер") != null || doc.Child("Передов") != null)
                {
                    fmtName = "Машиночитаемая доверенность (МЧД)";
                    candidate = FormatOf<McdFormat>();
                }
                else if (doc.Child("ИдИнфПрод") != null)
                {
                    fmtName = "Информация покупателя об отгрузке (ответ на УПД)";
                }
                else if (doc.Child("ИдИнфОтпр") != null)
                {
                    fmtName = "Ответ получателя на акт сверки";
                }
                else if (doc.Child("ТаблКСчФ") != null)
                {
                    fmtName = "Корректировочный документ";
                }
                else if (doc.Child("СвДокПТПрКроме") != null)
                {
                    fmtName = "Товарная накладная";
                }
            }

            return new DocumentIdentity
            {
                RootName = root.Name,
                RootKey = "Файл",
                Version = ver,
                Knd = knd,
                Function = func,
                FormatName = fmtName,
                Root = root,
                Handler = candidate,
                Document = doc,
            };
        }

        // 2. МЧД старых форматов с корнем <Доверенность>.
        if (root.Name == "Доверенность")
        {
            var ver = root.Attr("ВерсФорм")?.Trim() ?? root.Attr("Версия")?.Trim();
            var nsKey = root.Namespace.Length == 0 ? "" : " " + root.Namespace;
            return new DocumentIdentity
            {
                RootName = root.Name,
                RootKey = "Доверенность" + nsKey,
                Version = ver,
                Knd = null,
                Function = null,
                FormatName = "Машиночитаемая доверенность (МЧД)",
                Root = root,
                Document = root.Child("Документ"),
                Handler = FormatOf<McdFormat>(),
            };
        }

        // 3. Документ с корнем <Документ> и элементом СвСчФакт (упрощённый формат, встречающийся в выгрузках 1С).
        if (root.Name == "Документ" && root.Child("СвСчФакт") != null)
        {
            static string? TrimToNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            var ver = TrimToNull(root.Child("СвСчФакт")!.Attr("ВерсФорм")) ?? TrimToNull(root.Attr("ВерсияФормата")) ?? "5.01";
            return new DocumentIdentity
            {
                RootName = root.Name,
                RootKey = "Документ/СвСчФакт",
                Version = ver,
                Knd = TrimToNull(root.Attr("КНД")),
                Function = TrimToNull(root.Attr("Функция")),
                FormatName = "Счёт-фактура / УПД (упрощённая структура)",
                Root = root,
                Document = root,
                Handler = FormatOf<UpdFormat>(),
            };
        }

        // 4. Документы 1С в формате CommerceML 2.x (корневой элемент <КоммерческаяИнформация>).
        if (root.Name == "КоммерческаяИнформация"
            && root.Namespace == "urn:1C.ru:commerceml_2"
            && root.Child("Документ") != null)
        {
            var ver = root.Attr("ВерсияСхемы")?.Trim();
            if (string.IsNullOrEmpty(ver)) ver = null;
            return new DocumentIdentity
            {
                RootName = root.Name,
                RootKey = "CommerceML:КоммерческаяИнформация",
                Version = ver,
                Knd = null,
                Function = null,
                FormatName = "Документ 1С (CommerceML)",
                Root = root,
                Document = root.Child("Документ"),
                Handler = FormatOf<CommerceMlFormat>(),
            };
        }

        return null;
    }

    private static IDocumentFormat? FormatOf<T>() where T : IDocumentFormat
    {
        foreach (var f in AllFormats)
        {
            if (f is T) return f;
        }
        return null;
    }
}

/// <summary>Дополнительная проверка соответствия структуры документа выбранному обработчику и версии.</summary>
public interface IVersionedStructureCheck
{
    bool StructureMatches(DocumentIdentity identity);
}
