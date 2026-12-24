# AGENTS.md — карта приложения XmlDocViewer

Файл для быстрого входа в проект и понимания того, что уже реализовано и где что лежит.
Дополняйте его при изменениях архитектуры, форматов и проверок.

## 1. Назначение

XmlDocViewer — автономное WPF-приложение для Windows x64, которое читает XML-документы
(выгрузки ФНС/ЭДО и 1С CommerceML) и показывает их в виде человекочитаемой печатной формы.
Исходный XML доступен на отдельной вкладке и никогда не изменяется.

Важно: приложение не проверяет электронную подпись и юридическую значимость документа.
В каждой форме выводится предупреждение об этом.

## 2. Структура репозитория

```text
src/
  XmlDocViewer.Core/          net10.0 — вся логика без WPF
    Xml/                      безопасный разбор XML
      XmlLoader.cs            декодирование, DTD/XXE-запрет, лимиты, построение дерева
      XmlElem.cs              XmlElem / XmlAttr, дерево элементов, отметки использования
    Documents/
      DocumentLoader.cs       LoadFile/LoadBytes → OpenedDocument (Detection + PrintForm)
    Formats/
      IDocumentFormat.cs      контракт обработчика формата
      Detection.cs            DocumentIdentity / DetectionResult / FormatMatchKind
      DocumentDetector.cs     определение формата и версии, список AllFormats
      FormatContext.cs        FormatContext + H (чтение с отметкой Consumed*)
      Common.cs               общие разбор и склейка значений
      Residual.cs             Residual.Collect + Blocks (конструкторы блоков формы)
      Participants.cs         участники/организации
      Signers.cs              подписанты
      Labels.cs               русские подписи из labels.json
      UpdFormat.cs            УПД/СФ 5.01–5.03 и упрощённый УПД
      KschfFormat.cs          КСЧФ
      UkdFormat.cs            УКД
      Torg12Format.cs         ТОРГ-12
      AktRabFormat.cs         акт выполненных работ
      AktSverkiFormat.cs      акт сверки
      SchetFormat.cs          счёт на оплату
      McdFormat.cs            МЧД (доверенность/передоверие)
      CommerceMlFormat.cs     документ 1С CommerceML 2.x (добавлен 2026-12-23)
    Model/PrintModel.cs       PrintForm и блоки печатной формы
    Formatting/
      Fmt.cs                  форматирование сумм, количеств, цен
      RussianWords.cs         сумма прописью
    Layout/
      LayoutModel.cs          модель страниц/элементов отрисовки
      LayoutEngine.cs         вёрстка A4, пагинация, повтор заголовков таблиц, PDF
    Pdf/TtfFont.cs            чтение TTF для встраивания шрифтов в PDF
    Formats/labels.json       справочник русских подписей (embedded resource)
  XmlDocViewer.App/           net10.0-windows, WPF, self-contained win-x64
    App.xaml.cs               запуск, открытие файла из аргументов, --self-test
    MainWindow.xaml(.cs)      интерфейс, вкладки «Документ»/«Исходный XML», печать, PDF
    PageVisual.cs             отрисовка страницы; CreatePrintVisual для печати/XPS
    FileAssociation.cs        регистрация ассоциации .xml в HKCU
tests/
  XmlDocViewer.Tests/         консольный тест-раннер без сторонних фреймворков
    Program.cs                запуск тестов, --write-samples, --dump-form, --render-pdf
    Tests.cs                  24 теста; T(...), Load(...), FormText(...)
    Samples.cs                генератор синтетических XML-примеров
    XsdDump.cs                вспомогательный разбор XSD
  results.txt                 протокол последнего прогона тестов
samples/                      18 синтетических XML (16 поддерживаемых + buyer.xml, mcd002.xml)
docs/                         скриншот и лицензии .NET
tools/make-icon.ps1           пересоздание app.ico
dist/                         локальные результаты publish (в git не входят)
```

## 3. Поток обработки документа

```text
файл
  → XmlLoader.LoadFile / LoadBytes
      определяет кодировку (UTF-8/UTF-16/Windows-1251), запрещает DTD/XXE,
      проверяет лимиты, строит дерево XmlElem
  → DocumentDetector.Detect(LoadedXml)
      BuildIdentity(...) → DocumentIdentity
      перебор AllFormats → IDocumentFormat.CanHandle
      проверка версии (SupportedVersions) и при необходимости IVersionedStructureCheck
      результат: Supported / UnknownXml / UnsupportedVersion / InvalidStructure
  → IDocumentFormat.Build(FormatContext { Root, Form })
      читает поля через H.* (помечает использованные элементы/атрибуты),
      добавляет блоки в PrintForm, остаток складывает через Residual.Collect(root)
  → DocumentLoader возвращает OpenedDocument:
      Success, Form, Detection, Message, SourceText, DisplayType, DisplayVersion
  → LayoutEngine.Layout(form) → LayoutDocument (страницы A4 и элементы отрисовки)
  → экран через PageVisual, печать через WPF/XPS, PDF через LayoutEngine.WritePdf
```

