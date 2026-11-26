using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using FlappyBird.Models;
using FlappyBird.Rendering;
using FlappyBird.Services;
using FlappyBird.Services.Audio;

namespace FlappyBird;

/// <summary>
/// Ana pencere: ekranlar (menü, skor tablosu, oyun) arasında geçiş yapar, klavye/fare girişlerini
/// oyun motoruna iletir, motorun olaylarına göre ses çalar ve göstergeleri günceller.
/// Oyun kuralları <see cref="GameEngine"/>, çizim <see cref="GameRenderer"/> sınıfındadır.
/// </summary>
public partial class MainWindow : Window
{
    private enum Screen
    {
        Menu,
        Leaderboard,
        Game
    }

    private const int ToastDuration = 70;
    private const double StepSeconds = 1.0 / 60.0;   // oyun mantığı sabit 60 adım/saniye
    private const int MaxStepsPerFrame = 5;

    private readonly GameEngine _engine;
    private readonly GameRenderer _renderer;
    private readonly Leaderboard _leaderboard = new();
    private readonly JsonFileStore<AppSettings> _settingsStore = new("settings.json");
    private readonly AppSettings _settings;
    private readonly SoundManager _sound = new();

    private Screen _screen = Screen.Menu;
    private bool _flapKeyHeld;   // tuş basılı tutulunca sürekli zıplamayı engeller
    private int _toastTicks;
    private int _lastRank = -1;

    private TimeSpan? _lastFrameTime;
    private double _accumulator;
    private bool _isClosed;

    public MainWindow()
    {
        InitializeComponent();

        _settings = _settingsStore.Load() ?? new AppSettings();
        _sound.IsEnabled = _settings.SoundEnabled;

        _engine = new GameEngine(_leaderboard.BestScore);
        _engine.GameEvent += OnGameEvent;
        _engine.GameEnded += OnGameEnded;
        _renderer = new GameRenderer(GameCanvas, _engine.Pipes.Count);

        NameBox.Text = _settings.PlayerName;
        DifficultyBox.ItemsSource = Enum.GetValues<Difficulty>();
        DifficultyBox.SelectedItem = _settings.Difficulty;

        // Tunnel: tuşlar önce pencereye gelir, böylece butonlar Space/Enter tuşunu yutamaz.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        GameCanvas.PointerPressed += OnCanvasPointerPressed;

        // Pencere arka plana geçerse oyunu otomatik duraklat
        Deactivated += (_, _) =>
        {
            _flapKeyHeld = false;
            if (_engine.Status == GameStatus.Running)
            {
                _engine.TogglePause();
            }
        };

        // Oyun döngüsü: ekran yenilemesine bağlı (vsync) kare çağrısı.
        // DispatcherTimer'a göre çok daha düzgün çalışır.
        Opened += (_, _) => RequestAnimationFrame(OnAnimationFrame);

        ShowScreen(Screen.Menu);
        ShowWarnings();
    }

    private Difficulty SelectedDifficulty =>
        DifficultyBox.SelectedItem is Difficulty difficulty ? difficulty : Difficulty.Normal;

    // ================= Oyun döngüsü =================

    /// <summary>
    /// Her ekran karesinde çağrılır. Oyun mantığı, kare hızından bağımsız olarak saniyede
    /// sabit 60 adım ilerler (fixed timestep); böylece oyun her bilgisayarda aynı hızda oynar.
    /// </summary>
    private void OnAnimationFrame(TimeSpan time)
    {
        if (_isClosed)
        {
            return;
        }

        if (_lastFrameTime is { } last)
        {
            // Pencere uzun süre beklediyse (ör. sürüklenirken) birden ileri sıçramasın
            _accumulator += Math.Min((time - last).TotalSeconds, 0.25);
        }
        _lastFrameTime = time;

        int steps = 0;
        while (_accumulator >= StepSeconds && steps < MaxStepsPerFrame)
        {
            StepGame();
            _accumulator -= StepSeconds;
            steps++;
        }

        if (steps == MaxStepsPerFrame)
        {
            _accumulator = 0;
        }

        _renderer.Render(_engine);
        UpdateHud();

        RequestAnimationFrame(OnAnimationFrame);
    }

    private void StepGame()
    {
        _engine.Tick();

        if (_toastTicks > 0)
        {
            _toastTicks--;
            ToastText.Opacity = Math.Min(1, _toastTicks / 20.0);
        }
    }

