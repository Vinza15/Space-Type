using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Mengelola Main Menu (title + pulse press space) dan layar Game Over beserta animasinya.
/// </summary>
public class UIManager : MonoBehaviour
{
    [Header("Referensi Main Menu")]
    [SerializeField] private GameObject menuRoot;
    [SerializeField] private RectTransform titleRect;
    [SerializeField] private TMP_Text pressSpaceText;

    [Header("Animasi Main Menu")]
    [SerializeField] private float menuExitDuration = 0.6f;
    [SerializeField] private float titleSlideUpDistance = 650f;
    [SerializeField] private float pressSpacePulseSpeed = 2.5f;
    [SerializeField] private float pressSpacePulseScale = 1.08f;
    [Range(0f, 1f)]
    [SerializeField] private float pressSpaceMinAlpha = 0.4f;

    [Header("Referensi Game Over")]
    [SerializeField] private GameObject gameOverRoot;
    [SerializeField] private RectTransform gameOverTitleRect;
    [SerializeField] private TMP_Text survivalTimeValueText;
    [SerializeField] private TMP_Text wpmValueText;
    [SerializeField] private TMP_Text accuracyValueText;
    [SerializeField] private TMP_Text playAgainText;

    [Header("Animasi Game Over")]
    [SerializeField] private float gameOverTitleDropDistance = 600f;
    [SerializeField] private float gameOverTitleDuration = 0.55f;
    [SerializeField] private float timeCountDuration = 0.85f;
    [SerializeField] private float statsCountDuration = 0.85f;
    [SerializeField] private float playAgainFadeInDuration = 0.4f;

    private Vector2 initialTitlePos;
    private Vector3 initialPressSpaceScale = Vector3.one;
    private Color initialPressSpaceColor = Color.white;

    private Vector2 initialGameOverTitlePos;
    private Vector3 initialPlayAgainScale = Vector3.one;
    private Color initialPlayAgainColor = Color.white;

    private bool isExitingMenu;
    private bool isPlayAgainReady;
    private bool isPlayAgainPulsing;
    private Coroutine menuExitCoroutine;
    private Coroutine gameOverCoroutine;

    public Canvas Canvas => menuRoot != null ? menuRoot.GetComponentInParent<Canvas>(true) : null;
    public TMP_FontAsset InterfaceFont => pressSpaceText != null ? pressSpaceText.font : TMP_Settings.defaultFontAsset;

    public float MenuExitDuration => menuExitDuration;
    public bool IsPlayAgainReady => isPlayAgainReady;

