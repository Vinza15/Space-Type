using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ring perisai berputar di sekeliling Tower.
/// Pasang komponen ini di objek Tower (atau child manapun di bawahnya).
/// </summary>
public class TowerHealthRing : MonoBehaviour
{
    // ─────────────────────────────────────────────
    // Inspector Fields
    // ─────────────────────────────────────────────

    [Header("Referensi")]
    [Tooltip("Drag objek Tower ke sini.")]
    [SerializeField] private Tower tower;
    [Tooltip("Opsional: pilih sprite lingkaran bawaan Unity (misal Circle/Knob). Jika kosong, otomatis pakai sprite bawaan/prosedural.")]
    [SerializeField] private Sprite pipSprite;

    [Header("Ring")]
    [Tooltip("Jarak titik dari pusat tower.")]
    [SerializeField] private float ringRadius = 0.9f;
    [Tooltip("Ukuran satu titik (pip).")]
    [SerializeField] private float pipSize = 0.14f;
    [Tooltip("Kecepatan putar ring dalam derajat/detik. Positif = searah jarum jam (Unity 2D). Negatif = berlawanan.")]
    [SerializeField] private float rotationSpeed = 40f;
    [Tooltip("Sorting Order SpriteRenderer tiap pip.")]
    [SerializeField] private int sortingOrder = 3;

    [Header("Distribusi")]
    [Tooltip("True: titik selalu tersebar rata. False: slot tetap berdasarkan maxHp, kehilangan HP = celah.")]
    [SerializeField] private bool distributeEvenly = true;

    [Header("Warna HP")]
    [SerializeField] private Color colorHigh = Color.cyan;
    [SerializeField] private Color colorLow = Color.red;
    [Tooltip("Rasio HP di bawah nilai ini memakai warna kedua (default 0.3 = 30%).")]
    [SerializeField] private float thresholdLow = 0.3f;

    [Header("Denyut (HP Rendah)")]
    [Tooltip("Frekuensi denyut saat HP rendah (Hz).")]
    [SerializeField] private float pulseFrequency = 2f;

    [Header("Durasi Animasi")]
    [SerializeField] private float damageFadeDuration = 0.2f;
    [SerializeField] private float repositionDuration = 0.3f;
    [SerializeField] private float popDuration = 0.3f;

    [Header("Getaran Saat Hit")]
    [SerializeField] private float shakeIntensity = 0.05f;
    [SerializeField] private float shakeDuration = 0.1f;

    // ─────────────────────────────────────────────
    // Private State
    // ─────────────────────────────────────────────

    private Transform pivotTransform;
    private List<GameObject> pipObjects = new List<GameObject>();
    private List<SpriteRenderer> pipRenderers = new List<SpriteRenderer>();
    private List<float> pipTargetAngles = new List<float>();     // sudut lokal target (derajat)
    private List<float> pipCurrentAngles = new List<float>();    // sudut lokal saat ini (derajat)
    private List<Coroutine> pipRepoCoroutines = new List<Coroutine>();

    private Sprite circleSprite;
    private int currentHp;
    private int maxHp;
    private int prevHp;

    private Coroutine shakeCoroutine;
    private bool isShaking = false;

    // ─────────────────────────────────────────────
    // Unity Lifecycle
    // ─────────────────────────────────────────────

    private void Awake()
    {
        // Cari Tower jika belum di-assign
        if (tower == null)
            tower = GetComponentInParent<Tower>();
        if (tower == null)
            tower = FindFirstObjectByType<Tower>();

        if (pipSprite != null)
        {
            circleSprite = pipSprite;
        }
        else
        {
            circleSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
            if (circleSprite == null)
            {
                circleSprite = CreateCircleSprite(64);
            }
        }
        CreatePivot();

        // Subscribe di Awake agar tidak terlewat event dari Tower.Start()
        if (tower != null)
        {
            tower.OnHpChanged += HandleHpChanged;
            tower.OnTowerDestroyed += HandleTowerDestroyed;
        }
    }

    private void Start()
    {
        if (tower == null)
        {
            Debug.LogWarning("[TowerHealthRing] Tower tidak ditemukan! Ring tidak aktif.");
            enabled = false;
            return;
        }

        // Jika HandleHpChanged sudah dipanggil dari Tower.Start(), maxHp sudah terisi.
        // Jika belum (misalnya order eksekusi berbeda), inisialisasi manual di sini.
        if (maxHp <= 0)
        {
            maxHp = tower.MaxHp;
            currentHp = tower.CurrentHp;
            prevHp = currentHp;
            BuildPipPool();
            RefreshActivePips(animate: false);
        }
    }