    private void OnGameEvent(object? sender, GameEventArgs e)
    {
        switch (e.Type)
        {
            case GameEventType.Flap:
                _sound.Play(SoundEffect.Flap);
                break;
            case GameEventType.Score:
                _sound.Play(SoundEffect.Score);
                break;
            case GameEventType.LevelUp:
                _sound.Play(SoundEffect.LevelUp);
                ShowToast($"SEVİYE {_engine.Level}!");
                break;
            case GameEventType.CoinCollected:
                _sound.Play(SoundEffect.Coin);
                break;
            case GameEventType.ShieldCollected:
                _sound.Play(SoundEffect.Shield);
                ShowToast("KALKAN!");
                break;
            case GameEventType.ShieldBroken:
                _sound.Play(SoundEffect.ShieldBreak);
                _renderer.Flash(0.5);
                break;
            case GameEventType.Crash:
                _sound.Play(SoundEffect.Crash);
                _renderer.Flash(0.9);
                break;
        }
    }

    private void OnGameEnded(object? sender, EventArgs e)
    {
        var entry = new ScoreEntry(_settings.PlayerName, _engine.Score, _engine.Coins, _engine.Difficulty, DateTime.Now);
        _lastRank = _leaderboard.Add(entry);
        FillGameOverPanel();
        ShowWarnings();
    }

    // ================= Ekran geçişleri =================

    private void ShowScreen(Screen screen)
    {
        _screen = screen;
        MenuPanel.IsVisible = screen == Screen.Menu;
        LeaderboardPanel.IsVisible = screen == Screen.Leaderboard;

        switch (screen)
        {
            case Screen.Menu:
                // Menü arkasında kuş süzülür, arka plan kayar
                _engine.NewGame(SelectedDifficulty);
                NameBox.Focus();
                break;
            case Screen.Leaderboard:
                RefreshLeaderboard();
                break;
            case Screen.Game:
                FocusGameArea();
                break;
        }

        UpdateHud();
    }

    /// <summary>
    /// Klavye olaylarının pencereye ulaşması için odağın görünür bir kontrolde olması gerekir.
    /// Menü gizlenince odak kaybolmasın diye oyun alanına odak verilir.
    /// </summary>
    private void FocusGameArea()
    {
        GameCanvas.Focus();
        // Menü gizlendikten sonraki yerleşim (layout) tamamlanınca tekrar dene
        Dispatcher.UIThread.Post(() => GameCanvas.Focus(), DispatcherPriority.Input);
    }

    private void StartGame()
    {
        _settings.PlayerName = AppSettings.NormalizeName(NameBox.Text);
        _settings.Difficulty = SelectedDifficulty;
        NameBox.Text = _settings.PlayerName;
        SaveSettings();

        RestartGame();
        ShowScreen(Screen.Game);
    }

    private void RestartGame()
    {
        _lastRank = -1;
        _flapKeyHeld = false;
        _engine.NewGame(_settings.Difficulty);
    }

    // ================= Girişler =================

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (_screen)
        {
            case Screen.Menu:
                // Menüde tuşlar normal çalışır (isim yazılabilsin); sadece Enter oyunu başlatır
                if (e.Key == Key.Enter)
                {
                    StartGame();
                    e.Handled = true;
                }
                return;

            case Screen.Leaderboard:
                if (e.Key is Key.Escape or Key.Back or Key.Enter)
                {
                    ShowScreen(Screen.Menu);
                    e.Handled = true;
                }
                return;
        }

