namespace FlappyBird.Models;

/// <summary>
/// Çarpışma kontrolünde kullanılan eksene hizalı dikdörtgen (AABB).
/// Arayüz kütüphanesinden bağımsızdır; oyun mantığı sadece bu yapıyı kullanır.
/// </summary>
public readonly record struct Hitbox(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;

    public bool Intersects(Hitbox other) =>
        X < other.Right && Right > other.X &&
        Y < other.Bottom && Bottom > other.Y;
}
