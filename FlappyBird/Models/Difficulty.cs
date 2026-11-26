using System;

namespace FlappyBird.Models;

public enum Difficulty
{
    Kolay,
    Normal,
    Zor
}

/// <summary>Zorluk seviyesine göre değişen oyun parametreleri.</summary>
public sealed record DifficultySettings(double BaseSpeed, double GapHeight, double SpeedIncrement)
{
    public static DifficultySettings For(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Kolay => new DifficultySettings(BaseSpeed: 2.5, GapHeight: 190, SpeedIncrement: 0.3),
        Difficulty.Normal => new DifficultySettings(BaseSpeed: 3.2, GapHeight: 160, SpeedIncrement: 0.4),
        Difficulty.Zor => new DifficultySettings(BaseSpeed: 4.0, GapHeight: 135, SpeedIncrement: 0.5),
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, "Bilinmeyen zorluk seviyesi")
    };
}
