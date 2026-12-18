using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using Microsoft.Win32;
using XmlDocViewer.Core.Documents;
using XmlDocViewer.Core.Layout;

namespace XmlDocViewer.App;

public partial class MainWindow : Window
{
    private const double DipPerPoint = 96.0 / 72.0;
    private const double MinZoom = 0.4;
    private const double MaxZoom = 3.0;
    private const double ZoomStep = 1.15;

    private OpenedDocument? _doc;
    private LayoutDocument? _layout;
    private LayoutEngine? _engine;
    private double _zoom = 1.0;
    private bool _fitWidth;
    private bool _updatingTabs;
    private readonly List<PageVisual> _pageVisuals = new();
    private string? _lastDirectory;

    public MainWindow()
    {
        InitializeComponent();
        UpdateCommandState();
        SetMessage("Документ не открыт",
            "Откройте XML-файл электронного документа: нажмите «Открыть», перетащите файл в окно или откройте его через контекстное меню Windows. Исходные файлы не изменяются.",
            null, showOpen: true, showXml: false);
        Loaded += (_, _) => DocScroll.Focus();
    }

    // ------------------------------------------------------------------ Открытие файлов

    public void OpenFromShell(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { full = path; }
        OpenFile(full);
    }

    private void OpenFile(string path)
    {
        // Чтение файла только на чтение; результат загружается в память, файл не блокируется.
        OpenedDocument doc;
        try
        {
            doc = DocumentLoader.LoadFile(path);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            doc = new OpenedDocument
            {
                Success = false,
                FilePath = path,
                DisplayType = "Файл не открыт",
                Message = "Не удалось открыть файл. " + ex.Message,
            };
        }

        _doc = doc;
        _layout = null;
        _engine = null;
        _lastDirectory = SafeDirectory(path);
        ClearPages();
        XmlText.Text = doc.SourceText ?? "";

        if (doc.Success && doc.Form != null)
        {
            try
            {
                _engine = new LayoutEngine();
                _layout = _engine.Layout(doc.Form);
                RenderPages();
                MessagePanel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _layout = null;
                ClearPages();
                SetMessage("Не удалось сформировать печатную форму",
                    "При вёрстке документа возникла ошибка: " + ex.Message + " Исходный XML доступен на вкладке «Исходный XML».",
                    Path.GetFileName(path), showOpen: true, showXml: doc.HasSourceXml);
            }
        }
        else
        {
            SetMessage(TitleForFailure(doc), doc.Message ?? "Не удалось открыть документ.", Path.GetFileName(path),
                showOpen: true, showXml: doc.HasSourceXml);
            // Если XML прочитан — сразу показываем исходный XML, чтобы пользователь мог его просмотреть.
            if (doc.HasSourceXml) SelectTab(1);
        }

        if (doc.Success) SelectTab(0);
        UpdateStatus();
        UpdateCommandState();
        if (_fitWidth && _layout != null) ApplyZoom(ComputeFitWidthZoom(), fitWidth: true);
        else ApplyZoom(_zoom, fitWidth: _fitWidth);
    }

    private static string TitleForFailure(OpenedDocument doc)
    {
        var kind = doc.Detection?.Kind;
        return kind switch
        {
            Core.Formats.FormatMatchKind.UnsupportedVersion => "Версия формата документа не поддерживается",
            Core.Formats.FormatMatchKind.UnsupportedKind => "Формат документа не поддерживается",
            Core.Formats.FormatMatchKind.InvalidStructure => "Структура документа не соответствует заявленному формату",
            Core.Formats.FormatMatchKind.UnknownXml => "Неизвестный тип XML-документа",
            Core.Formats.FormatMatchKind.NotXml => "Файл не является XML-документом",
            _ => "Файл не открыт",
        };
    }

    private static string? SafeDirectory(string path)
    {
        try { return Path.GetDirectoryName(path); }
        catch { return null; }
    }

