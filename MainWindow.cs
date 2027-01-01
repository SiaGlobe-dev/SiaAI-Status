/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaAIStatus.Services;
using SiaAIStatus.ViewModels;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Controls;
using SiaGlobe.UI.Kit.Icons;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Updates;
using SiaGlobe.UI.Kit.Windows;

namespace SiaAIStatus;

/// <summary>
/// SiaAI-Status на SiaGlobe.UI.Kit. Главное окно (View): только разметка, привязки к
/// MainViewModel и передача действий. Состояние, формы и сеть живут в ViewModel и Services.
/// </summary>
public sealed class MainWindow : SiaShellWindow
{
    private readonly SiaUiRuntime _runtime;
    private readonly MainViewModel _vm;
    private readonly SiaPrivacyToggle _privacyToggle;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly StatusToast _toast = new();
    private readonly List<(Button Button, string Key)> _localizedButtons = new();
    private readonly List<(TextBox Box, string Key)> _watermarks = new();
    private readonly List<(Control Control, string Key)> _tooltips = new();
    private readonly List<ReceiverAddressEditor> _receiverAddressRows = new();

    private string _iconColor = "";
    private bool _allowClose;
    private bool _syncingRoleCombo;
    private bool _syncingForm;

    private Border _statusCard = null!;
    private TextBlock _statusText = null!;
    private Border _leftBadge = null!;
    private TextBlock _leftBadgeLine = null!;
    private Border _rightBadge = null!;
    private TextBlock _rightBadgeLine = null!;
    private TextBlock _modeCaption = null!;
    private SiaThemeCard _testMessageCard = null!;
    private TextBlock _testMessageText = null!;
    private TextBlock _testMessageMeta = null!;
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
        public ReceiverAddressRowViewModel Row { get; set; } = null!;
        public Grid Root { get; set; } = null!;
        public TextBox PlaceBox { get; set; } = null!;
        public TextBox HostBox { get; set; } = null!;
        public TextBox PortBox { get; set; } = null!;
        public CheckBox EnabledBox { get; set; } = null!;
        public Button RemoveButton { get; set; } = null!;
    }

    public MainWindow(SiaUiRuntime runtime, MainViewModel vm) : base(runtime)
    {
        _runtime = runtime;
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm;
        _privacyToggle = new SiaPrivacyToggle(runtime);
        SetHeaderRight(_privacyToggle);

        BuildInterface();
        _vm.FormReloaded += OnFormReloaded;
        _vm.RowsChanged += OnRowsChanged;
        _vm.ToastRequested += OnToastRequested;
        _vm.PropertyChanged += OnViewModelPropertyChanged;
        Localization.LanguageChanged += OnLanguageChanged;
        _timer.Tick += (_, _) => _vm.Refresh();
        _timer.Start();

        Opened += (_, _) =>
        {
            KeepBodyInsideShell();
            if (_runtime.State.OpenMaximized && WindowState != WindowState.Maximized) WindowState = WindowState.Maximized;
            ApplyFormFromVm();
            RebuildReceiverRows();
            ApplyVmState();
            _vm.Refresh();
        };
        Closing += OnWindowClosing;
        Closed += (_, _) =>
        {
            _timer.Stop();
            _vm.FormReloaded -= OnFormReloaded;
            _vm.RowsChanged -= OnRowsChanged;
            _vm.ToastRequested -= OnToastRequested;
            _vm.PropertyChanged -= OnViewModelPropertyChanged;
            Localization.LanguageChanged -= OnLanguageChanged;
            try { _privacyToggle.Dispose(); } catch { }
        };

        ApplyLocalizedControls();
        ApplyFormFromVm();
        RebuildReceiverRows();
        ApplyVmState();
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

    private Border BuildBadge(out TextBlock line, HorizontalAlignment align)
    {
        var badge = new Border
        {
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 9),
            MaxWidth = 520,
        }.Themed(Border.CornerRadiusProperty, "FlButtonRadius");
        line = Fonts.Add(new TextBlock { FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }, 20);
        badge.Child = line;
        return badge;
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
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 18 };
        _leftBadge = BuildBadge(out _leftBadgeLine, HorizontalAlignment.Left);
        Grid.SetColumn(_leftBadge, 0);
        grid.Children.Add(_leftBadge);

        _statusText = Fonts.Add(new TextBlock
        {
            FontWeight = FontWeight.Black, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
        }, 44);
        Grid.SetColumn(_statusText, 1);
        grid.Children.Add(_statusText);

        _rightBadge = BuildBadge(out _rightBadgeLine, HorizontalAlignment.Right);
        Grid.SetColumn(_rightBadge, 2);
        grid.Children.Add(_rightBadge);

        _statusCard = new Border { Child = grid, Padding = new Thickness(20, 16, 20, 18), Margin = new Thickness(0, 0, 0, 12) };
        _statusCard.Classes.Add("card");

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
        stack.Children.Add(_statusCard);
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
        _intervalBox.TextChanged += (_, _) => { if (!_syncingForm) _vm.IntervalText = _intervalBox.Text ?? ""; };
        intervalStack.Children.Add(_intervalBox);
        AddColumn(fields, intervalStack, 0);
        var machineStack = new StackPanel { Spacing = 4 };
        machineStack.Children.Add(Caption("source.machine"));
        _machineBox = Field("", 190, maxLength: 80);
        _machineBox.TextChanged += (_, _) => { if (!_syncingForm) _vm.MachineText = _machineBox.Text ?? ""; };
        machineStack.Children.Add(_machineBox);
        AddColumn(fields, machineStack, 1);
        var messageStack = new StackPanel { Spacing = 4 };
        messageStack.Children.Add(Caption("source.test_message"));
        _testMessageBox = Field("", double.NaN, "source.test_message_ph", 200);
        _testMessageBox.TextChanged += (_, _) => { if (!_syncingForm) _vm.TestMessage = _testMessageBox.Text ?? ""; };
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
        _holdSlider.ValueChanged += (_, _) =>
        {
            if (!_syncingForm) _vm.HoldSec = (int)Math.Round(_holdSlider.Value);
        };
        holdStack.Children.Add(_holdSlider);
        AddColumn(fields, holdStack, 3);
        panel.Children.Add(fields);

        var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
        var send = ActionButton("source.send", "primary", (_, _) => _vm.SendNowCommand.Execute(null));
        send.Margin = new Thickness(0, 0, 8, 0);
        var ping = ActionButton("common.check_ping", "ghost", (_, _) => _vm.CheckPingCommand.Execute(null));
        ping.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(send);
        buttons.Children.Add(ping);
        buttons.Children.Add(ActionButton("common.save_apply", "ghost", (_, _) => _vm.SaveApplyCommand.Execute(null)));
        panel.Children.Add(buttons);
        _sendResultText = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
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
        _sourceUrlBox.TextChanged += (_, _) => { if (!_syncingForm) _vm.SourceUrlText = _sourceUrlBox.Text ?? ""; };
        sourceStack.Children.Add(_sourceUrlBox);
        AddColumn(fields, sourceStack, 0);
        var trustStack = new StackPanel { Spacing = 4 };
        trustStack.Children.Add(Caption("receiver.trusted"));
        _trustedBox = Field("", double.NaN, "receiver.trusted_ph");
        _trustedBox.TextChanged += (_, _) => { if (!_syncingForm) _vm.TrustedNetworkText = _trustedBox.Text ?? ""; };
        trustStack.Children.Add(_trustedBox);
        AddColumn(fields, trustStack, 1);
        panel.Children.Add(fields);
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal };
        var auto = ActionButton("receiver.auto_setup", "primary", (_, _) => _vm.AutoSetupCommand.Execute(null));
        auto.Margin = new Thickness(0, 0, 8, 0);
        var sendIp = ActionButton("receiver.send_external", "ghost", (_, _) => _vm.SendExternalIpCommand.Execute(null));
        sendIp.Margin = new Thickness(0, 0, 8, 0);
        var ping = ActionButton("common.check_ping", "ghost", (_, _) => _vm.CheckPingCommand.Execute(null));
        ping.Margin = new Thickness(0, 0, 8, 0);
        buttons.Children.Add(auto);
        buttons.Children.Add(sendIp);
        buttons.Children.Add(ping);
        buttons.Children.Add(ActionButton("common.save_apply", "ghost", (_, _) => _vm.SaveApplyCommand.Execute(null)));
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
        var openPort = ActionButton("firewall.open_port", "ghost", (_, _) => _vm.OpenPortCommand.Execute(null));
        openPort.Margin = new Thickness(0, 0, 8, 0);
        firewallButtons.Children.Add(openPort);
        firewallButtons.Children.Add(ActionButton("firewall.allow_program", "ghost", (_, _) => _vm.AllowProgramCommand.Execute(null)));
        firewall.Children.Add(firewallButtons);
        _firewallStatusText = Fonts.Add(new TextBlock { TextWrapping = TextWrapping.Wrap }, 15)
            .Themed(TextBlock.ForegroundProperty, "FlMutedBrush");
        firewall.Children.Add(_firewallStatusText);
        AddColumn(grid, Card(firewall, 0), 0);

        var logPanel = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 8 };
        var logHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        AddColumn(logHead, Heading("log.title"), 0);
        var clear = ActionButton("ui.clear", "ghost", (_, _) => _vm.ClearLogCommand.Execute(null));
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

    // ---------------------------------------------------------------- привязка к ViewModel

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) ApplyVmState();
        else Dispatcher.UIThread.Post(ApplyVmState);
    }

    private void OnFormReloaded()
    {
        if (Dispatcher.UIThread.CheckAccess()) ApplyFormFromVm();
        else Dispatcher.UIThread.Post(ApplyFormFromVm);
    }

    private void OnRowsChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) RebuildReceiverRows();
        else Dispatcher.UIThread.Post(RebuildReceiverRows);
    }

    private void OnToastRequested(string status, string channel, bool working)
    {
        _toast.ShowStatus(status, channel, working);
    }

    private void ApplyFormFromVm()
    {
        _syncingForm = true;
        try
        {
            _sourceUrlBox.Text = _vm.SourceUrlText;
            _trustedBox.Text = _vm.TrustedNetworkText;
            _intervalBox.Text = _vm.IntervalText;
            _machineBox.Text = _vm.MachineText;
            _testMessageBox.Text = _vm.TestMessage;
            _holdSlider.Value = Math.Clamp(_vm.HoldSec, 0, 10);
        }
        finally { _syncingForm = false; }
        ApplySecrets();
    }

    private void ApplyVmState()
    {
        if (_statusText is null) return;
        _statusText.Text = _vm.StatusTitle;
        _statusText.Foreground = new SolidColorBrush(Color.Parse(_vm.StatusColorHex));

        _leftBadgeLine.Text = _vm.LeftBadgeText;
        _leftBadge.Background = new SolidColorBrush(Color.Parse(_vm.LeftBadgeBackground));
        _leftBadge.BorderBrush = new SolidColorBrush(Color.Parse(_vm.LeftBadgeForeground));
        _leftBadgeLine.Foreground = new SolidColorBrush(Color.Parse(_vm.LeftBadgeForeground));
        ToolTip.SetTip(_leftBadge, _vm.LeftBadgeHint);

        _rightBadgeLine.Text = _vm.RightBadgeText;
        _rightBadge.Background = new SolidColorBrush(Color.Parse(_vm.RightBadgeBackground));
        _rightBadge.BorderBrush = new SolidColorBrush(Color.Parse(_vm.RightBadgeForeground));
        _rightBadgeLine.Foreground = new SolidColorBrush(Color.Parse(_vm.RightBadgeForeground));
        ToolTip.SetTip(_rightBadge, _vm.RightBadgeHint);

        _modeCaption.Text = _vm.ModeCaption;
        _sourcePanel.IsVisible = _vm.IsSourceMode;
        _receiverPanel.IsVisible = _vm.IsReceiverMode;

        var labels = _vm.RoleLabels;
        if (_roleCombo.ItemsSource is not string[] current || !current.SequenceEqual(labels))
            _roleCombo.ItemsSource = labels;
        if (_roleCombo.SelectedIndex != _vm.SelectedRoleIndex)
        {
            _syncingRoleCombo = true;
            try { _roleCombo.SelectedIndex = _vm.SelectedRoleIndex; }
            finally { _syncingRoleCombo = false; }
        }

        _testMessageCard.IsVisible = _vm.ShowTestMessage;
        _testMessageText.Text = _vm.ReceivedMessageText;
        _testMessageMeta.Text = _vm.ReceivedMessageMeta;

        _sendResultText.Text = _vm.SendResultText;
        _sendResultText.Foreground = (IBrush?)Application.Current?.Resources[_vm.SendResultColorKey] ?? Brushes.Gray;
        _firewallStatusText.Text = _vm.FirewallStatusText;
        if (_logBox.Text != _vm.LogText) _logBox.Text = _vm.LogText;
        _holdValueText.Text = _vm.HoldLabel;
        if (Math.Abs(_holdSlider.Value - _vm.HoldSec) > 0.01 && !_syncingForm)
        {
            _syncingForm = true;
            try { _holdSlider.Value = Math.Clamp(_vm.HoldSec, 0, 10); }
            finally { _syncingForm = false; }
        }

        ApplySecrets();
        if (_iconColor != _vm.StatusColorHex && App.ApplyStatusIcon is not null)
        {
            _iconColor = _vm.StatusColorHex;
            App.ApplyStatusIcon(StatusIcon.Create(_vm.StatusColorHex));
        }
        App.ApplyStatusText?.Invoke(_vm.StatusTitle);
    }

    private void RebuildReceiverRows()
    {
        var oldControls = new HashSet<Control>();
        foreach (var editor in _receiverAddressRows)
        {
            oldControls.Add(editor.PlaceBox);
            oldControls.Add(editor.HostBox);
            oldControls.Add(editor.PortBox);
            oldControls.Add(editor.RemoveButton);
        }
        _watermarks.RemoveAll(x => oldControls.Contains(x.Box));
        _tooltips.RemoveAll(x => oldControls.Contains(x.Control));

        _receiverRowsPanel.Children.Clear();
        _receiverAddressRows.Clear();

        foreach (var rowVm in _vm.ReceiverRows)
        {
            var place = Field(rowVm.Place, maxLength: 80, watermarkKey: "source.receiver_place_ph");
            var hostBox = Field(rowVm.Host, watermarkKey: "source.receiver_host_ph");
            var portBox = Field(rowVm.Port, 90, "source.receiver_port_ph", 5);
            portBox.HorizontalContentAlignment = HorizontalAlignment.Center;
            var enabled = new CheckBox
            {
                IsChecked = rowVm.Enabled, IsThreeState = false,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            place.TextChanged += (_, _) => { if (!_syncingForm) rowVm.Place = place.Text ?? ""; };
            hostBox.TextChanged += (_, _) => { if (!_syncingForm) rowVm.Host = hostBox.Text ?? ""; };
            portBox.TextChanged += (_, _) => { if (!_syncingForm) rowVm.Port = portBox.Text ?? ""; };
            enabled.Click += (_, _) => { if (!_syncingForm) rowVm.Enabled = enabled.IsChecked == true; };

            var remove = new Button { Content = "×", MinHeight = 34, Padding = new Thickness(8, 2) };
            remove.Classes.Add("ghost");
            remove.Click += (_, _) => rowVm.RemoveCommand?.Execute(null);
            _tooltips.Add((remove, "source.remove_receiver_tip"));
            ToolTip.SetTip(remove, Localization.T("source.remove_receiver_tip"));

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,3*,90,88,42"), ColumnSpacing = 8 };
            AddColumn(grid, place, 0);
            AddColumn(grid, hostBox, 1);
            AddColumn(grid, portBox, 2);
            AddColumn(grid, enabled, 3);
            AddColumn(grid, remove, 4);
            var editor = new ReceiverAddressEditor
            {
                Row = rowVm, Root = grid, PlaceBox = place, HostBox = hostBox,
                PortBox = portBox, EnabledBox = enabled, RemoveButton = remove,
            };
            _receiverAddressRows.Add(editor);
            _receiverRowsPanel.Children.Add(grid);
        }

        ApplySecrets();
    }

    private void OnAddReceiverClick(object? sender, RoutedEventArgs e)
    {
        _vm.AddReceiverCommand.Execute(null);
        Dispatcher.UIThread.Post(() =>
        {
            if (_receiverAddressRows.Count > 0) _receiverAddressRows[^1].PlaceBox.Focus();
        }, DispatcherPriority.Background);
    }

    private void OnRoleSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingRoleCombo) return;
        _vm.SetRoleIndex(_roleCombo.SelectedIndex);
    }

    private void ApplySecrets()
    {
        bool hidden = _vm.SensitiveHidden;
        string tipKey = hidden ? "header.hide_ip_tip_on" : "header.hide_ip_tip_off";
        foreach (var box in new[] { _sourceUrlBox, _trustedBox })
        {
            if (box is null) continue;
            box.PasswordChar = hidden ? '*' : '\0';
            box.IsReadOnly = hidden;
            ToolTip.SetTip(box, Localization.T(tipKey));
        }
        foreach (var editor in _receiverAddressRows)
        {
            foreach (var box in new[] { editor.HostBox, editor.PortBox })
            {
                box.PasswordChar = hidden ? '*' : '\0';
                box.IsReadOnly = hidden;
                ToolTip.SetTip(box, Localization.T(tipKey));
            }
        }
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
        _vm.AnnounceUpdateCheck();
        SiaSetupLaunchResult launch = UpdateService.Start(silent: false, _vm.UpdateLog);
        if (launch.Started) return Localization.T("settings.update_started");
        _ = SiaUpdateNoticeWindow.ShowAsync(this, _runtime, launch);
        return SiaUpdateNoticeWindow.Message(_runtime, launch);
    }

    /// <summary>Применить актуальный режим приватности к полям и журналу после смены опции ядра.</summary>
    public void RefreshHideIp()
    {
        ApplySecrets();
        ApplyVmState();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        Hide();
        ShowInTaskbar = false;
    }

    public void AllowClose() => _allowClose = true;

    protected override void OnRuntimeChanged()
    {
        base.OnRuntimeChanged();
        if (_statusText is null || _vm is null) return;
        _vm.OnRuntimeChanged();
        ApplyLocalizedControls();
        _toast.RefreshTheme();
        ApplyVmState();
    }

    private void OnLanguageChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) ApplyLanguageChange();
        else Dispatcher.UIThread.Post(ApplyLanguageChange);
    }

    private void ApplyLanguageChange()
    {
        if (_statusText is null) return;
        ApplyLocalizedControls();
        _vm.OnLanguageChanged();
        ApplyFormFromVm();
        _toast.RefreshTheme();
        ApplyVmState();
    }

    private void ApplyLocalizedControls()
    {
        foreach (var (button, key) in _localizedButtons) button.Content = Localization.T(key);
        foreach (var (box, key) in _watermarks) box.PlaceholderText = Localization.T(key);
        foreach (var (control, key) in _tooltips) ToolTip.SetTip(control, Localization.T(key));
    }
}
