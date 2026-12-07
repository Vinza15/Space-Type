using System;
using UnityEngine;

/// <summary>
/// Meningkatkan kesulitan spawner secara bertahap berdasarkan waktu bertahan hidup.
/// </summary>
public class DifficultyManager : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private Tower tower;

    [Header("Progresi Waktu")]
    [Tooltip("Jumlah detik bertahan untuk naik 1 tingkat L")]
    [Min(1f)]
    [SerializeField] private float secondsPerLevel = 12f;
    [Tooltip("Interval pembaruan kesulitan ke spawner (detik). 0 = setiap frame.")]
    [Min(0f)]
    [SerializeField] private float updateInterval = 1f;

    [Header("Kurva Jeda Spawn")]
    [SerializeField] private float delayReductionPerLevel = 0.015f;
    [SerializeField] private float minDelayMultiplier = 0.6f;

    [Header("Kecepatan musuh baru")]
    [Min(0f)] [SerializeField] private float speedGainPerLevel = .023f;
    [Min(1f)] [SerializeField] private float maxSpeedMultiplier = 1.4f;

    [Header("Kurva Kepadatan Musuh")]
    [SerializeField] private float levelsPerExtraEnemy = 5f;
    [SerializeField] private int maxActiveCap = 3;
    [SerializeField] private float doubleTankLevel = 10f;

    [Header("Ambang Tingkat (L) Bobot & Kata")]
    [SerializeField] private float tier2Level = 2f;
    [SerializeField] private float tier3Level = 5f;
    [SerializeField] private float tier4Level = 9f;
    [Range(0f, 1f)]
    [SerializeField] private float highLevelLongWordChance = 0.2f;

    [Header("Bobot Tipe (Scout / Soldier / Tank)")]
    [SerializeField] private Vector3Int tier1Weights = new Vector3Int(100, 0, 0);
    [SerializeField] private Vector3Int tier2Weights = new Vector3Int(70, 30, 0);
    [SerializeField] private Vector3Int tier3Weights = new Vector3Int(55, 30, 15);
    [SerializeField] private Vector3Int tier4Weights = new Vector3Int(45, 35, 20);

    [Header("Batas Musuh Multi-Kata")]
    [Min(1)]
    [SerializeField] private int maxMultiWordEarly = 2;
    [Min(1)]
    [SerializeField] private int maxMultiWordLate = 2;
    [SerializeField] private float multiWordIncreaseLevel = 6f;

    [Header("Jeda Santai (Breather)")]
    [SerializeField] private bool enableBreather = true;
    [Tooltip("Tingkat L pertama kali jeda santai mulai aktif")]
    [SerializeField] private float breatherStartLevel = 3f;
    [Tooltip("Jeda santai muncul setiap kenaikan L sebanyak nilai ini")]
    [Min(1f)]
    [SerializeField] private float breatherEveryLevels = 3f;
    [Min(1f)]
    [SerializeField] private float breatherDuration = 8f;
    [Tooltip("Pengali jeda spawn saat santai (lebih besar = spawn lebih jarang)")]
    [Min(1f)]
    [SerializeField] private float breatherDelayMultiplier = 1.6f;
    [Min(0)]
    [SerializeField] private int breatherMaxActiveReduction = 1;

    [Header("Boss")]
    [Tooltip("Interval kemunculan Boss dalam detik (dimulai pada detik ke-bossInterval)")]
    [Min(5f)]
    [SerializeField] private float bossInterval = 60f;

    [Header("Debug / Pengujian")]
    [Tooltip("Menambah nilai L awal agar tingkat lanjut mudah dites tanpa menunggu")]
    [Min(0f)]
    [SerializeField] private float startLevelOffset = 0f;
    [Min(0f)]
    [SerializeField] private float debugTimeMultiplier = 1f;

    private int baseMaxActive;
    private float elapsedPlayTime;
    private float updateTimer;
    private float nextBossTime;
    private float nextBreatherLevel;
    private float breatherTimer;
    private int currentDisplayLevel = 1;
    private bool isStarted;
    private bool isStopped;

    public float ElapsedPlayTime => elapsedPlayTime;
    public int CurrentLevel => currentDisplayLevel;

    public event Action<int> OnLevelChanged;

    private void Awake()
    {
        if (enemySpawner == null)
        {
            enemySpawner = FindFirstObjectByType<EnemySpawner>();
        }

        if (tower == null)
        {
            tower = FindFirstObjectByType<Tower>();
        }
    }

    private void OnEnable()
    {
        if (tower != null)
        {
            tower.OnTowerDestroyed += HandleTowerDestroyed;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    private void OnDisable()
    {
        if (tower != null)
        {
            tower.OnTowerDestroyed -= HandleTowerDestroyed;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }
    }

    private void Start()
    {
        if (enemySpawner == null)
        {
            Debug.LogWarning("[DifficultyManager] EnemySpawner tidak ditemukan!");
            enabled = false;
            return;
        }

        if (GameManager.Instance == null || GameManager.Instance.IsPlaying)
        {
            BeginProgression();
        }
        else
        {
            // Pastikan listener terdaftar jika GameManager.Instance baru diset setelah Awake
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    public void ResetProgression()
    {
        elapsedPlayTime = 0f;
        updateTimer = 0f;
        breatherTimer = 0f;
        nextBossTime = bossInterval;
        currentDisplayLevel = 1;
        isStarted = false;
        isStopped = false;
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.Playing && !isStarted)
        {
            BeginProgression();
        }
    }

    private void BeginProgression()
    {
        if (isStarted || enemySpawner == null)
        {
            return;
        }

        isStarted = true;
        baseMaxActive = Mathf.Max(1, enemySpawner.BaseMaxActiveEnemies);
        nextBossTime = bossInterval;

        // Jadwalkan jeda santai pertama di atas level awal (memperhitungkan startLevelOffset)
        float initialL = CalculateCurrentL();
        nextBreatherLevel = breatherStartLevel;
        while (nextBreatherLevel <= initialL)
        {
            nextBreatherLevel += Mathf.Max(1f, breatherEveryLevels);
        }

        ApplyCurrentDifficulty();
        enemySpawner.StartSpawning();
    }

    private void Update()
    {
        if (isStopped)
        {
            return;
        }

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (tower != null && tower.IsDestroyed)
        {
            isStopped = true;
            return;
        }

        float delta = Time.deltaTime * Mathf.Max(0f, debugTimeMultiplier);
        elapsedPlayTime += delta;

        if (elapsedPlayTime >= nextBossTime)
        {
            enemySpawner.TriggerBoss();
            nextBossTime += bossInterval;
        }

        float levelFloat = CalculateCurrentL();

        bool breatherStateChanged = false;
        if (breatherTimer > 0f)
        {
            breatherTimer -= delta;
            if (breatherTimer <= 0f)
            {
                breatherTimer = 0f;
                breatherStateChanged = true;
            }
        }

        if (enableBreather && levelFloat >= nextBreatherLevel)
        {
            while (nextBreatherLevel <= levelFloat)
            {
                nextBreatherLevel += Mathf.Max(1f, breatherEveryLevels);
            }
            breatherTimer = breatherDuration;
            breatherStateChanged = true;
        }

        int newDisplayLevel = Mathf.FloorToInt(levelFloat) + 1;
        bool levelIncreased = newDisplayLevel != currentDisplayLevel;
        if (levelIncreased)
        {
            currentDisplayLevel = newDisplayLevel;
            OnLevelChanged?.Invoke(currentDisplayLevel);
        }

        if (updateInterval <= 0f || levelIncreased || breatherStateChanged)
        {
            ApplyCurrentDifficulty();
            updateTimer = 0f;
            return;
        }

        updateTimer += Time.deltaTime;
        if (updateTimer >= updateInterval)
        {
            updateTimer = 0f;
            ApplyCurrentDifficulty();
        }
    }

    private float CalculateCurrentL()
    {
        return (elapsedPlayTime / Mathf.Max(0.1f, secondsPerLevel)) + startLevelOffset;
    }

    private void ApplyCurrentDifficulty()
    {
        float l = CalculateCurrentL();
        currentDisplayLevel = Mathf.FloorToInt(l) + 1;

        float delayMultiplier = Mathf.Max(minDelayMultiplier, 1f - delayReductionPerLevel * l);
        int maxActive = Mathf.Min(maxActiveCap, baseMaxActive + Mathf.FloorToInt(l / Mathf.Max(0.1f, levelsPerExtraEnemy)));

        Vector3Int weights = GetWeightsForLevel(l);
        int maxTanks = l >= doubleTankLevel ? 2 : 1;
        int maxMultiWord = l >= multiWordIncreaseLevel ? maxMultiWordLate : maxMultiWordEarly;
        WordDifficulty meteoroidDifficulty = GetMeteoroidDifficultyForLevel(l);

        // Saat jeda santai aktif, perlambat spawn, kurangi kepadatan, dan tahan Tank baru
        if (enableBreather && breatherTimer > 0f)
        {
            delayMultiplier *= breatherDelayMultiplier;
            maxActive = Mathf.Max(2, maxActive - breatherMaxActiveReduction);
            weights.z = 0;
            maxMultiWord = Mathf.Min(maxMultiWord, 1);
        }

        float speed = Mathf.Min(maxSpeedMultiplier, 1f + l * speedGainPerLevel);
        enemySpawner.ApplyDifficulty(
            speed,
            delayMultiplier,
            maxActive,
            weights.x,
            weights.y,
            weights.z,
            meteoroidDifficulty,
            maxTanks,
            maxMultiWord
        );
    }

    private Vector3Int GetWeightsForLevel(float l)
    {
        if (l < tier2Level) return tier1Weights;
        if (l < tier3Level) return tier2Weights;
        if (l < tier4Level) return tier3Weights;
        return tier4Weights;
    }

    private WordDifficulty GetMeteoroidDifficultyForLevel(float l)
    {
        if (l < tier2Level)
        {
            return WordDifficulty.Short;
        }

        if (l < tier3Level)
        {
            return UnityEngine.Random.value < 0.5f ? WordDifficulty.Short : WordDifficulty.Medium;
        }

        if (l < tier4Level)
        {
            return WordDifficulty.Medium;
        }

        return UnityEngine.Random.value < highLevelLongWordChance
            ? WordDifficulty.Long
            : WordDifficulty.Medium;
    }

    private void HandleTowerDestroyed()
    {
        isStopped = true;
    }
}
