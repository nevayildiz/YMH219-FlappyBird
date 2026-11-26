namespace FlappyBird.Models;

/// <summary>Uygulama kapatılıp açıldığında hatırlanan kullanıcı tercihleri.</summary>
public sealed class AppSettings
{
    public const int MaxNameLength = 16;
    public const string DefaultPlayerName = "Oyuncu";

    public string PlayerName { get; set; } = DefaultPlayerName;
    public Difficulty Difficulty { get; set; } = Difficulty.Normal;
    public bool SoundEnabled { get; set; } = true;

    /// <summary>Boş veya çok uzun isimleri düzeltir.</summary>
    public static string NormalizeName(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return DefaultPlayerName;
        }

        return trimmed.Length > MaxNameLength ? trimmed[..MaxNameLength] : trimmed;
    }
}
