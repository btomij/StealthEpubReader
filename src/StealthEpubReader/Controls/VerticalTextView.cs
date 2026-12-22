using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using FlowDirection = System.Windows.FlowDirection;
using FontFamily = System.Windows.Media.FontFamily;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace StealthEpubReader.Controls;

/// <summary>
/// 純 WPF 中文直書（由上往下、由右往左）排版與虛擬化繪製控制項。
/// 完整相容 AllowsTransparency 透明視窗、滑鼠穿透與低記憶體佔用。
/// </summary>
public class VerticalTextView : FrameworkElement
{
    private sealed class VerticalGlyphItem
    {
        public string Text { get; init; } = string.Empty;
        public double Y { get; init; }
        public bool IsRotatedAscii { get; init; }
        public bool IsUpperRightPunctuation { get; init; }
    }

    private sealed class VerticalColumn
    {
        public List<VerticalGlyphItem> Items { get; } = new();
    }

    private static readonly Dictionary<char, char> VerticalPunctuationMap = new()
    {
        ['「'] = '﹁',
        ['」'] = '﹂',
        ['『'] = '﹃',
        ['』'] = '﹄',
        ['（'] = '︵',
        ['）'] = '︶',
        ['('] = '︵',
        [')'] = '︶',
        ['《'] = '︽',
        ['》'] = '︾',
        ['〈'] = '︿',
        ['〉'] = '﹀',
        ['【'] = '︻',
        ['】'] = '︼',
        ['〔'] = '︹',
        ['〕'] = '︺',
        ['｛'] = '︷',
        ['｝'] = '︸',
        ['［'] = '﹇',
        ['］'] = '﹈',
        ['—'] = '︱',
        ['─'] = '│',
        ['…'] = '⋮',
        ['～'] = '︴',
        ['~'] = '︴',
        ['：'] = '︰',
        ['；'] = '︔'
    };

