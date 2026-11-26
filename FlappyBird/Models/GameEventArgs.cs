using System;

namespace FlappyBird.Models;

/// <summary>Oyun motorunun arayüze bildirdiği olay türleri (ses, efekt vb. için).</summary>
public enum GameEventType
{
    Flap,
    Score,
    LevelUp,
    CoinCollected,
    ShieldCollected,
    ShieldBroken,
    Crash
}

public sealed class GameEventArgs : EventArgs
{
    public GameEventArgs(GameEventType type) => Type = type;

    public GameEventType Type { get; }
}
