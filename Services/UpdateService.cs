/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using SiaGlobe.UI.Kit.Updates;

namespace SiaAIStatus.Services;

/// <summary>Открывает именной SiaSetup-System-Utilities-SiaGlobe.exe из папки комплекта; сам ничего не скачивает.</summary>
public static class UpdateService
{
    public static SiaSetupLaunchResult Start(bool silent, IAppLogger? log = null)
    {
        _ = silent;
        return SiaSetupLauncher.TryLaunch(AppContext.BaseDirectory, "SiaSetup-System-Utilities-SiaGlobe.exe",
            message => { if (message.StartsWith("запущен", StringComparison.Ordinal)) log?.Info(message); else log?.Warn(message); });
    }
}