### Важный контракт форматов

- `IDocumentFormat`: `Id`, `DisplayName`, `SupportedVersions`, `CanHandle(DocumentIdentity)`,
  `Build(FormatContext)`.
- `IVersionedStructureCheck.StructureMatches(identity)` используется, когда одной версии мало
  для проверки структуры (УПД, КСЧФ, УКД, ТОРГ-12, акты, счёт, МЧД).
- Все чтения XML в обработчике должны идти через `H.A/AN/T/Kid/Kids/...`, чтобы выставить
  `ConsumedAttributes` / `ConsumedElement` / `ConsumedText`.
- В конце `Build` обязательно:
  `form.ExtraItems.AddRange(Residual.Collect(root));`
  Тогда ни одно необработанное поле или атрибут не будет потеряно — оно попадёт в
  «Дополнительные сведения…» / «Прочие элементы файла».
- Для нового формата нужно:
  1. добавить класс обработчика в `src/XmlDocViewer.Core/Formats/`;
  2. зарегистрировать его в `DocumentDetector.AllFormats`;
  3. добавить ветку в `DocumentDetector.BuildIdentity`;
  4. добавить синтетический пример в `Samples.cs`, тест в `Tests.cs` и ключ в `Program.cs`
     (`FormMap` и `--write-samples`);
  5. обновить README.md и README.ru.md, CHANGELOG.md, при необходимости пересобрать `dist/`.

## 4. Поддерживаемые форматы

| Формат | Обработчик | Версии |
|---|---|---|
| УПД/СФ и упрощённый УПД | `UpdFormat` | 5.01, 5.02, 5.03 |
| КСЧФ | `KschfFormat` | 5.01, 5.02 |
| УКД | `UkdFormat` | 5.01 |
| ТОРГ-12 | `Torg12Format` | 5.01, 5.02 |
| Акт выполненных работ | `AktRabFormat` | 5.01, 5.02 |
| Акт сверки | `AktSverkiFormat` | 5.01 |
| Счёт на оплату | `SchetFormat` | 5.01 |
| МЧД (доверенность/передоверие) | `McdFormat` | 5.01, 5.02, 5.03 |
| Документ 1С CommerceML | `CommerceMlFormat` | 2.00–2.15 (проверено на 2.08) |

Неподдерживаемые файлы получают понятное сообщение, но исходный XML остаётся доступен.

## 5. Что сделано 2026-12-23 (версия 1.1.0): поддержка 1С CommerceML

### Причина

Документы, выгружаемые из 1С в формате CommerceML 2.x (например, 2.08, кодировка
`windows-1251`), имеют корень `КоммерческаяИнформация` в пространстве имён
`urn:1C.ru:commerceml_2` и вложенный элемент `<Документ>`:

```xml
<КоммерческаяИнформация xmlns="urn:1C.ru:commerceml_2"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xsi:type="КоммерческаяИнформация"
    ВерсияСхемы="2.08" ДатаФормирования="...">
  <Документ>
    <Ид>...</Ид><Номер>...</Номер><Дата>...</Дата>
    <ХозОперация>...</ХозОперация><Роль>...</Роль>
    <Валюта>...</Валюта><Курс>...</Курс><Сумма>...</Сумма>
    <Контрагенты>...</Контрагенты>
    <СрокПлатежа>...</СрокПлатежа>
    <Налоги>...</Налоги>
    <Товары>...</Товары>
    <Подписанты>...</Подписанты>
  </Документ>
</КоммерческаяИнформация>
```

Раньше `DocumentDetector.BuildIdentity` не знал корень `КоммерческаяИнформация`,
поэтому такой файл определялся как `UnknownXml` («не относится к поддерживаемым
документам»), хотя сам XML корректен.

### Изменения в коде

- **Добавлен** `src/XmlDocViewer.Core/Formats/CommerceMlFormat.cs`:
  - `Id = "1c-commerceml"`, `DisplayName = "Документ 1С (CommerceML)"`;
  - `SupportedVersions`: `2.00`–`2.15`;
  - `CanHandle`: `RootKey == "CommerceML:КоммерческаяИнформация"` и есть `Document`;
  - `Build` выводит:
    - заголовок «Документ 1С (CommerceML) № … от …»;
    - реквизиты: номер, дата, хоз. операция, роль, Ид, валюта, курс, сумма,
      сумма прописью (для известных валют), срок платежа, дата формирования, версия схемы;
    - каждого контрагента: роль, наименование, ИНН, КПП, Ид, адрес и поля адреса,
      контакты, руководитель (должность + ФИО через пробел), расчётные счета
      (вложенные `РасчетныеСчета/РасчетныйСчет` и прямой `РасчетныйСчет`), банк, БИК,
      корр. счёт, банк-корреспондент;
    - таблицу налогов документа;
    - таблицу товаров/работ/услуг: наименование/описание, единица измерения
      (`БазоваяЕдиница`: краткое/полное название, код, международное сокращение),
      количество, цена, сумма, налоги товара; итог;
    - подписантов из `Подписанты/Подписант`;
    - все неиспользованные элементы/атрибуты через `Residual.Collect(root)`.
