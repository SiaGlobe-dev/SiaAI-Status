/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SiaAIStatus.Models;

namespace SiaAIStatus.Services;

/// <summary>
/// Наблюдение за OpenCode через официальный CLI/API запущенного процесса.
/// Использует ту же механику, что SiaActivityWidget: /api/session/active и
/// метаданные сессии /api/session/{id} только ради имени модели. Текст чата,
/// сообщения и заголовки сессий не запрашиваются и не сохраняются.
/// </summary>
public sealed class OpenCodeActivityMonitor : IDisposable
{
    public static OpenCodeActivityMonitor Current { get; } = new();

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FinishedWindow = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan IdleModelProbeWindow = TimeSpan.FromSeconds(30);

    private readonly object _sync = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<string, SessionModel> _sessionModels = new(StringComparer.Ordinal);
    private OpenCodeActivitySnapshot _snapshot = OpenCodeActivitySnapshot.Off;
    private string _cachedModel = "";
    private string _cachedProvider = "";
    private DateTime _lastWorkingAt = DateTime.MinValue;
    private DateTime _lastIdleModelProbe = DateTime.MinValue;
    private string _lastLogged = "";
    private int _started;
    private bool _disposed;
    private volatile bool _ready;

    public OpenCodeActivitySnapshot Snapshot
    {
        get { lock (_sync) return _snapshot; }
    }

