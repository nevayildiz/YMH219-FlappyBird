using System;
using System.Collections.Generic;
using System.IO;
using static FlappyBird.Services.Audio.SoundSynth;

namespace FlappyBird.Services.Audio;

public enum SoundEffect
{
    Flap,
    Score,
    LevelUp,
    Coin,
    Shield,
    ShieldBreak,
    Crash
}

/// <summary>
/// Oyun seslerini yönetir: açılışta WAV dosyalarını üretir, işletim sistemine uygun oynatıcıya
/// yükler ve olaylara göre çalar. Ses çalınamazsa oyun etkilenmez, sadece ses devre dışı kalır.
/// </summary>
public sealed class SoundManager
{
    private readonly ISoundPlayer? _player;
    private bool _failed;

    public SoundManager()
    {
        try
        {
            Dictionary<SoundEffect, string> files = GenerateSoundFiles();
            _player = CreatePlayer(files);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = "Ses dosyaları oluşturulamadı: " + ex.Message;
        }
    }

    public bool IsEnabled { get; set; } = true;

    public bool IsAvailable => _player is not null && !_failed;

    public string? LastError { get; private set; }

    public void Play(SoundEffect effect)
    {
        if (!IsEnabled || !IsAvailable)
        {
            return;
        }

        if (_player is ProcessSoundPlayer { BackgroundError: { } backgroundError })
        {
            Disable("Ses çalınamadı: " + backgroundError.Message);
            return;
        }

        try
        {
            _player!.Play(effect);
        }
        catch (Exception ex)
        {
            Disable("Ses çalınamadı: " + ex.Message);
        }
    }

    private void Disable(string reason)
    {
        _failed = true;
        LastError = reason;
    }

    /// <summary>
    /// İşletim sistemine göre en uygun oynatıcıyı seçer. macOS'ta önce yerel NSSound denenir;
    /// başarısız olursa afplay komutuna geri dönülür.
    /// </summary>
    private ISoundPlayer? CreatePlayer(Dictionary<SoundEffect, string> files)
    {
        var candidates = new List<Func<ISoundPlayer>>();

        if (OperatingSystem.IsMacOS())
        {
            candidates.Add(() => new MacNativeSoundPlayer());
            candidates.Add(() => new ProcessSoundPlayer("afplay"));
        }
        else if (OperatingSystem.IsWindows())
        {
            candidates.Add(() => new WindowsSoundPlayer());
        }
        else if (OperatingSystem.IsLinux())
        {
            candidates.Add(() => new ProcessSoundPlayer("aplay", "-q"));
        }

        foreach (var create in candidates)
        {
            try
            {
                ISoundPlayer player = create();
                foreach (var (effect, path) in files)
                {
                    player.Load(effect, path);
                }

                LastError = null;
                return player;
            }
            catch (Exception ex)
            {
                // Bu oynatıcı çalışmadı, sıradakini dene
                LastError = "Ses oynatıcı başlatılamadı: " + ex.Message;
            }
        }

        LastError ??= "Bu işletim sisteminde ses desteklenmiyor.";
        return null;
    }

    private static Dictionary<SoundEffect, string> GenerateSoundFiles()
    {
        Directory.CreateDirectory(AppPaths.SoundsDirectory);

        var sounds = new Dictionary<SoundEffect, float[]>
        {
            [SoundEffect.Flap] = Tone(380, 760, 0.09, Waveform.Sine, 0.3),

            [SoundEffect.Score] = Concat(
                Tone(880, 880, 0.07, Waveform.Square, 0.15),
                Tone(1320, 1320, 0.12, Waveform.Square, 0.15)),

            [SoundEffect.LevelUp] = Concat(
                Tone(659, 659, 0.08, Waveform.Square, 0.14),
                Tone(784, 784, 0.08, Waveform.Square, 0.14),
                Tone(1047, 1047, 0.08, Waveform.Square, 0.14),
                Tone(1319, 1319, 0.2, Waveform.Square, 0.14)),

            [SoundEffect.Coin] = Concat(
                Tone(988, 988, 0.06, Waveform.Square, 0.14),
                Tone(1319, 1319, 0.2, Waveform.Square, 0.14)),

            [SoundEffect.Shield] = Concat(
                Tone(523, 523, 0.07),
                Tone(659, 659, 0.07),
                Tone(784, 784, 0.07),
                Tone(1047, 1047, 0.16)),

            [SoundEffect.ShieldBreak] = Mix(
                Noise(0.2, 0.25),
                Tone(900, 200, 0.25, Waveform.Square, 0.12)),

            [SoundEffect.Crash] = Concat(
                Mix(Noise(0.12, 0.4), Tone(220, 110, 0.12, Waveform.Square, 0.18)),
                Tone(520, 120, 0.45, Waveform.Sine, 0.3))
        };

        var files = new Dictionary<SoundEffect, string>();
        foreach (var (effect, samples) in sounds)
        {
            string path = Path.Combine(AppPaths.SoundsDirectory, effect.ToString().ToLowerInvariant() + ".wav");
            WriteWav(path, samples);
            files[effect] = path;
        }

        return files;
    }
}
