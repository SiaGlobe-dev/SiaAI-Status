/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;

namespace SiaAIStatus.Services;

/// <summary>Открывает универсальный SiaSetup из папки комплекта; сам ничего не скачивает.</summary>
public static class UpdateService
{
    public static bool Start(bool silent, IAppLogger? log = null)
    {
        _ = silent;
        try
        {
            var appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var installDir = Directory.GetParent(appDir)?.FullName ?? appDir;
            var setup = Path.Combine(installDir, "SiaSetup-Utils-SiaGlobe.exe");
            if (!File.Exists(setup))
            {
                log?.Warn("SiaSetup-Utils-SiaGlobe.exe не найден в папке комплекта");
                return false;
            }
            Process.Start(new ProcessStartInfo(setup)
            {
                WorkingDirectory = installDir,
                UseShellExecute = true
            });
            log?.Info("открыт SiaSetup из папки комплекта");
            return true;
        }
        catch (Exception ex)
        {
            log?.Warn("SiaSetup не открыт: " + ex.Message);
            return false;
        }
    }
}
