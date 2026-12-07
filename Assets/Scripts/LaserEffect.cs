using System.Collections;
using UnityEngine;

public class LaserEffect : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private LineRenderer lineRenderer;

    [Header("Pengaturan Laser")]
    [SerializeField] private float laserDuration = 0.1f;
    [SerializeField] private float startWidth = 0.12f;
    [SerializeField] private float startOffset = 0.3f;
    [SerializeField] private Color laserColor = new Color(0.15f, 0.95f, 1f, 1f);
    [Tooltip("Harus lebih tinggi dari sprite musuh/satelit, tapi lebih rendah dari efek ledakan")]
    [SerializeField] private int sortingOrder = 5;

    [Header("Kilatan Awal Laser (Opsional)")]
    [SerializeField] private bool muzzleFlash = true;
    [SerializeField] private float muzzleFlashDuration = 0.08f;
    [SerializeField] private SpriteRenderer muzzleFlashRenderer;
    [SerializeField] private ParticleSystem muzzleFlashParticles;

    private Coroutine laserCoroutine;
    private Coroutine muzzleCoroutine;

    private void Awake()
    {
        SetupLineRenderer();

        if (muzzleFlashRenderer != null)
        {
            muzzleFlashRenderer.enabled = false;
        }
    }

    private void OnEnable()
    {
        TypingManager.OnWordCompleted += HandleWordCompleted;
    }

    private void OnDisable()
    {
        TypingManager.OnWordCompleted -= HandleWordCompleted;
    }

    private void OnValidate()
    {
        if (lineRenderer != null)
        {
            lineRenderer.sortingOrder = sortingOrder;
        }
    }

    private void SetupLineRenderer()
    {
        if (lineRenderer == null)
        {
            lineRenderer = GetComponent<LineRenderer>();
        }

        if (lineRenderer == null)
        {
            lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;
        lineRenderer.sortingOrder = sortingOrder;

        Shader spritesDefault = Shader.Find("Sprites/Default");
        if (spritesDefault != null)
        {
            // Buat material sekali saat Awake agar tidak mengalokasikan memory tiap tembakan
            lineRenderer.material = new Material(spritesDefault);
        }

        lineRenderer.enabled = false;
    }

    private void HandleWordCompleted(Enemy enemy, Vector3 enemyPosition)
    {
        Vector3 origin = transform.position;
        Vector3 toTarget = enemyPosition - origin;
        toTarget.z = 0f;

        Vector3 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.up;
        Vector3 startPos = origin + direction * startOffset;
        startPos.z = origin.z;

        Vector3 endPos = enemyPosition;
        endPos.z = origin.z;

        if (laserCoroutine != null)
        {
            StopCoroutine(laserCoroutine);
        }

        laserCoroutine = StartCoroutine(PlayLaserRoutine(startPos, endPos));

        if (muzzleFlash)
        {
            TriggerMuzzleFlash(startPos);
        }
    }

    private IEnumerator PlayLaserRoutine(Vector3 startPos, Vector3 endPos)
    {
        lineRenderer.enabled = true;
        lineRenderer.sortingOrder = sortingOrder;
        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(1, endPos);

        float duration = Mathf.Max(0.01f, laserDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float width = Mathf.Lerp(startWidth, 0f, t);
            lineRenderer.startWidth = width;
            lineRenderer.endWidth = width;

            Color c = laserColor;
            c.a = Mathf.Lerp(laserColor.a, 0f, t);
            lineRenderer.startColor = c;
            lineRenderer.endColor = c;

            elapsed += Time.deltaTime;
            yield return null;
        }

        lineRenderer.enabled = false;
        laserCoroutine = null;
    }

    private void TriggerMuzzleFlash(Vector3 position)
    {
        if (muzzleFlashParticles != null)
        {
            muzzleFlashParticles.transform.position = position;
            muzzleFlashParticles.Play();
        }

        if (muzzleFlashRenderer != null)
        {
            if (muzzleCoroutine != null)
            {
                StopCoroutine(muzzleCoroutine);
            }

            muzzleCoroutine = StartCoroutine(PlayMuzzleFlashRoutine(position));
        }
    }

    private IEnumerator PlayMuzzleFlashRoutine(Vector3 position)
    {
        muzzleFlashRenderer.transform.position = position;
        muzzleFlashRenderer.enabled = true;

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, muzzleFlashDuration);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        muzzleFlashRenderer.enabled = false;
        muzzleCoroutine = null;
    }
}
