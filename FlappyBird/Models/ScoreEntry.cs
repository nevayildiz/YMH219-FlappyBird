using System;
using System.Text.Json.Serialization;

namespace FlappyBird.Models;

/// <summary>Skor tablosundaki tek bir kayıt.</summary>
public sealed record ScoreEntry(string PlayerName, int Score, int Coins, Difficulty Difficulty, DateTime PlayedAt)
{
    [JsonIgnore]
    public Medal Medal => MedalRules.ForScore(Score);
}
