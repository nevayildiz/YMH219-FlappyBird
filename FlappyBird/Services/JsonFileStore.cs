using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlappyBird.Services;

/// <summary>
/// Herhangi bir nesneyi JSON dosyasına yazıp okuyan genel (generic) sınıf.
/// Hem skor tablosu hem ayarlar için kullanılır. Dosya hataları uygulamayı çökertmez;
/// hata mesajı <see cref="LastError"/> özelliğinde tutulur.
/// </summary>
public sealed class JsonFileStore<T> where T : class
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public JsonFileStore(string fileName)
    {
        FilePath = Path.Combine(AppPaths.DataDirectory, fileName);
    }

    public string FilePath { get; }

    public string? LastError { get; private set; }

    /// <returns>Dosya yoksa veya okunamazsa null.</returns>
    public T? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            string json = File.ReadAllText(FilePath);
            LastError = null;
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LastError = $"{Path.GetFileName(FilePath)} okunamadı: {ex.Message}";
            return null;
        }
    }

    /// <returns>Kayıt başarılıysa true.</returns>
    public bool Save(T data)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(data, Options));
            LastError = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastError = $"{Path.GetFileName(FilePath)} kaydedilemedi: {ex.Message}";
            return false;
        }
    }
}
