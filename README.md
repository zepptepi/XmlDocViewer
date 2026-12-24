**English** | [Русский](README.ru.md)

# XmlDocViewer — viewer for Russian electronic accounting XML documents

A desktop application for Windows 10/11 (x64) that displays XML documents exported from 1C and electronic
document interchange (EDI) systems in a familiar printable accounting form instead of a raw XML tree.
It runs fully offline, with no network access, telemetry, or third-party runtimes.

![XmlDocViewer main window with a synthetic UPD 5.03 document](docs/screenshots/main-window-upd503.png)

> **Important.** The printable representation is generated from the XML data and **is not a verification of the
> electronic signature, authenticity, or legal validity of the document**. The application does not verify
> signature files (`.sig`, `.sgn`, `.p7s`) and does not display any information from them. This warning is shown
> on every form.

---

## 1. Features

- Open XML files via a file dialog, drag and drop, the command line, or the Windows context menu / file
  association (registered under HKCU, no administrator rights required).
- Automatic detection of document type and version by structure and attributes (`ВерсФорм`, `КНД`, `Функция`,
  and `ВерсияСхемы` for CommerceML).
- Two tabs: **Document** (printable form; Russian UI: «Документ») and **Source XML** (decoded source text;
  «Исходный XML»).
- Zoom: zoom out / zoom in / fit to width (Ctrl+−, Ctrl+ +, Ctrl+0).
- Printing (WPF system print dialog, printer selection, page range). A4, portrait orientation.
- Save to PDF (built-in export; Times New Roman / Arial fonts are embedded in the PDF).
- Copy the entire document text (button or Ctrl+C on the Document tab).
- Encodings: UTF-8 (with and without BOM), UTF-16 LE/BE, Windows-1251. Detection is based on the BOM and the
  XML declaration.
- Multi-page documents and large tables: automatic pagination, table headers repeated on every page,
  "Page N of M" numbering, and wrapping of long column headers.
- Clear messages for corrupted, unsupported, and unknown files; the source text is still available on the
  Source XML tab.
- Source files are opened read-only and are never modified.
- Unknown XML elements and attributes are not discarded: they are shown in the
  "Additional information contained in the document" and "Other file elements" sections.

## 2. System requirements

- **OS:** Windows 10 or Windows 11, 64-bit (x64).
- **Runtime:** the ready-to-use self-contained build requires no .NET installation — the .NET 10 runtime, WPF,
  and libraries are bundled. Building from source requires .NET SDK 10 (tested with 10.0.405; test runtime
  10.0.16).
- **Fonts:** system Times New Roman and Arial (included with Windows; used for display, printing, and PDF).
- **Privileges:** standard user rights; administrator rights are not required.
- **Network:** not required; the application does not access the network.

## 3. Repository layout

| Path | Purpose |
|------|---------|
| `src/XmlDocViewer.Core` | Core library (net10.0): secure XML parser, format detection, format handlers, print form model, layout, PDF export. |
| `src/XmlDocViewer.App` | WPF application (net10.0-windows, x64): UI, printing, PDF, file association. |
| `tests/XmlDocViewer.Tests` | Console test suite (no third-party test frameworks) and synthetic document generator. |
| `tests/results.txt` | Report of the latest test run. |
| `samples/` | 18 synthetic XML samples (all data is fictional): 16 supported documents and 2 examples of unsupported formats/versions (`buyer.xml`, `mcd002.xml`). |
| `tools/make-icon.ps1` | Script that regenerates the `app.ico` icon. |
| `docs/screenshots/` | Synthetic UI screenshots (UPD 5.03 and a 1C CommerceML document) for the README. |
| `docs/licenses/` | License texts and notices for third-party components (.NET Runtime). |
| `LICENSE` | MIT license for the project's own code. |
| `THIRD-PARTY-NOTICES.md` | Notices and licenses for third-party components. |
| `SECURITY.md` | Security policy and private vulnerability reporting procedure (in Russian). |
| `CHANGELOG.md` | Change history (in Russian). |
| `AGENTS.md` | Brief project map for developers and AI agents: architecture, formats, build, rules (in Russian). |
| `README.md` | English version of this README (this file). |
| `README.ru.md` | Russian version of this README. |

Build outputs (`dist/`) and intermediate build artifacts (`bin/`, `obj/`) are not tracked in the repository —
they are created locally by the commands in section 6 and ignored by `.gitignore`. Real documents, scans,
signatures, keys, and secrets are ignored there as well.

## 4. Installation and usage

