using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FlappyBird.Models;

namespace FlappyBird.Rendering;

/// <summary>
/// Oyun motorunun durumunu Canvas üzerine çizer.
/// Tüm şekiller bir kez oluşturulur, her karede sadece konum/görünürlükleri güncellenir.
/// Katman sırası (arkadan öne): gökyüzü → güneş/ay/yıldızlar → bulutlar → şehir → gece filtresi
/// → borular ve bonuslar → zemin → kuş → çarpma parlaması.
/// </summary>
public sealed class GameRenderer
{
    private const double SceneWidth = GameEngine.WorldWidth;
    private const double SceneHeight = GameEngine.WorldHeight;
    private const double GroundY = GameEngine.PlayHeight;

    private const double CapHeight = 26;
    private const double CapOverhang = 3;
    private const double StripeWidth = 24;
    private const double SkylineSpeedFactor = 0.4;
    private static readonly double[] WingTops = { 9, 14, 19 };

    private static readonly IBrush PipeBrush = Gradient(horizontal: true,
        ("#558022", 0), ("#9CE659", 0.3), ("#73BF2E", 0.65), ("#558022", 1));
    private static readonly IBrush PipeStroke = Solid("#2F4A14");

    private readonly Canvas _canvas;
    private readonly Rectangle _nightSky;
    private readonly Control _stars;
    private readonly Canvas _sun;
    private readonly Canvas _moon;
    private readonly List<CloudVisual> _clouds = new();
    private readonly Control[] _skylineStrips = new Control[2];
    private readonly Rectangle _nightTint;
    private readonly List<PipeVisual> _pipes = new();
    private readonly Canvas _groundStripes;
    private readonly Canvas _bird;
    private readonly Ellipse _wing;
    private readonly Ellipse _shieldBubble;
    private readonly RotateTransform _birdRotation = new();
    private readonly Rectangle _flash;

    private double _nightAmount; // 0 = gündüz, 1 = gece (yumuşak geçiş)

    public GameRenderer(Canvas canvas, int pipeCount)
    {
        _canvas = canvas;

        // --- Gökyüzü ---
        Add(new Rectangle { Width = SceneWidth, Height = SceneHeight, Fill = Gradient(false, ("#4EC0CA", 0), ("#B9EEF2", 1)) });
        _sun = CreateSun();
        Add(_sun, 300, 55);

        _nightSky = new Rectangle
        {
            Width = SceneWidth,
            Height = SceneHeight,
            Fill = Gradient(false, ("#0B1A3A", 0), ("#2C4C7A", 1)),
            Opacity = 0
        };
        Add(_nightSky);

        _stars = Rasterize(CreateStars(), SceneWidth, SceneHeight);
        _stars.Opacity = 0;
        Add(_stars);
        _moon = CreateMoon();
        Add(_moon, 305, 60);

        // --- Bulutlar ---
        var random = new Random(3);
        for (int i = 0; i < 5; i++)
        {
            double scale = 0.6 + random.NextDouble() * 0.6;
            var cloud = new CloudVisual(CreateCloud(scale), BaseX: i * 105, SpeedFactor: 0.12 + random.NextDouble() * 0.15);
            Add(cloud.Visual, cloud.BaseX, 30 + random.NextDouble() * 170);
            _clouds.Add(cloud);
        }

        // --- Şehir silüeti ve çalılar (iki özdeş şerit yan yana kayar) ---
        var skyline = CreateSkylineLayout();
        for (int i = 0; i < _skylineStrips.Length; i++)
        {
            _skylineStrips[i] = Rasterize(CreateSkylineStrip(skyline), SceneWidth, SceneHeight);
            Add(_skylineStrips[i]);
        }

        _nightTint = new Rectangle { Width = SceneWidth, Height = SceneHeight, Fill = Solid("#0B1A3A"), Opacity = 0 };
        Add(_nightTint);

        // --- Borular ve bonuslar ---
        for (int i = 0; i < pipeCount; i++)
        {
            _pipes.Add(CreatePipeVisual());
        }

        // --- Zemin ---
        Add(new Rectangle { Width = SceneWidth, Height = GameEngine.GroundHeight, Fill = Solid("#DED895") }, 0, GroundY);
        _groundStripes = CreateGroundStripes();
        Add(_groundStripes, 0, GroundY);
        Add(new Rectangle { Width = SceneWidth, Height = 2, Fill = Solid("#4A7A1E") }, 0, GroundY);
        Add(new Rectangle { Width = SceneWidth, Height = 3, Fill = Solid("#558022") }, 0, GroundY + 16);
        Add(new Rectangle { Width = SceneWidth, Height = 3, Fill = Solid("#D0C874") }, 0, GroundY + 40);

        // --- Kuş ---
        _shieldBubble = Circle(-8, -8, 50, 50, "#334FC3F7", "#4FC3F7", 2);
        _wing = Circle(3, WingTops[1], 16, 10, "#F5B700", "#E07B00", 1.5);
        _bird = CreateBird(_shieldBubble, _wing);
        _bird.RenderTransform = _birdRotation;
        Add(_bird);

        // --- Çarpma parlaması ---
        _flash = new Rectangle { Width = SceneWidth, Height = SceneHeight, Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false };
        Add(_flash);
    }

