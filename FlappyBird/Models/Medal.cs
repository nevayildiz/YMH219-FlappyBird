namespace FlappyBird.Models;

public enum Medal
{
    Yok,
    Bronz,
    Gumus,
    Altin,
    Platin
}

/// <summary>Skora göre madalya kuralları.</summary>
public static class MedalRules
{
    public static Medal ForScore(int score) => score switch
    {
        >= 50 => Medal.Platin,
        >= 30 => Medal.Altin,
        >= 20 => Medal.Gumus,
        >= 10 => Medal.Bronz,
        _ => Medal.Yok
    };

    public static string DisplayName(Medal medal) => medal switch
    {
        Medal.Bronz => "Bronz",
        Medal.Gumus => "Gümüş",
        Medal.Altin => "Altın",
        Medal.Platin => "Platin",
        _ => "Madalya yok"
    };
}
