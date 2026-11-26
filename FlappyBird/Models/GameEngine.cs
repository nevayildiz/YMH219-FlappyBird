using System;
using System.Collections.Generic;
using System.Linq;

namespace FlappyBird.Models;

public enum GameStatus
{
    Ready,     // oyun başlamayı bekliyor
    Running,   // oyun oynanıyor
    Paused,    // duraklatıldı
    GameOver   // çarpışma oldu
}

/// <summary>
/// Oyunun tüm durumunu ve kurallarını yöneten sınıf.
/// Arayüzden tamamen bağımsızdır: pencere sadece Tick() çağırır, olayları dinler ve buradaki özellikleri çizer.
/// </summary>
public sealed class GameEngine
{
    public const double WorldWidth = 400;
    public const double WorldHeight = 600;
    public const double GroundHeight = 80;
    public const double PlayHeight = WorldHeight - GroundHeight;

    private const int PipeCount = 3;
    private const double PipeWidth = 64;
    private const double PipeSpacing = 220;
    private const double MinGapMargin = 50;
    private const int PointsPerLevel = 5;
    private const double MaxSpeed = 7.5;

    private const int MovingPipeMinLevel = 3;      // hareketli borular bu seviyeden itibaren çıkar
    private const double MovingPipeChance = 0.5;
    private const double MovingPipeAmplitude = 45;

    private const int ShieldMinLevel = 2;          // kalkan bu seviyeden itibaren çıkar
    private const double ShieldChance = 0.12;
    private const double CoinChance = 0.45;
    private const int InvulnerableDuration = 60;   // kalkan kırılınca ~1 sn dokunulmazlık

    private const int PointsPerDayCycle = 10;      // her 10 puanda gece/gündüz değişir

    private readonly Random _random = new();
    private readonly List<PipePair> _pipes = new();
    private DifficultySettings _settings = DifficultySettings.For(Difficulty.Normal);
    private int _invulnerableTicks;

    public GameEngine(int highScore = 0)
    {
        HighScore = Math.Max(0, highScore);
        Bird = new Bird(x: 80, y: 240, size: 34);

        for (int i = 0; i < PipeCount; i++)
        {
            _pipes.Add(new PipePair(PipeWidth, PlayHeight));
        }

        NewGame(Difficulty.Normal);
    }

    /// <summary>Zıplama, skor, altın, kalkan, çarpma gibi anlık olaylar.</summary>
    public event EventHandler<GameEventArgs>? GameEvent;

    /// <summary>Oyun bittiğinde bir kez tetiklenir.</summary>
    public event EventHandler? GameEnded;

    public Bird Bird { get; }
    public IReadOnlyList<PipePair> Pipes => _pipes;

    public GameStatus Status { get; private set; }
    public Difficulty Difficulty { get; private set; }
    public int Score { get; private set; }
    public int Coins { get; private set; }
    public int HighScore { get; private set; }
    public bool IsNewHighScore { get; private set; }
    public bool HasShield { get; private set; }
    public bool IsInvulnerable => _invulnerableTicks > 0;

    /// <summary>Toplam kare sayısı (animasyonlar için).</summary>
    public long TickCount { get; private set; }

    /// <summary>Kat edilen toplam yol; arka plan katmanlarının kaydırılmasında kullanılır.</summary>
    public double Distance { get; private set; }

    /// <summary>Her 5 puanda bir seviye artar.</summary>
    public int Level => 1 + Score / PointsPerLevel;

    /// <summary>Seviye arttıkça engeller hızlanır (üst sınırlı).</summary>
    public double Speed => Math.Min(MaxSpeed, _settings.BaseSpeed + (Level - 1) * _settings.SpeedIncrement);

    public bool IsNight => Score / PointsPerDayCycle % 2 == 1;

    public Medal Medal => MedalRules.ForScore(Score);

    public void NewGame(Difficulty difficulty)
    {
        Difficulty = difficulty;
        _settings = DifficultySettings.For(difficulty);
        Score = 0;
        Coins = 0;
        HasShield = false;
        IsNewHighScore = false;
        _invulnerableTicks = 0;
        Bird.Reset();

        for (int i = 0; i < _pipes.Count; i++)
        {
            ConfigurePipe(_pipes[i], WorldWidth + 120 + i * PipeSpacing);
        }

        Status = GameStatus.Ready;
    }

    public void Flap()
    {
        if (Status == GameStatus.Ready)
        {
            Status = GameStatus.Running;
        }
        else if (Status != GameStatus.Running)
        {
            return;
        }

        Bird.Flap();
        Raise(GameEventType.Flap);
    }

