using System;

namespace FlappyBird.Models;

/// <summary>
/// Oyuncunun kontrol ettiği kuş. Yer çekimiyle aşağı düşer, Flap() ile yukarı zıplar.
/// </summary>
public sealed class Bird : GameObject
{
    public const double Gravity = 0.45;        // her karede düşüş hızına eklenen değer
    public const double FlapVelocity = -7.5;   // zıplama anındaki dikey hız (negatif = yukarı)
    public const double MaxFallSpeed = 10.0;   // düşüş hızı sınırı

    private const int TicksPerWingFrame = 5;
    private const double HoverAmplitude = 8;

    private readonly double _startY;
    private long _animationTicks;

    public Bird(double x, double y, double size) : base(x, y, size, size)
    {
        _startY = y;
    }

    public double VelocityY { get; private set; }

    public bool IsDead { get; private set; }

    /// <summary>Kanat animasyonu karesi: 0 = yukarı, 1 = orta, 2 = aşağı.</summary>
    public int WingFrame => IsDead ? 1 : (int)(_animationTicks / TicksPerWingFrame % 3);

    /// <summary>Hıza göre kuşun burnunun açısı (görsel efekt için).</summary>
    public double RotationAngle => IsDead ? 90 : Math.Clamp(VelocityY * 4, -25, 70);

    // Kenarlardan birkaç piksel içeride bir kutu kullanmak, yuvarlak kuş için daha adil çarpışma sağlar.
    public override Hitbox Bounds => new(X + 3, Y + 3, Width - 6, Height - 6);

    public void Flap()
    {
        if (IsDead)
        {
            return;
        }

        VelocityY = FlapVelocity;
        _animationTicks = 0;
    }

    public override void Update(double speed)
    {
        _animationTicks++;
        VelocityY = Math.Min(VelocityY + Gravity, MaxFallSpeed);
        Y += VelocityY;

        // Ekranın üstünden çıkmasını engelle
        if (Y < 0)
        {
            Y = 0;
            VelocityY = 0;
        }
    }

    /// <summary>Oyun başlamadan önce kuşun havada hafifçe süzülmesi.</summary>
    public void Hover(long tick)
    {
        _animationTicks++;
        VelocityY = 0;
        Y = _startY + Math.Sin(tick * 0.08) * HoverAmplitude;
    }

    /// <summary>Kalkan varken zemine çarpınca kuş yukarı sekilir.</summary>
    public void BounceOffGround(double groundY)
    {
        Y = groundY - Height - 1;
        VelocityY = FlapVelocity;
    }

    public void Die() => IsDead = true;

    /// <summary>Oyun bittikten sonra kuşun zemine düşme animasyonu.</summary>
    public void FallToGround(double groundY)
    {
        double restY = groundY - Height;
        if (Y >= restY)
        {
            Y = restY;
            VelocityY = 0;
            return;
        }

        VelocityY = Math.Min(VelocityY + Gravity * 1.5, MaxFallSpeed * 1.4);
        Y = Math.Min(Y + VelocityY, restY);
    }

    public void Reset()
    {
        Y = _startY;
        VelocityY = 0;
        IsDead = false;
        _animationTicks = 0;
    }
}