    private void OnDestroy()
    {
        if (tower != null)
        {
            tower.OnHpChanged -= HandleHpChanged;
            tower.OnTowerDestroyed -= HandleTowerDestroyed;
        }
    }

    private void Update()
    {
        UpdatePivotScale();

        // Putar pivot terus-menerus
        if (pivotTransform != null && !isShaking)
        {
            pivotTransform.Rotate(0f, 0f, -rotationSpeed * Time.deltaTime);
        }

        // Update posisi & warna pip setiap frame
        UpdatePipTransforms();
        UpdatePipColors();
    }

    private void UpdatePivotScale()
    {
        if (pivotTransform == null) return;
        Vector3 ls = transform.lossyScale;
        pivotTransform.localScale = new Vector3(
            Mathf.Abs(ls.x) > 0.0001f ? 1f / ls.x : 1f,
            Mathf.Abs(ls.y) > 0.0001f ? 1f / ls.y : 1f,
            1f
        );
    }

    // ─────────────────────────────────────────────
    // Setup
    // ─────────────────────────────────────────────

    private void CreatePivot()
    {
        GameObject pivotGO = new GameObject("HP_Ring_Pivot");
        pivotGO.transform.SetParent(transform, false);
        pivotGO.transform.localPosition = Vector3.zero;

        // Kompensasi skala parent (misal Tower scale 0.11) agar ringRadius & pipSize selalu dalam satuan world
        Vector3 ls = transform.lossyScale;
        pivotGO.transform.localScale = new Vector3(
            Mathf.Abs(ls.x) > 0.0001f ? 1f / ls.x : 1f,
            Mathf.Abs(ls.y) > 0.0001f ? 1f / ls.y : 1f,
            1f
        );

        pivotTransform = pivotGO.transform;
    }

    private void BuildPipPool()
    {
        // Bersihkan pool lama jika ada
        foreach (var go in pipObjects)
        {
            if (go != null) Destroy(go);
        }
        pipObjects.Clear();
        pipRenderers.Clear();
        pipTargetAngles.Clear();
        pipCurrentAngles.Clear();
        pipRepoCoroutines.Clear();

        // Buat pool sebanyak maxHp
        for (int i = 0; i < maxHp; i++)
        {
            GameObject pip = new GameObject($"Pip_{i}");
            pip.transform.SetParent(pivotTransform, false);

            SpriteRenderer sr = pip.AddComponent<SpriteRenderer>();
            sr.sprite = circleSprite;
            sr.sortingOrder = sortingOrder;
            sr.color = colorHigh;

            pip.transform.localScale = Vector3.one * pipSize;
            pip.SetActive(false);

            pipObjects.Add(pip);
            pipRenderers.Add(sr);
            pipTargetAngles.Add(0f);
            pipCurrentAngles.Add(0f);
            pipRepoCoroutines.Add(null);
        }
    }

    // ─────────────────────────────────────────────
    // Pip Management
    // ─────────────────────────────────────────────

    /// <summary>
    /// Aktifkan/nonaktifkan pip sesuai HP saat ini, hitung sudut target, animasikan jika perlu.
    /// </summary>
    private void RefreshActivePips(bool animate = true)
    {
        if (distributeEvenly)
        {
            RefreshEvenlyDistributed(animate);
        }
        else
        {
            RefreshFixedSlots(animate);
        }
    }

    private void RefreshEvenlyDistributed(bool animate)
    {
        float step = currentHp > 0 ? 360f / currentHp : 360f;
        int activeCount = 0;

        for (int i = 0; i < maxHp; i++)
        {
            if (i < currentHp)
            {
                pipObjects[i].SetActive(true);
                float targetAngle = activeCount * step;
                pipTargetAngles[i] = targetAngle;

                if (!animate)
                {
                    pipCurrentAngles[i] = targetAngle;
                    SetPipLocalPos(i, targetAngle);
                }
                else
                {
                    StartRepoCoroutine(i, targetAngle);
                }

                activeCount++;
            }
            else
            {
                // Nonaktifkan pip melebihi HP — dilakukan setelah animasi damage
                // (dilakukan dari coroutine damage, bukan di sini)
            }
        }
    }