    public void TogglePause()
    {
        Status = Status switch
        {
            GameStatus.Running => GameStatus.Paused,
            GameStatus.Paused => GameStatus.Running,
            _ => Status
        };
    }

    /// <summary>Oyun döngüsünün bir adımı. Timer tarafından ~60 kez/saniye çağrılır.</summary>
    public void Tick()
    {
        TickCount++;

        switch (Status)
        {
            case GameStatus.Ready:
                Bird.Hover(TickCount);
                Distance += _settings.BaseSpeed;   // zemin ve arka plan başlamadan önce de kayar
                return;
            case GameStatus.GameOver:
                Bird.FallToGround(PlayHeight);
                return;
            case GameStatus.Paused:
                return;
        }

        double speed = Speed;
        int levelBefore = Level;

        Distance += speed;
        Bird.Update(speed);

        if (_invulnerableTicks > 0)
        {
            _invulnerableTicks--;
        }

        Hitbox birdBox = Bird.Bounds;
        foreach (var pipe in _pipes)
        {
            pipe.Update(speed);

            if (!pipe.Passed && pipe.Right < Bird.X)
            {
                pipe.Passed = true;
                Score++;
                Raise(GameEventType.Score);
            }

            if (pipe.Item is { IsCollected: false } item && item.CollidesWith(birdBox))
            {
                Collect(item);
            }
        }

        if (Level > levelBefore)
        {
            Raise(GameEventType.LevelUp);
        }

        RecycleOffScreenPipes();
        CheckCollisions();
    }

    private void Collect(Collectible item)
    {
        item.Collect();

        // Tür kontrolü ile her nesnenin etkisini uygula
        switch (item)
        {
            case Coin:
                Coins++;
                Raise(GameEventType.CoinCollected);
                break;
            case ShieldPowerUp:
                HasShield = true;
                Raise(GameEventType.ShieldCollected);
                break;
        }
    }

    private void CheckCollisions()
    {
        Hitbox box = Bird.Bounds;
        bool hitGround = box.Bottom >= PlayHeight;
        bool hitPipe = !hitGround && !IsInvulnerable && _pipes.Any(p => p.CollidesWith(box));

        if (!hitGround && !hitPipe)
        {
            return;
        }

        if (hitGround && IsInvulnerable)
        {
            Bird.BounceOffGround(PlayHeight);
            return;
        }

        if (HasShield)
        {
            // Kalkan bir çarpmayı affeder ve kısa süre dokunulmazlık verir
            HasShield = false;
            _invulnerableTicks = InvulnerableDuration;
            if (hitGround)
            {
                Bird.BounceOffGround(PlayHeight);
            }
            Raise(GameEventType.ShieldBroken);
            return;
        }

        EndGame();
    }

    private void EndGame()
    {
        Status = GameStatus.GameOver;
        Bird.Die();

        if (Score > HighScore)
        {
            HighScore = Score;
            IsNewHighScore = true;
        }

        Raise(GameEventType.Crash);
        GameEnded?.Invoke(this, EventArgs.Empty);
    }

    private void RecycleOffScreenPipes()
    {
        foreach (var pipe in _pipes)
        {
            if (!pipe.IsOffScreen)
            {
                continue;
            }

            double lastX = _pipes.Max(p => p.X);
            ConfigurePipe(pipe, lastX + PipeSpacing);
        }
    }

    /// <summary>Boruyu yeni konumuna taşır; seviyeye göre hareketli yapar ve bonus ekler.</summary>
    private void ConfigurePipe(PipePair pipe, double x)
    {
        bool moving = Level >= MovingPipeMinLevel && _random.NextDouble() < MovingPipeChance;
        double amplitude = moving ? MovingPipeAmplitude : 0;
        double phase = _random.NextDouble() * Math.PI * 2;

        pipe.Reposition(x, RandomGapY(amplitude), _settings.GapHeight, amplitude, phase, CreateRandomItem());
    }

    private Collectible? CreateRandomItem()
    {
        double roll = _random.NextDouble();
        bool shieldAlreadyOnScreen = _pipes.Any(p => p.Item is ShieldPowerUp { IsCollected: false });

        if (roll < ShieldChance && Level >= ShieldMinLevel && !HasShield && !shieldAlreadyOnScreen)
        {
            return new ShieldPowerUp();
        }

        return roll < CoinChance ? new Coin() : null;
    }

    private double RandomGapY(double amplitude)
    {
        double min = MinGapMargin + amplitude;
        double max = PlayHeight - _settings.GapHeight - MinGapMargin - amplitude;
        if (max < min)
        {
            max = min;
        }

        return min + _random.NextDouble() * (max - min);
    }

    private void Raise(GameEventType type) => GameEvent?.Invoke(this, new GameEventArgs(type));
}
