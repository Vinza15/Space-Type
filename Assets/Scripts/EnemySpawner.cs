using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class EnemySpawner : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private WordBank wordBank;
    [SerializeField] private Transform towerTarget;

    [Header("Prefab Musuh")]
    [Tooltip("Meteoroid = Scout (1 kata, cepat) — isi dengan Meteorid.prefab")]
    [SerializeField] private Enemy meteoroidPrefab;
    [Tooltip("Asteroid = Soldier (2 kata, sedang) — isi dengan Asteroid.prefab")]
    [SerializeField] private Enemy asteroidPrefab;
    [Tooltip("Siderit = Tank (3 kata, lambat) — isi dengan Siderit.prefab")]
    [SerializeField] private Enemy sideritPrefab;
    [Tooltip("Planetoid = Boss (rantai kata, sangat lambat) — isi dengan Planetoid.prefab")]
    [SerializeField] private Enemy planetoidPrefab;

    [Header("Efek Hancur Per Tipe (Opsional)")]
    [SerializeField] private GameObject meteoroidDestroyEffect;
    [SerializeField] private GameObject asteroidDestroyEffect;
    [SerializeField] private GameObject sideritDestroyEffect;
    [SerializeField] private GameObject planetoidDestroyEffect;

    [Header("Pengaturan Spawn Melingkar")]
    [Range(2f, 20f)]
    [SerializeField] private float spawnRadius = 8.5f;
    [Tooltip("Memastikan batas spawn mengikuti tepi kamera; pakai padding negatif agar muncul dari luar layar")]
    [SerializeField] private bool clampToCameraView = true;
    [Tooltip("Positif = masuk ke dalam layar, Negatif = di luar batas kamera")]
    [Range(-5f, 4f)]
    [SerializeField] private float screenEdgePadding = 0.7f;
    [Tooltip("Tambahan jarak khusus di sisi atas layar (positif = ke dalam, negatif = ke luar)")]
    [Range(-3f, 3f)]
    [SerializeField] private float topExtraPadding = 0.25f;

    [Header("Aturan Kepadatan & Jeda Acak")]
    [Min(1)]
    [SerializeField] private int maxActiveEnemies = 2;
    [SerializeField] private float minSpawnDelay = 2.0f;
    [SerializeField] private float maxSpawnDelay = 4.5f;
    [Tooltip("Jeda singkat saat layar kosong agar selalu ada musuh aktif")]
    [SerializeField] private float emptyBoardRespawnDelay = 0.15f;
    [Min(1)]
    [SerializeField] private int maxActiveTanks = 1;
    [Min(1)]
    [Tooltip("Batas maksimal musuh multi-kata (Soldier/Tank/Boss) aktif bersamaan di layar")]
    [SerializeField] private int maxActiveMultiWord = 1;
    [Tooltip("Jarak sudut minimal (derajat) dari 3 sudut spawn terakhir")]
    [SerializeField] private float minSpawnAngleSeparation = 40f;

    [Header("Bobot & Kontrol Kesulitan (Diatur DifficultyManager)")]
    [SerializeField] private bool autoStartTestWave = false;
    [SerializeField] private float testSpeedMultiplier = 1f;
    [SerializeField] private WordDifficulty testWordDifficulty = WordDifficulty.Short;
    [SerializeField] private int planetoidWordCount = 3;
    [SerializeField] private int weightScout = 100;
    [SerializeField] private int weightSoldier = 0;
    [SerializeField] private int weightTank = 0;

    private readonly List<Enemy> activeEnemies = new List<Enemy>();
    private readonly HashSet<char> usedFirstChars = new HashSet<char>();
    private readonly HashSet<string> excludedWords = new HashSet<string>();
    private readonly Queue<float> recentSpawnAnglesDeg = new Queue<float>(3);

    private float spawnTimer;
    private float currentDelayMultiplier = 1f;
    private int baseMaxActiveEnemies;
    private bool bossPending;
    private bool isSpawning;
    private bool wasAtCap;

    public IReadOnlyList<Enemy> ActiveEnemies => activeEnemies;
    public int BaseMaxActiveEnemies => baseMaxActiveEnemies;
    public float MinSpawnDelay => minSpawnDelay;
    public float MaxSpawnDelay => maxSpawnDelay;

    /// <summary>Dipanggil setiap kali musuh dihancurkan oleh ketikan pemain (bukan tabrak tower).</summary>
    public static event System.Action OnAnyEnemyKilledByPlayer;

    private void Awake()
    {
        baseMaxActiveEnemies = maxActiveEnemies;
    }

    private void Start()
    {
        if (autoStartTestWave)
        {
            StartSpawning();
        }
    }

    public void StartSpawning()
    {
        if (isSpawning)
        {
            return;
        }

        isSpawning = true;
        // Langsung spawn musuh pertama agar arena tidak kosong di awal
        spawnTimer = emptyBoardRespawnDelay;
    }

    public void ApplyDifficulty(
        float speedMultiplier,
        float delayMultiplier,
        int maxActive,
        int wScout,
        int wSoldier,
        int wTank,
        WordDifficulty meteoroidDifficulty,
        int maxTanks,
        int maxMultiWord = 1)
    {
        testSpeedMultiplier = Mathf.Max(0.1f, speedMultiplier);
        currentDelayMultiplier = Mathf.Max(0.1f, delayMultiplier);
        maxActiveEnemies = Mathf.Max(1, maxActive);
        weightScout = Mathf.Max(0, wScout);
        weightSoldier = Mathf.Max(0, wSoldier);
        weightTank = Mathf.Max(0, wTank);
        testWordDifficulty = meteoroidDifficulty;
        maxActiveTanks = Mathf.Max(1, maxTanks);
        maxActiveMultiWord = Mathf.Max(1, maxMultiWord);
    }

    public void TriggerBoss()
    {
        bossPending = true;
    }

    private void Update()
    {
        if (!isSpawning)
        {
            return;
        }

        // Tahan spawn saat jumlah musuh aktif sudah mencapai batas maksimal
        if (activeEnemies.Count >= maxActiveEnemies)
        {
            wasAtCap = true;
            return;
        }

        // Setelah turun dari batas maksimal, jadwalkan ulang jeda acak agar tidak selalu penuh 3 musuh
        if (wasAtCap)
        {
            wasAtCap = false;
            spawnTimer = GetRandomSpawnDelay();
        }

        // Pastikan selalu ada minimal 1 musuh aktif bila semua musuh di layar habis terbunuh
        if (activeEnemies.Count == 0 && spawnTimer > emptyBoardRespawnDelay)
        {
            spawnTimer = emptyBoardRespawnDelay;
        }

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            SpawnTestEnemy();
            spawnTimer = GetRandomSpawnDelay();
        }
    }

    private float GetRandomSpawnDelay()
    {
        float min = Mathf.Min(minSpawnDelay, maxSpawnDelay) * currentDelayMultiplier;
        float max = Mathf.Max(minSpawnDelay, maxSpawnDelay) * currentDelayMultiplier;
        return Random.Range(min, max);
    }

    private void SpawnTestEnemy()
    {
        EnemyType typeToSpawn = PickEnemyType();
        SpawnEnemy(typeToSpawn, testWordDifficulty, testSpeedMultiplier);
    }

    private EnemyType PickEnemyType()
    {
        int activeSoldiers = CountActiveByType(EnemyType.Asteroid);
        int activeTanks = CountActiveByType(EnemyType.Siderit);
        int activeBosses = CountActiveByType(EnemyType.Planetoid);
        int activeMultiWord = activeSoldiers + activeTanks + activeBosses;

        // Jika boss menunggu dan arena bebas dari Boss maupun Tank, spawn Boss lalu matikan flag
        if (bossPending && activeBosses == 0 && activeTanks == 0)
        {
            bossPending = false;
            return EnemyType.Planetoid;
        }

        int totalWeight = weightScout + weightSoldier + weightTank;
        EnemyType selected = EnemyType.Meteoroid;

        if (totalWeight > 0)
        {
            int roll = Random.Range(0, totalWeight);
            if (roll < weightScout)
            {
                selected = EnemyType.Meteoroid;
            }
            else if (roll < weightScout + weightSoldier)
            {
                selected = EnemyType.Asteroid;
            }
            else
            {
                selected = EnemyType.Siderit;
            }
        }

        // Batasi jumlah musuh multi-kata (Soldier/Tank/Boss) aktif bersamaan agar layar tidak penuh kata panjang
        if ((selected == EnemyType.Asteroid || selected == EnemyType.Siderit) && activeMultiWord >= maxActiveMultiWord)
        {
            return EnemyType.Meteoroid;
        }

        // Batasi jumlah Tank aktif bersamaan; jika penuh, alihkan ke Scout atau Soldier
        if (selected == EnemyType.Siderit && activeTanks >= maxActiveTanks)
        {
            selected = PickLightEnemyFallback(activeMultiWord);
        }
        else if (selected == EnemyType.Planetoid && activeBosses >= 1)
        {
            selected = PickLightEnemyFallback(activeMultiWord);
        }

        return selected;
    }

    private EnemyType PickLightEnemyFallback(int activeMultiWord)
    {
        if (activeMultiWord >= maxActiveMultiWord)
        {
            return EnemyType.Meteoroid;
        }

        int lightTotal = weightScout + weightSoldier;
        if (lightTotal <= 0)
        {
            return EnemyType.Meteoroid;
        }

        return Random.Range(0, lightTotal) < weightScout
            ? EnemyType.Meteoroid
            : EnemyType.Asteroid;
    }

    private int CountActiveByType(EnemyType type)
    {
        int count = 0;
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            Enemy enemy = activeEnemies[i];
            if (enemy != null && enemy.IsAlive && enemy.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public Enemy SpawnEnemy(EnemyType type, WordDifficulty difficulty, float speedMultiplier)
    {
        Enemy prefab = GetPrefabForType(type);
        if (prefab == null)
        {
            Debug.LogWarning("[EnemySpawner] Prefab musuh belum diisi di Inspector!");
            return null;
        }

        Vector3 spawnPos = GetRandomCirclePosition();
        Enemy enemyInstance = Instantiate(prefab, spawnPos, Quaternion.identity);

        string[] words = BuildInitialWordChain(type, difficulty);
        GameObject destroyEffect = GetDestroyEffectForType(type);
        enemyInstance.Setup(type, words, speedMultiplier, towerTarget, difficulty, RequestNextWordForEnemy, destroyEffect);
        enemyInstance.OnEnemyDestroyed += HandleEnemyDestroyed;

        activeEnemies.Add(enemyInstance);
        return enemyInstance;
    }

    private Enemy GetPrefabForType(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.Asteroid: return asteroidPrefab != null ? asteroidPrefab : meteoroidPrefab;
            case EnemyType.Siderit: return sideritPrefab != null ? sideritPrefab : meteoroidPrefab;
            case EnemyType.Planetoid: return planetoidPrefab != null ? planetoidPrefab : meteoroidPrefab;
            default: return meteoroidPrefab;
        }
    }

    private GameObject GetDestroyEffectForType(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.Asteroid: return asteroidDestroyEffect;
            case EnemyType.Siderit: return sideritDestroyEffect;
            case EnemyType.Planetoid: return planetoidDestroyEffect;
            default: return meteoroidDestroyEffect;
        }
    }

    private Vector3 GetRandomCirclePosition()
    {
        const int maxAttempts = 5;
        float chosenAngleRad = Random.Range(0f, Mathf.PI * 2f);

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float candidateRad = attempt == 0 ? chosenAngleRad : Random.Range(0f, Mathf.PI * 2f);
            float candidateDeg = candidateRad * Mathf.Rad2Deg;

            if (IsAngleFarEnough(candidateDeg))
            {
                chosenAngleRad = candidateRad;
                break;
            }
        }

        RecordSpawnAngle(chosenAngleRad * Mathf.Rad2Deg);
        return GetSpawnPositionForAngle(chosenAngleRad, clampToCameraView);
    }

    private bool IsAngleFarEnough(float candidateDeg)
    {
        foreach (float prevDeg in recentSpawnAnglesDeg)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(candidateDeg, prevDeg)) < minSpawnAngleSeparation)
            {
                return false;
            }
        }
        return true;
    }

    private void RecordSpawnAngle(float angleDeg)
    {
        if (recentSpawnAnglesDeg.Count >= 3)
        {
            recentSpawnAnglesDeg.Dequeue();
        }
        recentSpawnAnglesDeg.Enqueue(angleDeg);
    }

    private Vector3 GetSpawnPositionForAngle(float angle, bool applyCameraClamp)
    {
        Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        Vector3 center = towerTarget != null ? towerTarget.position : Vector3.zero;
        float radius = spawnRadius;

        if (applyCameraClamp && Camera.main != null && Camera.main.orthographic)
        {
            Camera cam = Camera.main;
            float halfWidth = Mathf.Max(1f, cam.orthographicSize * cam.aspect - screenEdgePadding);
            // Tambahan padding atas bersifat opsional agar teks di atas musuh tetap terlihat utuh
            float topPadding = dir.y > 0f ? screenEdgePadding + topExtraPadding : screenEdgePadding;
            float halfHeight = Mathf.Max(1f, cam.orthographicSize - topPadding);

            float maxDistX = Mathf.Abs(dir.x) > 0.001f ? halfWidth / Mathf.Abs(dir.x) : float.MaxValue;
            float maxDistY = Mathf.Abs(dir.y) > 0.001f ? halfHeight / Mathf.Abs(dir.y) : float.MaxValue;
            radius = Mathf.Min(spawnRadius, maxDistX, maxDistY);
        }

        return center + dir * radius;
    }

    private string[] BuildInitialWordChain(EnemyType type, WordDifficulty difficulty)
    {
        CollectActiveFirstChars(null);
        excludedWords.Clear();

        int count = GetWordCountForType(type);
        string[] words = new string[count];
        words[0] = PickWordForEnemy(type, difficulty);
        return words;
    }

    private string RequestNextWordForEnemy(Enemy requester)
    {
        CollectActiveFirstChars(requester);
        excludedWords.Clear();

        // Pastikan kata ke-2, ke-3, dst tidak pernah mengulang kata atau huruf awal dari tahap sebelumnya pada musuh ini
        if (requester != null)
        {
            requester.AddUsedHistoryTo(usedFirstChars, excludedWords);
        }

        return PickWordForEnemy(requester.Type, requester.LevelWordDifficulty);
    }

    private string PickWordForEnemy(EnemyType type, WordDifficulty difficulty)
    {
        if (wordBank == null)
        {
            return "tes";
        }

        WordDifficulty enemyDifficulty = ResolveDifficultyForEnemy(type, difficulty);
        return wordBank.GetRandomWord(enemyDifficulty, usedFirstChars, excludedWords);
    }

    private WordDifficulty ResolveDifficultyForEnemy(EnemyType type, WordDifficulty levelDifficulty)
    {
        // Asteroid (Soldier) dan Siderit (Tank) dibatasi Short/Medium agar tidak terlalu berat
        if (type == EnemyType.Asteroid || type == EnemyType.Siderit)
        {
            if (levelDifficulty == WordDifficulty.Short)
            {
                return WordDifficulty.Short;
            }
            return Random.value < 0.5f ? WordDifficulty.Short : WordDifficulty.Medium;
        }

        // Planetoid (Boss) pakai difficulty level saat ini, tidak dipaksa panjang
        return levelDifficulty;
    }

    private void CollectActiveFirstChars(Enemy excludeEnemy)
    {
        usedFirstChars.Clear();
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            Enemy enemy = activeEnemies[i];
            if (enemy != null && enemy != excludeEnemy && enemy.IsAlive && !string.IsNullOrEmpty(enemy.CurrentWord))
            {
                usedFirstChars.Add(enemy.CurrentWord[0]);
            }
        }
    }

    private int GetWordCountForType(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.Meteoroid: return 1;
            case EnemyType.Asteroid: return 2;
            case EnemyType.Siderit: return 3;
            case EnemyType.Planetoid: return Mathf.Max(2, planetoidWordCount);
            default: return 1;
        }
    }

    private void HandleEnemyDestroyed(Enemy enemy, bool killedByPlayer)
    {
        enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
        activeEnemies.Remove(enemy);

        // Beritahu sistem audio bahwa musuh mati oleh ketikan pemain
        if (killedByPlayer)
        {
            OnAnyEnemyKilledByPlayer?.Invoke();
        }
    }

    public void StopSpawning()
    {
        isSpawning = false;
    }

    public void ClearAllEnemies()
    {
        StopSpawning();
        bossPending = false;
        wasAtCap = false;
        recentSpawnAnglesDeg.Clear();

        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = activeEnemies[i];
            if (enemy != null)
            {
                enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
                Destroy(enemy.gameObject);
            }
        }

        activeEnemies.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        const int segments = 64;

        // Gambar lingkaran radius mentah jika clamp aktif agar terlihat bedanya
        if (clampToCameraView)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.45f);
            DrawSpawnRing(segments, false);
        }

        Gizmos.color = Color.cyan;
        DrawSpawnRing(segments, clampToCameraView);
    }

    private void DrawSpawnRing(int segments, bool applyCameraClamp)
    {
        Vector3 prevPoint = GetSpawnPositionForAngle(0f, applyCameraClamp);
        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 nextPoint = GetSpawnPositionForAngle(angle, applyCameraClamp);
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
    }
}
