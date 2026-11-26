using System;

namespace FlappyBird.Models;

/// <summary>
/// Kuşun içinden geçerek toplayabildiği nesnelerin soyut taban sınıfı.
/// Somut türler: <see cref="Coin"/> ve <see cref="ShieldPowerUp"/>.
/// </summary>
public abstract class Collectible : GameObject
{
    private const double FloatAmplitude = 5;

    protected Collectible(double size) : base(0, 0, size, size)
    {
    }

    public bool IsCollected { get; private set; }

    /// <summary>Süzülme ve dönme animasyonları için zaman sayacı.</summary>
    public double AnimationTime { get; private set; }

    public abstract string DisplayName { get; }

    public void Collect() => IsCollected = true;

    /// <summary>Nesneyi verilen merkez noktasına (borunun boşluğu) yerleştirir.</summary>
    public void PlaceAt(double centerX, double centerY)
    {
        X = centerX - Width / 2;
        Y = centerY - Height / 2 + Math.Sin(AnimationTime) * FloatAmplitude;
    }

    public override void Update(double speed) => AnimationTime += 0.1;
}

/// <summary>Toplandığında altın sayacını artırır.</summary>
public sealed class Coin : Collectible
{
    public Coin() : base(22)
    {
    }

    public override string DisplayName => "Altın";
}

/// <summary>Toplandığında kuşa bir çarpmayı affeden kalkan verir.</summary>
public sealed class ShieldPowerUp : Collectible
{
    public ShieldPowerUp() : base(26)
    {
    }

    public override string DisplayName => "Kalkan";
}