- **Изменён** `src/XmlDocViewer.Core/Formats/DocumentDetector.cs`:
  - `new CommerceMlFormat()` добавлен в `AllFormats`;
  - в `BuildIdentity` добавлена ветка №4: корень `КоммерческаяИнформация`,
    namespace `urn:1C.ru:commerceml_2`, наличие дочернего `Документ`;
    версия берётся из `ВерсияСхемы`, `RootKey = "CommerceML:КоммерческаяИнформация"`.
- **Изменён** `tests/XmlDocViewer.Tests/Samples.cs`:
  - добавлен `CommerceMl(string version = "2.08")` — синтетический документ со всеми
    основными узлами (два контрагента, вложенные и прямые счёта, налоги, товар, подписант).
- **Изменён** `tests/XmlDocViewer.Tests/Tests.cs`:
  - `TestDetection` проверяет `CommerceMl()` (`CommerceML`, `2.08`);
  - добавлен тест 18 `TestCommerceMlContent` (реквизиты, контрагенты, товары, налоги,
    подписанты, сумма прописью, отсутствие лишних `ExtraItems`);
  - всего тестов: **24**.
- **Изменён** `tests/XmlDocViewer.Tests/Program.cs`:
  - ключ `commerceml` в `FormMap` и в `--write-samples` (файл `samples/commerceml.xml`).
- **Добавлен** `samples/commerceml.xml`.
- **Изменены** `README.md`, `CHANGELOG.md` (версия 1.1.0), `tests/results.txt`;
  версия в `src/XmlDocViewer.App/XmlDocViewer.App.csproj` поднята до `1.1.0`.
- **Пересобраны** `dist/XmlDocViewer-win-x64/` и `dist/XmlDocViewer-portable/XmlDocViewer.exe`.

### Проверка

- Тесты: `24 из 24 успешно`.
- Синтетический `samples/commerceml.xml` (CP1251, CommerceML 2.08) загружается с типом
  «Документ 1С (CommerceML)», версия 2.08; форма на 1 страницу; `--self-test`
  (включая портативную сборку) даёт `RESULT: PASS` (загрузка, макет, WPF-отрисовка, XPS, PDF).

## 6. Сборка и проверка

Требуется .NET SDK 10 (проверено на 10.0.405); в командах ниже используется `dotnet` из `PATH`.

```powershell
$dotnet = 'dotnet'

# сборка приложения
& $dotnet build src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release

# сборка и запуск тестов (отчёт в tests\results.txt)
& $dotnet build tests\XmlDocViewer.Tests\XmlDocViewer.Tests.csproj -c Release
& tests\XmlDocViewer.Tests\bin\Release\net10.0\XmlDocViewer.Tests.exe tests\results.txt

# публикация автономных сборок
& $dotnet publish src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release -r win-x64 --self-contained true -o dist\XmlDocViewer-win-x64
& $dotnet publish src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:PublishReadyToRun=false -p:DebugType=none `
  -o dist\XmlDocViewer-portable

# скрытая самопроверка приложения (результат в <pdf>.report.txt, код 0 = PASS)
& dist\XmlDocViewer-portable\XmlDocViewer.exe --self-test файл.xml отчёт.pdf
```

Полезные ключи тестового раннера:

- `--write-samples samples` — пересоздать синтетические примеры;
- `--dump-form out.txt ключ1,ключ2` — выгрузить текст печатной формы (`FormMap`);
- `--render-pdf outdir ключи` — сформировать PDF для примеров.

## 7. Правила и ограничения

- Не удалять и не перезаписывать пользовательские XML-файлы.
- Реальные документы, подписи, ключи и сканы не коммитить (см. `.gitignore`).
- Не ослаблять безопасность XML-парсера: DTD/XXE запрещены, сеть не используется.
- Все изменения форматов и архитектуры кратко фиксировать здесь и в `CHANGELOG.md`.
- README поддерживается на двух языках: `README.md` (английский, основной) и `README.ru.md` (русский);
  изменения возможностей и документации нужно отражать в обоих файлах.
- Печатные формы собственные, не являются официальными шаблонами ФНС/1С.