        switch (e.Key)
        {
            case Key.Space:
            case Key.Up:
            case Key.W:
                if (!_flapKeyHeld)
                {
                    _flapKeyHeld = true;
                    _engine.Flap();
                }
                e.Handled = true;
                break;

            case Key.P:
            case Key.Escape:
                _engine.TogglePause();
                e.Handled = true;
                break;

            case Key.R:
            case Key.Enter:
                if (_engine.Status == GameStatus.GameOver)
                {
                    RestartGame();
                }
                e.Handled = true;
                break;

            case Key.M:
                if (_engine.Status is GameStatus.GameOver or GameStatus.Paused or GameStatus.Ready)
                {
                    ShowScreen(Screen.Menu);
                }
                e.Handled = true;
                break;

            case Key.S:
                ToggleSound();
                e.Handled = true;
                break;
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Up or Key.W)
        {
            _flapKeyHeld = false;
        }
    }

    private void OnCanvasPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_screen == Screen.Game)
        {
            GameCanvas.Focus();
            _engine.Flap();
        }
    }

    private void Play_Click(object? sender, RoutedEventArgs e) => StartGame();

    private void Leaderboard_Click(object? sender, RoutedEventArgs e) => ShowScreen(Screen.Leaderboard);

    private void Back_Click(object? sender, RoutedEventArgs e) => ShowScreen(Screen.Menu);

    private void Retry_Click(object? sender, RoutedEventArgs e)
    {
        RestartGame();
        FocusGameArea();
    }

    private void MainMenu_Click(object? sender, RoutedEventArgs e) => ShowScreen(Screen.Menu);

    private void NewGame_Click(object? sender, RoutedEventArgs e)
    {
        if (_screen == Screen.Game)
        {
            RestartGame();
            FocusGameArea();
        }
        else
        {
            StartGame();
        }
    }

    private void Pause_Click(object? sender, RoutedEventArgs e)
    {
        _engine.TogglePause();
        FocusGameArea();
    }

    private void Sound_Click(object? sender, RoutedEventArgs e) => ToggleSound();

    private void ToggleSound()
    {
        if (!_sound.IsAvailable)
        {
            return;
        }

        _sound.IsEnabled = !_sound.IsEnabled;
        _settings.SoundEnabled = _sound.IsEnabled;
        SaveSettings();
        _sound.Play(SoundEffect.Coin); // açıldıysa duyulur
        UpdateHud();
    }

    // ================= Arayüz güncelleme =================

    private void UpdateHud()
    {
        bool inGame = _screen == Screen.Game;
        GameStatus status = _engine.Status;

        HudPanel.IsVisible = inGame;
        BigScoreText.IsVisible = inGame && status != GameStatus.GameOver;
        ToastText.IsVisible = inGame;
        GameOverPanel.IsVisible = inGame && status == GameStatus.GameOver;

        BigScoreText.Text = _engine.Score.ToString();
        CoinText.Text = _engine.Coins.ToString();
        ShieldBadge.IsVisible = _engine.HasShield;
        LevelBadgeText.Text = $"Seviye {_engine.Level}";

        UpdateHint(inGame, status);

        StatusText.Text = _screen switch
        {
            Screen.Menu => "Durum: Ana menü",
            Screen.Leaderboard => "Durum: Skor tablosu",
            _ => status switch
            {
                GameStatus.Ready => "Durum: Hazır",
                GameStatus.Running => "Durum: Oynanıyor",
                GameStatus.Paused => "Durum: Duraklatıldı",
                _ => "Durum: Oyun bitti"
            }
        };

        PlayerText.Text = $"Oyuncu: {_settings.PlayerName}";
        ScoreText.Text = $"Skor: {_engine.Score}";
        HighScoreText.Text = $"En yüksek: {Math.Max(_engine.HighScore, _leaderboard.BestScore)}";
        CoinsText.Text = $"Altın: {_engine.Coins}";
        LevelText.Text = $"Seviye: {_engine.Level}  ({_engine.Difficulty})";
        SpeedText.Text = $"Hız: {_engine.Speed:0.0}";
        ShieldText.Text = _engine.HasShield ? "Kalkan: Var" : "Kalkan: Yok";

        PauseButton.IsEnabled = inGame && status is GameStatus.Running or GameStatus.Paused;
        PauseButton.Content = status == GameStatus.Paused ? "Devam Et" : "Duraklat";
        MenuButton.IsEnabled = _screen != Screen.Menu;

        SoundButton.IsEnabled = _sound.IsAvailable;
        SoundButton.Content = !_sound.IsAvailable ? "Ses: Kullanılamıyor"
            : _sound.IsEnabled ? "Ses: Açık" : "Ses: Kapalı";
    }

    private void UpdateHint(bool inGame, GameStatus status)
    {
        if (inGame && status == GameStatus.Ready)
        {
            HintTitle.Text = "Hazır mısın?";
            HintMessage.Text = "Space / ↑ / tıkla ile zıpla";
            HintPanel.IsVisible = true;
        }
        else if (inGame && status == GameStatus.Paused)
        {
            HintTitle.Text = "Duraklatıldı";
            HintMessage.Text = "P / Esc ile devam et\nM ile ana menüye dön";
            HintPanel.IsVisible = true;
        }
        else
        {
            HintPanel.IsVisible = false;
        }
    }

    private void ShowToast(string text)
    {
        ToastText.Text = text;
        ToastText.Opacity = 1;
        _toastTicks = ToastDuration;
    }

    private void FillGameOverPanel()
    {
        Medal medal = _engine.Medal;
        var (fill, stroke) = MedalColors(medal);
        MedalCircle.Fill = new SolidColorBrush(Color.Parse(fill));
        MedalCircle.Stroke = new SolidColorBrush(Color.Parse(stroke));
        MedalText.Text = MedalRules.DisplayName(medal);

        FinalScoreText.Text = _engine.Score.ToString();
        BestScoreText.Text = Math.Max(_engine.HighScore, _leaderboard.BestScore).ToString();
        FinalCoinsText.Text = _engine.Coins.ToString();
        NewRecordBadge.IsVisible = _engine.IsNewHighScore;

        RankText.Text = _lastRank > 0
            ? $"Skor tablosunda {_lastRank}. sıradasın!"
            : "Skor tablosuna girmek için biraz daha puan topla.";
    }

    private static (string Fill, string Stroke) MedalColors(Medal medal) => medal switch
    {
        Medal.Bronz => ("#CD7F32", "#8B5A2B"),
        Medal.Gumus => ("#D9D9D9", "#9E9E9E"),
        Medal.Altin => ("#FFD34D", "#C9A000"),
        Medal.Platin => ("#BFE9F5", "#6FB7CF"),
        _ => ("#EAECF0", "#D0D5DD")
    };

    private void RefreshLeaderboard()
    {
        LeaderboardRows.Children.Clear();
        LeaderboardRows.Children.Add(CreateLeaderboardRow("#", "Oyuncu", "Skor", "Altın", "Zorluk", isHeader: true, Medal.Yok));

        if (_leaderboard.Entries.Count == 0)
        {
            LeaderboardRows.Children.Add(new TextBlock
            {
                Text = "Henüz skor yok. İlk rekoru sen kır!",
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12)
            });
            return;
        }

        for (int i = 0; i < _leaderboard.Entries.Count; i++)
        {
            ScoreEntry entry = _leaderboard.Entries[i];
            LeaderboardRows.Children.Add(CreateLeaderboardRow(
                (i + 1).ToString(), entry.PlayerName, entry.Score.ToString(), entry.Coins.ToString(),
                entry.Difficulty.ToString(), isHeader: false, entry.Medal));
        }
    }

    private static Control CreateLeaderboardRow(string rank, string name, string score, string coins,
                                                string difficulty, bool isHeader, Medal medal)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("34,*,50,46,62") };
        string[] cells = { rank, name, score, coins, difficulty };

        for (int column = 0; column < cells.Length; column++)
        {
            var text = new TextBlock
            {
                Text = cells[column],
                FontWeight = isHeader || column == 2 ? FontWeight.Bold : FontWeight.Normal,
                Foreground = isHeader ? Brushes.Gray : Brushes.Black,
                HorizontalAlignment = column >= 2 ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(text, column);
            grid.Children.Add(text);
        }

        if (medal != Medal.Yok)
        {
            var (fill, stroke) = MedalColors(medal);
            var dot = new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 12,
                Height = 12,
                Fill = new SolidColorBrush(Color.Parse(fill)),
                Stroke = new SolidColorBrush(Color.Parse(stroke)),
                StrokeThickness = 1.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 6, 0)
            };
            grid.Children.Add(dot);
        }

        return new Border
        {
            Child = grid,
            Padding = new Thickness(8, 5),
            CornerRadius = new CornerRadius(6),
            Background = isHeader ? Brushes.Transparent : new SolidColorBrush(Color.Parse("#F2F4F7"))
        };
    }

    private void SaveSettings()
    {
        _settingsStore.Save(_settings);
        ShowWarnings();
    }

    /// <summary>Dosya/ses hatalarını uygulamayı durdurmadan yan panelde gösterir.</summary>
    private void ShowWarnings()
    {
        string? warning = _leaderboard.LastError ?? _settingsStore.LastError ?? _sound.LastError;
        WarningText.Text = warning is null ? string.Empty : "Uyarı: " + warning;
        WarningText.IsVisible = warning is not null;
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        base.OnClosed(e);
    }
}