    /// <summary>Çarpma/kalkan kırılması anında ekranı kısa süre beyaz parlatır.</summary>
    public void Flash(double strength) => _flash.Opacity = Math.Clamp(strength, 0, 1);

    public void Render(GameEngine engine)
    {
        RenderBackground(engine);
        for (int i = 0; i < _pipes.Count && i < engine.Pipes.Count; i++)
        {
            RenderPipe(_pipes[i], engine.Pipes[i]);
        }
        RenderBird(engine);

        _flash.Opacity = _flash.Opacity > 0.01 ? _flash.Opacity * 0.88 : 0;
    }

    // ================= Kare güncellemeleri =================

    private void RenderBackground(GameEngine engine)
    {
        double target = engine.IsNight ? 1 : 0;
        _nightAmount += (target - _nightAmount) * 0.03;

        _nightSky.Opacity = _nightAmount;
        _stars.Opacity = _nightAmount;
        _moon.Opacity = _nightAmount;
        _sun.Opacity = 1 - _nightAmount;
        _nightTint.Opacity = _nightAmount * 0.45;

        double distance = engine.Distance;

        foreach (var cloud in _clouds)
        {
            Canvas.SetLeft(cloud.Visual, Wrap(cloud.BaseX - distance * cloud.SpeedFactor, -130, SceneWidth + 30));
        }

        double skylineOffset = -Mod(distance * SkylineSpeedFactor, SceneWidth);
        Canvas.SetLeft(_skylineStrips[0], skylineOffset);
        Canvas.SetLeft(_skylineStrips[1], skylineOffset + SceneWidth);

        Canvas.SetLeft(_groundStripes, -Mod(distance, StripeWidth));
    }

    private static void RenderPipe(PipeVisual visual, PipePair pipe)
    {
        double gapTop = pipe.GapY;
        double gapBottom = pipe.GapY + pipe.GapHeight;
        double capWidth = pipe.Width + 2 * CapOverhang;

        Place(visual.TopBody, pipe.X, -4, pipe.Width, gapTop - CapHeight + 4);
        Place(visual.TopCap, pipe.X - CapOverhang, gapTop - CapHeight, capWidth, CapHeight);
        Place(visual.BottomCap, pipe.X - CapOverhang, gapBottom, capWidth, CapHeight);
        Place(visual.BottomBody, pipe.X, gapBottom + CapHeight, pipe.Width, GroundY - gapBottom - CapHeight);

        Collectible? item = pipe.Item;
        visual.Coin.IsVisible = item is Coin { IsCollected: false };
        visual.Shield.IsVisible = item is ShieldPowerUp { IsCollected: false };

        if (item is Coin coin)
        {
            Canvas.SetLeft(visual.Coin, coin.X);
            Canvas.SetTop(visual.Coin, coin.Y);
            visual.CoinSpin.ScaleX = Math.Max(0.15, Math.Abs(Math.Cos(coin.AnimationTime * 0.6)));
        }
        else if (item is ShieldPowerUp shield)
        {
            Canvas.SetLeft(visual.Shield, shield.X);
            Canvas.SetTop(visual.Shield, shield.Y);
        }
    }

    private void RenderBird(GameEngine engine)
    {
        Bird bird = engine.Bird;
        Canvas.SetLeft(_bird, bird.X);
        Canvas.SetTop(_bird, bird.Y);
        _birdRotation.Angle = bird.RotationAngle;
        Canvas.SetTop(_wing, WingTops[bird.WingFrame]);

        _shieldBubble.IsVisible = engine.HasShield;
        bool blink = engine.IsInvulnerable && engine.TickCount / 4 % 2 == 0;
        _bird.Opacity = blink ? 0.35 : 1;
    }

    // ================= Şekil oluşturma =================

    private sealed class PipeVisual
    {
        public required Rectangle TopBody { get; init; }
        public required Rectangle TopCap { get; init; }
        public required Rectangle BottomBody { get; init; }
        public required Rectangle BottomCap { get; init; }
        public required Canvas Coin { get; init; }
        public required ScaleTransform CoinSpin { get; init; }
        public required Canvas Shield { get; init; }
    }

    private sealed record CloudVisual(Canvas Visual, double BaseX, double SpeedFactor);

    private sealed record Building(double X, double Width, double Height);

