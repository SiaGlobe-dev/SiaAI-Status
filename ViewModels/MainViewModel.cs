/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using SiaAIStatus.Services;
using SiaGlobe.UI.Kit;

namespace SiaAIStatus.ViewModels;

/// <summary>
/// ViewModel главного окна SiaAI-Status. Хранит состояние статуса OpenCode и DeepSeek Harness,
/// форму связи, журнал и команды; View только отображает свойства и передаёт действия.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private static readonly Regex SecretUrl = new(@"\bhttps?://[^\s,;·)]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SecretIp = new(@"\b\d{1,3}(?:\.\d{1,3}){3}(?:/\d{1,2})?(?::\d{1,5})?\b", RegexOptions.Compiled);

    private readonly SiaUiRuntime _runtime;
    private readonly IAppLogger _log;
    private readonly List<string> _lines = new();

    private string? _lastToastKey;
    private DateTime _lastTestSeen = DateTime.MinValue;
    private string _shownMode = "";
    private string _lastDefaultMessage = "";
    private string _sendNeverText = "";
    private string _firewallNeverText = "";

    private string _statusTitle = "";
    private string _statusColor = "#EF4444";
    private string _leftBadgeText = "OpenCode";
    private string _leftBadgeBackground = "#FDECEC";
    private string _leftBadgeForeground = "#EF4444";
    private string _leftBadgeHint = "";
    private string _rightBadgeText = "DeepSeek Harness";
    private string _rightBadgeBackground = "#FFFFFF";
    private string _rightBadgeForeground = "#1F2A3A";
    private string _rightBadgeHint = "";
    private string _modeCaption = "";
    private bool _isSourceMode = true;
    private bool _isReceiverMode;
    private string[] _roleLabels = Array.Empty<string>();
    private int _selectedRoleIndex;
    private bool _showTestMessage;
    private string _receivedMessageText = "";
    private string _receivedMessageMeta = "";
    private string _sendResultText = "";
    private string _sendResultColorKey = "FlMutedBrush";
    private string _firewallStatusText = "";
    private string _logText = "";
    private string _holdLabel = "";
    private string _mode = "source";

    private string _intervalText = "5";
    private string _machineText = "";
    private string _testMessage = "";
    private string _sourceUrlText = "";
    private string _trustedNetworkText = "";
    private int _holdSec;

    public MainViewModel(SiaUiRuntime runtime, IAppLogger? log = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _log = log ?? new StatusLogger();

        SaveApplyCommand = new RelayCommand(() => ApplyConfig(verifyReceiverAfterSave: true));
        SendNowCommand = new RelayCommand(SendTestNow);
        CheckPingCommand = new RelayCommand(() => _ = CheckPingAsync());
        AddReceiverCommand = new RelayCommand(AddReceiver);
        ClearLogCommand = new RelayCommand(ClearLog);
        AutoSetupCommand = new RelayCommand(AutoSetup);
        SendExternalIpCommand = new RelayCommand(() => _ = SendExternalIpAsync());
        OpenPortCommand = new RelayCommand(() => _ = OpenPortAsync());
        AllowProgramCommand = new RelayCommand(() => _ = AllowProgramAsync());

        _lastDefaultMessage = Localization.T("test.default");
        _sendNeverText = Localization.T("source.send_never");
        _firewallNeverText = Localization.T("firewall.never");
        _sendResultText = _sendNeverText;
        _firewallStatusText = _firewallNeverText;
        LoadConfigCore(notifyRows: false);
        SyncSensitiveFromRuntime();
        Refresh();
    }

    public event Action? FormReloaded;
    public event Action? RowsChanged;
    public event Action<string, string, bool>? ToastRequested;

    // ------------------------------------------------------------------ команды
    public ICommand SaveApplyCommand { get; }
    public ICommand SendNowCommand { get; }
    public ICommand CheckPingCommand { get; }
    public ICommand AddReceiverCommand { get; }
    public ICommand ClearLogCommand { get; }
    public ICommand AutoSetupCommand { get; }
    public ICommand SendExternalIpCommand { get; }
    public ICommand OpenPortCommand { get; }
    public ICommand AllowProgramCommand { get; }

    // ------------------------------------------------------------------ состояние для View
    public string StatusTitle { get => _statusTitle; private set => _statusTitle = value; }
    public string StatusColorHex { get => _statusColor; private set => _statusColor = value; }
    public string LeftBadgeText { get => _leftBadgeText; private set => _leftBadgeText = value; }
    public string LeftBadgeBackground { get => _leftBadgeBackground; private set => _leftBadgeBackground = value; }
    public string LeftBadgeForeground { get => _leftBadgeForeground; private set => _leftBadgeForeground = value; }
    public string LeftBadgeHint { get => _leftBadgeHint; private set => _leftBadgeHint = value; }
    public string RightBadgeText { get => _rightBadgeText; private set => _rightBadgeText = value; }
    public string RightBadgeBackground { get => _rightBadgeBackground; private set => _rightBadgeBackground = value; }
    public string RightBadgeForeground { get => _rightBadgeForeground; private set => _rightBadgeForeground = value; }
    public string RightBadgeHint { get => _rightBadgeHint; private set => _rightBadgeHint = value; }
    public string ModeCaption { get => _modeCaption; private set => _modeCaption = value; }
    public bool IsSourceMode { get => _isSourceMode; private set => _isSourceMode = value; }
    public bool IsReceiverMode { get => _isReceiverMode; private set => _isReceiverMode = value; }
    public string[] RoleLabels { get => _roleLabels; private set => _roleLabels = value; }
    public int SelectedRoleIndex { get => _selectedRoleIndex; private set => _selectedRoleIndex = value; }
    public bool ShowTestMessage { get => _showTestMessage; private set => _showTestMessage = value; }
    public string ReceivedMessageText { get => _receivedMessageText; private set => _receivedMessageText = value; }
    public string ReceivedMessageMeta { get => _receivedMessageMeta; private set => _receivedMessageMeta = value; }
    public string SendResultText { get => _sendResultText; private set => _sendResultText = value; }
    public string SendResultColorKey { get => _sendResultColorKey; private set => _sendResultColorKey = value; }
    public string FirewallStatusText { get => _firewallStatusText; private set => _firewallStatusText = value; }
    public string LogText { get => _logText; private set => _logText = value; }
    public string HoldLabel { get => _holdLabel; private set => _holdLabel = value; }
    public string Mode { get => _mode; private set => _mode = value; }
    public bool SensitiveHidden => StatusService.Current.Config.HideIp;

    public ObservableCollection<ReceiverAddressRowViewModel> ReceiverRows { get; } = new();

    // Поля формы: View синхронизирует их при вводе и перечитывает по FormReloaded.
    public string IntervalText { get => _intervalText; set => _intervalText = value ?? ""; }
    public string MachineText { get => _machineText; set => _machineText = value ?? ""; }
    public string TestMessage { get => _testMessage; set => _testMessage = value ?? ""; }
    public string SourceUrlText { get => _sourceUrlText; set => _sourceUrlText = value ?? ""; }
    public string TrustedNetworkText { get => _trustedNetworkText; set => _trustedNetworkText = value ?? ""; }

    public int HoldSec
    {
        get => _holdSec;
        set
        {
            int clamped = Math.Clamp(value, 0, 10);
            if (_holdSec == clamped) return;
            _holdSec = clamped;
            HoldLabel = Localization.T("hold.instant");
            if (clamped > 0) HoldLabel = Localization.F("hold.sec_fmt", clamped);
            NotifyStateChanged();
        }
    }

    // ------------------------------------------------------------------ загрузка формы и настройки
    private void LoadConfigCore(bool notifyRows)
    {
        var cfg = StatusService.Current.Config;
        cfg.NormalizeReceiverAddresses();
        RebuildRows(cfg, notifyRows);
        SourceUrlText = cfg.SourceUrl;
        TrustedNetworkText = cfg.TrustedNetwork;
        IntervalText = cfg.IntervalSec.ToString();
        MachineText = cfg.Machine;
        _lastDefaultMessage = Localization.T("test.default");
        TestMessage = _lastDefaultMessage;
        HoldSec = Math.Clamp(cfg.NotifyHoldSec, 0, 10);
        HoldLabel = HoldSec <= 0 ? Localization.T("hold.instant") : Localization.F("hold.sec_fmt", HoldSec);
        if (notifyRows) FormReloaded?.Invoke();
    }

    public void ReloadConfigForm()
    {
        LoadConfigCore(notifyRows: true);
        NotifyStateChanged();
    }

    private void RebuildRows(AppConfig cfg, bool notify)
    {
        ReceiverRows.Clear();
        if (cfg.ReceiverAddresses.Count == 0)
        {
            ReceiverRows.Add(CreateRow("", "48850", "", true));
        }
        else
        {
            foreach (var address in cfg.ReceiverAddresses)
            {
                var (host, port) = SplitReceiverAddress(address.Url);
                ReceiverRows.Add(CreateRow(host, port, address.Place ?? "", address.Enabled));
            }
        }
        if (notify) RowsChanged?.Invoke();
    }

    private ReceiverAddressRowViewModel CreateRow(string host, string port, string place, bool enabled)
    {
        var row = new ReceiverAddressRowViewModel
        {
            Place = place,
            Host = host,
            Port = port,
            Enabled = enabled,
        };
        row.RemoveCommand = new RelayCommand(() => RemoveReceiver(row));
        return row;
    }

    private void AddReceiver()
    {
        ReceiverRows.Add(CreateRow("", "48850", "", true));
        RowsChanged?.Invoke();
        NotifyStateChanged();
    }

    private void RemoveReceiver(ReceiverAddressRowViewModel row)
    {
        if (!ReceiverRows.Remove(row)) return;
        RowsChanged?.Invoke();
        NotifyStateChanged();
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

    private static string ReceiverUrlFromFields(ReceiverAddressRowViewModel row)
    {
        var host = (row.Host ?? "").Trim();
        var portText = (row.Port ?? "").Trim();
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
        foreach (var row in ReceiverRows)
        {
            var url = ReceiverUrlFromFields(row);
            if (url.Length == 0) continue;
            list.Add(new ReceiverAddress { Place = (row.Place ?? "").Trim(), Url = url, Enabled = row.Enabled });
        }
        return list;
    }

    public void SetRoleIndex(int index)
    {
        var mode = index == 1 ? "receiver" : "source";
        if (mode == StatusService.Current.Config.Mode) return;
        var cfg = StatusService.Current.Config;
        cfg.Mode = mode;
        ApplyConfig(verifyReceiverAfterSave: false);
    }

    private void ApplyConfig(bool verifyReceiverAfterSave)
    {
        var cfg = StatusService.Current.Config;
        cfg.ReceiverAddresses = CollectReceiverAddresses();
        cfg.NormalizeReceiverAddresses();
        cfg.SourceUrl = (SourceUrlText ?? "").Trim();
        cfg.TrustedNetwork = (TrustedNetworkText ?? "").Trim();
        cfg.Machine = (MachineText ?? "").Trim();
        cfg.IntervalSec = int.TryParse((IntervalText ?? "").Trim(), out var sec) ? Math.Clamp(sec, 1, 600) : 5;
        cfg.NotifyHoldSec = Math.Clamp(HoldSec, 0, 10);
        cfg.Save();
        RebuildRows(cfg, notify: true);
        SourceUrlText = cfg.SourceUrl;
        TrustedNetworkText = cfg.TrustedNetwork;
        IntervalText = cfg.IntervalSec.ToString();
        MachineText = cfg.Machine;
        HoldSec = cfg.NotifyHoldSec;
        HoldLabel = HoldSec <= 0 ? Localization.T("hold.instant") : Localization.F("hold.sec_fmt", HoldSec);
        FormReloaded?.Invoke();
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

    private void SyncSensitiveFromRuntime()
    {
        bool shown = _runtime.GetOptionValue("showSensitive") is JsonValue value &&
                     value.TryGetValue<bool>(out bool current) && current;
        bool hide = !shown;
        var cfg = StatusService.Current.Config;
        if (cfg.HideIp == hide) return;
        cfg.HideIp = hide;
        cfg.Save();
    }

    public void OnRuntimeChanged()
    {
        SyncSensitiveFromRuntime();
        Refresh();
        NotifyStateChanged();
    }

    public void OnLanguageChanged()
    {
        var newDefault = Localization.T("test.default");
        if (TestMessage == _lastDefaultMessage) TestMessage = newDefault;
        _lastDefaultMessage = newDefault;
        var newSendNever = Localization.T("source.send_never");
        if (SendResultText == _sendNeverText) SendResultText = newSendNever;
        _sendNeverText = newSendNever;
        var newFirewallNever = Localization.T("firewall.never");
        if (FirewallStatusText == _firewallNeverText) FirewallStatusText = newFirewallNever;
        _firewallNeverText = newFirewallNever;
        Refresh();
        NotifyStateChanged();
    }

    // ------------------------------------------------------------------ действия
    private void SendTestNow()
    {
        if (StatusService.Current.Config.Mode == "receiver")
        {
            Say(Localization.T("source.receiver_only"));
            return;
        }
        SendTestMessageNow();
    }

    private void SendTestMessageNow()
    {
        var message = (TestMessage ?? "").Trim();
        if (message.Length == 0)
        {
            message = Localization.T("test.default");
            TestMessage = message;
            FormReloaded?.Invoke();
        }
        Say(Localization.F("source.send_started_fmt", message));
        SetResult(Localization.F("source.send_started_fmt", message));
        _ = SendTestAsync(message);
    }

    private async Task SendTestAsync(string message)
    {
        try
        {
            var note = await Task.Run(() => StatusService.Current.SendNow(true, message));
            var stamp = DateTime.Now.ToString("HH:mm:ss");
            if (note.StartsWith("ok", StringComparison.Ordinal))
            {
                var who = note.Length > 3 ? Localization.F("source.accepted_fmt", note[3..]) : "";
                var text = Localization.F("source.send_ok_fmt", stamp, who);
                SetResult(text, ok: true);
                RaiseToast();
                Say(text);
            }
            else
            {
                var text = Localization.F("source.not_sent_fmt", stamp, note);
                SetResult(text, error: true);
                RaiseToast();
                Say(text);
            }
        }
        catch (Exception ex)
        {
            var error = ex.GetBaseException().Message;
            if (string.IsNullOrWhiteSpace(error)) error = Localization.T("common.unknown_error");
            var text = Localization.F("source.not_sent_simple_fmt", error);
            SetResult(text, error: true);
            Say(text);
        }
    }

    private void SetResult(string text, bool ok = false, bool error = false)
    {
        SendResultText = text;
        SendResultColorKey = error ? "FlAlarmBrush" : ok ? "FlGreenBrush" : "FlMutedBrush";
        NotifyStateChanged();
    }

    private async Task CheckPingAsync()
    {
        var url = StatusService.Current.PeerUrl();
        if (string.IsNullOrWhiteSpace(url))
        {
            Say(Localization.T("ping.need_peer"));
            return;
        }
        var port = StatusService.Current.Config.Port;
        Say(Localization.F("ping.checking_fmt", url));
        try
        {
            var result = await Task.Run(() => NetCheck.Check(url, port));
            Say(result);
        }
        catch (Exception ex)
        {
            Say(Localization.F("ping.failed_fmt", ex.GetBaseException().Message));
        }
    }

    private async Task SendExternalIpAsync()
    {
        if (StatusService.Current.Config.Mode != "receiver")
        {
            Say(Localization.T("ip.receiver_only"));
            return;
        }
        Say(Localization.T("ip.learning"));
        try
        {
            var text = await Task.Run(() =>
            {
                var ip = NetScan.ExternalIp();
                if (ip.Length == 0) return Localization.T("ip.learn_failed");
                var result = StatusService.Current.ReportExternalIp(ip);
                return result == "ok"
                    ? Localization.F("ip.sent_fmt", ip)
                    : Localization.F("ip.not_delivered_fmt", ip, result);
            });
            Say(text);
        }
        catch (Exception ex)
        {
            Say(Localization.F("ip.error_fmt", ex.GetBaseException().Message));
        }
    }

    private void AutoSetup()
    {
        var text = StatusService.Current.AutoConfigureReceiver();
        LoadConfigCore(notifyRows: true);
        Refresh();
        Say(text);
    }

    private async Task OpenPortAsync()
    {
        var port = StatusService.Current.Config.Port;
        FirewallStatusText = Localization.F("firewall.opening_fmt", port);
        NotifyStateChanged();
        try
        {
            var text = await Firewall.AllowPortAsync(port);
            FirewallStatusText = text;
            Say(text);
        }
        catch (Exception ex)
        {
            var text = Localization.F("status.error_fmt", ex.GetBaseException().Message);
            FirewallStatusText = text;
            Say(text);
        }
    }

    private async Task AllowProgramAsync()
    {
        var exe = Environment.ProcessPath ?? System.IO.Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.exe");
        FirewallStatusText = Localization.T("firewall.allowing");
        NotifyStateChanged();
        try
        {
            var text = await Firewall.AllowExeAsync(exe);
            FirewallStatusText = text;
            Say(text);
        }
        catch (Exception ex)
        {
            var text = Localization.F("status.error_fmt", ex.GetBaseException().Message);
            FirewallStatusText = text;
            Say(text);
        }
    }

    private void ClearLog()
    {
        _lines.Clear();
        LogText = "";
        Say(Localization.T("log.cleared"));
    }

    public string? CheckUpdatesFromHeader()
    {
        Say(Localization.T("source.update_checking"));
        bool started = UpdateService.Start(silent: false, _log);
        return started ? Localization.T("settings.update_started") : Localization.T("settings.update_missing");
    }

    // ------------------------------------------------------------------ отрисовка состояния
    public void Refresh()
    {
        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var working = code == "working";
        StatusTitle = AgentStatus.Label(code);
        StatusColorHex = AgentStatus.Color(code);
        Mode = s.Mode;

        var openWorking = s.OpenCodeWorking;
        var openModel = (s.OpenCodeModel ?? "").Trim();
        LeftBadgeText = openModel.Length > 0 ? Localization.F("channel.label_fmt", AgentChannel.OpenCodeLabel, openModel) : AgentChannel.OpenCodeLabel;
        LeftBadgeBackground = openWorking ? AgentStatus.Soft("working") : AgentStatus.Soft("idle");
        LeftBadgeForeground = openWorking ? AgentStatus.Color("working") : AgentStatus.Color("idle");
        LeftBadgeHint = Localization.T(openWorking ? "channel.opencode_working_tip" : "channel.opencode_idle_tip");

        var deepSeekState = s.DeepSeekWorking ? "working" : "idle";
        var deepSeekBadge = AgentChannel.Badge(deepSeekState, s.DeepSeekProvider, s.DeepSeekModel,
            AgentChannel.DeepSeekHarnessId, AgentChannel.DeepSeekHarnessLabel);
        RightBadgeText = deepSeekBadge.Text;
        RightBadgeBackground = deepSeekBadge.Background;
        RightBadgeForeground = deepSeekBadge.Foreground;
        RightBadgeHint = deepSeekBadge.Hint;

        if (_shownMode != s.Mode)
        {
            _shownMode = s.Mode;
            _log.Info(Localization.T(s.Mode == "receiver" ? "log.role_receiver_fmt" : "log.role_source_fmt"));
        }

        var cfgNow = StatusService.Current.Config;
        var place = (cfgNow.Machine ?? "").Trim();
        string Label(string key)
        {
            var role = Localization.T(key);
            return place.Length > 0 ? role + " · " + place : role;
        }
        RoleLabels = new[] { Label("role.source"), Label("role.receiver") };
        SelectedRoleIndex = s.Mode == "receiver" ? 1 : 0;

        IsSourceMode = s.Mode == "source";
        IsReceiverMode = s.Mode == "receiver";
        ModeCaption = Localization.T(s.Mode == "receiver" ? "mode.receiver_caption" : "mode.source_caption");

        var toastKey = s.Mode + "|" + code;
        if (_lastToastKey is null) _lastToastKey = toastKey;
        else if (_lastToastKey != toastKey)
        {
            if (AgentStatus.IsNotifyState(code))
            {
                if (!s.HoldPending)
                {
                    _lastToastKey = toastKey;
                    RaiseToast();
                }
            }
            else _lastToastKey = toastKey;
        }

        ShowTestMessage = s.Mode == "receiver" && !string.IsNullOrWhiteSpace(s.TestText);
        if (ShowTestMessage)
        {
            ReceivedMessageText = s.TestText;
            ReceivedMessageMeta = Localization.F("message.meta_fmt", s.FromMachine, s.LastTest.ToString("HH:mm:ss"), StatusTitle);
        }

        if (s.LastTest != DateTime.MinValue && s.LastTest != _lastTestSeen)
        {
            _lastTestSeen = s.LastTest;
            if (s.Mode == "receiver")
            {
                var testText = string.IsNullOrWhiteSpace(s.TestText) ? StatusTitle : s.TestText;
                RaiseToast();
                Say(Localization.F("log.received_fmt", s.FromMachine, testText));
            }
        }

        LogText = Mask(string.Join(Environment.NewLine, _lines));
        HoldLabel = HoldSec <= 0 ? Localization.T("hold.instant") : Localization.F("hold.sec_fmt", HoldSec);
        NotifyStateChanged();
    }

    private void RaiseToast()
    {
        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var provider = (s.Provider ?? "").Trim();
        var model = (s.Model ?? "").Trim();
        var channel = provider.Length > 0 && model.Length > 0
            ? provider + " - " + model
            : provider.Length > 0 ? provider : model.Length > 0 ? model : "—";
        var status = AgentStatus.Label(code);
        ToastRequested?.Invoke(status, channel, code == "working");
    }

    private void Say(string line)
    {
        var role = Localization.T(StatusService.Current.Config.Mode == "receiver" ? "log.role_receiver" : "log.role_source");
        _lines.Insert(0, "[" + DateTime.Now.ToString("HH:mm:ss") + "] [" + role + "] " + line);
        if (_lines.Count > 200) _lines.RemoveAt(_lines.Count - 1);
        LogText = Mask(string.Join(Environment.NewLine, _lines));
        _log.Info("[" + role + "] " + line);
        NotifyStateChanged();
    }

    private string Mask(string text)
    {
        if (!StatusService.Current.Config.HideIp || string.IsNullOrEmpty(text)) return text;
        return SecretIp.Replace(SecretUrl.Replace(text, "********"), "********");
    }

    private void NotifyStateChanged() => OnPropertyChanged(string.Empty);
}