    private void BtnOpen_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Открыть XML-документ",
            Filter = "XML-документы (*.xml)|*.xml|Все файлы (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = _lastDirectory ?? "",
        };
        if (dlg.ShowDialog(this) == true)
        {
            OpenFile(dlg.FileName);
        }
    }

    private void BtnMsgXml_Click(object sender, RoutedEventArgs e)
    {
        if (_doc?.HasSourceXml == true) SelectTab(1);
    }

    private void SelectTab(int index)
    {
        _updatingTabs = true;
        try { Tabs.SelectedIndex = index; }
        finally { _updatingTabs = false; }
        DocumentTab.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        XmlTab.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (index == 1 && _doc?.SourceText != null)
        {
            // Исходный XML показываем как есть (декодированный текст), без выполнения и интерпретации.
            XmlText.Text = _doc.SourceText;
            XmlText.CaretIndex = 0;
            XmlText.ScrollToHome();
        }
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingTabs) return;
        if (!ReferenceEquals(e.OriginalSource, Tabs)) return;
        SelectTab(Tabs.SelectedIndex);
    }

    // ------------------------------------------------------------------ Сообщения / статус

    private void SetMessage(string title, string text, string? file, bool showOpen, bool showXml)
    {
        MsgTitle.Text = title;
        MsgText.Text = text;
        MsgFile.Text = string.IsNullOrEmpty(file) ? "" : "Файл: " + file;
        MsgFile.Visibility = string.IsNullOrEmpty(file) ? Visibility.Collapsed : Visibility.Visible;
        BtnMsgOpen.Visibility = showOpen ? Visibility.Visible : Visibility.Collapsed;
        BtnMsgXml.Visibility = showXml ? Visibility.Visible : Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
    }

    private void UpdateStatus()
    {
        var doc = _doc;
        if (doc == null)
        {
            StatusFile.Text = "";
            StatusType.Text = "";
            StatusVersion.Text = "";
            StatusPages.Text = "";
            return;
        }
        StatusFile.Text = doc.FileName;
        StatusType.Text = doc.DisplayType;
        StatusVersion.Text = string.IsNullOrEmpty(doc.DisplayVersion) ? "" : "Формат " + doc.DisplayVersion;
        StatusPages.Text = _layout != null ? $"Страниц: {_layout.PageCount}" : "";
    }

    private void UpdateCommandState()
    {
        bool hasLayout = _layout != null;
        BtnPrint.IsEnabled = hasLayout;
        BtnPdf.IsEnabled = hasLayout;
        BtnCopy.IsEnabled = hasLayout;
        BtnZoomIn.IsEnabled = hasLayout;
        BtnZoomOut.IsEnabled = hasLayout;
        BtnFitWidth.IsEnabled = hasLayout;
        TxtZoom.Text = Math.Round(_zoom * 100) + "%";
    }

    // ------------------------------------------------------------------ Отрисовка страниц и масштаб

    private void ClearPages()
    {
        PagesPanel.Children.Clear();
        _pageVisuals.Clear();
    }

    private void RenderPages()
    {
        ClearPages();
        if (_layout == null) return;
        foreach (var page in _layout.Pages)
        {
            var host = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xB8, 0xC0, 0xCC)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 18),
                HorizontalAlignment = HorizontalAlignment.Center,
                SnapsToDevicePixels = true,
            };
            var visual = new PageVisual(page);
            host.Child = visual;
            // Тень страницы.
            host.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.18, Color = Colors.Black };
            PagesPanel.Children.Add(host);
            _pageVisuals.Add(visual);
            host.Tag = visual;
        }
        ApplyZoom(_zoom, _fitWidth);
    }

    private double ComputeFitWidthZoom()
    {
        double viewport = DocScroll.ViewportWidth > 0 ? DocScroll.ViewportWidth : ActualWidth - 40;
        double pageDip = LayoutDocument.PageWidth * DipPerPoint + 2; // рамка 1px с каждой стороны
        double available = viewport - 60; // поля StackPanel (24+24) и запас под полосу прокрутки
        if (available <= 50) available = 50;
        double z = available / pageDip;
        return Math.Clamp(z, MinZoom, MaxZoom);
    }

    private void ApplyZoom(double zoom, bool fitWidth)
    {
        _zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        _fitWidth = fitWidth;
        TxtZoom.Text = Math.Round(_zoom * 100) + "%";
        foreach (var child in PagesPanel.Children)
        {
            if (child is Border host && host.Tag is PageVisual visual && host.Child == visual)
            {
                // Масштабируем через LayoutTransform, чтобы страницы участвовали в прокрутке.
                visual.LayoutTransform = new ScaleTransform(_zoom, _zoom);
            }
        }
        if (BtnFitWidth != null)
        {
            // Визуально отмечаем активный режим «По ширине».
            BtnFitWidth.FontWeight = _fitWidth ? FontWeights.SemiBold : FontWeights.Normal;
            BtnFitWidth.Foreground = _fitWidth ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("TextPrimaryBrush");
        }
    }

    private void DocScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fitWidth && _layout != null)
        {
            ApplyZoom(ComputeFitWidthZoom(), fitWidth: true);
        }
    }

    private void BtnZoomIn_Click(object sender, RoutedEventArgs e) => ApplyZoom(_zoom * ZoomStep, fitWidth: false);

    private void BtnZoomOut_Click(object sender, RoutedEventArgs e) => ApplyZoom(_zoom / ZoomStep, fitWidth: false);

    private void BtnFitWidth_Click(object sender, RoutedEventArgs e) => ApplyZoom(ComputeFitWidthZoom(), fitWidth: true);

    private void ZoomTo(double zoom) => ApplyZoom(zoom, fitWidth: false);

    // ------------------------------------------------------------------ Копирование текста

    private void BtnCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_layout == null) return;
        CopyToClipboard(_layout.PlainText);
    }

    private void CopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
            StatusPages.Text = "Текст документа скопирован в буфер обмена";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            StatusPages.Text = "Не удалось скопировать текст в буфер обмена";
        }
    }

    // ------------------------------------------------------------------ PDF

    private void BtnPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_layout == null || _doc == null) return;
        string baseName = Path.GetFileNameWithoutExtension(_doc.FilePath);
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "document";
        var dlg = new SaveFileDialog
        {
            Title = "Сохранить документ в PDF",
            Filter = "PDF-документ (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = baseName + ".pdf",
            InitialDirectory = _lastDirectory ?? "",
        };
        if (dlg.ShowDialog(this) != true) return;

        string target = dlg.FileName;
        string? temp = null;
        try
        {
            // Атомарная запись: сначала во временный файл рядом с целевым, затем переименование.
            string dir = Path.GetDirectoryName(target) ?? _lastDirectory ?? Path.GetTempPath();
            temp = Path.Combine(dir, ".xmlviewer-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.SequentialScan))
            {
                LayoutEngine.WritePdf(_layout, fs);
                fs.Flush(true);
            }
            File.Move(temp, target, overwrite: true);
            temp = null;
            StatusPages.Text = $"PDF сохранён: {Path.GetFileName(target)} ({_layout.PageCount} стр.)";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show(this, "Не удалось сохранить PDF-файл.\n" + ex.Message, "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (temp != null)
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    // ------------------------------------------------------------------ Печать

    private void BtnPrint_Click(object sender, RoutedEventArgs e)
    {
        if (_layout == null || _doc == null) return;
        var dlg = new PrintDialog { UserPageRangeEnabled = true };
        try
        {
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch (Exception ex) when (ex is PrintQueueException or PrintSystemException or NotSupportedException) { }

        if (dlg.ShowDialog() != true) return;
        try
        {
            int total = _layout.PageCount;
            int from = 1, to = total;
            if (dlg.UserPageRangeEnabled && dlg.PageRangeSelection == PageRangeSelection.UserPages)
            {
                from = Math.Max(1, dlg.PageRange.PageFrom);
                to = Math.Min(total, dlg.PageRange.PageTo);
            }
            if (from > to)
            {
                MessageBox.Show(this, "Выбран пустой диапазон страниц.", "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var paginator = new DocumentPaginatorAdapter(_layout, _doc.FileName, from, to);
            dlg.PrintDocument(paginator, Path.GetFileNameWithoutExtension(_doc.FileName));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            MessageBox.Show(this, "Не удалось отправить документ на печать.\n" + ex.Message, "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Печать через XpsDocumentWriter: каждая страница — DrawingVisual с теми же примитивами, что и в PDF.
    /// Содержимое DrawingVisual создаётся сразу (RenderOpen), поэтому корректно сериализуется в XPS-очередь
    /// печати; OnRender экранного элемента вне окна при печати не вызывался, и страницы уходили пустыми.
    /// </summary>
    internal sealed class DocumentPaginatorAdapter : DocumentPaginator
    {
        private readonly LayoutDocument _layout;
        private readonly string _title;
        private readonly int _from;
        private readonly int _to;
        private readonly DrawingVisual?[] _cache;

        public DocumentPaginatorAdapter(LayoutDocument layout, string title, int from, int to)
        {
            _layout = layout;
            _title = title;
            _from = from;
            _to = to;
            _cache = new DrawingVisual?[to - from + 1];
        }

        public override bool IsPageCountValid => true;
        public override int PageCount => _to - _from + 1;
        public override Size PageSize { get; set; } = new Size(LayoutDocument.PageWidth * DipPerPoint, LayoutDocument.PageHeight * DipPerPoint);
        public override IDocumentPaginatorSource? Source => null;

        public override DocumentPage GetPage(int pageNumber)
        {
            int idx = _from - 1 + pageNumber;
            if (idx < 0 || idx >= _layout.Pages.Count) return DocumentPage.Missing;
            var visual = _cache[pageNumber] ??= PageVisual.CreatePrintVisual(_layout.Pages[idx]);
            // Печатаем на A4 (в DIP). Поля страницы (не менее 8,5 мм) перекрывают типичные непечатаемые поля принтера.
            var bounds = new Rect(0, 0, PageSize.Width, PageSize.Height);
            return new DocumentPage(visual, PageSize, bounds, bounds);
        }
    }

    // ------------------------------------------------------------------ Ассоциация файлов (HKCU)

    private void BtnAssoc_Click(object sender, RoutedEventArgs e)
    {
        if (FileAssociation.IsRegistered())
        {
            var res = MessageBox.Show(this,
                "XmlDocViewer уже зарегистрирован для открытия XML-файлов в профиле текущего пользователя.\n\nУдалить регистрацию?",
                "XmlDocViewer", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                if (FileAssociation.Unregister(out string err))
                    MessageBox.Show(this, "Регистрация удалена.", "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Information);
                else
                    MessageBox.Show(this, err, "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return;
        }

        if (!FileAssociation.Register(out string error))
        {
            MessageBox.Show(this, error, "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        MessageBox.Show(this,
            "XmlDocViewer зарегистрирован для открытия XML-файлов в профиле текущего пользователя.\n\n" +
            "Чтобы назначить его приложением по умолчанию, нажмите «ОК» — откроется раздел «Приложения по умолчанию» параметров Windows, " +
            "где XmlDocViewer можно выбрать для расширения .xml (кнопка «Выбрать приложение по умолчанию» → «Выбрать приложение на компьютере»).",
            "XmlDocViewer", MessageBoxButton.OK, MessageBoxImage.Information);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    // ------------------------------------------------------------------ Перетаскивание и клавиатура

    private static string? FirstXmlFile(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop)) return null;
        if (data.GetData(DataFormats.FileDrop) is not string[] files) return null;
        foreach (var f in files)
        {
            if (!string.IsNullOrEmpty(f) && f.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) return f;
        }
        return files.Length > 0 ? files[0] : null;
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        bool ok = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
        DropOverlay.Visibility = ok ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        string? file = FirstXmlFile(e.Data);
        if (file != null) OpenFile(file);
        e.Handled = true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        bool ctrl = (mods & ModifierKeys.Control) != 0;
        if (ctrl && e.Key == Key.O)
        {
            BtnOpen_Click(sender, e);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.P)
        {
            if (_layout != null) BtnPrint_Click(sender, e);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.S)
        {
            if (_layout != null) BtnPdf_Click(sender, e);
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add))
        {
            ZoomTo(_zoom * ZoomStep);
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract))
        {
            ZoomTo(_zoom / ZoomStep);
            e.Handled = true;
        }
        else if (ctrl && (e.Key == Key.D0 || e.Key == Key.NumPad0))
        {
            if (_layout != null) ApplyZoom(ComputeFitWidthZoom(), fitWidth: true);
            e.Handled = true;
        }
        else if (ctrl && e.Key == Key.C && Tabs.SelectedIndex == 0 && _layout != null && !(Keyboard.FocusedElement is TextBox))
        {
            // Копирование всего текста документа, если фокус не в поле ввода.
            if (Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase)
            {
                CopyToClipboard(_layout.PlainText);
                e.Handled = true;
            }
        }
    }
}
