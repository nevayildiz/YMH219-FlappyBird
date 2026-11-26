using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
/// Oyun seslerini yönetir: ilk açılışta WAV dosyalarını üretir ve işletim sistemine uygun
/// oynatıcıyla çalar. Ses çalınamazsa oyun etkilenmez, sadece ses devre dışı kalır.
/// </summary>
public sealed class SoundManager
{
    private readonly Dictionary<SoundEffect, string> _files = new();
    private readonly ISoundPlayer? _player;
    private volatile bool _failed;

    public SoundManager()
    {
        _player = CreatePlayerForCurrentOs();

        try
        {
            GenerateSoundFiles();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = "Ses dosyaları oluşturulamadı: " + ex.Message;
            _files.Clear();
        }

        if (_player is null)
        {
            LastError = "Bu işletim sisteminde ses desteklenmiyor.";
        }
    }

    public bool IsEnabled { get; set; } = true;

    public bool IsAvailable => _player is not null && _files.Count > 0 && !_failed;

    public string? LastError { get; private set; }

    public void Play(SoundEffect effect)
    {
        if (!IsEnabled || !IsAvailable || !_files.TryGetValue(effect, out string? path))
        {
            return;
        }

        ISoundPlayer player = _player!;
        string file = path;

        // Ses programını başlatmak birkaç milisaniye sürebilir; arayüz donmasın diye
        // bu iş arka plandaki bir iş parçacığında (thread pool) yapılır.
        Task.Run(() =>
        {
            try
            {
                player.Play(file);
            }
            catch (Exception ex)
            {
                // Oynatıcı programı bulunamazsa (ör. afplay/aplay yok) sesi kapat, oyuna devam et.
                _failed = true;
                LastError = "Ses çalınamadı: " + ex.Message;
            }
        });
    }

    private static ISoundPlayer? CreatePlayerForCurrentOs()
    {
        if (OperatingSystem.IsMacOS()) return new MacSoundPlayer();
        if (OperatingSystem.IsWindows()) return new WindowsSoundPlayer();
        if (OperatingSystem.IsLinux()) return new LinuxSoundPlayer();
        return null;
    }

    private void GenerateSoundFiles()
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

        foreach (var (effect, samples) in sounds)
        {
            string path = Path.Combine(AppPaths.SoundsDirectory, effect.ToString().ToLowerInvariant() + ".wav");
            WriteWav(path, samples);
            _files[effect] = path;
        }
    }
}
