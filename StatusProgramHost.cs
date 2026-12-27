/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.IO;
using SiaGlobe.UI.Kit.Contracts;
using SiaAIStatus.Services;

namespace SiaAIStatus;

/// <summary>Прикладная часть SiaAI-Status для ядра SiaGlobe.UI.Kit: метаданные, тексты и штатная проверка обновлений.</summary>
public sealed class StatusProgramHost : ISiaProgramHost
{
    public string ApplicationId => Program.ProgramId;
    public string Version => AppInfo.Version;
    public string BuildMode => AppInfo.BuildMode;

    public string BuildTime
    {
        get
        {
            try
            {
                string path = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.exe");
                return File.GetLastWriteTime(path).ToString("dd.MM.yyyy HH:mm");
            }
            catch { return "—"; }
        }
    }

    public string BookNumber => "—";

    public string GetText(string key)
    {
        if (key == "app.subtitle")
            return Localization.T(StatusService.Current.Config.Mode == "receiver" ? "app.subtitle_receiver" : "app.subtitle_source");
        if (key == "settings.about_purpose")
            return Localization.T("settings.about_text");
        return Localization.T(key);
    }

    public string FormatText(string key, params object[] args) => Localization.F(key, args);
    public void SetLanguage(string language) => Localization.SetLanguage(language);
    public string PipeName => "sia.ai-status";
    public int CommandCount => 0;
    public event Action<int>? CommandCountChanged { add { } remove { } }

    /// <summary>Штатная иконка ICON-001 в шапке ядра — только проверка обновления через SiaUpdater.</summary>
    public Func<string?>? UpdateCheckHandler { get; set; }

    public string? ExecuteCommand(string command)
        => command == SiaBuiltInCommands.UpdatesCheck ? UpdateCheckHandler?.Invoke() : null;
}
