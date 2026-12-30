/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SiaAIStatus.Services;
using SiaAIStatus.ViewModels;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Composition;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;

namespace SiaAIStatus;

public partial class App : Application
{
    private TrayIcon? _tray;
    private MainWindow? _window;
    private SiaUiRuntime? _runtime;
    private NativeMenuItem? _trayOpen;
    private NativeMenuItem? _traySettings;
    private NativeMenuItem? _trayExit;
    private readonly DateTime _startedAt = DateTime.UtcNow;

    public static IAppLogger? Logger { get; private set; }
    public static bool IsExiting { get; private set; }

    /// <summary>Обновить значок окна и трея (цвет статуса). Вызывает окно при смене статуса.</summary>
    public static Action<WindowIcon?>? ApplyStatusIcon;

    /// <summary>Обновить подсказку в трее единственными словами состояния: «Работает» / «Не работает».</summary>
    public static Action<string>? ApplyStatusText;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Logger = new StatusLogger();
        string baseDir = AppContext.BaseDirectory;
        var cfg = AppConfig.Load();

        Localization.Load(Path.Combine(baseDir, "lang"), cfg.Language, Logger);

        Assembly assembly = Assembly.GetExecutingAssembly();
        string resourceName = assembly.GetManifestResourceNames()
            .Single(n => n.EndsWith("ui.manifest.json", StringComparison.Ordinal));
        string manifestJson;
        using (Stream stream = assembly.GetManifestResourceStream(resourceName)
                                ?? throw new InvalidOperationException("ui.manifest.json не встроен в SiaAI-Status"))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            manifestJson = reader.ReadToEnd();
        var host = new StatusProgramHost();
        SiaUiRuntime runtime = SiaUiBootstrap.Use(SiaManifestLoader.Load(manifestJson), host,
            Path.Combine(baseDir, "ui.json"), Path.Combine(baseDir, "config.json"));
        _runtime = runtime;
        SeedRuntimeFromConfig(runtime, cfg);
        runtime.ApplyToApplication();
        runtime.Changed += OnRuntimeChanged;

        // Настройки связи читаем один раз и отдаём службе до показа окна.
        OpenCodeActivityMonitor.Current.Start();
        StatusService.Current.Start(cfg);

        var mainViewModel = new MainViewModel(runtime, Logger);
        _window = new MainWindow(runtime, mainViewModel);
        host.UpdateCheckHandler = _window.CheckUpdatesFromHeader;
        var initialIcon = StatusIcon.Create("#64748B");
        _window.Icon = initialIcon;
        var icon = initialIcon;

        ApplyStatusIcon = nextIcon =>
        {
            if (nextIcon is null) return;
            if (_window is not null) _window.Icon = nextIcon;
            if (_tray is null) return;
            _tray.Icon = nextIcon;
            // Windows кэширует значок по GUID: снимаем и ставим заново.
            try { _tray.IsVisible = false; _tray.IsVisible = true; } catch { }
        };
        ApplyStatusText = label =>
        {
            if (_tray is not null) _tray.ToolTipText = Localization.T("app.name") + " — " + label;
        };

        _tray = BuildTray(_window, icon);
        Localization.LanguageChanged += OnLanguageChanged;
        LocalizeTray();

        bool wantSettings = Array.Exists(Environment.GetCommandLineArgs(),
            argument => argument.Equals("--settings", StringComparison.OrdinalIgnoreCase));
        bool startHidden = runtime.State.StartInTray && !wantSettings;
        if (startHidden)
        {
            _window.ShowInTaskbar = false;
        }
        else
        {
            Dispatcher.UIThread.Post(_window.ShowMain, DispatcherPriority.Background);
            if (wantSettings) Dispatcher.UIThread.Post(() => _window.OpenSettings(), DispatcherPriority.Background);
        }

        // Сервер и слежение работают и из трея; окно появляется по ярлыку, клику или второй копии.
        ApiServer.Start(cfg.Port, _window.ShowMain);

