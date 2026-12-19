using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Ready, Playing, Paused, Won, Lost }

/// Stan gry, system fal i rosnącej trudności, wynik, pauza, reset. Powieś na pustym obiekcie "Game Manager".
/// Wygrana = przetrwanie wszystkich fal (domyślnie 6 x 20 s = 2 minuty). Przegrana = HP zamku 0.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Wartości STARTOWE z menu (fala 1). Są static, więc przeżywają reset sceny.
    public static int EnemyCount = 2;       // katapulty + armaty
    public static int ArcherCount = 1;      // łucznicy (strzały)
    public static int MeteorsPerMinute = 6;

    public CastleHealth castle;

    [Header("Fale")]
    public int totalWaves = 6;
    public float waveDuration = 20f;

    [Header("Przyrost trudności co falę")]
    public int enemiesPerWave = 1;
    public int archersPerWave = 1;
    public int meteorsPerWave = 4;
    [Tooltip("O ile szybciej strzelają wrogowie co falę (0.2 = +20%)")]
    public float difficultyPerWave = 0.2f;

    [Header("Limity")]
    public int maxEnemies = 10;
    public int maxArchers = 10;
    public int maxMeteorsPerMinute = 60;

    public GameState State { get; private set; } = GameState.Ready;
    public int CurrentWave { get; private set; } = 1;
    public float Elapsed { get; private set; }
    public int BlockedCount { get; private set; }
    public int CastleHits { get; private set; }

    public bool IsPlaying { get { return State == GameState.Playing; } }
    public float TotalTime { get { return totalWaves * waveDuration; } }
    public float TimeLeft { get { return Mathf.Max(0f, TotalTime - Elapsed); } }

    // aktualne wartości (start z menu + przyrost za każdą falę)
    public int CurrentEnemies { get { return Mathf.Min(maxEnemies, EnemyCount + (CurrentWave - 1) * enemiesPerWave); } }
    public int CurrentArchers { get { return Mathf.Min(maxArchers, ArcherCount + (CurrentWave - 1) * archersPerWave); } }
    public int CurrentMeteorsPerMinute
    {
        get { return Mathf.Min(maxMeteorsPerMinute, MeteorsPerMinute <= 0 ? 0 : MeteorsPerMinute + (CurrentWave - 1) * meteorsPerWave); }
    }
    public float Difficulty { get { return 1f + difficultyPerWave * (CurrentWave - 1); } }

    public int Score
    {
        get
        {
            int s = BlockedCount * 10 + (CurrentWave - 1) * 100;
            if (State == GameState.Won) s += 100 + (castle != null ? Mathf.RoundToInt(castle.Current) * 10 : 0);
            return s;
        }
    }

    const string BestKey = "CastleguardBestScore";
    public static int BestScore { get { return PlayerPrefs.GetInt(BestKey, 0); } }

    public event Action<int> OnWaveChanged;

    bool started;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        if (castle == null) castle = FindFirstObjectByType<CastleHealth>();
        if (FindFirstObjectByType<Effects>() == null) new GameObject("Effects").AddComponent<Effects>();
    }

    void Start()
    {
        if (castle != null) castle.OnDestroyed += Lose;
    }

    void OnDestroy()
    {
        if (castle != null) castle.OnDestroyed -= Lose;
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
    }

    void Update()
    {
        if (State != GameState.Playing) return;

        Elapsed += Time.deltaTime;

        int wave = Mathf.Min(totalWaves, 1 + (int)(Elapsed / waveDuration));
        if (wave != CurrentWave)
        {
            CurrentWave = wave;
            if (OnWaveChanged != null) OnWaveChanged(CurrentWave);
            Effects.PlayWave();
        }

        if (Elapsed >= TotalTime) Win();
    }

    public void StartOrResume()
    {
        if (State != GameState.Ready && State != GameState.Paused) return;

        State = GameState.Playing;
        Time.timeScale = 1f;

        if (!started)
        {
            started = true;
            if (OnWaveChanged != null) OnWaveChanged(CurrentWave);
            Effects.PlayWave();
        }
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
    }

    public void TogglePause()
    {
        if (State == GameState.Playing) Pause();
        else if (State == GameState.Paused) StartOrResume();
    }

    public void ResetGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void AddBlock() { BlockedCount++; }
    public void AddCastleHit() { if (IsPlaying) CastleHits++; }

    void Win()
    {
        if (State != GameState.Playing) return;
        Elapsed = Mathf.Min(Elapsed, TotalTime);
        State = GameState.Won;
        SaveBest();
        Effects.PlayWin();
    }

    void Lose()
    {
        if (State != GameState.Playing) return;
        State = GameState.Lost;
        SaveBest();
        Effects.PlayLose();
    }

    void SaveBest()
    {
        int s = Score;
        if (s > BestScore)
        {
            PlayerPrefs.SetInt(BestKey, s);
            PlayerPrefs.Save();
        }
    }
}