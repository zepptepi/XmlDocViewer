using System.Globalization;
using System.Windows;
using System.Windows.Media;
using XmlDocViewer.Core.Layout;
using XmlDocViewer.Core.Model;

namespace XmlDocViewer.App;

/// <summary>
/// Визуальный элемент одной страницы свёрстанного документа (LayoutPage).
/// Используется и для показа на экране (с масштабированием), и для печати.
/// </summary>
public sealed class PageVisual : FrameworkElement
{
    private const double DipPerPoint = 96.0 / 72.0;

    private static readonly Typeface Serif = new(new FontFamily("Times New Roman"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface SerifBold = new(new FontFamily("Times New Roman"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface Sans = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface SansBold = new(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Dictionary<int, SolidColorBrush> BrushCache = new();

    private readonly LayoutPage _page;
    private readonly double _pixelsPerDip;

    public PageVisual(LayoutPage page)
    {
        _page = page;
        _pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Width = page.Width * DipPerPoint;
        Height = page.Height * DipPerPoint;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
    }

    protected override Size MeasureOverride(Size availableSize) => new(Width, Height);

    protected override Size ArrangeOverride(Size finalSize) => new(Width, Height);

    private static SolidColorBrush BrushFor(double gray)
    {
        int v = (int)Math.Round(Math.Clamp(gray, 0, 1) * 255);
        if (BrushCache.TryGetValue(v, out var b)) return b;
        b = new SolidColorBrush(Color.FromRgb((byte)v, (byte)v, (byte)v));
        b.Freeze();
        BrushCache[v] = b;
        return b;
    }

    protected override void OnRender(DrawingContext dc) => DrawPage(dc, _page, _pixelsPerDip);

    /// <summary>
    /// Рисует страницу в переданном DrawingContext (в координатах страницы — пунктах — с масштабированием в DIP).
    /// Общий метод для экранного элемента и для печати.
    /// </summary>
    internal static void DrawPage(DrawingContext dc, LayoutPage page, double pixelsPerDip)
    {
        // Рисуем в координатах страницы (пункты), затем масштабируем в DIP (96/72).
        dc.PushTransform(new ScaleTransform(DipPerPoint, DipPerPoint));
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, page.Width, page.Height));

        foreach (var it in page.Items)
        {
            switch (it.Kind)
            {
                case DrawKind.Rect:
                    if (it.Text == "stroke")
                    {
                        var pen = new Pen(BrushFor(0.35), it.LineWidth <= 0 ? 0.5 : it.LineWidth);
                        pen.Freeze();
                        dc.DrawRectangle(null, pen, new Rect(it.X, it.Y, it.W, it.H));
                    }
                    else
                    {
                        dc.DrawRectangle(BrushFor(it.Gray), null, new Rect(it.X, it.Y, it.W, it.H));
                    }
                    break;
                case DrawKind.Line:
                    {
                        var pen = new Pen(BrushFor(it.Gray), it.LineWidth <= 0 ? 0.5 : it.LineWidth);
                        pen.Freeze();
                        dc.DrawLine(pen, new Point(it.X, it.Y), new Point(it.W, it.H));
                        break;
                    }
                case DrawKind.Text:
                    if (string.IsNullOrEmpty(it.Text)) break;
                    DrawText(dc, it, pixelsPerDip);
                    break;
            }
        }

        dc.Pop();
    }

    /// <summary>
    /// Готовый визуальный элемент страницы для сериализации в XPS (очередь печати).
    /// В отличие от FrameworkElement, содержимое DrawingVisual создаётся сразу в RenderOpen и не зависит от
    /// прохода отрисовки (OnRender у элемента вне окна при печати не вызывался, и в очередь уходили пустые листы).
    /// </summary>
    internal static DrawingVisual CreatePrintVisual(LayoutPage page)
    {
        var visual = new DrawingVisual();
        double pixelsPerDip = VisualTreeHelper.GetDpi(visual).PixelsPerDip;
        using (DrawingContext dc = visual.RenderOpen())
        {
            DrawPage(dc, page, pixelsPerDip);
        }
        return visual;
    }

    private static void DrawText(DrawingContext dc, DrawItem it, double pixelsPerDip)
    {
        Typeface tf = it.Sans ? (it.Bold ? SansBold : Sans) : (it.Bold ? SerifBold : Serif);
        var ft = new FormattedText(
            it.Text,
            CultureInfo.GetCultureInfo("ru-RU"),
            FlowDirection.LeftToRight,
            tf,
            it.FontSize,
            BrushFor(it.Gray),
            pixelsPerDip)
        {
            Trimming = TextTrimming.None,
            TextAlignment = TextAlignment.Left,
            MaxLineCount = 1,
        };
        // Y в модели — базовая линия текста.
        dc.DrawText(ft, new Point(it.X, it.Y - ft.Baseline));
    }
}