    private static readonly HashSet<char> UpperRightPunctuations = new()
    {
        '，', '、', '。', '．'
    };

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty FontFamilyProperty =
        DependencyProperty.Register(nameof(FontFamily), typeof(FontFamily), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(new FontFamily("Microsoft JhengHei UI"), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty FontSizeProperty =
        DependencyProperty.Register(nameof(FontSize), typeof(double), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(15.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty LineHeightMultiplierProperty =
        DependencyProperty.Register(nameof(LineHeightMultiplier), typeof(double), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(1.65, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(nameof(Foreground), typeof(Brush), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(nameof(Padding), typeof(Thickness), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(new Thickness(14, 10, 14, 14), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty ViewportHeightProperty =
        DependencyProperty.Register(nameof(ViewportHeight), typeof(double), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(200.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutPropertyChanged));

    public static readonly DependencyProperty MinViewportWidthProperty =
        DependencyProperty.Register(nameof(MinViewportWidth), typeof(double), typeof(VerticalTextView),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly List<VerticalColumn> _columns = new();
    private bool _layoutDirty = true;
    private double _lastLayoutHeight = -1;
    private double _columnPitch = 25.0;
    private double _visibleLeft = 0.0;
    private double _visibleWidth = 0.0;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public double LineHeightMultiplier
    {
        get => (double)GetValue(LineHeightMultiplierProperty);
        set => SetValue(LineHeightMultiplierProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public Thickness Padding
    {
        get => (Thickness)GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    public double ViewportHeight
    {
        get => (double)GetValue(ViewportHeightProperty);
        set => SetValue(ViewportHeightProperty, value);
    }

    public double MinViewportWidth
    {
        get => (double)GetValue(MinViewportWidthProperty);
        set => SetValue(MinViewportWidthProperty, value);
    }

    /// <summary>
    /// 更新可見水平視窗範圍，僅重繪可視區域內直行以維持高捲動效能
    /// </summary>
    public void UpdateVisibleHorizontalRange(double horizontalOffset, double viewportWidth)
    {
        if (Math.Abs(_visibleLeft - horizontalOffset) > 0.5 || Math.Abs(_visibleWidth - viewportWidth) > 0.5)
        {
            _visibleLeft = horizontalOffset;
            _visibleWidth = viewportWidth;
            InvalidateVisual();
        }
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is VerticalTextView view)
        {
            view._layoutDirty = true;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double targetHeight = !double.IsInfinity(availableSize.Height) && availableSize.Height > 20
            ? availableSize.Height
            : Math.Max(40.0, ViewportHeight);

        EnsureLayout(targetHeight);

        double contentWidth = Padding.Left + Padding.Right + _columns.Count * _columnPitch;
        double minW = Math.Max(MinViewportWidth, !double.IsInfinity(availableSize.Width) ? availableSize.Width : 0.0);
        double desiredWidth = Math.Max(minW, contentWidth);

        return new Size(desiredWidth, targetHeight);
    }

    private void EnsureLayout(double targetHeight)
    {
        if (!_layoutDirty && Math.Abs(_lastLayoutHeight - targetHeight) < 0.5)
        {
            return;
        }

        _columns.Clear();
        _lastLayoutHeight = targetHeight;
        _layoutDirty = false;

        double fontSize = Math.Clamp(FontSize, 10.0, 48.0);
        double multiplier = Math.Clamp(LineHeightMultiplier, 1.1, 2.8);
        _columnPitch = Math.Max(fontSize * 1.15, Math.Round(fontSize * multiplier));

        string content = Text ?? string.Empty;
        if (string.IsNullOrEmpty(content))
        {
            return;
        }

        double topPad = Padding.Top;
        double bottomPad = Padding.Bottom;
        double usableHeight = Math.Max(fontSize * 1.6, targetHeight - topPad - bottomPad);
        double charStep = fontSize * 1.08;
        double maxY = topPad + usableHeight;

        var typeface = new Typeface(FontFamily ?? new FontFamily("Microsoft JhengHei UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        string[] rawLines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        bool previousWasBlank = false;

        for (int lineIdx = 0; lineIdx < rawLines.Length; lineIdx++)
        {
            string line = rawLines[lineIdx];
            if (string.IsNullOrWhiteSpace(line))
            {
                // 避免連續多空行產生過寬空白，最多保留一欄作為段落間隔
                if (!previousWasBlank && _columns.Count > 0)
                {
                    _columns.Add(new VerticalColumn());
                }
                previousWasBlank = true;
                continue;
            }

            previousWasBlank = false;
            var currentCol = new VerticalColumn();
            _columns.Add(currentCol);
            double curY = topPad;

            int i = 0;
            while (i < line.Length)
            {
                char ch = line[i];

                // 處理連續半形 ASCII 字母、數字與常見符號（排除已映射直排括號）
                if (IsRotatableAscii(ch))
                {
                    int start = i;
                    while (i < line.Length && IsRotatableAscii(line[i]))
                    {
                        i++;
                    }
                    string run = line.Substring(start, i - start);
                    PlaceAsciiRun(run, ref currentCol, ref curY, topPad, maxY, fontSize, typeface, pixelsPerDip);
                    continue;
                }

                // 處理 Surrogate Pair（延伸漢字 / 符號）
                string glyph;
                bool isUpperRight = false;
                if (char.IsHighSurrogate(ch) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]))
                {
                    glyph = line.Substring(i, 2);
                    i += 2;
                }
                else
                {
                    char mapped = VerticalPunctuationMap.TryGetValue(ch, out char vCh) ? vCh : ch;
                    isUpperRight = UpperRightPunctuations.Contains(mapped);
                    glyph = mapped.ToString();
                    i++;
                }

                if (curY + charStep > maxY && currentCol.Items.Count > 0)
                {
                    currentCol = new VerticalColumn();
                    _columns.Add(currentCol);
                    curY = topPad;
                }

                currentCol.Items.Add(new VerticalGlyphItem
                {
                    Text = glyph,
                    Y = curY,
                    IsRotatedAscii = false,
                    IsUpperRightPunctuation = isUpperRight
                });
                curY += charStep;
            }
        }
    }

    private void PlaceAsciiRun(
        string run,
        ref VerticalColumn currentCol,
        ref double curY,
        double topPad,
        double maxY,
        double fontSize,
        Typeface typeface,
        double pixelsPerDip)
    {
        if (string.IsNullOrEmpty(run)) return;

        // 若全為空白，僅適度推進垂直間距
        if (string.IsNullOrWhiteSpace(run))
        {
            double spaceAdvance = Math.Min(fontSize * 0.6 * run.Length, fontSize * 1.2);
            if (curY + spaceAdvance > maxY && currentCol.Items.Count > 0)
            {
                currentCol = new VerticalColumn();
                _columns.Add(currentCol);
                curY = topPad;
            }
            else
            {
                curY += spaceAdvance;
            }
            return;
        }

        double usableHeight = Math.Max(fontSize * 1.6, maxY - topPad);
        int offset = 0;

        while (offset < run.Length)
        {
            // 計算剩餘高度可容納的片段長度
            double remaining = maxY - curY;
            if (remaining < fontSize * 0.9 && currentCol.Items.Count > 0)
            {
                currentCol = new VerticalColumn();
                _columns.Add(currentCol);
                curY = topPad;
                remaining = maxY - curY;
            }

            // 嘗試放入整個剩餘片段；若太長則切分
            string slice = run.Substring(offset);
            double sliceWidth = MeasureAsciiWidth(slice, typeface, fontSize, pixelsPerDip);

            if (sliceWidth <= remaining)
            {
                currentCol.Items.Add(new VerticalGlyphItem
                {
                    Text = slice,
                    Y = curY,
                    IsRotatedAscii = true
                });
                curY += sliceWidth + fontSize * 0.12;
                break;
            }

            // 若目前欄已有內容且整段放得進新欄，優先換欄保持單詞完整
            if (currentCol.Items.Count > 0 && sliceWidth <= usableHeight)
            {
                currentCol = new VerticalColumn();
                _columns.Add(currentCol);
                curY = topPad;
                currentCol.Items.Add(new VerticalGlyphItem
                {
                    Text = slice,
                    Y = curY,
                    IsRotatedAscii = true
                });
                curY += sliceWidth + fontSize * 0.12;
                break;
            }

            // 單段長度超過整欄高度，以二分搜尋切出可容納的最大字數
            int low = 1;
            int high = slice.Length;
            int fit = 1;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                double w = MeasureAsciiWidth(slice.Substring(0, mid), typeface, fontSize, pixelsPerDip);
                if (w <= remaining)
                {
                    fit = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            string part = slice.Substring(0, fit);
            double partWidth = MeasureAsciiWidth(part, typeface, fontSize, pixelsPerDip);
            currentCol.Items.Add(new VerticalGlyphItem
            {
                Text = part,
                Y = curY,
                IsRotatedAscii = true
            });
            offset += fit;

            if (offset < run.Length)
            {
                currentCol = new VerticalColumn();
                _columns.Add(currentCol);
                curY = topPad;
            }
            else
            {
                curY += partWidth + fontSize * 0.12;
            }
        }
    }

    private static double MeasureAsciiWidth(string text, Typeface typeface, double fontSize, double pixelsPerDip)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            fontSize * 0.92,
            Brushes.Black,
            pixelsPerDip);
        return Math.Max(fontSize * 0.4, ft.WidthIncludingTrailingWhitespace);
    }

    private static bool IsRotatableAscii(char ch)
    {
        if (ch < 0x20 || ch > 0x7E) return false;
        if (VerticalPunctuationMap.ContainsKey(ch)) return false;
        return true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double totalWidth = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
        double totalHeight = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

        // 繪製透明底以確保全區域可接收滑鼠點擊翻頁、拖曳與滾輪事件
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, totalWidth, totalHeight));

        if (_columns.Count == 0) return;

        var brush = Foreground ?? Brushes.LightGray;
        double fontSize = Math.Clamp(FontSize, 10.0, 48.0);
        var typeface = new Typeface(FontFamily ?? new FontFamily("Microsoft JhengHei UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // 計算水平可視區間（加上左右緩衝避免捲動邊緣閃爍）
        bool useCulling = _visibleWidth > 1.0;
        double viewMinX = _visibleLeft - _columnPitch * 2;
        double viewMaxX = _visibleLeft + _visibleWidth + _columnPitch * 2;

        double rightEdge = totalWidth - Padding.Right;

        for (int colIdx = 0; colIdx < _columns.Count; colIdx++)
        {
            double colLeft = rightEdge - (colIdx + 1) * _columnPitch;
            if (useCulling && (colLeft + _columnPitch < viewMinX || colLeft > viewMaxX))
            {
                continue;
            }

            var col = _columns[colIdx];
            if (col.Items.Count == 0) continue;

            double colCenterX = colLeft + _columnPitch * 0.5;

            foreach (var item in col.Items)
            {
                if (item.IsRotatedAscii)
                {
                    var ft = new FormattedText(
                        item.Text,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        fontSize * 0.92,
                        brush,
                        pixelsPerDip);

                    // 以欄中心與 item.Y 為軸心順時針旋轉 90°
                    double pivotX = colCenterX + ft.Height * 0.42;
                    double pivotY = item.Y;

                    dc.PushTransform(new RotateTransform(90.0, pivotX, pivotY));
                    dc.DrawText(ft, new Point(pivotX, pivotY));
                    dc.Pop();
                }
                else
                {
                    var ft = new FormattedText(
                        item.Text,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        fontSize,
                        brush,
                        pixelsPerDip);

                    double drawX = colCenterX - ft.Width * 0.5;
                    double drawY = item.Y;

                    if (item.IsUpperRightPunctuation)
                    {
                        drawX += fontSize * 0.28;
                        drawY -= fontSize * 0.26;
                    }

                    dc.DrawText(ft, new Point(drawX, drawY));
                }
            }
        }
    }
}
