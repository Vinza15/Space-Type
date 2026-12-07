using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public enum EnemyType
{
    Meteoroid,
    Asteroid,
    Siderit,
    Planetoid
}

public class Enemy : MonoBehaviour
{
    [Header("Konfigurasi Tipe Musuh")]
    [SerializeField] private EnemyType enemyType = EnemyType.Meteoroid;
    [SerializeField] private float moveSpeed = 0.8f;
    [SerializeField] private int towerDamage = 1;

    [Header("Referensi Visual & Teks")]
    [Tooltip("Objek child khusus visual (berisi SpriteRenderer & EnemyHighlight) agar teks tidak ikut berputar.")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private TMP_Text wordText;
    [SerializeField] private TMP_Text chainCounterText;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private GameObject lockHighlight;
    [SerializeField] private GameObject destroyEffectPrefab;

    [Header("Rotasi Melayang")]
    [SerializeField] private bool enableFloatingRotation = true;
    [SerializeField] private float minRotationSpeed = 15f;
    [SerializeField] private float maxRotationSpeed = 45f;
    [Tooltip("Variasi kecepatan putar agar terasa organik seperti benda di luar angkasa (0 = konstan).")]
    [Range(0f, 0.8f)]
    [SerializeField] private float rotationWobbleAmount = 0.25f;
    [SerializeField] private float rotationWobbleFrequency = 0.6f;
    [SerializeField] private bool randomInitialRotation = true;

    [Header("Background Teks")]
    [SerializeField] private bool enableTextBackground = true;
    [SerializeField] private Color textBackgroundColor = new Color(0f, 0f, 0f, 0.65f);
    [Tooltip("Jarak tambahan (kiri-kanan, atas-bawah) di luar ukuran teks.")]
    [SerializeField] private Vector2 textBackgroundPadding = new Vector2(0.18f, 0.08f);
    [Tooltip("Opsional: sprite capsule 9-slice. Kosongkan untuk otomatis pakai capsule prosedural.")]
    [SerializeField] private Sprite textBackgroundSprite;
    [Tooltip("Aktifkan jika sprite capsule bawaan berbentuk vertikal sehingga perlu diputar 90 derajat.")]
    [SerializeField] private bool rotateBackground90 = true;

    [Header("Warna Feedback Ketikan")]
    [SerializeField] private string typedHexColor = "#4DFF66";
    [SerializeField] private Color normalTextColor = Color.white;
    [SerializeField] private Color errorFlashColor = new Color(1f, 0.25f, 0.25f, 1f);
    [SerializeField] private float errorFlashDuration = 0.14f;
    [Tooltip("Jika aktif, warna badan musuh juga ikut berubah menjadi Locked Tint saat terkunci")]
    [SerializeField] private bool tintBodyWhenLocked = false;
    [SerializeField] private Color lockedTint = new Color(1f, 0.92f, 0.45f, 1f);

    private Transform targetTransform;
    private string[] wordChain;
    private int currentWordIndex;
    private int typedCharIndex;
    private Func<Enemy, string> nextWordProvider;
    private WordDifficulty levelWordDifficulty;
    private bool isLocked;
    private bool isAlive = true;
    private bool isDying;

    private float baseMoveSpeed;
    private Vector3 pulseDestination;
    private float pulseTime;
    private float currentRotationSpeed;
    private float rotationPhaseOffset;
    private Color baseBodyColor = Color.white;
    private float errorTimer;
    private float deathTimer;
    private const float DeathAnimDuration = 0.14f;
    private Vector3 initialScale;
    private Vector3 initialWordTextScale = Vector3.one;
    private Vector3 initialChainTextScale = Vector3.one;
    private Vector3 initialWordLocalPos;
    private Vector2 cachedWordHalfSize;
    private Camera mainCamera;
    private SpriteRenderer textBackgroundRenderer;
    private static Sprite cachedCapsuleSprite;

    // Dipakai ulang untuk menghindari alokasi string berulang di memory
    private readonly StringBuilder textBuilder = new StringBuilder(64);

    public EnemyType Type => enemyType;
    public WordDifficulty LevelWordDifficulty => levelWordDifficulty;
    public bool IsAlive => isAlive;
    public bool IsLocked => isLocked;
    public string CurrentWord => (wordChain != null && currentWordIndex < wordChain.Length) ? wordChain[currentWordIndex] : string.Empty;
    public char CurrentExpectedChar => (typedCharIndex < CurrentWord.Length) ? CurrentWord[typedCharIndex] : '\0';
    public bool IsCurrentWordCompleted => typedCharIndex >= CurrentWord.Length;
    public bool HasNextWord => wordChain != null && (currentWordIndex + 1) < wordChain.Length;

    public void AddUsedHistoryTo(HashSet<char> firstChars, HashSet<string> words)
    {
        if (wordChain == null)
        {
            return;
        }

        int limit = Mathf.Min(currentWordIndex + 1, wordChain.Length);
        for (int i = 0; i < limit; i++)
        {
            string w = wordChain[i];
            if (string.IsNullOrEmpty(w))
            {
                continue;
            }

            words?.Add(w);
            firstChars?.Add(w[0]);
        }
    }

    public event Action<Enemy, bool> OnEnemyDestroyed;

    private void Awake()
    {
        if (bodyRenderer == null)
        {
            bodyRenderer = visualRoot != null
                ? visualRoot.GetComponent<SpriteRenderer>()
                : GetComponent<SpriteRenderer>();

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        if (visualRoot == null && bodyRenderer != null && bodyRenderer.transform != transform)
        {
            visualRoot = bodyRenderer.transform;
        }

        if (wordText == null)
        {
            wordText = GetComponentInChildren<TMP_Text>();
        }

        if (bodyRenderer != null)
        {
            baseBodyColor = bodyRenderer.color;
        }

        baseMoveSpeed = moveSpeed;
        initialScale = transform.localScale;
        mainCamera = Camera.main;

        if (wordText != null)
        {
            initialWordTextScale = wordText.transform.localScale;
            initialWordLocalPos = wordText.transform.localPosition;
        }

        if (chainCounterText != null)
        {
            initialChainTextScale = chainCounterText.transform.localScale;
        }

        SyncTextScale();
        SetupTextBackground();

        if (lockHighlight != null)
        {
            lockHighlight.SetActive(false);
        }
    }

    public void Setup(
        EnemyType type,
        string[] words,
        float speedMultiplier,
        Transform target,
        WordDifficulty difficulty = WordDifficulty.Short,
        Func<Enemy, string> onRequestNextWord = null,
        GameObject destroyEffectOverride = null)
    {
        enemyType = type;
        wordChain = words;
        currentWordIndex = 0;
        typedCharIndex = 0;
        levelWordDifficulty = difficulty;
        nextWordProvider = onRequestNextWord;
        if (destroyEffectOverride != null)
        {
            destroyEffectPrefab = destroyEffectOverride;
        }
        isLocked = false;
        isAlive = true;
        isDying = false;
        targetTransform = target;

        moveSpeed = baseMoveSpeed * speedMultiplier;
        InitializeFloatingRotation();
        SyncTextScale();

        if (lockHighlight != null)
        {
            lockHighlight.SetActive(false);
        }

        UpdateCachedWordBounds();
        RefreshWordDisplay();
        ClampWordTextToCamera(0.2f);
    }

    private void Update()
    {
        if (isDying)
        {
            UpdateDeathAnimation();
            return;
        }

        if (!isAlive)
        {
            return;
        }

        MoveTowardTarget();
        UpdateFloatingRotation();
        UpdateErrorFlashTimer();
    }

    private void LateUpdate()
    {
        SyncTextScale();
        ClampWordTextToCamera(0.2f);
    }

    private void ClampWordTextToCamera(float padding)
    {
        if (wordText == null || !isAlive)
        {
            return;
        }

        wordText.transform.localPosition = initialWordLocalPos;

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null || !mainCamera.orthographic)
        {
            return;
        }

        float camHalfH = mainCamera.orthographicSize;
        float camHalfW = camHalfH * mainCamera.aspect;
        Vector3 camPos = mainCamera.transform.position;

        float minX = camPos.x - camHalfW + padding + cachedWordHalfSize.x;
        float maxX = camPos.x + camHalfW - padding - cachedWordHalfSize.x;
        float minY = camPos.y - camHalfH + padding + cachedWordHalfSize.y;
        float maxY = camPos.y + camHalfH - padding - cachedWordHalfSize.y;

        Vector3 worldPos = wordText.transform.position;
        if (minX <= maxX) worldPos.x = Mathf.Clamp(worldPos.x, minX, maxX);
        if (minY <= maxY) worldPos.y = Mathf.Clamp(worldPos.y, minY, maxY);
        GameManager game = GameManager.Instance;
        if (game != null && game.IsArcade && game.IsPlaying && game.Display != null)
        {
            Rect hud = game.Display.HudWorldBounds(mainCamera);
            // Expand the obstruction by the label size so the whole word clears the strip.
            Vector2 gap = cachedWordHalfSize + Vector2.one * padding;
            Rect blocked = Rect.MinMaxRect(hud.xMin - gap.x, hud.yMin - gap.y,
                                           hud.xMax + gap.x, hud.yMax + gap.y);
            if (blocked.Contains(worldPos))
            {
                float x = worldPos.x, y = worldPos.y;
                float dx = float.PositiveInfinity, dy = float.PositiveInfinity;
                Consider(blocked.xMin, worldPos.x, minX, maxX, ref dx, ref x);
                Consider(blocked.xMax, worldPos.x, minX, maxX, ref dx, ref x);
                Consider(blocked.yMin, worldPos.y, minY, maxY, ref dy, ref y);
                Consider(blocked.yMax, worldPos.y, minY, maxY, ref dy, ref y);
                if (dy < dx) worldPos.y = y;
                else worldPos.x = x;
            }
        }
        wordText.transform.position = worldPos;
    }

    private static void Consider(float candidate, float origin, float min, float max,
                                 ref float bestDistance, ref float bestPosition)
    {
        float distance = Mathf.Abs(candidate - origin);
        if (candidate < min || candidate > max || distance >= bestDistance) return;
        bestDistance = distance;
        bestPosition = candidate;
    }

    private void UpdateCachedWordBounds()
    {
        if (wordText == null || string.IsNullOrEmpty(CurrentWord))
        {
            cachedWordHalfSize = Vector2.zero;
            return;
        }

        // Hitung ukuran teks hanya saat kata berganti agar tidak membebani frame
        Vector2 preferred = wordText.GetPreferredValues(CurrentWord);
        cachedWordHalfSize = new Vector2(
            preferred.x * Mathf.Abs(initialWordTextScale.x) * 0.5f,
            preferred.y * Mathf.Abs(initialWordTextScale.y) * 0.5f
        );
    }

    private void SyncTextScale()
    {
        if (wordText != null)
        {
            ApplyConstantWorldScale(wordText.transform, initialWordTextScale);
        }

        if (chainCounterText != null)
        {
            ApplyConstantWorldScale(chainCounterText.transform, initialChainTextScale);
        }
    }

    private void ApplyConstantWorldScale(Transform target, Vector3 desiredWorldScale)
    {
        Transform parent = target.parent;
        if (parent == null)
        {
            target.localScale = desiredWorldScale;
            return;
        }

        // Menjaga ukuran teks tetap konstan meski prefab atau tipe musuh di-scale
        Vector3 parentScale = parent.lossyScale;
        float x = Mathf.Abs(parentScale.x) > 0.0001f ? desiredWorldScale.x / parentScale.x : desiredWorldScale.x;
        float y = Mathf.Abs(parentScale.y) > 0.0001f ? desiredWorldScale.y / parentScale.y : desiredWorldScale.y;
        float z = Mathf.Abs(parentScale.z) > 0.0001f ? desiredWorldScale.z / parentScale.z : desiredWorldScale.z;
        target.localScale = new Vector3(x, y, z);
    }

    private void MoveTowardTarget()
    {
        if (pulseTime > 0f)
        {
            float step = Mathf.Min(Time.deltaTime, pulseTime);
            transform.position = Vector3.Lerp(transform.position, pulseDestination, step / pulseTime);
            pulseTime -= step;
            return;
        }
        Vector3 destination = targetTransform != null ? targetTransform.position : Vector3.zero;
        transform.position = Vector3.MoveTowards(transform.position, destination, moveSpeed * Time.deltaTime);
    }

    public void Repel(Vector3 origin)
    {
        Vector3 offset = transform.position - origin;
        if (!isAlive || offset.sqrMagnitude > ArcadeRun.PulseRadius * ArcadeRun.PulseRadius) return;
        Vector3 direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector3.up;
        pulseDestination = transform.position + direction * 1.8f;
        pulseTime = 0.22f;
    }

    private void InitializeFloatingRotation()
    {
        if (!enableFloatingRotation || visualRoot == null)
        {
            return;
        }

        float minSpeed = Mathf.Min(minRotationSpeed, maxRotationSpeed);
        float maxSpeed = Mathf.Max(minRotationSpeed, maxRotationSpeed);
        float direction = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        currentRotationSpeed = UnityEngine.Random.Range(minSpeed, maxSpeed) * direction;
        rotationPhaseOffset = UnityEngine.Random.Range(0f, 10f);

        if (randomInitialRotation)
        {
            visualRoot.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        }

        if (lockHighlight != null && !lockHighlight.transform.IsChildOf(visualRoot))
        {
            lockHighlight.transform.rotation = visualRoot.rotation;
        }
    }

    private void UpdateFloatingRotation()
    {
        if (!enableFloatingRotation || visualRoot == null)
        {
            return;
        }

        float wobble = 1f;
        if (rotationWobbleAmount > 0f && rotationWobbleFrequency > 0f)
        {
            wobble += Mathf.Sin((Time.time + rotationPhaseOffset) * rotationWobbleFrequency * 2f * Mathf.PI) * rotationWobbleAmount;
        }

        visualRoot.Rotate(0f, 0f, currentRotationSpeed * wobble * Time.deltaTime);

        if (lockHighlight != null && !lockHighlight.transform.IsChildOf(visualRoot))
        {
            lockHighlight.transform.rotation = visualRoot.rotation;
        }
    }

    private void UpdateErrorFlashTimer()
    {
        if (errorTimer <= 0f)
        {
            return;
        }

        errorTimer -= Time.deltaTime;
        if (errorTimer <= 0f)
        {
            RefreshWordDisplay();
        }
    }

    private void UpdateDeathAnimation()
    {
        deathTimer += Time.deltaTime;
        float t = Mathf.Clamp01(deathTimer / DeathAnimDuration);
        transform.localScale = Vector3.Lerp(initialScale, initialScale * 1.3f, t);

        if (bodyRenderer != null)
        {
            Color c = bodyRenderer.color;
            c.a = 1f - t;
            bodyRenderer.color = c;
        }

        if (t >= 1f)
        {
            Destroy(gameObject);
        }
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;

        if (lockHighlight != null)
        {
            lockHighlight.SetActive(locked);
        }

        if (bodyRenderer != null)
        {
            bool shouldTintBody = locked && (tintBodyWhenLocked || lockHighlight == null);
            bodyRenderer.color = shouldTintBody ? lockedTint : baseBodyColor;
        }
    }

    public void AdvanceTypedChar()
    {
        if (typedCharIndex < CurrentWord.Length)
        {
            typedCharIndex++;
            errorTimer = 0f;
            RefreshWordDisplay();
        }
    }

    public void ResetTypedProgress()
    {
        if (typedCharIndex != 0)
        {
            typedCharIndex = 0;
            RefreshWordDisplay();
        }
    }

    public void MoveToNextWord()
    {
        if (!HasNextWord)
        {
            return;
        }

        // Ambil kata baru secara dinamis agar huruf awalnya tetap berbeda dari semua musuh yang sedang aktif
        string dynamicWord = nextWordProvider != null ? nextWordProvider.Invoke(this) : null;
        currentWordIndex++;
        if (!string.IsNullOrEmpty(dynamicWord))
        {
            wordChain[currentWordIndex] = dynamicWord;
        }

        typedCharIndex = 0;
        errorTimer = 0f;
        UpdateCachedWordBounds();
        RefreshWordDisplay();
        ClampWordTextToCamera(0.2f);
    }

    public void TriggerErrorFlash()
    {
        errorTimer = errorFlashDuration;
        if (wordText != null)
        {
            // Mengubah warna teks penuh saat salah ketik agar langsung terlihat tanpa mereset progres
            wordText.text = CurrentWord;
            wordText.color = errorFlashColor;
        }
    }

    public void KillByPlayer()
    {
        if (!isAlive)
        {
            return;
        }

        isAlive = false;
        isDying = true;
        deathTimer = 0f;
        baseMoveSpeed = moveSpeed;
        initialScale = transform.localScale;
        SetLocked(false);

        if (wordText != null)
        {
            wordText.enabled = false;
        }

        if (textBackgroundRenderer != null)
        {
            textBackgroundRenderer.enabled = false;
        }

        if (chainCounterText != null)
        {
            chainCounterText.enabled = false;
        }

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.enabled = false;
        }

        if (destroyEffectPrefab != null)
        {
            // Mempertahankan rotasi asli prefab partikel agar arah sebaran 2D tidak tereset
            GameObject effectObj = Instantiate(destroyEffectPrefab, transform.position, destroyEffectPrefab.transform.rotation);
            float destroyDelay = 0f;
            ParticleSystem[] particleSystems = effectObj.GetComponentsInChildren<ParticleSystem>();
            for (int i = 0; i < particleSystems.Length; i++)
            {
                ParticleSystem.MainModule main = particleSystems[i].main;
                float totalDuration = main.duration + main.startLifetime.constantMax + 0.1f;
                if (totalDuration > destroyDelay)
                {
                    destroyDelay = totalDuration;
                }
            }
            Destroy(effectObj, destroyDelay > 0f ? destroyDelay : 2f);
        }

        OnEnemyDestroyed?.Invoke(this, true);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isAlive || !other.CompareTag("Tower"))
        {
            return;
        }

