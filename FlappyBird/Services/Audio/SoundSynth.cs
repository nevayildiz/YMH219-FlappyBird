using System;
using System.IO;
using System.Linq;
using System.Text;

namespace FlappyBird.Services.Audio;

public enum Waveform
{
    Sine,
    Square
}

/// <summary>
/// Basit ses sentezleyici: ton ve gürültü üretip 16-bit mono WAV dosyası olarak yazar.
/// Böylece projeye hazır ses dosyası eklemeye gerek kalmaz.
/// </summary>
public static class SoundSynth
{
    public const int SampleRate = 22050;

    /// <summary>startHz'den endHz'e kayan bir ton üretir (sönümlenen zarfla).</summary>
    public static float[] Tone(double startHz, double endHz, double seconds,
                               Waveform waveform = Waveform.Sine, double volume = 0.3)
    {
        int count = (int)(seconds * SampleRate);
        var samples = new float[count];
        int attack = Math.Max(1, SampleRate / 200); // 5 ms
        double phase = 0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / count;
            double frequency = startHz + (endHz - startHz) * t;
            phase += 2 * Math.PI * frequency / SampleRate;

            double wave = waveform == Waveform.Sine
                ? Math.Sin(phase)
                : Math.Sign(Math.Sin(phase)) * 0.6;

            double envelope = Math.Min(1.0, (double)i / attack) * Math.Pow(1 - t, 1.5);
            samples[i] = (float)(wave * envelope * volume);
        }

        return samples;
    }

    /// <summary>Sönümlenen beyaz gürültü (çarpma sesleri için).</summary>
    public static float[] Noise(double seconds, double volume = 0.3, int seed = 42)
    {
        var random = new Random(seed);
        int count = (int)(seconds * SampleRate);
        var samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            double envelope = Math.Pow(1 - (double)i / count, 2);
            samples[i] = (float)((random.NextDouble() * 2 - 1) * envelope * volume);
        }

        return samples;
    }

    /// <summary>Parçaları art arda ekler.</summary>
    public static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();

    /// <summary>Parçaları üst üste bindirir (aynı anda çalar).</summary>
    public static float[] Mix(params float[][] parts)
    {
        var result = new float[parts.Max(p => p.Length)];
        foreach (float[] part in parts)
        {
            for (int i = 0; i < part.Length; i++)
            {
                result[i] += part[i];
            }
        }

        return result;
    }

    public static void WriteWav(string path, float[] samples)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        const short blockAlign = channels * bitsPerSample / 8;
        int dataSize = samples.Length * blockAlign;

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));

        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);                          // fmt bölümü boyutu
        writer.Write((short)1);                    // PCM
        writer.Write(channels);
        writer.Write(SampleRate);
        writer.Write(SampleRate * blockAlign);     // byte rate
        writer.Write(blockAlign);
        writer.Write(bitsPerSample);

        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);
        foreach (float sample in samples)
        {
            writer.Write((short)(Math.Clamp(sample, -1f, 1f) * short.MaxValue));
        }
    }
}
