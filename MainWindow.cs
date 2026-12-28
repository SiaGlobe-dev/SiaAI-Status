/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaAIStatus.Controls;
using SiaAIStatus.Services;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Controls;
using SiaGlobe.UI.Kit.Icons;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;

namespace SiaAIStatus;

/// <summary>
/// SiaAI-Status на SiaGlobe.UI.Kit. Шапка, четыре темы, языки, системные настройки,
/// подвал и масштаб принадлежат ядру; здесь — только прикладная панель статуса.
/// </summary>
public sealed class MainWindow : SiaShellWindow
{
    private static readonly Regex SecretUrl = new(@"\bhttps?://[^\s,;·)]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SecretIp = new(@"\b\d{1,3}(?:\.\d{1,3}){3}(?:/\d{1,2})?(?::\d{1,5})?\b", RegexOptions.Compiled);

    private readonly SiaUiRuntime _runtime;
    private readonly StatusProgramHost _host;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _lines = new();
    private readonly StatusToast _toast = new();
    private readonly List<(Button Button, string Key)> _localizedButtons = new();
    private readonly List<(TextBox Box, string Key)> _watermarks = new();
    private readonly List<(Control Control, string Key)> _tooltips = new();
    private readonly List<ReceiverAddressEditor> _receiverAddressRows = new();

    private string? _lastToastKey;
    private DateTime _lastTestSeen = DateTime.MinValue;
    private string _iconColor = "";
    private string _shownMode = "";
    private bool _loading = true;
    private bool _allowClose;
    private string _lastDefaultMessage = "";
    private bool _syncingRoleCombo;
    private string _roleComboPlace = "";
    private string _roleComboLanguage = "";

    private SiaThemeCard _testMessageCard = null!;
    private TextBlock _statusText = null!;
    private Border _channelBadge = null!;
    private TextBlock _channelBadgeLine = null!;
    private SiaIcon _privacyGlyph = null!;
    private Button _hideIpButton = null!;
    private TextBlock _testMessageText = null!;
    private TextBlock _testMessageMeta = null!;
    private TextBlock _modeCaption = null!;
    private ComboBox _roleCombo = null!;
    private StackPanel _sourcePanel = null!;
    private StackPanel _receiverPanel = null!;
    private StackPanel _receiverRowsPanel = null!;
    private TextBox _intervalBox = null!;
    private TextBox _machineBox = null!;
    private TextBox _testMessageBox = null!;
    private TextBox _sourceUrlBox = null!;
    private TextBox _trustedBox = null!;
    private Slider _holdSlider = null!;
    private TextBlock _holdValueText = null!;
    private TextBlock _sendResultText = null!;
    private TextBlock _firewallStatusText = null!;
    private TextBox _logBox = null!;
    private ScrollViewer _bodyScroll = null!;

    private sealed class ReceiverAddressEditor
    {
        public Grid Root { get; set; } = null!;
        public TextBox PlaceBox { get; set; } = null!;
        public TextBox HostBox { get; set; } = null!;
        public TextBox PortBox { get; set; } = null!;
        public CheckBox EnabledBox { get; set; } = null!;
    }

    public MainWindow(SiaUiRuntime runtime, StatusProgramHost host) : base(runtime)
    {
        _runtime = runtime;
        _host = host;
        BuildInterface();
        LoadConfigIntoForm();
        _lastDefaultMessage = Localization.T("test.default");
        _testMessageBox.Text = _lastDefaultMessage;
        StatusService.Current.Changed += OnServiceChanged;
        Localization.LanguageChanged += OnLanguageChanged;
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Opened += (_, _) =>
        {
            KeepBodyInsideShell();
            if (_runtime.State.OpenMaximized && WindowState != WindowState.Maximized) WindowState = WindowState.Maximized;
            Refresh();
        };
        Closing += OnWindowClosing;
        Closed += (_, _) =>
        {
            _timer.Stop();
            StatusService.Current.Changed -= OnServiceChanged;
            Localization.LanguageChanged -= OnLanguageChanged;
        };
        RefreshHideIp();
        _loading = false;
        Refresh();
    }

    // ---------------------------------------------------------------- прикладное тело

    private SiaThemeCard Card(Control child, double bottom = 14)
    {
        var card = new SiaThemeCard { Child = child, Padding = new Thickness(20, 16, 20, 18), Margin = new Thickness(0, 0, 0, bottom) };
        card.Classes.Add("card");
        return card;
    }

    private TextBlock Heading(string key)
    {
        var block = Fonts.Add(new TextBlock { FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 4) }, 22)
            .Themed(TextBlock.ForegroundProperty, "FlAccentBrush");
        block.Classes.Add("cardTitle");
        RegisterLanguageText(block, key);
        return block;
    }

