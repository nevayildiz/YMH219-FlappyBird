using System;
using System.IO;

namespace FlappyBird.Services;

/// <summary>
/// Uygulamanın veri dosyalarının (skor tablosu, ayarlar, sesler) tutulduğu klasör.
/// macOS: ~/.config/YMH219-FlappyBird   ·   Windows: %APPDATA%\YMH219-FlappyBird
/// </summary>
public static class AppPaths
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "YMH219-FlappyBird");

    public static string SoundsDirectory { get; } = Path.Combine(DataDirectory, "sounds");
}
