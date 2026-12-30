/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Windows.Input;

namespace SiaAIStatus.ViewModels;

/// <summary>Строка таблицы адресов приёмников: место, IP/имя, порт и флаг отправки.</summary>
public sealed class ReceiverAddressRowViewModel : ViewModelBase
{
    private string _place = "";
    private string _host = "";
    private string _port = "48850";
    private bool _enabled = true;

    public ICommand? RemoveCommand { get; set; }

    public string Place
    {
        get => _place;
        set => SetProperty(ref _place, value ?? "");
    }

    public string Host
    {
        get => _host;
        set => SetProperty(ref _host, value ?? "");
    }

    public string Port
    {
        get => _port;
        set => SetProperty(ref _port, value ?? "");
    }

    public bool Enabled
    {
        get => _enabled;
        set => SetProperty(ref _enabled, value);
    }
}
