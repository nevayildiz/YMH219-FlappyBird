using System;

namespace FlappyBird.Models;

/// <summary>
/// Üst ve alt borudan oluşan engel çifti. Aradaki boşluktan (gap) kuş geçmelidir.
/// İleri seviyelerde boşluk yukarı-aşağı hareket edebilir (Amplitude &gt; 0).
/// Boşluğun ortasında isteğe bağlı bir toplanabilir nesne (altın / kalkan) taşıyabilir.
/// </summary>
public sealed class PipePair : GameObject
{
    private const double PhaseStep = 0.035;

    public PipePair(double width, double playHeight) : base(0, 0, width, playHeight)
    {
    }

    /// <summary>Hareketsizken boşluğun üst kenarının Y koordinatı.</summary>
    public double BaseGapY { get; private set; }

    /// <summary>Boşluğun yukarı-aşağı salınım genliği (0 ise boru sabittir).</summary>
    public double Amplitude { get; private set; }

    public double Phase { get; private set; }

    public double GapHeight { get; private set; }

    /// <summary>Boşluğun o anki üst kenarı.</summary>
    public double GapY => BaseGapY + Amplitude * Math.Sin(Phase);

    public double GapCenterY => GapY + GapHeight / 2;

    public bool IsMoving => Amplitude > 0;

    /// <summary>Kuş bu engeli geçtiyse true olur; skorun iki kez sayılmasını engeller.</summary>
    public bool Passed { get; set; }

    public Collectible? Item { get; private set; }

    public bool IsOffScreen => Right < 0;

    public Hitbox TopBounds => new(X, 0, Width, GapY);

    public Hitbox BottomBounds => new(X, GapY + GapHeight, Width, Height - (GapY + GapHeight));

    /// <summary>Engeli yeni bir konuma taşır (ekran dışına çıkan engeller yeniden kullanılır).</summary>
    public void Reposition(double x, double baseGapY, double gapHeight,
                           double amplitude = 0, double phase = 0, Collectible? item = null)
    {
        X = x;
        BaseGapY = baseGapY;
        GapHeight = gapHeight;
        Amplitude = amplitude;
        Phase = phase;
        Passed = false;
        Item = item;
        PlaceItem();
    }

    public override void Update(double speed)
    {
        X -= speed;

        if (IsMoving)
        {
            Phase += PhaseStep;
        }

        Item?.Update(speed);
        PlaceItem();
    }

    public override bool CollidesWith(Hitbox other) =>
        TopBounds.Intersects(other) || BottomBounds.Intersects(other);

    private void PlaceItem() => Item?.PlaceAt(X + Width / 2, GapCenterY);
}