    private TextBlock Note(string key)
    {
        var block = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) }, 16)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        RegisterLanguageText(block, key);
        return block;
    }

    private TextBlock LabelKey(string key)
    {
        var block = Fonts.Add(new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }, 17)
            .Themed(TextBlock.ForegroundProperty, "FlTextBrush");
        RegisterLanguageText(block, key);
        return block;
    }

    private TextBlock Caption(string key)
    {
        var block = Fonts.Add(new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3) }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        RegisterLanguageText(block, key);
        return block;
    }

    private TextBox Field(string text = "", double width = double.NaN, string? watermarkKey = null, int maxLength = 0)
    {
        var box = Fonts.Add(new TextBox { Text = text, MinHeight = 38, VerticalAlignment = VerticalAlignment.Center, Width = width }, 16);
        if (maxLength > 0) box.MaxLength = maxLength;
        if (!string.IsNullOrWhiteSpace(watermarkKey))
        {
            box.PlaceholderText = Localization.T(watermarkKey);
            _watermarks.Add((box, watermarkKey));
        }
        return box;
    }

    private Button ActionButton(string key, string style, EventHandler<RoutedEventArgs> click)
    {
        var button = new Button { Content = Localization.T(key), VerticalAlignment = VerticalAlignment.Center, MinHeight = 40 };
        if (!string.IsNullOrEmpty(style)) button.Classes.Add(style);
        Fonts.Add(button, 16);
        _localizedButtons.Add((button, key));
        button.Click += click;
        return button;
    }

    private void BuildInterface()
    {
        ConfigureShellBaseSize(1536, 912, 1080, 680);
        var root = new StackPanel { Margin = new Thickness(22, 16, 22, 22), Spacing = 0 };
        root.Children.Add(BuildStatusCard());
        _roleCombo = Fonts.Add(new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Left, Width = 440, MinHeight = 50,
            Padding = new Thickness(16, 10), Margin = new Thickness(0, 0, 0, 12), FontWeight = FontWeight.SemiBold,
        }, 20);
        _roleCombo.SelectionChanged += OnRoleSelectionChanged;
        root.Children.Add(_roleCombo);
        root.Children.Add(BuildConnectionCard());
        root.Children.Add(BuildBottomCards());
        _bodyScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = root,
        };
        Body = _bodyScroll;
        KeepBodyInsideShell();
    }

    private Control BuildStatusCard()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 18 };
        _statusText = Fonts.Add(new TextBlock
        {
            FontWeight = FontWeight.Black, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
        }, 44);
        Grid.SetRowSpan(_statusText, 2);
        grid.Children.Add(_statusText);

        _channelBadge = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1), Padding = new Thickness(16, 9), MaxWidth = 520,
        }.Themed(Border.CornerRadiusProperty, "FlButtonRadius");
        _channelBadgeLine = Fonts.Add(new TextBlock { FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }, 20);
        _channelBadge.Child = _channelBadgeLine;
        Grid.SetColumn(_channelBadge, 1);
        grid.Children.Add(_channelBadge);

        _privacyGlyph = new SiaIcon(StandardPrivacyIcons.Code(StatusService.Current.Config.HideIp), 24, "FlAccentBrush");
        _hideIpButton = new Button
        {
            Content = _privacyGlyph, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            MinHeight = 40, Padding = new Thickness(9), Margin = new Thickness(0, 8, 0, 0),
        };
        _hideIpButton.Classes.Add("ghost");
        _hideIpButton.Click += OnHideIpClick;
        ToolTip.SetTip(_hideIpButton, "");
        Grid.SetColumn(_hideIpButton, 1);
        Grid.SetRow(_hideIpButton, 1);
        grid.Children.Add(_hideIpButton);

        var testStack = new StackPanel { Spacing = 6 };
        testStack.Children.Add(Caption("message.from_source"));
        _testMessageText = Fonts.Add(new TextBlock { FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap }, 26)
            .Themed(TextBlock.ForegroundProperty, "FlTextBrush");
        _testMessageMeta = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        testStack.Children.Add(_testMessageText);
        testStack.Children.Add(_testMessageMeta);
        _testMessageCard = Card(testStack, 12);
        _testMessageCard.IsVisible = false;

        var stack = new StackPanel();
        stack.Children.Add(Card(grid, 12));
        stack.Children.Add(_testMessageCard);
        return stack;
    }

    private Control BuildConnectionCard()
    {
        var panel = new StackPanel { Spacing = 10 };
        _modeCaption = Caption("mode.source_caption");
        panel.Children.Add(_modeCaption);
        _sourcePanel = BuildSourcePanel();
        _receiverPanel = BuildReceiverPanel();
        _receiverPanel.IsVisible = false;
        panel.Children.Add(_sourcePanel);
        panel.Children.Add(_receiverPanel);
        return Card(panel);
    }

    private StackPanel BuildSourcePanel()
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(LabelKey("source.note"));

        var addressBox = new StackPanel { Spacing = 6 };
        addressBox.Children.Add(Caption("source.receiver_url"));
        var table = new StackPanel { Spacing = 6 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*,90,88,42"), ColumnSpacing = 8, Margin = new Thickness(4, 0, 4, 0) };
        AddColumn(head, Caption("source.receiver_place"), 0);
        AddColumn(head, Caption("source.receiver_host"), 1);
        AddColumn(head, Caption("source.receiver_port"), 2);
        var enabledHead = Caption("source.receiver_enabled");
        enabledHead.HorizontalAlignment = HorizontalAlignment.Center;
        AddColumn(head, enabledHead, 3);
        table.Children.Add(head);
        _receiverRowsPanel = new StackPanel { Spacing = 6 };
        table.Children.Add(_receiverRowsPanel);
        var add = ActionButton("source.add_receiver", "ghost", OnAddReceiverClick);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        add.Padding = new Thickness(12, 5);
        add.MinHeight = 34;
        table.Children.Add(add);
        var tableFrame = new Border { Child = table, Padding = new Thickness(8), BorderThickness = new Thickness(1) }
            .Themed(Border.BackgroundProperty, "FlInputBgBrush").Themed(Border.BorderBrushProperty, "FlLineBrush")
            .Themed(Border.CornerRadiusProperty, "FlButtonRadius");
        addressBox.Children.Add(tableFrame);
        var hint = Note("source.receiver_url_hint");
        hint.Margin = new Thickness(0);
        addressBox.Children.Add(hint);
        panel.Children.Add(addressBox);

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,2*,1.45*"), ColumnSpacing = 12 };
        var intervalStack = new StackPanel { Spacing = 4 };
        intervalStack.Children.Add(Caption("common.interval"));
        _intervalBox = Field("", 110);
        intervalStack.Children.Add(_intervalBox);
        AddColumn(fields, intervalStack, 0);
        var machineStack = new StackPanel { Spacing = 4 };
        machineStack.Children.Add(Caption("source.machine"));
        _machineBox = Field("", 190, maxLength: 80);
        machineStack.Children.Add(_machineBox);
        AddColumn(fields, machineStack, 1);
        var messageStack = new StackPanel { Spacing = 4 };
        messageStack.Children.Add(Caption("source.test_message"));
        _testMessageBox = Field("", double.NaN, "source.test_message_ph", 200);
        messageStack.Children.Add(_testMessageBox);
        AddColumn(fields, messageStack, 2);
        var holdStack = new StackPanel { Spacing = 4 };
        var holdHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        AddColumn(holdHead, Caption("source.hold"), 0);
        _holdValueText = Fonts.Add(new TextBlock { FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center }, 17)
            .Themed(TextBlock.ForegroundProperty, "FlAccentBrush");
        AddColumn(holdHead, _holdValueText, 1);
        holdStack.Children.Add(holdHead);
        _holdSlider = new Slider { Minimum = 0, Maximum = 10, TickFrequency = 1, IsSnapToTickEnabled = true };
        _holdSlider.Classes.Add("aged");
        _holdSlider.ValueChanged += (_, _) => UpdateHoldLabel();
        holdStack.Children.Add(_holdSlider);
        AddColumn(fields, holdStack, 3);
        panel.Children.Add(fields);

        var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
        var send = ActionButton("source.send", "primary", OnSendNowClick);
        send.Margin = new Thickness(0, 0, 8, 0);
        var ping = ActionButton("common.check_ping", "ghost", OnCheckPingClick);
        ping.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(send);
        buttons.Children.Add(ping);
        buttons.Children.Add(ActionButton("common.save_apply", "ghost", OnApplyClick));
        panel.Children.Add(buttons);
        _sendResultText = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        _sendResultText.Text = Localization.T("source.send_never");
        panel.Children.Add(_sendResultText);
        return panel;
    }

    private StackPanel BuildReceiverPanel()
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(LabelKey("receiver.note"));
        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
        var sourceStack = new StackPanel { Spacing = 4 };
        sourceStack.Children.Add(Caption("receiver.source_url"));
        _sourceUrlBox = Field("", double.NaN, "receiver.source_url_ph");
        sourceStack.Children.Add(_sourceUrlBox);
        AddColumn(fields, sourceStack, 0);
        var trustStack = new StackPanel { Spacing = 4 };
        trustStack.Children.Add(Caption("receiver.trusted"));
        _trustedBox = Field("", double.NaN, "receiver.trusted_ph");
        trustStack.Children.Add(_trustedBox);
        AddColumn(fields, trustStack, 1);
        panel.Children.Add(fields);
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
        var auto = ActionButton("receiver.auto_setup", "primary", OnAutoSetupClick);
        auto.Margin = new Thickness(0, 0, 8, 0);
        var sendIp = ActionButton("receiver.send_external", "ghost", OnSendExternalIpClick);
        sendIp.Margin = new Thickness(0, 0, 8, 0);
        var ping = ActionButton("common.check_ping", "ghost", OnCheckPingClick);
        ping.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(auto);
        buttons.Children.Add(sendIp);
        buttons.Children.Add(ping);
        buttons.Children.Add(ActionButton("common.save_apply", "ghost", OnApplyClick));
        panel.Children.Add(buttons);
        return panel;
    }

    private Control BuildBottomCards()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
        var firewall = new StackPanel { Spacing = 10 };
        firewall.Children.Add(Heading("firewall.title"));
        firewall.Children.Add(Note("firewall.note"));
        var firewallButtons = new WrapPanel { Orientation = Orientation.Horizontal };
        var openPort = ActionButton("firewall.open_port", "ghost", OnOpenPortClick);
        openPort.Margin = new Thickness(0, 0, 8, 0);
        firewallButtons.Children.Add(openPort);
        firewallButtons.Children.Add(ActionButton("firewall.allow_program", "ghost", OnAllowProgramClick));
        firewall.Children.Add(firewallButtons);
        _firewallStatusText = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        _firewallStatusText.Text = Localization.T("firewall.never");
        firewall.Children.Add(_firewallStatusText);
        AddColumn(grid, Card(firewall, 0), 0);

        var logPanel = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 8 };
        var logHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        AddColumn(logHead, Heading("log.title"), 0);
        var clear = ActionButton("ui.clear", "ghost", OnClearLogClick);
        clear.HorizontalAlignment = HorizontalAlignment.Right;
        clear.Padding = new Thickness(10, 5);
        clear.MinHeight = 32;
        AddColumn(logHead, clear, 1);
        logPanel.Children.Add(logHead);
        _logBox = Fonts.Add(new TextBox
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Height = 170, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 4),
            FontFamily = new FontFamily(SiaThemeRuntime.Current.Monospace),
        }, 14);
        var logFrame = new Border { Child = _logBox, Padding = new Thickness(2), BorderThickness = new Thickness(1) }
            .Themed(Border.BackgroundProperty, "FlInputBgBrush").Themed(Border.BorderBrushProperty, "FlLineBrush")
            .Themed(Border.CornerRadiusProperty, "FlButtonRadius");
        Grid.SetRow(logFrame, 1);
        logPanel.Children.Add(logFrame);
        AddColumn(grid, Card(logPanel, 0), 1);
        return grid;
    }

    private static void AddColumn(Grid grid, Control child, int column)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    private void KeepBodyInsideShell()
    {
        RootScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        if (RootScrollViewer.Offset != default) RootScrollViewer.Offset = default;
    }

    /// <summary>Сдвиг прикладного тела для локальной приёмки длинной формы.</summary>
    public string ScrollBodyTo(double y)
    {
        double max = Math.Max(0, _bodyScroll.Extent.Height - _bodyScroll.Viewport.Height);
        _bodyScroll.Offset = new Vector(0, Math.Clamp(y, 0, max));
        return System.Text.Json.JsonSerializer.Serialize(new { ok = true, offset = _bodyScroll.Offset.Y, max });
    }

    // ---------------------------------------------------------------- жизнь окна

    public void ShowMain()
    {
        ShowInTaskbar = true;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        if (_runtime.State.OpenMaximized && WindowState != WindowState.Maximized) WindowState = WindowState.Maximized;
        Activate();
        Focus();
    }

    public string? CheckUpdatesFromHeader()
    {
        Say(Localization.T("source.update_checking"));
        bool started = UpdateService.Start(silent: false, App.Logger);
        return started ? Localization.T("settings.update_started") : Localization.T("settings.update_missing");
    }

    private void OnServiceChanged() => Dispatcher.UIThread.Post(Refresh);
    private void OnLanguageChanged() => Dispatcher.UIThread.Post(ApplyLocalizedLanguage);

    protected override void OnRuntimeChanged()
    {
        base.OnRuntimeChanged();
        if (_statusText is null) return;
        foreach (var (button, key) in _localizedButtons) button.Content = Localization.T(key);
        foreach (var (box, key) in _watermarks) box.PlaceholderText = Localization.T(key);
        foreach (var (control, key) in _tooltips) ToolTip.SetTip(control, Localization.T(key));
        _toast.RefreshTheme();
        RefreshHideIp();
        var cfg = StatusService.Current.Config;
        PopulateRoleCombo(cfg);
        UpdateHoldLabel();
        var newDefault = Localization.T("test.default");
        if (_testMessageBox.Text == _lastDefaultMessage) _testMessageBox.Text = newDefault;
        _lastDefaultMessage = newDefault;
        Refresh();
    }

    private void ApplyLocalizedLanguage()
    {
        if (_statusText is null) return;
        foreach (var (button, key) in _localizedButtons) button.Content = Localization.T(key);
        foreach (var (box, key) in _watermarks) box.PlaceholderText = Localization.T(key);
        foreach (var (control, key) in _tooltips) ToolTip.SetTip(control, Localization.T(key));
        RefreshHideIp();
        PopulateRoleCombo(StatusService.Current.Config);
        UpdateHoldLabel();
        var newDefault = Localization.T("test.default");
        if (_testMessageBox.Text == _lastDefaultMessage) _testMessageBox.Text = newDefault;
        _lastDefaultMessage = newDefault;
        Refresh();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        Hide();
        ShowInTaskbar = false;
        Say(Localization.T("tray.hidden_log"));
    }

    public void AllowClose() => _allowClose = true;

    // ---------------------------------------------------------------- настройки связи в рабочей панели

    private void LoadConfigIntoForm()
    {
        var cfg = StatusService.Current.Config;
        cfg.NormalizeReceiverAddresses();
        RebuildReceiverRows(cfg);
        _sourceUrlBox.Text = cfg.SourceUrl;
        _trustedBox.Text = cfg.TrustedNetwork;
        _intervalBox.Text = cfg.IntervalSec.ToString();
        _machineBox.Text = cfg.Machine;
        PopulateRoleCombo(cfg);
        _lastDefaultMessage = Localization.T("test.default");
        _testMessageBox.Text = _lastDefaultMessage;
        _holdSlider.Value = Math.Clamp(cfg.NotifyHoldSec, 0, 10);
        UpdateHoldLabel();
        ApplySecrets();
    }

    private void RebuildReceiverRows(AppConfig cfg)
    {
        _receiverRowsPanel.Children.Clear();
        _receiverAddressRows.Clear();
        if (cfg.ReceiverAddresses.Count == 0)
        {
            AddReceiverRow(new ReceiverAddress { Url = "", Enabled = true });
            return;
        }
        foreach (var address in cfg.ReceiverAddresses) AddReceiverRow(address);
    }

    private ReceiverAddressEditor AddReceiverRow(ReceiverAddress address)
    {
        var (host, port) = SplitReceiverAddress(address.Url);
        var place = Field(address.Place ?? "", maxLength: 80, watermarkKey: "source.receiver_place_ph");
        var hostBox = Field(host, watermarkKey: "source.receiver_host_ph");
        var portBox = Field(port, 90, "source.receiver_port_ph", 5);
        portBox.HorizontalContentAlignment = HorizontalAlignment.Center;
        var enabled = new CheckBox
        {
            IsChecked = address.Enabled, IsThreeState = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new ReceiverAddressEditor { PlaceBox = place, HostBox = hostBox, PortBox = portBox, EnabledBox = enabled };
        var remove = new Button { Content = "×", Tag = row, MinHeight = 34, Padding = new Thickness(8, 2) };
        remove.Classes.Add("ghost");
        remove.Click += OnRemoveReceiverClick;
        _tooltips.Add((remove, "source.remove_receiver_tip"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*,90,88,42"), ColumnSpacing = 8 };
        AddColumn(grid, place, 0); AddColumn(grid, hostBox, 1); AddColumn(grid, portBox, 2); AddColumn(grid, enabled, 3); AddColumn(grid, remove, 4);
        row.Root = grid;
        _receiverAddressRows.Add(row);
        _receiverRowsPanel.Children.Add(grid);
        ApplySecrets();
        return row;
    }

    private void OnAddReceiverClick(object? sender, RoutedEventArgs e) => AddReceiverRow(new ReceiverAddress { Url = "", Enabled = true }).PlaceBox.Focus();

    private void OnRemoveReceiverClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ReceiverAddressEditor row }) return;
        _receiverAddressRows.Remove(row);
        _receiverRowsPanel.Children.Remove(row.Root);
        _watermarks.RemoveAll(x => ReferenceEquals(x.Box, row.PlaceBox) || ReferenceEquals(x.Box, row.HostBox) || ReferenceEquals(x.Box, row.PortBox));
        _tooltips.RemoveAll(x => ReferenceEquals(x.Control, row.HostBox) || ReferenceEquals(x.Control, row.PortBox));
    }

    private static (string Host, string Port) SplitReceiverAddress(string? raw)
    {
        var text = (raw ?? "").Trim();
        if (text.Length == 0) return ("", "48850");
        var url = text.Contains("://", StringComparison.Ordinal) ? text : "http://" + text;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host)) return (text, "48850");
        var authority = url[(url.IndexOf("://", StringComparison.Ordinal) + 3)..].Split('/', '?', '#')[0];
        var colon = authority.LastIndexOf(':');
        var port = colon > 0 && int.TryParse(authority[(colon + 1)..], out var parsed) && parsed is >= 1 and <= 65535 ? parsed.ToString() : "48850";
        return (uri.Host, port);
    }

    private static string ReceiverUrlFromFields(ReceiverAddressEditor row)
    {
        var host = (row.HostBox.Text ?? "").Trim();
        var portText = (row.PortBox.Text ?? "").Trim();
        if (host.Length == 0) return "";
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host[7..];
        else if (host.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) host = host[8..];
        host = host.Split('/', '?', '#')[0].Trim();
        int port = int.TryParse(portText, out var value) && value is >= 1 and <= 65535 ? value : 48850;
        var colon = host.LastIndexOf(':');
        if (colon > 0 && host.IndexOf(':') == colon &&
            int.TryParse(host[(colon + 1)..], out var embedded) && embedded is >= 1 and <= 65535)
        {
            host = host[..colon];
            if (portText.Length == 0) port = embedded;
        }
        return host.Length == 0 ? "" : "http://" + host + ":" + port;
    }

    private List<ReceiverAddress> CollectReceiverAddresses()
    {
        var list = new List<ReceiverAddress>();
        foreach (var row in _receiverAddressRows)
        {
            var url = ReceiverUrlFromFields(row);
            if (url.Length == 0) continue;
            list.Add(new ReceiverAddress { Place = (row.PlaceBox.Text ?? "").Trim(), Url = url, Enabled = row.EnabledBox.IsChecked == true });
        }
        return list;
    }

    private void UpdateHoldLabel()
    {
        var sec = (int)Math.Round(_holdSlider.Value);
        _holdValueText.Text = sec <= 0 ? Localization.T("hold.instant") : Localization.F("hold.sec_fmt", sec);
    }

    private void ApplyConfig(bool verifyReceiverAfterSave = false)
    {
        var cfg = StatusService.Current.Config;
        cfg.ReceiverAddresses = CollectReceiverAddresses();
        cfg.NormalizeReceiverAddresses();
        cfg.SourceUrl = (_sourceUrlBox.Text ?? "").Trim();
        cfg.TrustedNetwork = (_trustedBox.Text ?? "").Trim();
        cfg.Machine = (_machineBox.Text ?? "").Trim();
        cfg.IntervalSec = int.TryParse((_intervalBox.Text ?? "").Trim(), out var sec) ? Math.Clamp(sec, 1, 600) : 5;
        cfg.NotifyHoldSec = Math.Clamp((int)Math.Round(_holdSlider.Value), 0, 10);
        cfg.Save();
        RebuildReceiverRows(cfg);
        ApplySecrets();
        _intervalBox.Text = cfg.IntervalSec.ToString();
        PopulateRoleCombo(cfg);
        UpdateHoldLabel();
        StatusService.Current.Start(cfg);
        Say(cfg.Mode == "receiver" ? Localization.T("settings.saved_receiver") : Localization.F("settings.saved_source_fmt", cfg.IntervalSec));
        Refresh();
        if (verifyReceiverAfterSave && cfg.Mode == "source")
        {
            var enabled = cfg.ReceiverAddresses.Where(a => a.Enabled && !string.IsNullOrWhiteSpace(a.Url)).Select(a => a.Url).ToList();
            if (enabled.Count == 0)
            {
                var missing = Localization.T("source.address_missing");
                Say(missing);
                SetResult(missing, error: true);
                return;
            }
            Say(Localization.F("source.address_saved_fmt", string.Join(", ", enabled)));
            SendTestMessageNow();
        }
    }

    private void SetMode(string mode)
    {
        if (_loading) return;
        var cfg = StatusService.Current.Config;
        cfg.Mode = mode == "receiver" ? "receiver" : "source";
        ApplyConfig();
    }

    private void PopulateRoleCombo(AppConfig cfg)
    {
        _syncingRoleCombo = true;
        try
        {
            var place = (cfg.Machine ?? "").Trim();
            string Label(string key) { var role = Localization.T(key); return place.Length > 0 ? role + " · " + place : role; }
            _roleCombo.ItemsSource = new[] { Label("role.source"), Label("role.receiver") };
            _roleCombo.SelectedIndex = cfg.Mode == "receiver" ? 1 : 0;
            _roleComboPlace = cfg.Machine ?? "";
            _roleComboLanguage = Localization.Language;
        }
        finally { _syncingRoleCombo = false; }
    }

    private void OnRoleSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || _syncingRoleCombo) return;
        var mode = _roleCombo.SelectedIndex == 1 ? "receiver" : "source";
        if (mode == StatusService.Current.Config.Mode) return;
        SetMode(mode);
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e) => ApplyConfig(verifyReceiverAfterSave: true);

    private void OnHideIpClick(object? sender, RoutedEventArgs e)
    {
        bool shown = _runtime.GetOptionValue("showSensitive") is JsonValue value && value.TryGetValue<bool>(out bool current) && current;
        _runtime.SetOptionValue("showSensitive", JsonValue.Create(!shown));
    }

    public void RefreshHideIp()
    {
        var cfg = StatusService.Current.Config;
        bool hidden = cfg.HideIp;
        if (_privacyGlyph is not null)
        {
            _privacyGlyph.ColorKey = hidden ? "FlAccentBrush" : "FlTextBrush";
            _privacyGlyph.IconId = StandardPrivacyIcons.Code(hidden);
            ToolTip.SetTip(_hideIpButton, Localization.T(hidden ? "header.hide_ip_tip_on" : "header.hide_ip_tip_off"));
        }
        ApplySecrets();
        Refresh();
    }

    private void ApplySecrets()
    {
        var hidden = StatusService.Current.Config.HideIp;
        foreach (var box in new[] { _sourceUrlBox, _trustedBox })
        {
            if (box is null) continue;
            box.PasswordChar = hidden ? '*' : '\0';
            box.IsReadOnly = hidden;
            ToolTip.SetTip(box, Localization.T(hidden ? "header.hide_ip_tip_on" : "header.hide_ip_tip_off"));
        }
        foreach (var row in _receiverAddressRows)
            foreach (var box in new[] { row.HostBox, row.PortBox })
            {
                box.PasswordChar = hidden ? '*' : '\0';
                box.IsReadOnly = hidden;
                ToolTip.SetTip(box, Localization.T(hidden ? "header.hide_ip_tip_on" : "header.hide_ip_tip_off"));
            }
    }

    private string Mask(string text)
    {
        if (!StatusService.Current.Config.HideIp || string.IsNullOrEmpty(text)) return text;
        return SecretIp.Replace(SecretUrl.Replace(text, "********"), "********");
    }

    // ---------------------------------------------------------------- действия

    private void ShowToast(string title, string detail, string accent)
    {
        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var provider = (s.Provider ?? "").Trim();
        var model = (s.Model ?? "").Trim();
        var channel = provider.Length > 0 && model.Length > 0 ? provider + " - " + model : provider.Length > 0 ? provider : model.Length > 0 ? model : "—";
        _toast.ShowStatus(AgentStatus.Label(code), channel, code == "working", string.IsNullOrWhiteSpace(title) ? detail : title + (string.IsNullOrWhiteSpace(detail) ? "" : " · " + detail));
    }

    private void OnSendNowClick(object? sender, RoutedEventArgs e)
    {
        if (StatusService.Current.Config.Mode == "receiver") { Say(Localization.T("source.receiver_only")); return; }
        SendTestMessageNow();
    }

    private void SendTestMessageNow()
    {
        var message = (_testMessageBox.Text ?? "").Trim();
        if (message.Length == 0)
        {
            message = Localization.T("test.default");
            _testMessageBox.Text = message;
        }
        Say(Localization.F("source.send_started_fmt", message));
        SetResult(Localization.F("source.send_started_fmt", message));
        Task.Run(() => StatusService.Current.SendNow(true, message)).ContinueWith(task => Dispatcher.UIThread.Post(() =>
        {
            if (task.IsFaulted)
            {
                var error = task.Exception?.GetBaseException().Message ?? Localization.T("common.unknown_error");
                SetResult(Localization.F("source.not_sent_simple_fmt", error), error: true);
                Say(Localization.F("source.not_sent_simple_fmt", error));
                return;
            }
            var note = task.Result;
            var stamp = DateTime.Now.ToString("HH:mm:ss");
            if (note.StartsWith("ok", StringComparison.Ordinal))
            {
                var who = note.Length > 3 ? Localization.F("source.accepted_fmt", note[3..]) : "";
                var text = Localization.F("source.send_ok_fmt", stamp, who);
                SetResult(text, ok: true);
                ShowToast(Localization.T("toast.send_ok_title"), text, "#22C55E");
                Say(text);
            }
            else
            {
                var text = Localization.F("source.not_sent_fmt", stamp, note);
                SetResult(text, error: true);
                ShowToast(Localization.T("toast.send_fail_title"), text, "#EF4444");
                Say(text);
            }
        }));
    }

    private void SetResult(string text, bool ok = false, bool error = false)
    {
        _sendResultText.Text = text;
        _sendResultText.Foreground = (IBrush?)Application.Current?.Resources[
            error ? "FlAlarmBrush" : ok ? "FlGreenBrush" : "FlMutedBrush"] ?? Brushes.Gray;
    }

    private void OnCheckPingClick(object? sender, RoutedEventArgs e)
    {
        var url = StatusService.Current.PeerUrl();
        if (string.IsNullOrWhiteSpace(url)) { Say(Localization.T("ping.need_peer")); return; }
        var port = StatusService.Current.Config.Port;
        Say(Localization.F("ping.checking_fmt", url));
        Task.Run(() => NetCheck.Check(url, port)).ContinueWith(task => Dispatcher.UIThread.Post(() => Say(task.IsFaulted
            ? Localization.F("ping.failed_fmt", task.Exception?.GetBaseException().Message ?? "")
            : task.Result)));
    }

    private void OnSendExternalIpClick(object? sender, RoutedEventArgs e)
    {
        if (StatusService.Current.Config.Mode != "receiver") { Say(Localization.T("ip.receiver_only")); return; }
        Say(Localization.T("ip.learning"));
        Task.Run(() =>
        {
            var ip = NetScan.ExternalIp();
            if (ip.Length == 0) return Localization.T("ip.learn_failed");
            var result = StatusService.Current.ReportExternalIp(ip);
            return result == "ok" ? Localization.F("ip.sent_fmt", ip) : Localization.F("ip.not_delivered_fmt", ip, result);
        }).ContinueWith(task => Dispatcher.UIThread.Post(() => Say(task.IsFaulted
            ? Localization.F("ip.error_fmt", task.Exception?.GetBaseException().Message ?? "")
            : task.Result)));
    }

    private void OnAutoSetupClick(object? sender, RoutedEventArgs e)
    {
        var text = StatusService.Current.AutoConfigureReceiver();
        LoadConfigIntoForm();
        Refresh();
        Say(text);
    }

    private async void OnOpenPortClick(object? sender, RoutedEventArgs e)
    {
        var port = StatusService.Current.Config.Port;
        _firewallStatusText.Text = Localization.F("firewall.opening_fmt", port);
        var text = await Firewall.AllowPortAsync(port);
        _firewallStatusText.Text = text;
        Say(text);
    }

    private async void OnAllowProgramClick(object? sender, RoutedEventArgs e)
    {
        var exe = Environment.ProcessPath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.exe");
        _firewallStatusText.Text = Localization.T("firewall.allowing");
        var text = await Firewall.AllowExeAsync(exe);
        _firewallStatusText.Text = text;
        Say(text);
    }

    private void OnClearLogClick(object? sender, RoutedEventArgs e)
    {
        _lines.Clear();
        _logBox.Text = "";
        Say(Localization.T("log.cleared"));
    }

    // ---------------------------------------------------------------- отрисовка состояния

    private void Refresh()
    {
        if (_loading) return;
        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var working = code == "working";
        var title = AgentStatus.Label(code);
        var color = AgentStatus.Color(code);
        var holdPending = s.Mode == "source" && s.HoldPending;
        var badge = AgentChannel.Badge(code, s.Provider, s.Model, s.ProgramId, s.ProgramLabel);

        if (_shownMode != s.Mode)
        {
            _shownMode = s.Mode;
            Program.Log(Localization.T(s.Mode == "receiver" ? "log.role_receiver_fmt" : "log.role_source_fmt"));
            RefreshLocalization();
        }

        _statusText.Text = title;
        _statusText.Foreground = new SolidColorBrush(Color.Parse(color));
        _channelBadgeLine.Text = badge.Text;
        _channelBadge.Background = new SolidColorBrush(Color.Parse(badge.Background));
        _channelBadge.BorderBrush = new SolidColorBrush(Color.Parse(badge.Foreground));
        var badgeForeground = new SolidColorBrush(Color.Parse(badge.Kind == AgentChannelKind.Idle ? SiaThemeRuntime.Current.Text : badge.Foreground));
        _channelBadgeLine.Foreground = badgeForeground;
        ToolTip.SetTip(_channelBadge, badge.Hint);

        var cfgNow = StatusService.Current.Config;
        if (_roleComboPlace != (cfgNow.Machine ?? "") || _roleComboLanguage != Localization.Language) PopulateRoleCombo(cfgNow);
        var wantedRoleIndex = s.Mode == "receiver" ? 1 : 0;
        if (_roleCombo.SelectedIndex != wantedRoleIndex)
        {
            _syncingRoleCombo = true;
            try { _roleCombo.SelectedIndex = wantedRoleIndex; } finally { _syncingRoleCombo = false; }
        }
        _sourcePanel.IsVisible = s.Mode == "source";
        _receiverPanel.IsVisible = s.Mode == "receiver";
        _modeCaption.Text = Localization.T(s.Mode == "receiver" ? "mode.receiver_caption" : "mode.source_caption");

        var toastKey = s.Mode + "|" + code;
        if (_lastToastKey is null) _lastToastKey = toastKey;
        else if (_lastToastKey != toastKey)
        {
            if (AgentStatus.IsNotifyState(code))
            {
                if (!holdPending) { _lastToastKey = toastKey; ShowToast(title, "", color); }
            }
            else _lastToastKey = toastKey;
        }

        var showTestMessage = s.Mode == "receiver" && !string.IsNullOrWhiteSpace(s.TestText);
        _testMessageCard.IsVisible = showTestMessage;
        if (showTestMessage)
        {
            _testMessageText.Text = s.TestText;
            _testMessageMeta.Text = Localization.F("message.meta_fmt", s.FromMachine, s.LastTest.ToString("HH:mm:ss"), title);
        }
        if (s.LastTest != DateTime.MinValue && s.LastTest != _lastTestSeen)
        {
            _lastTestSeen = s.LastTest;
            if (s.Mode == "receiver")
            {
                var testText = string.IsNullOrWhiteSpace(s.TestText) ? title : s.TestText;
                ShowToast(testText, s.FromMachine + " · " + s.LastTest.ToString("HH:mm:ss"), color);
                Say(Localization.F("log.received_fmt", s.FromMachine, testText));
            }
        }
        if (_iconColor != color && App.ApplyStatusIcon is not null) { _iconColor = color; App.ApplyStatusIcon(StatusIcon.Create(color)); }
        App.ApplyStatusText?.Invoke(title);
        _logBox.Text = Mask(string.Join(Environment.NewLine, _lines));
    }

    private void Say(string line)
    {
        var role = Localization.T(StatusService.Current.Config.Mode == "receiver" ? "log.role_receiver" : "log.role_source");
        _lines.Insert(0, "[" + DateTime.Now.ToString("HH:mm:ss") + "] [" + role + "] " + line);
        if (_lines.Count > 200) _lines.RemoveAt(_lines.Count - 1);
        _logBox.Text = Mask(string.Join(Environment.NewLine, _lines));
        Program.Log("[" + role + "] " + line);
    }
}