    private PipeVisual CreatePipeVisual()
    {
        var coinSpin = new ScaleTransform();
        var coin = new Canvas { Width = 22, Height = 22, RenderTransform = coinSpin, IsVisible = false };
        coin.Children.Add(Circle(0, 0, 22, 22, "#F7C325", "#B8860B", 2));
        coin.Children.Add(Circle(5, 5, 12, 12, "#FFD84D", "#E0A800", 1.5));

        var shield = new Canvas { Width = 26, Height = 26, IsVisible = false };
        shield.Children.Add(Circle(0, 0, 26, 26, "#4FC3F7", "#0277BD", 2));
        shield.Children.Add(new Polygon
        {
            Points = new List<Point> { new(13, 5), new(20, 8), new(19, 15), new(13, 21), new(7, 15), new(6, 8) },
            Fill = Brushes.White
        });

        var visual = new PipeVisual
        {
            TopBody = CreatePipeRectangle(),
            TopCap = CreatePipeRectangle(),
            BottomBody = CreatePipeRectangle(),
            BottomCap = CreatePipeRectangle(),
            Coin = coin,
            CoinSpin = coinSpin,
            Shield = shield
        };

        Add(visual.TopBody);
        Add(visual.BottomBody);
        Add(visual.TopCap);
        Add(visual.BottomCap);
        Add(coin);
        Add(shield);
        return visual;
    }

    private static Rectangle CreatePipeRectangle() => new()
    {
        Fill = PipeBrush,
        Stroke = PipeStroke,
        StrokeThickness = 2,
        RadiusX = 3,
        RadiusY = 3
    };

    private static Canvas CreateBird(Ellipse shieldBubble, Ellipse wing)
    {
        var bird = new Canvas { Width = 34, Height = 34 };
        bird.Children.Add(shieldBubble);
        bird.Children.Add(Circle(0, 0, 34, 34, "#FFD93D", "#E07B00", 2));        // gövde
        bird.Children.Add(Circle(8, 20, 16, 9, "#FFF1A8"));                       // karın
        bird.Children.Add(wing);                                                  // kanat
        bird.Children.Add(Circle(19, 5, 12, 12, "#FFFFFF", "#333333", 1));        // göz
        bird.Children.Add(Circle(25, 9, 5, 5, "#000000"));                        // göz bebeği
        bird.Children.Add(new Polygon                                             // gaga
        {
            Points = new List<Point> { new(29, 16), new(42, 20), new(29, 25) },
            Fill = Solid("#FF7A00"),
            Stroke = Solid("#C85A00"),
            StrokeThickness = 1
        });
        return bird;
    }

    private static Canvas CreateSun()
    {
        var sun = new Canvas { Width = 70, Height = 70 };
        sun.Children.Add(Circle(0, 0, 70, 70, "#66FFF6B3"));
        sun.Children.Add(Circle(12, 12, 46, 46, "#FFE45C"));
        return sun;
    }

    private static Canvas CreateMoon()
    {
        var moon = new Canvas { Width = 44, Height = 44, Opacity = 0 };
        moon.Children.Add(Circle(-8, -8, 60, 60, "#22F4F1DE"));
        moon.Children.Add(Circle(0, 0, 44, 44, "#F4F1DE"));
        moon.Children.Add(Circle(10, 12, 9, 9, "#DCD8C0"));
        moon.Children.Add(Circle(24, 24, 7, 7, "#DCD8C0"));
        moon.Children.Add(Circle(26, 8, 5, 5, "#DCD8C0"));
        return moon;
    }

    private static Canvas CreateStars()
    {
        var stars = new Canvas { Width = SceneWidth, Height = SceneHeight };
        var random = new Random(7);
        for (int i = 0; i < 45; i++)
        {
            double size = 1.5 + random.NextDouble() * 1.5;
            stars.Children.Add(Circle(random.NextDouble() * SceneWidth, random.NextDouble() * 330, size, size, "#FFFFFF"));
        }
        return stars;
    }

    private static Canvas CreateCloud(double scale)
    {
        var cloud = new Canvas { Width = 95 * scale, Height = 42 * scale, Opacity = 0.9 };
        cloud.Children.Add(Circle(0, 14 * scale, 50 * scale, 28 * scale, "#FFFFFF"));
        cloud.Children.Add(Circle(20 * scale, 0, 45 * scale, 40 * scale, "#FFFFFF"));
        cloud.Children.Add(Circle(45 * scale, 12 * scale, 50 * scale, 30 * scale, "#FFFFFF"));
        return cloud;
    }

    private static List<Building> CreateSkylineLayout()
    {
        var random = new Random(11);
        var buildings = new List<Building>();
        double x = 0;
        while (x < SceneWidth)
        {
            double width = 28 + random.NextDouble() * 34;
            buildings.Add(new Building(x, width, 45 + random.NextDouble() * 85));
            x += width - 4;
        }
        return buildings;
    }

