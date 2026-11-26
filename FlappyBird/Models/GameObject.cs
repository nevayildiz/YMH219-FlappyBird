namespace FlappyBird.Models;

/// <summary>
/// Oyundaki tüm hareketli nesnelerin ortak taban sınıfı.
/// Konum, boyut ve çarpışma kutusu burada tutulur; her alt sınıf kendi hareketini tanımlar.
/// </summary>
public abstract class GameObject
{
    protected GameObject(double x, double y, double width, double height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public double X { get; protected set; }
    public double Y { get; protected set; }
    public double Width { get; }
    public double Height { get; }

    public double Right => X + Width;
    public double Bottom => Y + Height;

    public virtual Hitbox Bounds => new(X, Y, Width, Height);

    public virtual bool CollidesWith(Hitbox other) => Bounds.Intersects(other);

    /// <summary>Her oyun karesinde (tick) bir kez çağrılır.</summary>
    /// <param name="speed">Oyunun o anki yatay kayma hızı (piksel/kare).</param>
    public abstract void Update(double speed);
}