        Tower tower = other.GetComponent<Tower>();
        if (tower != null)
        {
            tower.TakeDamage(towerDamage);
        }

        isAlive = false;
        SetLocked(false);
        OnEnemyDestroyed?.Invoke(this, false);
        Destroy(gameObject);
    }

    private void RefreshWordDisplay()
    {
        if (wordText == null)
        {
            return;
        }

        string word = CurrentWord;
        wordText.color = normalTextColor;

        if (typedCharIndex > 0 && typedCharIndex <= word.Length)
        {
            textBuilder.Clear();
            textBuilder.Append("<color=");
            textBuilder.Append(typedHexColor);
            textBuilder.Append(">");
            textBuilder.Append(word, 0, typedCharIndex);
            textBuilder.Append("</color>");
            textBuilder.Append(word, typedCharIndex, word.Length - typedCharIndex);
            wordText.text = textBuilder.ToString();
        }
        else
        {
            wordText.text = word;
        }

        if (chainCounterText != null)
        {
            int remaining = wordChain != null ? (wordChain.Length - currentWordIndex) : 0;
            chainCounterText.text = remaining > 1 ? $"({remaining})" : string.Empty;
        }

        UpdateTextBackgroundSize();
    }

    private void SetupTextBackground()
    {
        if (!enableTextBackground || wordText == null || textBackgroundRenderer != null)
        {
            return;
        }

        GameObject bgObj = new GameObject("TextBackground");
        bgObj.transform.SetParent(wordText.transform, false);
        bgObj.transform.localPosition = Vector3.zero;
        bgObj.transform.localRotation = Quaternion.identity;
        bgObj.transform.localScale = Vector3.one;

        textBackgroundRenderer = bgObj.AddComponent<SpriteRenderer>();
        textBackgroundRenderer.sprite = textBackgroundSprite != null ? textBackgroundSprite : GetOrCreateCapsuleSprite();
        textBackgroundRenderer.drawMode = SpriteDrawMode.Sliced;
        textBackgroundRenderer.color = textBackgroundColor;

        Renderer wordRenderer = wordText.GetComponent<Renderer>();
        if (wordRenderer != null)
        {
            textBackgroundRenderer.sortingLayerID = wordRenderer.sortingLayerID;
            textBackgroundRenderer.sortingOrder = wordRenderer.sortingOrder - 1;
        }
        else
        {
            textBackgroundRenderer.sortingOrder = 9;
        }
    }

    private void UpdateTextBackgroundSize()
    {
        if (textBackgroundRenderer == null || wordText == null)
        {
            return;
        }

        if (!enableTextBackground || string.IsNullOrEmpty(CurrentWord))
        {
            textBackgroundRenderer.enabled = false;
            return;
        }

        textBackgroundRenderer.enabled = wordText.enabled;
        textBackgroundRenderer.color = textBackgroundColor;

        wordText.ForceMeshUpdate();
        Bounds bounds = wordText.textBounds;
        if (bounds.size.x <= 0f || bounds.size.y <= 0f)
        {
            return;
        }

        float height = bounds.size.y + textBackgroundPadding.y * 2f;
        float width = Mathf.Max(bounds.size.x + textBackgroundPadding.x * 2f, height);

        textBackgroundRenderer.transform.localRotation = rotateBackground90
            ? Quaternion.Euler(0f, 0f, 90f)
            : Quaternion.identity;
        textBackgroundRenderer.size = rotateBackground90
            ? new Vector2(height, width)
            : new Vector2(width, height);
        textBackgroundRenderer.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, 0f);
    }

    private static Sprite GetOrCreateCapsuleSprite()
    {
        if (cachedCapsuleSprite != null)
        {
            return cachedCapsuleSprite;
        }

        const int resolution = 64;
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        tex.name = "ProceduralTextCapsuleTexture";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = resolution * 0.5f;
        float radius = center - 1f;
        Color[] pixels = new Color[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                float alpha = 1f - Mathf.SmoothStep(radius - 1.5f, radius, dist);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        // Border 31px pada 64x64 dengan PPU 512 membuat ujung kiri-kanan tetap setengah lingkaran saat di-slice
        cachedCapsuleSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, resolution, resolution),
            new Vector2(0.5f, 0.5f),
            512f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(31f, 31f, 31f, 31f)
        );
        cachedCapsuleSprite.name = "ProceduralTextCapsuleSprite";
        return cachedCapsuleSprite;
    }
}
