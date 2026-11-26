using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace FlappyBird.Services.Audio;

/// <summary>
/// Ses efektlerini yükleyip çalabilen nesnelerin ortak arayüzü.
/// Her işletim sistemi için ayrı bir uygulama (implementation) vardır.
/// </summary>
public interface ISoundPlayer
{
    /// <summary>Sesi önceden belleğe yükler (açılışta bir kez çağrılır).</summary>
    void Load(SoundEffect effect, string wavFilePath);

    /// <summary>Sesi çalar. Hızlı olmalı; oyun döngüsünü bekletmemelidir.</summary>
    void Play(SoundEffect effect);
}

/// <summary>
/// macOS: Sesler AppKit'in NSSound sınıfıyla belleğe yüklenir ve aynı süreç içinde çalınır.
/// C#'tan Objective-C nesnelerine libobjc üzerinden P/Invoke ile erişilir.
/// Her ses için yeni bir program başlatmak gerekmediği için oyunda takılma olmaz.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MacNativeSoundPlayer : ISoundPlayer
{
    private const string ObjCLibrary = "/usr/lib/libobjc.A.dylib";
    private const string AppKitLibrary = "/System/Library/Frameworks/AppKit.framework/AppKit";

    private readonly Dictionary<SoundEffect, IntPtr> _sounds = new();
    private readonly IntPtr _nsStringClass;
    private readonly IntPtr _nsSoundClass;
    private readonly IntPtr _selStringWithUtf8;
    private readonly IntPtr _selAlloc;
    private readonly IntPtr _selInitWithFile;
    private readonly IntPtr _selStop;
    private readonly IntPtr _selPlay;

    public MacNativeSoundPlayer()
    {
        _nsSoundClass = objc_getClass("NSSound");
        if (_nsSoundClass == IntPtr.Zero)
        {
            NativeLibrary.Load(AppKitLibrary); // AppKit yüklü değilse yükle
            _nsSoundClass = objc_getClass("NSSound");
        }

        _nsStringClass = objc_getClass("NSString");
        if (_nsSoundClass == IntPtr.Zero || _nsStringClass == IntPtr.Zero)
        {
            throw new PlatformNotSupportedException("NSSound sınıfına erişilemedi.");
        }

        _selStringWithUtf8 = sel_registerName("stringWithUTF8String:");
        _selAlloc = sel_registerName("alloc");
        _selInitWithFile = sel_registerName("initWithContentsOfFile:byReference:");
        _selStop = sel_registerName("stop");
        _selPlay = sel_registerName("play");
    }

    public void Load(SoundEffect effect, string wavFilePath)
    {
        IntPtr path = SendString(_nsStringClass, _selStringWithUtf8, wavFilePath);
        IntPtr sound = Send(_nsSoundClass, _selAlloc);

        // byReference: false → ses verisi hemen belleğe okunur
        sound = SendPointerBool(sound, _selInitWithFile, path, false);
        if (sound == IntPtr.Zero)
        {
            throw new InvalidOperationException($"{wavFilePath} yüklenemedi.");
        }

        _sounds[effect] = sound;
    }

    public void Play(SoundEffect effect)
    {
        if (_sounds.TryGetValue(effect, out IntPtr sound))
        {
            Send(sound, _selStop);   // aynı ses hâlâ çalıyorsa baştan başlat
            Send(sound, _selPlay);
        }
    }

    [DllImport(ObjCLibrary)]
    private static extern IntPtr objc_getClass(string name);

    [DllImport(ObjCLibrary)]
    private static extern IntPtr sel_registerName(string name);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr SendString(IntPtr receiver, IntPtr selector,
                                            [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(ObjCLibrary, EntryPoint = "objc_msgSend")]
    private static extern IntPtr SendPointerBool(IntPtr receiver, IntPtr selector, IntPtr argument,
                                                 [MarshalAs(UnmanagedType.I1)] bool flag);
}

/// <summary>Windows: winmm.dll içindeki PlaySound fonksiyonunu çağırır (zaten asenkron).</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSoundPlayer : ISoundPlayer
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndFileName = 0x00020000;

    private readonly Dictionary<SoundEffect, string> _files = new();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(string? sound, nint module, uint flags);

    public void Load(SoundEffect effect, string wavFilePath) => _files[effect] = wavFilePath;

    public void Play(SoundEffect effect)
    {
        if (_files.TryGetValue(effect, out string? file))
        {
            PlaySound(file, 0, SndAsync | SndNoDefault | SndFileName);
        }
    }
}

/// <summary>
/// Yedek yöntem: her ses için bir komut satırı programı başlatır (macOS: afplay, Linux: aplay).
/// Program başlatmak yavaş olduğu için bu iş arka plandaki bir iş parçacığında yapılır.
/// </summary>
public sealed class ProcessSoundPlayer : ISoundPlayer
{
    private readonly Dictionary<SoundEffect, string> _files = new();
    private readonly string _program;
    private readonly string[] _extraArguments;

    public ProcessSoundPlayer(string program, params string[] extraArguments)
    {
        _program = program;
        _extraArguments = extraArguments;
    }

    /// <summary>Arka planda oluşan hata (ör. program bulunamadı); SoundManager tarafından okunur.</summary>
    public Exception? BackgroundError { get; private set; }

    public void Load(SoundEffect effect, string wavFilePath) => _files[effect] = wavFilePath;

    public void Play(SoundEffect effect)
    {
        if (BackgroundError is not null || !_files.TryGetValue(effect, out string? file))
        {
            return;
        }

        Task.Run(() =>
        {
            try
            {
                var info = new ProcessStartInfo(_program) { UseShellExecute = false, CreateNoWindow = true };
                foreach (string argument in _extraArguments)
                {
                    info.ArgumentList.Add(argument);
                }
                info.ArgumentList.Add(file);

                using var process = Process.Start(info);
            }
            catch (Exception ex)
            {
                BackgroundError = ex;
            }
        });
    }
}
