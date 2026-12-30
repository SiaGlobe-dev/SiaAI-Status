/* MIT License · Copyright (c) 2026 Elena Me · SiaGlobe (SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaAIStatus.Models;

/// <summary>
/// Снимок состояния OpenCode, полученный только из служебного API CLI.
/// Текст переписки и содержимое сообщений сюда не попадают.
/// </summary>
public sealed record OpenCodeActivitySnapshot(
    bool Available,
    bool Working,
    string State,
    string Model,
    string Provider,
    string Detail)
{
    public bool Finished => State == "finished";

    public static OpenCodeActivitySnapshot Off { get; } =
        new(false, false, "off", "", "", "opencode-cli не найден");
}