    private void RefreshFixedSlots(bool animate)
    {
        float step = maxHp > 0 ? 360f / maxHp : 360f;

        for (int i = 0; i < maxHp; i++)
        {
            float targetAngle = i * step;
            pipTargetAngles[i] = targetAngle;

            if (i < currentHp)
            {
                pipObjects[i].SetActive(true);
                if (!animate)
                {
                    pipCurrentAngles[i] = targetAngle;
                    SetPipLocalPos(i, targetAngle);
                }
                else
                {
                    StartRepoCoroutine(i, targetAngle);
                }
            }
            else
            {
                pipObjects[i].SetActive(false);
            }
        }
    }

    private void SetPipLocalPos(int index, float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        pipObjects[index].transform.localPosition = new Vector3(
            Mathf.Cos(rad) * ringRadius,
            Mathf.Sin(rad) * ringRadius,
            0f
        );
    }

    private void StartRepoCoroutine(int index, float targetAngle)
    {
        if (pipRepoCoroutines[index] != null)
            StopCoroutine(pipRepoCoroutines[index]);
        pipRepoCoroutines[index] = StartCoroutine(ReposCoroutine(index, targetAngle));
    }

    private void UpdatePipTransforms()
    {
        // Hanya untuk pip yang sudah sampai tujuan (tidak sedang coroutine)
        // agar posisi tetap benar setelah pivot berputar
        for (int i = 0; i < maxHp; i++)
        {
            if (!pipObjects[i].activeSelf) continue;
            // Posisi sudah diatur lewat localPosition; pivot yang memutar.
            // Tidak perlu update tiap frame kecuali reposisi selesai.
        }
    }

    private void UpdatePipColors()
    {
        if (maxHp <= 0) return;
        float ratio = (float)currentHp / maxHp;
        Color baseColor = GetColorForRatio(ratio);

        for (int i = 0; i < maxHp; i++)
        {
            if (!pipObjects[i].activeSelf) continue;

            Color c = baseColor;

            // Denyut saat HP di bawah thresholdLow
            if (ratio < thresholdLow)
            {
                float pulse = Mathf.Sin(Time.time * pulseFrequency * 2f * Mathf.PI) * 0.5f + 0.5f;
                c.a = Mathf.Lerp(0.3f, 1f, pulse);
            }

            // Jangan timpa alpha pip yang sedang animasi fade
            // (coroutine damage mengelola alpha sendiri)
            if (pipRenderers[i].color.a > 0.01f || ratio >= thresholdLow)
            {
                pipRenderers[i].color = c;
            }
        }
    }

    private Color GetColorForRatio(float ratio)
    {
        return ratio < thresholdLow ? colorLow : colorHigh;
    }

    // ─────────────────────────────────────────────
    // Event Handlers
    // ─────────────────────────────────────────────

    private void HandleHpChanged(int newHp, int newMaxHp)
    {
        int oldHp = currentHp;
        bool wasUninitialized = maxHp <= 0;

        currentHp = newHp;
        maxHp = newMaxHp;
        prevHp = newHp;

        // Inisialisasi pertama (dipanggil dari Tower.Start() sebelum Start() kita)
        if (wasUninitialized)
        {
            BuildPipPool();
            RefreshActivePips(animate: false);
            return;
        }

        // Reset penuh (misal saat Play Again dari Game Over)
        if (oldHp <= 0 && newHp == newMaxHp)
        {
            StopAllCoroutines();
            isShaking = false;
            shakeCoroutine = null;
            if (pivotTransform != null)
            {
                pivotTransform.localPosition = Vector3.zero;
                pivotTransform.gameObject.SetActive(true);
            }
            for (int i = 0; i < pipObjects.Count; i++)
            {
                pipRepoCoroutines[i] = null;
                if (pipObjects[i] != null)
                {
                    pipObjects[i].transform.localScale = Vector3.one * pipSize;
                }
            }
            RefreshActivePips(animate: false);
            return;
        }

        if (newHp < oldHp)
        {
            // Damage
            int lost = oldHp - newHp;
            StartCoroutine(DamageAnimation(oldHp, lost));
            StartShake();
        }
        else if (newHp > oldHp)
        {
            // Heal / reset
            int gained = newHp - oldHp;
            StartCoroutine(HealAnimation(oldHp, gained));
        }
    }

