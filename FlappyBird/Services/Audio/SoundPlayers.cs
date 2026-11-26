using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace FlappyBird.Services.Audio;

/// <summary>
/// Bir ses dosyasını çalabilen nesnelerin ortak arayüzü.
/// Her işletim sistemi için ayrı bir uygulama (implementation) vardır.
/// </summary>
public interface ISoundPlayer
{
    void Play(string wavFilePath);
}

/// <summary>macOS: sistemle gelen afplay komutunu kullanır.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacSoundPlayer : ISoundPlayer
{
    public void Play(string wavFilePath) => ProcessSound.Start("afplay", wavFilePath);
}

/// <summary>Linux: ALSA ile gelen aplay komutunu kullanır.</summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxSoundPlayer : ISoundPlayer
{
    public void Play(string wavFilePath) => ProcessSound.Start("aplay", "-q", wavFilePath);
}

/// <summary>Windows: winmm.dll içindeki PlaySound fonksiyonunu çağırır.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSoundPlayer : ISoundPlayer
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndFileName = 0x00020000;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(string? sound, nint module, uint flags);

    public void Play(string wavFilePath) => PlaySound(wavFilePath, 0, SndAsync | SndNoDefault | SndFileName);
}

internal static class ProcessSound
{
    public static void Start(string program, params string[] arguments)
    {
        var info = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        // Ses arka planda çalar; süreç tutamacı hemen bırakılır.
        using var process = Process.Start(info);
    }
}
