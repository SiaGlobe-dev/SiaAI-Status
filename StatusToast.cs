/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Theming;
using SiaAIStatus.Services;

namespace SiaAIStatus;

/// Маленькое окно-плашка: выезжает у самого нижнего края экрана, когда статус изменился.
/// Одна строка: слева только «Работает» / «Не работает», справа «Провайдер - Модель».
/// Цвета, шрифт, скругление и толщина рамки берутся из активной темы программы.
/// Живёт отдельно от главного окна, поэтому видно и тогда, когда окно спрятано в трей.
public sealed class StatusToast : Window
{
    private const double ToastWidth = 620;

    private readonly TextBlock _status = new();
    private readonly TextBlock _channel = new();
    private readonly Border _card = new();
    private bool _working;

    private readonly DispatcherTimer _slide = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _hide = new();

    private PixelRect _area;
    private int _targetX;
    private int _targetY;
    private int _currentY;
    private int _step;
    private const int Steps = 14;
    private const int SlidePixels = 120;

    public StatusToast()
    {
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = ToastWidth;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };

        _status.FontWeight = FontWeight.Black;
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.VerticalAlignment = VerticalAlignment.Center;

        _channel.FontWeight = FontWeight.Bold;
        _channel.TextWrapping = TextWrapping.NoWrap;
        _channel.TextTrimming = TextTrimming.CharacterEllipsis;
        _channel.TextAlignment = TextAlignment.Right;
        _channel.HorizontalAlignment = HorizontalAlignment.Right;
        _channel.VerticalAlignment = VerticalAlignment.Center;
        _channel.MaxWidth = 390;
        _channel.Margin = new Thickness(18, 0, 0, 0);

        var row = new DockPanel { LastChildFill = true, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(_channel, Dock.Right);
        row.Children.Add(_channel);
        row.Children.Add(_status);

        _card.Child = row;
        // Высота идёт по строке шрифта: только небольшие внутренние поля и рамка темы.
        _card.Padding = new Thickness(18, 2, 18, 2);
        _card.BorderThickness = new Thickness(2);
        _card.Background = new SolidColorBrush(Color.Parse("#0F172A"));
        Content = _card;

        ApplyTheme();

        _slide.Tick += (_, _) => SlideStep();
        _hide.Tick += (_, _) =>
        {
            _hide.Stop();
            _slide.Start();
        };
    }

    private static Color Parse(string value, string fallback)
    {
        try { return Color.Parse(string.IsNullOrWhiteSpace(value) ? fallback : value); }
        catch { return Color.Parse(fallback); }
    }

    /// <summary>Оформление плашки следует действующей теме, включая её геометрию и шрифт.</summary>
    private void ApplyTheme()
    {
        var theme = SiaThemeRuntime.Current;
        // Тост — тоже часть интерфейса: его текст следует той же базе FontSize/20.
        double scale = Math.Clamp((SiaUiBootstrap.Current?.State.FontSize ?? 20) / 20.0, 0.7, 1.7);
        _status.FontSize = 24 * scale;
        _channel.FontSize = 18 * scale;
        var semantic = _working ? theme.Green : theme.Alarm;
        var border = Parse(semantic, _working ? "#22C55E" : "#EF4444");
        _status.Foreground = new SolidColorBrush(border);
        _card.BorderBrush = new SolidColorBrush(border);
        _card.Background = new SolidColorBrush(Parse(theme.Panel, "#FFFFFF"));
        _channel.Foreground = new SolidColorBrush(Parse(theme.Text, "#1F2A3A"));
        _card.CornerRadius = new CornerRadius(Math.Max(0, theme.CardRadius));
        _card.BorderThickness = new Thickness(Math.Max(1, theme.CardBorderThickness));
        try
        {
            if (!string.IsNullOrWhiteSpace(theme.UiFont))
            {
                var font = new FontFamily(theme.UiFont);
                _status.FontFamily = font;
                _channel.FontFamily = font;
            }
        }
        catch { }
    }

    /// <summary>Ядро сменило тему/шрифт — обновить оформление и заново прижать к низу экрана.</summary>
    public void RefreshTheme()
    {
        ApplyTheme();
        if (IsVisible) Dispatcher.UIThread.Post(PlaceBottom, DispatcherPriority.Loaded);
    }

    /// <summary>Показать однострочную плашку: состояние слева, провайдер и модель справа.</summary>
    public void ShowStatus(string status, string channel, bool working)
    {
        _status.Text = status;
        _channel.Text = channel;
        _working = working;
        ApplyTheme();

        if (!IsVisible)
        {
            // До первого показа прячем окно ниже нижней кромки экрана, чтобы не мелькало поверх чата.
            PrimeBelowBottom();
            Show();
        }
        // После фактической раскладки знаем настоящую высоту строки и ставим плашку точно к низу.
        Dispatcher.UIThread.Post(PlaceBottom, DispatcherPriority.Loaded);
        Activate();

        _hide.Stop();
        _hide.Interval = TimeSpan.FromSeconds(7);
        _hide.Start();
    }

    private (PixelRect area, double scaling) CurrentScreen()
    {
        var screen = Screens.Primary ?? Screens.ScreenFromWindow(this)
                     ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
        return (screen?.Bounds ?? new PixelRect(0, 0, 1920, 1080), screen?.Scaling ?? 1.0);
    }

    private void PrimeBelowBottom()
    {
        var (area, scaling) = CurrentScreen();
        var widthDip = Bounds.Width > 1 ? Bounds.Width : Width;
        var widthPx = (int)Math.Ceiling(widthDip * scaling);
        Position = new PixelPoint(
            area.X + Math.Max(0, (area.Width - widthPx) / 2),
            area.Y + area.Height);
    }

    private void PlaceBottom()
    {
        var (area, scaling) = CurrentScreen();
        _area = area;
        var widthDip = Bounds.Width > 1 ? Bounds.Width : Width;
        var heightDip = Bounds.Height > 1 ? Bounds.Height : DesiredSize.Height;
        if (double.IsNaN(heightDip) || heightDip <= 1) heightDip = 34;
        var widthPx = (int)Math.Ceiling(widthDip * scaling);
        var heightPx = (int)Math.Ceiling(heightDip * scaling);

        // Полный Bounds экрана, а не WorkingArea: плашка лежит у самой нижней кромки
        // монитора, ниже окна DeepSeek Harness, и не перекрывает его строку ввода.
        _targetX = _area.X + Math.Max(0, (_area.Width - widthPx) / 2);
        _targetY = _area.Y + _area.Height - heightPx;
        _currentY = _targetY + SlidePixels;
        _step = 0;
        Position = new PixelPoint(_targetX, _currentY);
        _slide.Start();
    }

    private void SlideStep()
    {
        _step++;
        var up = _step <= Steps;
        var done = up ? _step >= Steps : _step >= Steps * 2;

        if (up)
        {
            _currentY = _targetY + SlidePixels - SlidePixels * _step / Steps;
        }
        else
        {
            _currentY = _targetY + SlidePixels * (_step - Steps) / Steps;
        }

        Position = new PixelPoint(_targetX, _currentY);

        if (done)
        {
            _slide.Stop();
            if (!up) Hide();
        }
    }
}