    private void HandleTowerDestroyed()
    {
        if (pivotTransform != null)
            pivotTransform.gameObject.SetActive(false);
    }

    // ─────────────────────────────────────────────
    // Coroutines — Animasi
    // ─────────────────────────────────────────────

    /// <summary>
    /// Animasi pip terakhir berkedip lalu mengecil & memudar, lalu reposisi pip yang tersisa.
    /// </summary>
    private IEnumerator DamageAnimation(int oldHp, int lostCount)
    {
        // Proses satu per satu untuk setiap nyawa yang hilang
        for (int d = 0; d < lostCount; d++)
        {
            int targetIndex = oldHp - 1 - d;
            if (targetIndex < 0 || targetIndex >= pipObjects.Count) break;
            if (!pipObjects[targetIndex].activeSelf) continue;

            // Kilat putih
            pipRenderers[targetIndex].color = Color.white;
            yield return new WaitForSeconds(0.05f);

            // Fade + shrink
            yield return StartCoroutine(FadeAndShrinkPip(targetIndex, damageFadeDuration));

            pipObjects[targetIndex].SetActive(false);
        }

        // Reposisi pip yang tersisa
        RefreshActivePips(animate: true);
    }

    private IEnumerator FadeAndShrinkPip(int index, float duration)
    {
        SpriteRenderer sr = pipRenderers[index];
        Transform t = pipObjects[index].transform;
        Color startColor = sr.color;
        Vector3 startScale = t.localScale;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            float alpha = Mathf.Lerp(1f, 0f, p);
            startColor.a = alpha;
            sr.color = startColor;
            t.localScale = startScale * (1f - p);
            yield return null;
        }

