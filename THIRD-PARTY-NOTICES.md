# Сторонние компоненты XmlDocViewer

XmlDocViewer распространяется по лицензии MIT (см. [`LICENSE`](LICENSE)). В состав проекта входят
или при сборке используются перечисленные ниже сторонние компоненты. Все они распространяются
по лицензии MIT, совместимой с MIT; уведомления об авторских правах сохранены ниже.

## 1. Сторонние NuGet-пакеты

Прямые и транзитивные зависимости проекта `src/XmlDocViewer.Core` (точные версии зафиксированы
в `src/XmlDocViewer.Core/XmlDocViewer.Core.csproj`):

| Пакет | Версия | Назначение | Лицензия |
|-------|--------|------------|----------|
| [PDFsharp](https://github.com/empira/PDFsharp) | 6.2.4 | Экспорт печатной формы в PDF | MIT |
| [System.Security.Cryptography.Pkcs](https://github.com/dotnet/runtime) | 8.0.2 | Транзитивная зависимость PDFsharp 6.2.4; версия явно поднята с 8.0.1 до 8.0.2 из-за известных уязвимостей (GHSA-2fmv-rv2c-59x7, GHSA-846f-f764-76mx). Приложением криптографические функции пакета не используются | MIT |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/runtime) | 8.0.3 | Транзитивная зависимость PDFsharp 6.2.4 | MIT |
| [Microsoft.Extensions.DependencyInjection.Abstractions](https://github.com/dotnet/runtime) | 8.0.2 | Транзитивная зависимость PDFsharp 6.2.4 | MIT |

PDFsharp 6.2.4 — последняя версия PDFsharp под лицензией MIT (начиная с 6.5.0 библиотека
распространяется под AGPL-3.0); она и закреплена в проекте. Тестовый проект
`tests/XmlDocViewer.Tests` сторонних пакетов не использует.

Пакет `Microsoft.NET.ILLink.Tasks` 10.0.16 используется только во время сборки (задача MSBuild
для компоновщика IL) и в состав приложения не входит.

### Уведомления NuGet-пакетов

#### PDFsharp 6.2.4

```text
Copyright (c) 2001-2026 empira Software GmbH, Troisdorf (Cologne Area), Germany

http://docs.pdfsharp.net

MIT License

Permission is hereby granted, free of charge, to any person obtaining a
copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included
in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL
THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
DEALINGS IN THE SOFTWARE.
```

#### System.Security.Cryptography.Pkcs 8.0.2,
#### Microsoft.Extensions.Logging.Abstractions 8.0.3,
#### Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2

```text
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 2. Среда исполнения .NET 10

Автономная (self-contained) сборка `XmlDocViewer.exe` включает среду исполнения .NET Runtime,
WPF и сопутствующие библиотеки Microsoft, распространяемые по лицензии
**MICROSOFT .NET LIBRARY** (`LICENSE.txt` из состава .NET SDK). Сторонние компоненты, входящие
в состав среды исполнения, перечислены в `ThirdPartyNotices.txt` из состава .NET SDK (файл
`ThirdPartyNotices.txt` рядом с `dotnet.exe`; для .NET SDK 10.0.405 / runtime 10.0.16).

Исходный код XmlDocViewer не включает код .NET Runtime; уведомления Microsoft приводятся в
неизменном виде при распространении автономной сборки. Тексты из состава .NET SDK сохранены в
репозитории без изменений:

- [`docs/licenses/dotnet/LICENSE.txt`](docs/licenses/dotnet/LICENSE.txt) — лицензия MICROSOFT .NET LIBRARY;
- [`docs/licenses/dotnet/ThirdPartyNotices.txt`](docs/licenses/dotnet/ThirdPartyNotices.txt) — уведомления
  сторонних компонентов .NET Runtime (runtime 10.0.16);
- [`docs/licenses/dotnet/ThirdPartyNotices.net8-packages.txt`](docs/licenses/dotnet/ThirdPartyNotices.net8-packages.txt) —
  уведомления из пакетов .NET 8 (`System.Security.Cryptography.Pkcs` 8.0.2 и др.; файл идентичен
  `THIRD-PARTY-NOTICES.TXT` этих пакетов).

## 3. Шрифты и данные

- Печатные формы отображаются системными шрифтами Windows **Times New Roman** и **Arial**
  (`%WINDIR%\Fonts`); шрифты в репозиторий не входят и не распространяются.
- `src/XmlDocViewer.Core/Formats/labels.json` — собственные подписи проекта.
- `samples/*.xml` — синтетические документы, созданные авторами проекта; все данные вымышлены.

## 4. Материалы, которые не используются

- Сторонний код репозитория `Masl0v/Viewerxml2html` не копировался и не подключался.
- Библиотека визуализации ФНС (`vislib`) не используется.
- XSD-схемы ФНС применялись только как справочник по структуре форматов; их текст в репозиторий
  не входит.