    /// <summary>
    /// Şehir şeridi: binalar + çalılar. Sağ kenardan taşan şekiller sol kenara da kopyalanır;
    /// böylece iki şerit yan yana dizildiğinde ek yeri görünmez (kesintisiz döngü).
    /// </summary>
    private static Canvas CreateSkylineStrip(List<Building> buildings)
    {
        var strip = new Canvas { Width = SceneWidth, Height = SceneHeight };
        IBrush buildingFill = Solid("#9BD4C3");
        IBrush windowFill = Solid("#C8EBE0");
        IBrush bushFill = Solid("#6CC04A");

        foreach (var b in buildings)
        {
            foreach (double x in PeriodicPositions(b.X, b.Width))
            {
                double top = GroundY - 18 - b.Height;
                AddTo(strip, new Rectangle { Width = b.Width, Height = b.Height + 18, Fill = buildingFill }, x, top);

                for (double wy = top + 8; wy < GroundY - 30; wy += 14)
                {
                    for (double wx = x + 6; wx < x + b.Width - 8; wx += 10)
                    {
                        AddTo(strip, new Rectangle { Width = 4, Height = 6, Fill = windowFill }, wx, wy);
                    }
                }
            }
        }

        for (double bx = 0; bx < SceneWidth; bx += 34)
        {
            foreach (double x in PeriodicPositions(bx, 52))
            {
                AddTo(strip, new Ellipse { Width = 52, Height = 46, Fill = bushFill }, x, GroundY - 24);
            }
        }

        return strip;
    }

    private static IEnumerable<double> PeriodicPositions(double x, double width)
    {
        yield return x;
        if (x + width > SceneWidth)
        {
            yield return x - SceneWidth;
        }
    }

    private static Canvas CreateGroundStripes()
    {
        var stripes = new Canvas { Width = SceneWidth + StripeWidth, Height = 16, Background = Solid("#73BF2E") };
        IBrush light = Solid("#9CE659");
        for (double x = 0; x < SceneWidth + StripeWidth; x += StripeWidth)
        {
            AddTo(stripes, new Rectangle { Width = StripeWidth / 2, Height = 16, Fill = light }, x, 0);
        }
        return stripes;
    }

    // ================= Yardımcılar =================

    /// <summary>
    /// Çok sayıda küçük şekilden oluşan sabit bir katmanı (şehir, yıldızlar) bir kez resme çevirir.
    /// Her karede yüzlerce şekil yerine tek bir resim çizildiği için oyun daha akıcı çalışır.
    /// Resim oluşturulamazsa şekiller olduğu gibi kullanılır.
    /// </summary>
    private static Control Rasterize(Control visual, double width, double height)
    {
        const double scale = 2; // Retina ekranlarda net görünmesi için 2x çözünürlük

        try
        {
            var size = new Size(width, height);
            visual.Measure(size);
            visual.Arrange(new Rect(size));

            var bitmap = new RenderTargetBitmap(
                new PixelSize((int)(width * scale), (int)(height * scale)),
                new Vector(96 * scale, 96 * scale));
            bitmap.Render(visual);

            return new Image { Source = bitmap, Width = width, Height = height, IsHitTestVisible = false };
        }
        catch (Exception)
        {
            return visual;
        }
    }

    private void Add(Control control, double x = 0, double y = 0) => AddTo(_canvas, control, x, y);

    private static void AddTo(Canvas parent, Control control, double x, double y)
    {
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
        parent.Children.Add(control);
    }

    private static void Place(Rectangle rectangle, double x, double y, double width, double height)
    {
        Canvas.SetLeft(rectangle, x);
        Canvas.SetTop(rectangle, y);
        rectangle.Width = Math.Max(0, width);
        rectangle.Height = Math.Max(0, height);
    }

    private static Ellipse Circle(double x, double y, double width, double height,
                                  string fill, string? stroke = null, double strokeThickness = 0)
    {
        var ellipse = new Ellipse { Width = width, Height = height, Fill = Solid(fill) };
        if (stroke is not null)
        {
            ellipse.Stroke = Solid(stroke);
            ellipse.StrokeThickness = strokeThickness;
        }

        Canvas.SetLeft(ellipse, x);
        Canvas.SetTop(ellipse, y);
        return ellipse;
    }

    private static IBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));

    private static IBrush Gradient(bool horizontal, params (string Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = horizontal
                ? new RelativePoint(1, 0, RelativeUnit.Relative)
                : new RelativePoint(0, 1, RelativeUnit.Relative)
        };

        foreach (var (color, offset) in stops)
        {
            brush.GradientStops.Add(new GradientStop(Color.Parse(color), offset));
        }

        return brush;
    }

    private static double Mod(double value, double modulus) => (value % modulus + modulus) % modulus;

    private static double Wrap(double value, double min, double max) => Mod(value - min, max - min) + min;
}