    /// <summary>Первый опрос уже завершён — можно использовать снимок в общем статусе.</summary>
    public bool IsReady => _ready;

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        _ = Task.Run(() => RunAsync(_stop.Token));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _stop.Cancel(); } catch { }
        _stop.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            await PollOnceAsync(cancellationToken).ConfigureAwait(false);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await PollOnceAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Нормальная остановка при выходе из программы.
        }
    }

    private async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cliPath = FindRunningCliPath();
            if (cliPath is null)
            {
                Publish(false, false, "off", "", "", "opencode-cli не найден");
                return;
            }

            var activeResponse = await GetApiResponseAsync(cliPath, "/api/session/active", cancellationToken)
                .ConfigureAwait(false);
            if (activeResponse is null || !TryReadActiveSessions(activeResponse, out var activeSessions))
            {
                Publish(true, false, "error", "", "", "API OpenCode не ответил или ответ не разобран");
                return;
            }

            if (activeSessions.Count == 0)
            {
                await EnsureIdleModelAsync(cliPath, cancellationToken).ConfigureAwait(false);
                bool finished;
                lock (_sync)
                {
                    finished = _lastWorkingAt != DateTime.MinValue &&
                               DateTime.UtcNow - _lastWorkingAt <= FinishedWindow;
                }

                Publish(true, false, finished ? "finished" : "idle", "", "",
                    finished ? "ход завершён" : "активных сессий нет");
                return;
            }

            lock (_sync) _lastWorkingAt = DateTime.UtcNow;

            string model = "";
            string provider = "";
            foreach (var session in activeSessions)
            {
                if (session.Id.Length == 0 || session.Id.Length > 128) continue;
                var sessionModel = await ResolveModelAsync(cliPath, session.Id, cancellationToken)
                    .ConfigureAwait(false);
                if (model.Length == 0 && sessionModel.Model.Length > 0)
                {
                    model = sessionModel.Model;
                    provider = sessionModel.Provider;
                }
            }

            Publish(true, true, "working", model, provider, "сессия выполняется");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Нормальная остановка.
        }
        catch (Exception exception) when (
            exception is IOException or InvalidOperationException or NotSupportedException or
                Win32Exception or UnauthorizedAccessException)
        {
            Program.Log("OpenCode: сбой опроса — " + exception.Message);
            Publish(false, false, "error", "", "", "сбой опроса: " + exception.Message);
        }
        finally
        {
            _ready = true;
        }
    }

    private async Task<SessionModel> ResolveModelAsync(
        string cliPath,
        string sessionId,
        CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (_sessionModels.TryGetValue(sessionId, out var cached) && cached.Model.Length > 0)
            {
                return cached;
            }
        }

        var response = await GetApiResponseAsync(
                cliPath,
                "/api/session/" + Uri.EscapeDataString(sessionId),
                cancellationToken)
            .ConfigureAwait(false);
        var found = response is null ? default : TryReadSessionModel(response);
        if (found.Model.Length > 0)
        {
            lock (_sync)
            {
                _sessionModels[sessionId] = found;
                _cachedModel = found.Model;
                _cachedProvider = found.Provider;
                if (_sessionModels.Count > 64) _sessionModels.Clear();
            }
            return found;
        }

        lock (_sync) return new SessionModel(_cachedModel, _cachedProvider);
    }

    private async Task EnsureIdleModelAsync(string cliPath, CancellationToken cancellationToken)
    {
        bool needProbe;
        lock (_sync)
        {
            if (_cachedModel.Length > 0) return;
            needProbe = _lastIdleModelProbe == DateTime.MinValue ||
                        DateTime.UtcNow - _lastIdleModelProbe > IdleModelProbeWindow;
            if (needProbe) _lastIdleModelProbe = DateTime.UtcNow;
        }

        if (!needProbe) return;

        var response = await GetApiResponseAsync(cliPath, "/api/session", cancellationToken)
            .ConfigureAwait(false);
        if (response is null) return;

        var found = TryReadFirstSessionModel(response);
        if (found.Model.Length == 0) return;

        lock (_sync)
        {
            _cachedModel = found.Model;
            _cachedProvider = found.Provider;
        }
    }

    private void Publish(bool available, bool working, string state, string model, string provider, string detail)
    {
        OpenCodeActivitySnapshot next;
        string logLine;
        lock (_sync)
        {
            if (model.Length == 0) model = _cachedModel;
            if (provider.Length == 0) provider = _cachedProvider;
            if (model.Length > 0) _cachedModel = model;
            if (provider.Length > 0) _cachedProvider = provider;
            next = new OpenCodeActivitySnapshot(available, working, state, model, provider, detail);
            bool changed = _snapshot.State != next.State ||
                           _snapshot.Working != next.Working ||
                           _snapshot.Model != next.Model ||
                           _snapshot.Provider != next.Provider ||
                           _snapshot.Available != next.Available;
            _snapshot = next;
            logLine = "OpenCode: " + next.State +
                      (next.Model.Length > 0 ? " · модель " + next.Model : "") +
                      (next.Detail.Length > 0 ? " — " + next.Detail : "");
            if (!changed) return;
            if (_lastLogged == logLine) return;
            _lastLogged = logLine;
        }

        Program.Log(logLine);
    }

    private static string? FindRunningCliPath()
    {
        foreach (var process in Process.GetProcessesByName("opencode-cli"))
        {
            try
            {
                var path = process.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or Win32Exception or NotSupportedException)
            {
                // Процесс мог завершиться, пока читали список.
            }
            finally
            {
                process.Dispose();
            }
        }

        return null;
    }

    private static async Task<string?> GetApiResponseAsync(
        string cliPath,
        string apiPath,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = cliPath,
            WorkingDirectory = Path.GetDirectoryName(cliPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        startInfo.ArgumentList.Add("api");
        startInfo.ArgumentList.Add("get");
        startInfo.ArgumentList.Add(apiPath);

        using var process = new Process { StartInfo = startInfo };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);

        try
        {
            if (!process.Start()) return null;
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = await outputTask.ConfigureAwait(false);
            _ = await errorTask.ConfigureAwait(false);
            return process.ExitCode == 0 ? output : null;
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Короткоживущий клиент API мог уже завершиться.
            }

            if (cancellationToken.IsCancellationRequested) throw;
            return null;
        }
    }

    private static bool TryReadActiveSessions(string response, out List<ActiveSession> sessions)
    {
        sessions = new List<ActiveSession>();
        try
        {
            using var document = JsonDocument.Parse(response);
            if (!document.RootElement.TryGetProperty("data", out var data)) return false;

            if (data.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in data.EnumerateObject())
                {
                    var status = property.Value.ValueKind == JsonValueKind.Object &&
                                 property.Value.TryGetProperty("type", out var type)
                        ? type.GetString() ?? ""
                        : "";
                    sessions.Add(new ActiveSession(property.Name, status));
                }
                return true;
            }

            if (data.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in data.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object ||
                        !item.TryGetProperty("id", out var id) ||
                        id.ValueKind != JsonValueKind.String) continue;
                    var status = item.TryGetProperty("type", out var type) &&
                                 type.ValueKind == JsonValueKind.String
                        ? type.GetString() ?? ""
                        : "";
                    sessions.Add(new ActiveSession(id.GetString() ?? "", status));
                }
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static SessionModel TryReadSessionModel(string response)
    {
        try
        {
            using var document = JsonDocument.Parse(response);
            if (!document.RootElement.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Object) return default;
            return ReadModel(data);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static SessionModel TryReadFirstSessionModel(string response)
    {
        try
        {
            using var document = JsonDocument.Parse(response);
            if (!document.RootElement.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Array) return default;
            foreach (var item in data.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var model = ReadModel(item);
                if (model.Model.Length > 0) return model;
            }
        }
        catch (JsonException)
        {
            // Ответ не разобрался — модель останется пустой до следующего опроса.
        }

        return default;
    }

    private static SessionModel ReadModel(JsonElement item)
    {
        if (!item.TryGetProperty("model", out var model) || model.ValueKind != JsonValueKind.Object)
            return default;
        var id = model.TryGetProperty("id", out var idValue) && idValue.ValueKind == JsonValueKind.String
            ? (idValue.GetString() ?? "").Trim()
            : "";
        var provider = model.TryGetProperty("providerID", out var providerValue) &&
                       providerValue.ValueKind == JsonValueKind.String
            ? (providerValue.GetString() ?? "").Trim()
            : "";
        return new SessionModel(id, provider);
    }

    private readonly record struct ActiveSession(string Id, string Status);
    private readonly record struct SessionModel(string Model, string Provider);
}
