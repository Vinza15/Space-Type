using System;
using UnityEngine;

public class Tower : MonoBehaviour
{
    [Header("Status Tower")]
    [SerializeField] private int maxHp = 15;

    [Header("Visual Feedback")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [SerializeField] private float hitFlashDuration = 0.15f;

    private int currentHp;
    private Color originalColor = Color.white;
    private float flashTimer;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsDestroyed => currentHp <= 0;

    public event Action<int, int> OnHpChanged;
    public event Action OnTowerDestroyed;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        currentHp = maxHp;
    }

    private void Start()
    {
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    private void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }
        }
    }

    public void ResetHp()
    {
        currentHp = maxHp;
        flashTimer = 0f;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    public void TakeDamage(int damage)
    {
        if (IsDestroyed || damage <= 0)
        {
            return;
        }

        currentHp = Mathf.Max(0, currentHp - damage);
        TriggerHitFlash();
        OnHpChanged?.Invoke(currentHp, maxHp);

        Debug.Log($"[Tower] Terkena {damage} damage! Sisa HP: {currentHp}/{maxHp}");

        if (currentHp <= 0)
        {
            Debug.Log("[Tower] HP habis! Game Over.");
            OnTowerDestroyed?.Invoke();
        }
    }

    private void TriggerHitFlash()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        spriteRenderer.color = hitFlashColor;
        flashTimer = hitFlashDuration;
    }
}