        t.localScale = startScale; // reset untuk pakai ulang
    }

    /// <summary>
    /// Aktifkan pip baru dengan pop, lalu reposisi semua pip.
    /// </summary>
    private IEnumerator HealAnimation(int oldHp, int gainedCount)
    {
        for (int g = 0; g < gainedCount; g++)
        {
            int index = oldHp + g;
            if (index < 0 || index >= pipObjects.Count) break;

            // Aktifkan di sudut saat ini pivot (agar tidak loncat)
            float ratio2 = currentHp > 0 ? 360f / currentHp : 360f;
            float spawnAngle = distributeEvenly ? index * ratio2 : index * (360f / maxHp);
            pipCurrentAngles[index] = spawnAngle;
            SetPipLocalPos(index, spawnAngle);
            pipObjects[index].SetActive(true);
            pipObjects[index].transform.localScale = Vector3.zero;

            float ratio = (float)currentHp / maxHp;
            pipRenderers[index].color = GetColorForRatio(ratio);

            // Pop: 0 → 1.3 → 1
            yield return StartCoroutine(PopScaleCoroutine(index, pipDuration: popDuration));
        }

        RefreshActivePips(animate: true);
    }

    private IEnumerator PopScaleCoroutine(int index, float pipDuration)
    {
        Transform t = pipObjects[index].transform;
        float half = pipDuration * 0.6f;
        float elapsed = 0f;

        // Fase naik: 0 → 1.3
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / half);
            t.localScale = Vector3.one * pipSize * Mathf.Lerp(0f, 1.3f, p);
            yield return null;
        }

        elapsed = 0f;
        float second = pipDuration - half;

        // Fase turun: 1.3 → 1
        while (elapsed < second)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / second);
            t.localScale = Vector3.one * pipSize * Mathf.Lerp(1.3f, 1f, p);
            yield return null;
        }

        t.localScale = Vector3.one * pipSize;
    }

    private IEnumerator ReposCoroutine(int index, float targetAngle)
    {
        float startAngle = pipCurrentAngles[index];
        float elapsed = 0f;

        while (elapsed < repositionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / repositionDuration);
            // Ease-out cubic
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float angle = Mathf.LerpAngle(startAngle, targetAngle, eased);
            pipCurrentAngles[index] = angle;
            SetPipLocalPos(index, angle);
            yield return null;
        }

        pipCurrentAngles[index] = targetAngle;
        SetPipLocalPos(index, targetAngle);
        pipRepoCoroutines[index] = null;
    }

    // ─────────────────────────────────────────────
    // Shake
    // ─────────────────────────────────────────────

    private void StartShake()
    {
        if (shakeCoroutine != null)
            StopCoroutine(shakeCoroutine);
        shakeCoroutine = StartCoroutine(ShakeCoroutine());
    }

    private IEnumerator ShakeCoroutine()
    {
        isShaking = true;
        float elapsed = 0f;
        Vector3 origin = Vector3.zero; // posisi lokal pivot selalu di (0,0,0)

        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            float ratio = 1f - (elapsed / shakeDuration);
            float offsetX = Random.Range(-shakeIntensity, shakeIntensity) * ratio;
            float offsetY = Random.Range(-shakeIntensity, shakeIntensity) * ratio;

            if (pivotTransform != null)
                pivotTransform.localPosition = new Vector3(offsetX, offsetY, 0f);

            yield return null;
        }

        if (pivotTransform != null)
            pivotTransform.localPosition = Vector3.zero;

        isShaking = false;
        shakeCoroutine = null;
    }

    // ─────────────────────────────────────────────
    // Editor Gizmos (hanya tampil di Scene view)
    // ─────────────────────────────────────────────

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        // Karena HP_Ring_Pivot mengkompensasi lossyScale parent,
        // ringRadius dan pipSize langsung merepresentasikan ukuran di world space (1:1).
        float worldRadius = ringRadius;
        float worldPipSize = pipSize;

        // ── Lingkaran radius ──────────────────────────────
        Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
        DrawGizmoCircle(transform.position, worldRadius, 64);

        // Label radius di samping kanan
        UnityEditor.Handles.color = new Color(0f, 1f, 1f, 0.9f);
        UnityEditor.Handles.Label(
            transform.position + Vector3.right * worldRadius,
            $" r = {ringRadius:F2}"
        );

        // ── Preview pip ───────────────────────────────────
        int previewCount = Application.isPlaying ? currentHp : maxHp;
        if (previewCount <= 0) previewCount = 15; // fallback saat belum play

        int slotCount = distributeEvenly ? previewCount : (maxHp > 0 ? maxHp : 15);
        float halfSize = worldPipSize * 0.5f;
        float ratio = maxHp > 0 ? (float)previewCount / maxHp : 1f;

        for (int i = 0; i < slotCount; i++)
        {
            bool active = distributeEvenly ? true : (i < previewCount);

            float angleDeg = i * (distributeEvenly
                ? (previewCount > 0 ? 360f / previewCount : 360f)
                : (maxHp > 0 ? 360f / maxHp : 360f));
            float angleRad = angleDeg * Mathf.Deg2Rad;

            // Posisi pip di world space (1:1 dengan runtime)
            Vector3 pos = transform.position + new Vector3(
                Mathf.Cos(angleRad) * worldRadius,
                Mathf.Sin(angleRad) * worldRadius,
                0f
            );

            if (active)
            {
                Color previewColor = ratio < thresholdLow ? colorLow : colorHigh;
                Gizmos.color = new Color(previewColor.r, previewColor.g, previewColor.b, 0.85f);
            }
            else
            {
                Gizmos.color = new Color(0.4f, 0.4f, 0.4f, 0.3f);
            }

            Gizmos.DrawSphere(pos, halfSize);
        }

        // Label ukuran pip di pip pertama
        if (previewCount > 0)
        {
            Vector3 pip0 = transform.position + new Vector3(worldRadius, 0f, 0f);
            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(
                pip0 + Vector3.up * (halfSize + 0.05f),
                $" size={pipSize:F3}"
            );
        }
    }

    private void DrawGizmoCircle(Vector3 center, float radius, int segments)
    {
        float angleStep = 360f / segments;
        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float rad = i * angleStep * Mathf.Deg2Rad;
            Vector3 next = center + new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, 0f);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
#endif

    // ─────────────────────────────────────────────
    // Procedural Sprite
    // ─────────────────────────────────────────────

    private Sprite CreateCircleSprite(int resolution)
    {
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        tex.name = "ProceduralCircleTexture";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float center = resolution / 2f;
        float radius = center - 1f;

        Color[] pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                float alpha = 1f - Mathf.SmoothStep(radius - 2f, radius, dist);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0, 0, resolution, resolution),
            new Vector2(0.5f, 0.5f),
            resolution
        );
        sprite.name = "ProceduralCircleSprite";
        return sprite;
    }
}