The ready-to-use portable EXE is published in [Releases](https://github.com/zepptepi/XmlDocViewer/releases/tag/v1.1.0):
file `XmlDocViewer-1.1.0-win-x64-portable.exe` (~60 MB), SHA-256
`7E59417CA52D8DE038F02FE1D4EFB00690E822699D4C2C6B5A885A2B71AAB886` (also in `SHA256SUMS.txt`).
The EXE is not signed with an Authenticode certificate, so on first launch SmartScreen may show an
"Unknown publisher" warning — verify the SHA-256 and choose "More info → Run anyway".
No installation is required. You can also build the application yourself from source (section 6).

1. Run `XmlDocViewer.exe` (the portable single file, or the file in `dist\XmlDocViewer-win-x64` after building).
2. Open a file with the **Open** button (Ctrl+O; Russian UI: «Открыть»), drag it into the window, or pass its
   path on the command line.
3. The **Document** tab shows the printable form; **Source XML** shows the source text.
4. **Print** (Ctrl+P) opens the system print dialog; **Save to PDF** (Ctrl+S) lets you choose where to save.
5. The **Open XML files in XmlDocViewer** button («Открывать XML в XmlDocViewer») registers the application
   for XML files in the current user's profile (HKCU, no administrator rights required) and opens the Windows
   "Default apps" settings, where XmlDocViewer can be assigned as the handler for `.xml`. Pressing the button
   again unregisters it. Registration does not change the existing `.xml` association without user action.

The status bar shows the file name, detected document type, format version, and page count.
The user interface is currently available in Russian only.

## 5. Supported documents (actually implemented and tested)

| Document | КНД | Format (FNS XSD) | Supported versions (`ВерсФорм`) |
|----------|-----|------------------|--------------------------------|
| Universal Transfer Document / invoice (functions СЧФ, СЧФДОП, ДОП, СвРК, СвЗК) | 1115131 | `ON_NSCHFDOPPR_1_997_01_05_01_04`, `…_05_02_02`, `…_05_03_05` | 5.01, 5.02, 5.03 |
| Simplified UPD / invoice: root element `<Документ>` with `<СвСчФакт …>` (no `<Файл>`) | — | simplified 997_01 structure | 5.01 |
| Adjustment invoice (КСЧФ; functions КСЧФ, КСЧФДИС, ДИС) | 1115127 | `ON_KORSCHFDOPPR_1_996_01_05_02_01` | 5.01, 5.02 |
| Universal Adjustment Document (УКД; functions КСЧФ, КСЧФДИС, ДИС, СвИСРК, СвИСЗК) | 1115133 | `ON_NKORSCHFDOPPR_1_996_03_05_01_06` | 5.01 |
| Consignment note (ТОРГ-12) | 1175010 | `DP_TOVTORGPR_1_992_01_05_02_02` | 5.01, 5.02 |
| Certificate of completed work | 1175012 | `DP_REZRUISP_1_990_01_05_02_02` | 5.01, 5.02 |
| Reconciliation report (sender) | 1110332 | `ON_AKTSVEROTP_1_972_01_05_01_01` | 5.01 |
| Reconciliation report (recipient's response) | 1110333 | `ON_AKTSVERPOL_1_972_02_05_01_01` | 5.01 |
| Payment invoice | 1110379 | `ON_CHETOP_1_998_01_05_01_04` | 5.01 |
| Machine-readable power of attorney (МЧД; power of attorney and sub-delegation) | 1110310 | `ON_DOVEL_1_885_00_05_01_01`, `…_05_02_01`, `…_05_03_01` | 5.01, 5.02, 5.03 |
| 1C CommerceML document (root element `<КоммерческаяИнформация>`, `<Документ>`) | — | `urn:1C.ru:commerceml_2` (`ВерсияСхемы` attribute) | 2.00–2.15 (tested with 2.08) |

The document type is detected from the root element, nested elements (`СвСчФакт`, `СвКСчФ`, `ТаблАкт`,
`СодСч`, `СвДов`/`Довер`/`Передов`, etc.), and attributes (`ВерсФорм`, `КНД`, `Функция`). For CommerceML, the
type is determined by the root `КоммерческаяИнформация` in the `urn:1C.ru:commerceml_2` namespace, the
presence of `<Документ>`, and the version from `ВерсияСхемы`. For an unsupported version or type, a clear
message is shown (for example, «Документ … версии формата 002 не поддерживается. Поддерживаемые версии:
5.01, 5.02, 5.03»), and the source XML remains accessible.

**Not supported (the user is explicitly informed):** buyer's response to a UPD (`ON_NSCHFDOPPOK_1_997_02…`,
root flag `ИдИнфПрод`), customer's response to a work act (`DP_REZRUZAK_1_990_02…`), buyer's response to a
TORG-12 (`DP_TOVTORGPOK…`), the old adjustment response (`ON_KORSCHFDOPPOK_1_996_02…`), МЧД formats b2b 002
(`ON_DOVBB_1_928_00_01_02_01`) and 003 (`ON_EMCHD_1_928_00_01_01_01`), versions newer than those listed
(e.g. UPD 5.04), and any other XML documents (including the work acceptance act under Order No. 691, work
orders, transport waybills, etc.).

Example of the printable form of a 1C (CommerceML) document generated from the synthetic
`samples/commerceml.xml`:

![XmlDocViewer main window with a synthetic 1C CommerceML 2.08 document](docs/screenshots/main-window-commerceml.png)

## 6. Building from source

Requires [.NET SDK 10](https://dotnet.microsoft.com/download) (tested with 10.0.405) and Windows x64.
Commands are run in PowerShell from the repository root; `dotnet` must be available in `PATH`.

```powershell
# build the application
dotnet build src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release

# build and run the tests (the report is written to tests\results.txt)
dotnet build tests\XmlDocViewer.Tests\XmlDocViewer.Tests.csproj -c Release
dotnet run --project tests\XmlDocViewer.Tests\XmlDocViewer.Tests.csproj -c Release --no-build -- tests\results.txt

# publish a self-contained Windows x64 build (a folder with files)
dotnet publish src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release -r win-x64 --self-contained true -o dist\XmlDocViewer-win-x64

# publish a single-file portable build XmlDocViewer.exe (no trimming)
dotnet publish src\XmlDocViewer.App\XmlDocViewer.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:PublishReadyToRun=false -p:DebugType=none -o dist\XmlDocViewer-portable
```

The portable build is a single `XmlDocViewer.exe` file (~60 MB): the .NET 10 runtime, WPF, managed and native
libraries, resources, and PDFsharp font data are packed inside the EXE. On startup, the contents are extracted
to a temporary .NET cache (`%TEMP%\.net\XmlDocViewer`); nothing is created next to the EXE, and the EXE can be
run from any directory, including read-only media. Trimming is not used (`PublishTrimmed=false`), so behavior
and functionality are identical to the regular build.

Additionally:

- Regenerate the synthetic samples: `dotnet run --project tests\XmlDocViewer.Tests -c Release --no-build -- --write-samples samples`.
- Regenerate the icon: `powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1` (by default it writes
  `src\XmlDocViewer.App\app.ico` relative to the repository root).
- Hidden self-test of the built application (load → layout → WPF rendering → print paginator → XPS → PDF):
  `XmlDocViewer.exe --self-test <file.xml> <file.pdf>`; the report is written to `<file.pdf>.report.txt`,
  exit code 0 on success.

## 7. Dependencies and licenses

- The project's own code is distributed under the **MIT** license (see [`LICENSE`](LICENSE)).
- Third-party NuGet packages (the only third-party dependencies, used only in `XmlDocViewer.Core`; all MIT;
  notices and license texts are in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)):
  - **PDFsharp 6.2.4** — MIT license, exact version pinned. Starting with 6.5.0/7.x, PDFsharp is distributed
    under AGPL-3.0 (dual licensing), so those versions are not used.
  - **System.Security.Cryptography.Pkcs 8.0.2** — explicit override of the transitive 8.0.1 dependency of
    PDFsharp 6.2.4: 8.0.1 has known DoS vulnerabilities (GHSA-2fmv-rv2c-59x7 / CVE-2026-70162 and
    GHSA-846f-f764-76mx / CVE-2026-84008) fixed in 8.0.2. The application does not use the cryptographic
    functionality (PDF signing/encryption).
  - **Microsoft.Extensions.Logging.Abstractions 8.0.3** and **Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2** —
    transitive dependencies of PDFsharp 6.2.4, MIT.
  - According to OSV, at the time of checking none of the listed versions had known vulnerabilities.
- The self-contained build includes the .NET 10 runtime (Microsoft .NET Library license); `LICENSE.txt` and
  `ThirdPartyNotices.txt` from the .NET SDK are saved in [`docs/licenses/dotnet/`](docs/licenses/dotnet/).
- The test project does not use any third-party packages.
- Windows system fonts: Times New Roman (times.ttf/timesbd.ttf), Arial (arial.ttf/arialbd.ttf); they are not
  included in the repository.
- No code from the `Masl0v/Viewerxml2html` repository was copied or included; the FNS visualization library
  (`vislib`) is not used (it requires Java and XLSX templates; no reuse license was provided) — FNS XSD
  schemas were used only as a reference for format structure.

## 8. Testing results

Actual verification results for version 1.1.0 (Windows 11 10.0.26300 x64, .NET SDK 10.0.405, runtime 10.0.16,
no administrator rights):

- Release build of `XmlDocViewer.App` — succeeded, 0 warnings, 0 errors;
- 24-test suite (report: [`tests/results.txt`](tests/results.txt)): **24 of 24 passed**;
- `--self-test` on all 18 samples in `samples\*.xml`: 16 supported documents — `RESULT: PASS` (loading, layout,
  WPF rendering, XPS serialization of print paginator pages, PDF export); 2 unsupported samples (`buyer.xml`,
  `mcd002.xml`) — expected load failure with a clear message;
- portable single-file build `XmlDocViewer.exe`, copied to a separate empty directory and run from there —
  `RESULT: PASS` on all 16 supported samples; no accompanying files are created next to the EXE.

| № | Test |
|---|------|
| 01 | Formatting of amounts and quantities (precision preserved, thousands separators). |
| 02 | Amount in words (rubles/kopecks, units, zeros). |
| 03 | Encodings UTF-8 (with and without BOM), UTF-16 LE/BE, Windows-1251; rejection of unsupported encodings. |
| 04 | DTD, XXE (`file:///…`), and Billion Laughs are blocked — rejected with a message; external files are not read. |
| 05 | Malformed XML — clear message with position. |
| 06 | Limits: depth, size, number of elements, empty file. |
| 07 | Detection of type and version for all supported formats/versions (including CommerceML, МЧД sub-delegation, and simplified UPD). |
| 08 | Unsupported versions and formats: clear message and access to the source XML. |
| 09 | UPD 5.03 (СЧФДОП and СЧФ): details, items, VAT 20/10 %, no VAT, excise, traceability, KIZ (item identification codes), government systems, signatories, additional information. |
| 10 | UPD 5.01: details, items, totals, signatories. |
| 11 | Adjustment invoice 5.02/5.01. |
| 12 | УКД 5.01. |
| 13 | Consignment note (ТОРГ-12) 5.02/5.01. |
| 14 | Certificate of completed work 5.02/5.01. |
| 15 | Reconciliation report 5.01. |
| 16 | Payment invoice 5.01 (bank details, items, discounts, totals, amount in words, signatories). |
| 17 | МЧД 5.01/5.02/5.03 (power of attorney and sub-delegation). |
| 18 | 1C CommerceML 2.08 document: details, counterparties, addresses, contacts, head, bank accounts, taxes, items, signatories. |
| 19 | Unknown elements and attributes are not lost — shown under "other elements". |
| 20 | Monetary amounts in the form: formatting, precision preserved. |
| 21 | Large table (120 rows): multi-page layout, repeated headers, page numbers, element borders, PDF (PDFsharp, page count matches, no JavaScript/Launch/Encrypt). |
| 22 | Single-page layout and copyable text. |
| 23 | Source file is opened read-only and is not modified (hash and modification time). |
| 24 | No references to network assemblies in Core. |

### Print verification (without sending to a physical printer)

Printing was verified **without sending any jobs to a printer**: pages passed by the WPF paginator to
`PrintDialog.PrintDocument` / `XpsDocumentWriter` are serialized to an XPS document (the print queue format),
after which each page is checked to contain graphics and text (`<Glyphs`/`<Path`) and to have A4 size
(793.71 × 1122.52 DIP) matching the layout. For UPD 5.03 (3 pages): `visual=DrawingVisual`, `glyphs=192`,
`paths=34`, the size matches, and content is present on all 3 pages.

**Empty-page printing bug.** Previously, the paginator returned the on-screen `PageVisual` element
(`FrameworkElement`), whose content was not rendered outside the window (`OnRender` was not called), so blank
pages were sent to the queue. Now printing uses a `DrawingVisual` with immediately created content
(`PageVisual.CreatePrintVisual`) — the same drawing as on screen, scaled by 96/72 DIP. The fix is confirmed at
the level of serializing pages to XPS (content is present on every page).
**No print job was sent to a physical printer**, so the result on a specific printer/driver is not confirmed.

### Portable build verification

The single-file portable build `XmlDocViewer.exe` (~60 MB) was copied to a separate empty directory with no
accompanying files and run from there: `--self-test` on all 16 supported document samples (UPD 5.01/5.02/5.03,
УКД, КСЧФ, ТОРГ-12, work act, reconciliation report, payment invoice, МЧД, CommerceML, large table, simplified
UPD) returned `RESULT: PASS`, including WPF page rendering, XPS serialization, and PDF export; a normal launch
with an XML path on the command line opens the window and the document. After the runs, the directory next to
the EXE still contains only `XmlDocViewer.exe` (extraction goes to `%TEMP%\.net\XmlDocViewer\<id>`). Unsupported
samples (`buyer.xml`, `mcd002.xml`) produce the expected rejection message in the portable build as well.

## 9. Security

- **Secure XML parsing** (`Xml/XmlLoader.cs`): the file is opened read-only (`FileAccess.Read`, `FileShare.Read`);
  `XmlReaderSettings`: `DtdProcessing.Prohibit`, `XmlResolver = null`, `MaxCharactersFromEntities = 1024`;
  comments and processing instructions are ignored. DOCTYPE, internal and external entities (XXE), and
  "billion laughs" are rejected before parsing with the message «DTD и внешние сущности запрещены»
  ("DTD and external entities are prohibited"). XSLT, JavaScript, scripts, and any external resources are not
  used or loaded.
- **Complexity limits** (`XmlLoadLimits`): file size 32 MB, 24 million document characters, nesting depth 32,
  1.5 million elements, 128 attributes per element, attribute value length 32,768 characters. Exceeding a limit
  produces a clear error message.
- **Encodings**: UTF-8, UTF-16 LE/BE, Windows-1251; unsupported encodings (UTF-32, etc.) are rejected.
- **No network or telemetry**: the code contains no HTTP/sockets/DNS/file downloads, and `Process.Start` is
  not used to launch external programs based on XML data (the only call opens the system "Default apps" page
  when the user clicks the button). The build runs offline.
- **Logging**: the application keeps no logs and does not include document contents in error messages (only
  the exception type / parser error text without document data).
- **Temporary files**: when saving a PDF, data is written to a temporary file in the destination folder
  (`.xmlviewer-<guid>.tmp`) and atomically renamed; the temporary file is deleted in `finally`.
- **Registry**: writes only to `HKEY_CURRENT_USER` (file association, `FileAssociation.cs`); administrator
  rights are not required (`asInvoker` manifest). The application does not disable or modify Windows security
  features.
- **Content spoofing protection**: values are rendered via WPF `TextBlock`/`FormattedText` without interpreting
  markup; PDF export creates new documents without embedding external objects, without JavaScript, Launch
  actions, or encryption. Fonts are loaded only from `%FONTS%` (Times New Roman, Arial).
- **Dependency vulnerabilities checked**: PDFsharp 6.2.4 (MIT) — no vulnerabilities found in OSV; the
  transitive `System.Security.Cryptography.Pkcs` was updated from 8.0.1 to 8.0.2 (fixes GHSA-2fmv-rv2c-59x7
  and GHSA-846f-f764-76mx).
- **Privacy**: the application does not send documents to external services; all samples and screenshots in
  the repository are synthetic.
- **Vulnerability reports**: see [`SECURITY.md`](SECURITY.md) — report privately via GitHub:
  **Security** tab → **Report a vulnerability** (GitHub Private Vulnerability Reporting).

## 10. Known limitations

- **The application does not verify the electronic signature, authenticity, or legal validity of a document**
  and does not display information from the signature file (`.sig`); only the XML content is displayed.
- Printable forms are custom, designed from the official FNS XSD schemas; they are not official FNS
  machine-readable visualization templates and may look different from 1C/FNS forms.
- Printing on a physical printer has not been tested (see section 8); non-standard drivers may require
  reducing the scale. Page margins are designed for typical printer non-printable margins (at least 8.5 mm).
- Not supported: buyer/customer responses (997_02, 992_02, 990_02, 996_02, 996_04), МЧД formats 002 and 003,
  format versions newer than those listed in section 5, and other document types. For these, a message is
  shown and the source XML remains available.
- The Source XML tab shows decoded text (no syntax highlighting); very large files are displayed as plain text.
- PDF output is A4 portrait, without bookmarks or accessibility tags; source fonts are Times New Roman and
  Arial (Windows system fonts).
- Wide tables (УКД/КСЧФ, 24 columns) are printed in a small font; columns with long headers wrap at syllable
  boundaries.
- "Additional item information" (traceability, KIZ, characteristics, etc.) is shown in a separate table after
  the main one.
- The recipient's reconciliation report is shown without parties (the XML does not specify the participants).
- One document can be open at a time; text search, editing, and version comparison are not provided.
- The registered file association applies to the current user; assigning the app as the default handler is
  done by the user in Windows "Default apps".

## 11. License

The project's own code is distributed under the MIT License — see [`LICENSE`](LICENSE).
Information about third-party components, their licenses, and notices is in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).