        desktop.Exit += (_, _) =>
        {
            if (_runtime is not null) _runtime.Changed -= OnRuntimeChanged;
            Localization.LanguageChanged -= OnLanguageChanged;
            StatusService.Current.Stop();
            OpenCodeActivityMonitor.Current.Dispose();
            _tray?.Dispose();
            _tray = null;
        };
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Старый config.json хранил оформление и поведение окна сам. Переносим именно его
    /// действующие значения в каноническое состояние ядра, затем единственный источник — ui.json.
    /// </summary>
    private static void SeedRuntimeFromConfig(SiaUiRuntime runtime, AppConfig cfg)
    {
        string theme = SiaThemeRuntime.Find(cfg.Theme)?.Id ?? runtime.Descriptor.Themes.Initial;
        runtime.SetTheme(theme);
        runtime.SetLanguage(cfg.Language);
        runtime.SetBaseFontSize(cfg.FontSize);
        runtime.SetZoom(cfg.Zoom);
        runtime.SetStartInTray(cfg.StartInTray);
        runtime.SetOpenMaximized(cfg.OpenMaximized);
        // Старая privacy имела обратный смысл (true = скрыто). Каноническая положительная опция:
        // showSensitive=false по умолчанию — скрыто, true — пользователь разрешил показ.
        runtime.State.Options.Remove("privacy");
        runtime.SetOptionValue("showSensitive", JsonValue.Create(!cfg.HideIp));
    }

    /// <summary>Оформление меняется только через ядро; доменный config.json получает его копию для API/совместимости.</summary>
    private void OnRuntimeChanged()
    {
        if (_runtime is null) return;
        var cfg = StatusService.Current.Config;
        var state = _runtime.State;
        bool changed = false;
        string theme = SiaThemeRuntime.Resolve(state.ThemeId).Id;
        if (cfg.Theme != theme) { cfg.Theme = theme; changed = true; }
        if (cfg.Language != Localization.Language) { cfg.Language = Localization.Language; changed = true; }
        int fontSize = (int)Math.Round(state.FontSize);
        if (cfg.FontSize != fontSize) { cfg.FontSize = fontSize; changed = true; }
        if (Math.Abs(cfg.Zoom - state.Zoom) > 0.0001) { cfg.Zoom = state.Zoom; changed = true; }
        if (cfg.StartInTray != state.StartInTray) { cfg.StartInTray = state.StartInTray; changed = true; }
        if (cfg.OpenMaximized != state.OpenMaximized) { cfg.OpenMaximized = state.OpenMaximized; changed = true; }
        var privacy = _runtime.GetOptionValue("showSensitive");
        if (privacy is JsonValue value && value.TryGetValue<bool>(out bool shown) && cfg.HideIp == shown)
        {
            // Внутренний HideIp — обратная величина к публичному смыслу showSensitive.
            cfg.HideIp = !shown;
            changed = true;
        }
        if (changed) cfg.Save();
    }

    /// <summary>API /api/config тоже проходит через ядро, чтобы тема, язык, масштаб и приватность не расходились.</summary>
    public void ApplyAppearanceFromConfig()
    {
        if (_runtime is null)
        {
            _window?.RefreshHideIp();
            return;
        }

        var cfg = StatusService.Current.Config;
        // Снимок присланных API значений: Changed от первого сеттера не должен
        // перезаписать остальные ещё не применённые поля старым состоянием.
        string theme = SiaThemeRuntime.Find(cfg.Theme)?.Id ?? _runtime.Descriptor.Themes.Initial;
        string language = cfg.Language;
        double fontSize = cfg.FontSize;
        double zoom = cfg.Zoom;
        bool startInTray = cfg.StartInTray;
        bool openMaximized = cfg.OpenMaximized;
        bool showSensitive = !cfg.HideIp;
        _runtime.SetTheme(theme);
        _runtime.SetLanguage(language);
        _runtime.SetBaseFontSize(fontSize);
        _runtime.SetZoom(zoom);
        _runtime.SetStartInTray(startInTray);
        _runtime.SetOpenMaximized(openMaximized);
        _runtime.SetOptionValue("showSensitive", JsonValue.Create(showSensitive));
        _runtime.ApplyToApplication();
        _window?.RefreshHideIp();
    }

