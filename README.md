# YMH219 - Flappy Bird

Nesne Tabanlı Programlama (YMH 219) dersi ek uygulama ödevi 1. Zamanlayıcı (timer) ve klavye olaylarıyla çalışan, Flappy Bird benzeri bir masaüstü oyunu. Ödevde istenenlerin yanında menü, skor tablosu, madalyalar, ses efektleri, altın ve kalkan bonusları ile gece/gündüz geçişi de var.

> **Not:** Föyde Visual Studio / Windows Forms belirtiliyor. macOS kullandığım için ders hocasının onayıyla **JetBrains Rider + Avalonia UI** ile geliştirdim. Avalonia, Windows Forms/WPF'e benzeyen ve Windows, macOS ve Linux'ta çalışan bir .NET arayüz kütüphanesi. Proje Windows'ta da aynı şekilde derlenip çalışır.

## Kullanılan Teknolojiler

| Teknoloji | Sürüm |
|---|---|
| C# / .NET | .NET 8.0 |
| Avalonia UI | 11.2.3 |
| IDE | JetBrains Rider |

NuGet paketleri: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`

Seslerin hepsi kodla üretiliyor (`SoundSynth`), projede hazır ses dosyası yok. Sesler açılışta belleğe yükleniyor ve işletim sistemine göre çalınıyor: macOS'ta AppKit'in `NSSound` sınıfı (P/Invoke ile, `afplay` yedek olarak), Windows'ta `winmm.dll` içindeki `PlaySound`, Linux'ta `aplay`.

## Kurulum ve Çalıştırma

1. [.NET 8 SDK](https://dotnet.microsoft.com/download) kurulu olmalı (`dotnet --version` ile kontrol edebilirsin).
2. Depoyu klonla:
   ```bash
   git clone https://github.com/nevayildiz/YMH219-FlappyBird.git
   cd YMH219-FlappyBird
   ```
3. Çalıştır:
   ```bash
   dotnet run --project FlappyBird
   ```
   Ya da `FlappyBird.sln` dosyasını Rider'da (veya Visual Studio'da) açıp **Run** ile başlat.

## Kontroller

| Tuş | İşlev |
|---|---|
| `Space` / `↑` / `W` / fare tıklaması | Zıpla (ilk basış oyunu başlatır) |
| `P` / `Esc` | Duraklat / devam et |
| `R` / `Enter` | Oyun bitince tekrar oyna |
| `M` | Ana menü |
| `S` | Sesi aç / kapat |

## Özellikler

### Ödevde istenen temel özellikler
- Kuş klavyeyle yukarı zıplar, yer çekimiyle aşağı düşer.
- 3 boru engeli sağdan sola hareket eder; ekrandan çıkan engel rastgele boşluk yüksekliğiyle sağa yeniden yerleştirilir.
- Boruya veya zemine çarpınca oyun durur, kuş yere düşer ve **GAME OVER** ekranı gösterilir.
- Geçilen her engel skoru 1 artırır.
- **Tekrar Oyna** / **Yeni Oyun** ile yeniden başlatma.
- Skor, hız, seviye ve oyun durumu `GameEngine` sınıfının özellikleriyle yönetilir.

### Menü ve skor tablosu
- Ana menü: oyuncu adı, zorluk seçimi (Kolay / Normal / Zor), skor tablosu.
- **Top 10 skor tablosu** `leaderboard.json` dosyasında saklanır (oyuncu, skor, altın, zorluk, tarih).
- Oyuncu adı, zorluk ve ses tercihi `settings.json` dosyasında hatırlanır.
- Skora göre madalya: **Bronz** (10), **Gümüş** (20), **Altın** (30), **Platin** (50).

### Oyun mekaniği
- Her 5 puanda seviye artar ve engeller hızlanır.
- 3. seviyeden itibaren bazı borular **yukarı aşağı hareket eder**.
- Boruların arasında **altınlar** çıkar; toplananlar sayılır.
- 2. seviyeden itibaren **kalkan** çıkabilir: bir çarpmayı affeder ve kısa süre dokunulmazlık verir (kuş yanıp söner).

### Görsellik
- Hızları farklı katmanlar (parallax): bulutlar, şehir silüeti, çalılar ve kayan zemin.
- Her 10 puanda **gece/gündüz geçişi** (yıldızlar, ay, güneş).
- Kanat çırpma animasyonu, hıza göre dönen kuş, başlıklı boru grafikleri, dönen altın.
- Çarpınca ekranda parlama efekti.

### Ses
- Zıplama, skor, seviye atlama, altın, kalkan alma, kalkan kırılması ve çarpma sesleri.
- Ses açılıp kapatılabilir; ses çalınamazsa oyun etkilenmez, yan panelde uyarı görünür.

## Sınıf Tasarımı

```
FlappyBird/
├── Models/                    → Oyun mantığı (arayüzden bağımsız)
│   ├── GameObject.cs          → Hareketli nesnelerin soyut taban sınıfı (konum, boyut, çarpışma)
│   ├── Bird.cs                → Kuş: yer çekimi, zıplama, kanat animasyonu, düşme
│   ├── PipePair.cs            → Üst+alt boru, sabit veya hareketli boşluk, taşıdığı bonus
│   ├── Collectible.cs         → Toplanabilir nesnelerin soyut sınıfı + Coin, ShieldPowerUp
│   ├── Hitbox.cs              → Çarpışma kontrolü için dikdörtgen (record struct)
│   ├── GameEngine.cs          → Oyun durumu ve kurallar; olay (event) yayınlar
│   ├── GameEventArgs.cs       → Motorun bildirdiği olay türleri
│   ├── Difficulty.cs          → Zorluk enum'u ve parametreleri (record)
│   ├── Medal.cs               → Madalya enum'u ve kuralları
│   ├── ScoreEntry.cs          → Skor tablosu kaydı (record)
│   └── AppSettings.cs         → Kullanıcı tercihleri
├── Services/
│   ├── JsonFileStore.cs       → Generic JSON dosya okuma/yazma (hata kontrollü)
│   ├── Leaderboard.cs         → Top 10 skor tablosu
│   ├── AppPaths.cs            → Veri klasörü yolları
│   └── Audio/
│       ├── SoundManager.cs    → Ses efektlerini üretir ve çalar
│       ├── SoundPlayers.cs    → ISoundPlayer arayüzü + macOS (NSSound) / Windows / komut satırı uygulamaları
│       └── SoundSynth.cs      → Ton/gürültü sentezleyip WAV dosyası yazar
├── Rendering/
│   └── GameRenderer.cs        → Motorun durumunu Canvas'a çizer (katmanlar, animasyonlar)
├── MainWindow.axaml(.cs)      → Ekranlar, girişler, göstergeler
├── App.axaml(.cs)
└── Program.cs
```

**Kullanılan nesne tabanlı kavramlar**

- **Kalıtım:** `Bird`, `PipePair` ve `Collectible` sınıfları `GameObject` sınıfından; `Coin` ve `ShieldPowerUp` sınıfları `Collectible` sınıfından türer.
- **Çok biçimlilik:** Her sınıf `Update()` metodunu kendine göre uygular. `PipePair`, `CollidesWith()` metodunu iki boruyu kontrol edecek şekilde override eder. Toplanan nesnenin etkisi tür kontrolüyle (`switch (item) { case Coin: ... }`) belirlenir.
- **Soyutlama ve arayüz:** `ISoundPlayer` arayüzünün her işletim sistemi için ayrı bir uygulaması var. `SoundManager` uygun oynatıcıyı seçer (biri çalışmazsa sıradakini dener) ve hangi sistemde çalıştığını bilmeden sadece `Play()` metodunu çağırır.
- **Kapsülleme:** Skor, seviye, hız ve kalkan gibi durumlar `GameEngine` içinde `private set` ile korunur; arayüz bunları sadece okur.
- **Generic sınıf:** `JsonFileStore<T>` hem skor tablosu hem ayarlar için kullanılır.
- **Olaylar (event):** `GameEngine`, `GameEvent` ve `GameEnded` olaylarını yayınlar. Pencere bu olaylara ses, efekt ve skor kaydıyla tepki verir.
- **Sorumlulukların ayrılması:** Kurallar `GameEngine`'de, çizim `GameRenderer`'da, dosya ve ses işlemleri `Services` klasöründe; pencere bunları birbirine bağlar.
- **Oyun döngüsü:** `DispatcherTimer` her 16 ms'de (~60 FPS) `GameEngine.Tick()` ve `GameRenderer.Render()` metodlarını çağırır.
- **Klavye olayları:** `KeyDown` (tunnel routing) ile zıplama, `KeyUp` ile tuş basılı tutulduğunda sürekli zıplamanın engellenmesi.
- **Hata kontrolü:** Dosya okuma/yazma ve ses hataları yakalanır; uygulama kapanmaz, kullanıcıya uyarı gösterilir.

## Veri Dosyaları

| Dosya | İçerik |
|---|---|
| `leaderboard.json` | En iyi 10 skor |
| `settings.json` | Oyuncu adı, zorluk, ses tercihi |
| `sounds/*.wav` | Açılışta üretilen ses efektleri |

Konum: macOS'ta `~/.config/YMH219-FlappyBird/`, Windows'ta `%APPDATA%\YMH219-FlappyBird\`

## Ekran Görüntüleri

| Ana menü | Oyun sırasında |
|---|---|
| ![Menü](docs/screenshots/menu.png) | ![Oyun](docs/screenshots/oyun.png) |

| Game Over | Skor tablosu |
|---|---|
| ![Game Over](docs/screenshots/gameover.png) | ![Skor tablosu](docs/screenshots/skor-tablosu.png) |

## Bilinen Sınırlamalar / Geliştirme Notları

- Fizik kare (tick) tabanlı; çok yavaş bir bilgisayarda oyun biraz yavaşlayabilir.
- İlk sürümde macOS'ta her ses için ayrı bir `afplay` süreci başlatılıyordu ve ses açıkken oyun takılıyordu. Sesler artık belleğe yüklenip `NSSound` ile çalınıyor. Linux'ta hâlâ `aplay` süreci kullanılıyor.
- Windows'ta `PlaySound` aynı anda tek ses çalar; yeni ses öncekini keser.
- Pencere boyutu sabit (400×600 oyun alanı).
- Görseller kodla çiziliyor, resim dosyası kullanılmıyor.

## Öğrenci Bilgileri

- **Ad Soyad:** Neva Yıldız
- **Öğrenci No:** 250541034
