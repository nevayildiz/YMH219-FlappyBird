using System.Collections.Generic;
using System.Linq;
using FlappyBird.Models;

namespace FlappyBird.Services;

/// <summary>En iyi 10 skoru tutan ve leaderboard.json dosyasında saklayan skor tablosu.</summary>
public sealed class Leaderboard
{
    public const int MaxEntries = 10;

    private readonly JsonFileStore<List<ScoreEntry>> _store = new("leaderboard.json");
    private readonly List<ScoreEntry> _entries;

    public Leaderboard()
    {
        // Bozuk/eksik kayıtları ayıkla
        _entries = (_store.Load() ?? new List<ScoreEntry>())
            .Where(e => e is not null && !string.IsNullOrWhiteSpace(e.PlayerName) && e.Score >= 0)
            .ToList();
        SortAndTrim();
    }

    public IReadOnlyList<ScoreEntry> Entries => _entries;

    public int BestScore => _entries.Count == 0 ? 0 : _entries[0].Score;

    public string? LastError => _store.LastError;

    public bool Qualifies(int score) =>
        score > 0 && (_entries.Count < MaxEntries || score > _entries[^1].Score);

    /// <summary>Skoru tabloya ekler.</summary>
    /// <returns>Tablodaki sıra (1-10) veya tabloya giremediyse -1.</returns>
    public int Add(ScoreEntry entry)
    {
        if (!Qualifies(entry.Score))
        {
            return -1;
        }

        _entries.Add(entry);
        SortAndTrim();
        _store.Save(_entries);

        int index = _entries.IndexOf(entry);
        return index >= 0 ? index + 1 : -1;
    }

    private void SortAndTrim()
    {
        // Yüksek skor önce; eşitlikte önce yapılan skor üstte kalır
        _entries.Sort((a, b) => a.Score != b.Score
            ? b.Score.CompareTo(a.Score)
            : a.PlayedAt.CompareTo(b.PlayedAt));

        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
        }
    }
}