    private TrayIcon BuildTray(MainWindow window, WindowIcon? icon)
    {
        var menu = new NativeMenu();
        _trayOpen = new NativeMenuItem(Localization.T("tray.open"));
        _trayOpen.Click += (_, _) => window.ShowMain();
        menu.Add(_trayOpen);
        _traySettings = new NativeMenuItem(Localization.T("settings.title"));
        _traySettings.Click += (_, _) => window.OpenSettings();
        menu.Add(_traySettings);
        menu.Add(new NativeMenuItemSeparator());
        _trayExit = new NativeMenuItem(Localization.T("tray.exit"));
        _trayExit.Click += (_, _) => ExitApplication();
        menu.Add(_trayExit);

        var tray = new TrayIcon
        {
            Icon = icon ?? StatusIcon.Create("#64748B"),
            ToolTipText = Localization.T("app.name"),
            IsVisible = true,
            Menu = menu
        };
        tray.Clicked += (_, _) =>
        {
            if ((DateTime.UtcNow - _startedAt).TotalSeconds < 3) return;
            window.ShowMain();
        };
        var icons = new TrayIcons();
        TrayIcon.SetIcons(this, icons);
        icons.Add(tray);
        return tray;
    }

    private void OnLanguageChanged() => Dispatcher.UIThread.Post(LocalizeTray);

    private void LocalizeTray()
    {
        if (_trayOpen is not null) _trayOpen.Header = Localization.T("tray.open");
        if (_traySettings is not null) _traySettings.Header = Localization.T("settings.title");
        if (_trayExit is not null) _trayExit.Header = Localization.T("tray.exit");
    }

    /// <summary>Показать окно первой копии, при необходимости развёрнутым, и передать фокус.</summary>
    public void ShowMainWindow() => _window?.ShowMain();

    /// <summary>Открыть штатное системное окно настроек ядра (кнопка-шестерёнка или /api/settings).</summary>
    public void ShowSettingsWindow() => _window?.OpenSettings();

    /// <summary>Снять реальное окно самой программы в PNG для локальной приёмки.</summary>
    public string CaptureScreenshot(string which)
    {
        try
        {
            Window? target = which == "settings" ? _window?.CurrentSettingsWindow : _window;
            if (target is null || !target.IsVisible)
                return "{\"ok\":false,\"error\":\"окно не открыто\"}";
            target.UpdateLayout();
            var bounds = target.Bounds;
            if (bounds.Width < 1 || bounds.Height < 1)
                return "{\"ok\":false,\"error\":\"пустые границы окна\"}";
            double scaling = target.RenderScaling > 0 ? target.RenderScaling : 1.0;
            var pixelSize = new PixelSize(Math.Max(1, (int)Math.Round(bounds.Width * scaling)), Math.Max(1, (int)Math.Round(bounds.Height * scaling)));
            using var bitmap = new RenderTargetBitmap(pixelSize, new Vector(96 * scaling, 96 * scaling));
            bitmap.Render(target);
            string dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"siaaistatus_{which}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            bitmap.Save(path);
            return System.Text.Json.JsonSerializer.Serialize(new { ok = true, path, width = pixelSize.Width, height = pixelSize.Height });
        }
        catch (Exception ex)
        {
            return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = ex.Message });
        }
    }

    public string ScrollBodyTo(double y) => _window?.ScrollBodyTo(y) ?? "{\"ok\":false,\"error\":\"нет окна\"}";

    public static void ExitApplication()
    {
        IsExiting = true;
        StatusService.Current.Stop();
        if (Application.Current is App app) app._window?.AllowClose();
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