    private void Awake()
    {
        if (titleRect != null)
        {
            initialTitlePos = titleRect.anchoredPosition;
        }

        if (pressSpaceText != null)
        {
            initialPressSpaceColor = pressSpaceText.color;
            initialPressSpaceScale = pressSpaceText.transform.localScale;
        }

        if (gameOverTitleRect != null)
        {
            initialGameOverTitlePos = gameOverTitleRect.anchoredPosition;
        }

        if (playAgainText != null)
        {
            initialPlayAgainColor = playAgainText.color;
            initialPlayAgainScale = playAgainText.transform.localScale;
        }
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            ApplyStateVisibility(GameManager.Instance.CurrentState);
        }
    }

    private void Update()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        if (GameManager.Instance.CurrentState == GameState.Menu && !isExitingMenu)
        {
            ApplyPulseEffect(pressSpaceText, initialPressSpaceColor, initialPressSpaceScale);
        }
        else if (GameManager.Instance.CurrentState == GameState.GameOver && isPlayAgainPulsing)
        {
            ApplyPulseEffect(playAgainText, initialPlayAgainColor, initialPlayAgainScale);
        }
    }

    public void PlayMenuExitAnimation()
    {
        if (isExitingMenu)
        {
            return;
        }

        if (menuExitCoroutine != null)
        {
            StopCoroutine(menuExitCoroutine);
        }
        menuExitCoroutine = StartCoroutine(MenuExitCoroutine());
    }

    public void ShowGameOver(float survivalSeconds, float targetWpm, float targetAccuracy)
    {
        if (gameOverCoroutine != null)
        {
            StopCoroutine(gameOverCoroutine);
        }
        gameOverCoroutine = StartCoroutine(GameOverSequenceCoroutine(survivalSeconds, targetWpm, targetAccuracy));
    }

    public void HideGameOver()
    {
        if (gameOverCoroutine != null)
        {
            StopCoroutine(gameOverCoroutine);
            gameOverCoroutine = null;
        }

        isPlayAgainReady = false;
        isPlayAgainPulsing = false;

        if (gameOverRoot != null)
        {
            gameOverRoot.SetActive(false);
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        ApplyStateVisibility(newState);
    }

    private void ApplyStateVisibility(GameState state)
    {
        if (menuRoot != null && state == GameState.Menu)
        {
            isExitingMenu = false;
            menuRoot.SetActive(true);

            if (titleRect != null)
            {
                titleRect.anchoredPosition = initialTitlePos;
            }

            if (pressSpaceText != null)
            {
                pressSpaceText.color = initialPressSpaceColor;
                pressSpaceText.transform.localScale = initialPressSpaceScale;
            }
        }

        if (gameOverRoot != null && state != GameState.GameOver)
        {
            HideGameOver();
        }
    }

    private void ApplyPulseEffect(TMP_Text targetText, Color baseColor, Vector3 baseScale)
    {
        if (targetText == null)
        {
            return;
        }

        float pulse = Mathf.Sin(Time.time * pressSpacePulseSpeed * Mathf.PI) * 0.5f + 0.5f;
        Color c = baseColor;
        c.a = Mathf.Lerp(pressSpaceMinAlpha, baseColor.a, pulse);
        targetText.color = c;

        float scale = Mathf.Lerp(1f, pressSpacePulseScale, pulse);
        targetText.transform.localScale = baseScale * scale;
    }

    private IEnumerator MenuExitCoroutine()
    {
        isExitingMenu = true;
        Vector2 startPos = titleRect != null ? titleRect.anchoredPosition : Vector2.zero;
        Vector2 targetPos = startPos + Vector2.up * titleSlideUpDistance;
        Color startColor = pressSpaceText != null ? pressSpaceText.color : Color.white;

        float duration = Mathf.Max(0.05f, menuExitDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);

            if (titleRect != null)
            {
                titleRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, eased);
            }

            if (pressSpaceText != null)
            {
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                pressSpaceText.color = c;
            }

            yield return null;
        }

        if (titleRect != null)
        {
            titleRect.anchoredPosition = targetPos;
        }

        if (pressSpaceText != null)
        {
            Color c = startColor;
            c.a = 0f;
            pressSpaceText.color = c;
        }

        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }

        menuExitCoroutine = null;
    }

    private IEnumerator GameOverSequenceCoroutine(float survivalSeconds, float targetWpm, float targetAccuracy)
    {
        isPlayAgainReady = false;
        isPlayAgainPulsing = false;

        // 1. Tampilkan panel dengan semua angka masih 0 dan teks play again tersembunyi
        SetFormattedTime(0f);
        SetFormattedWpm(0f);
        SetFormattedAccuracy(0f);

        if (playAgainText != null)
        {
            Color hidden = initialPlayAgainColor;
            hidden.a = 0f;
            playAgainText.color = hidden;
            playAgainText.transform.localScale = initialPlayAgainScale;
        }

        if (gameOverTitleRect != null)
        {
            gameOverTitleRect.anchoredPosition = initialGameOverTitlePos + Vector2.up * gameOverTitleDropDistance;
        }

        if (gameOverRoot != null)
        {
            gameOverRoot.SetActive(true);
        }

        // 2. Title Game Over turun dari atas
        if (gameOverTitleRect != null)
        {
            Vector2 startPos = initialGameOverTitlePos + Vector2.up * gameOverTitleDropDistance;
            float duration = Mathf.Max(0.05f, gameOverTitleDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                gameOverTitleRect.anchoredPosition = Vector2.Lerp(startPos, initialGameOverTitlePos, eased);
                yield return null;
            }

            gameOverTitleRect.anchoredPosition = initialGameOverTitlePos;
        }

        // 3. Angka Waktu Bertahan naik dari 0 dulu sendiri
        {
            float duration = Mathf.Max(0.05f, timeCountDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                SetFormattedTime(Mathf.Lerp(0f, survivalSeconds, eased));
                yield return null;
            }

            SetFormattedTime(survivalSeconds);
        }

        // 4. Angka WPM dan Akurasi naik barengan
        {
            float duration = Mathf.Max(0.05f, statsCountDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                SetFormattedWpm(Mathf.Lerp(0f, targetWpm, eased));
                SetFormattedAccuracy(Mathf.Lerp(0f, targetAccuracy, eased));
                yield return null;
            }

            SetFormattedWpm(targetWpm);
            SetFormattedAccuracy(targetAccuracy);
        }

        // 5. Teks Play Again fade in, lalu aktifkan pulse & input spasi
        if (playAgainText != null)
        {
            float duration = Mathf.Max(0.05f, playAgainFadeInDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Color c = initialPlayAgainColor;
                c.a = Mathf.Lerp(0f, initialPlayAgainColor.a, t);
                playAgainText.color = c;
                yield return null;
            }

            playAgainText.color = initialPlayAgainColor;
        }

        isPlayAgainReady = true;
        isPlayAgainPulsing = true;
        gameOverCoroutine = null;
    }

    private void SetFormattedTime(float seconds)
    {
        if (survivalTimeValueText == null)
        {
            return;
        }

        int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
        int mins = total / 60;
        int secs = total % 60;
        survivalTimeValueText.text = $"{mins:00}:{secs:00}";
    }

    private void SetFormattedWpm(float wpm)
    {
        if (wpmValueText == null)
        {
            return;
        }

        wpmValueText.text = $"{Mathf.Max(0, Mathf.RoundToInt(wpm))}";
    }

    private void SetFormattedAccuracy(float accuracy)
    {
        if (accuracyValueText == null)
        {
            return;
        }

        accuracyValueText.text = $"{Mathf.Clamp(Mathf.RoundToInt(accuracy), 0, 100)}%";
    }
}
