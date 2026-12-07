using System;
using System.Collections;
using UnityEngine;

public enum PlayMode { Classic, Arcade }

public enum GameState
{
    Menu,
    Intro,
    Playing,
    GameOver
}

/// <summary>
/// Mengelola alur Main Menu -> animasi masuk Tower -> Playing -> GameOver -> Play Again.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private Tower tower;
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private TypingManager typingManager;
    [SerializeField] private DifficultyManager difficultyManager;
    [SerializeField] private UIManager uiManager;

    [Header("Animasi Masuk Tower")]
    [Tooltip("Jeda setelah Space ditekan pada Main Menu sebelum Tower mulai masuk")]
    [Min(0f)]
    [SerializeField] private float delayBeforeTowerEnter = 0.45f;
    [Tooltip("Jeda singkat setelah Space ditekan pada Game Over sebelum Tower mulai masuk")]
    [Min(0f)]
    [SerializeField] private float delayBeforePlayAgainEnter = 0.15f;
    [Min(0.1f)]
    [SerializeField] private float towerEnterDuration = 1.2f;
    [SerializeField] private float towerIntroStartScale = 0.8f;
    [Tooltip("Jarak tambahan di luar tepi kiri & bawah kamera agar Tower benar-benar tersembunyi di awal")]
    [SerializeField] private Vector2 offscreenMargin = new Vector2(2.8f, 2.8f);
    [Tooltip("Geseran titik kontrol kurva Bezier dari titik tengah jalur agar gerakan melengkung")]
    [SerializeField] private Vector2 curveControlOffset = new Vector2(-1.8f, 2.4f);
    [Tooltip("Sudut miring awal Tower saat meluncur masuk (derajat)")]
    [SerializeField] private float towerIntroStartRotationZ = -28f;

    public static GameManager Instance { get; private set; }

    public GameState CurrentState { get; private set; } = GameState.Menu;
    public bool IsPlaying => CurrentState == GameState.Playing;

    public event Action<GameState> OnGameStateChanged;

    public PlayMode Mode { get; private set; }
    public bool IsArcade => Mode == PlayMode.Arcade;
    private ArcadeRun arcade;
    [SerializeField] private ArcadeDisplay display;
    public ArcadeDisplay Display => display;
    private int endedFrame;

    public void SelectMode(PlayMode mode)
    {
        if (CurrentState != GameState.Menu || display == null) return;
        Mode = mode;
        display.SelectMode(mode);
    }

    public void BeginArcadeWord()
    {
        if (IsPlaying && IsArcade) arcade.StartWord();
    }

    public void ArcadeMistake(bool locked)
    {
        if (!IsPlaying || !IsArcade) return;
        arcade.Mistake(locked);
        display.RefreshHud(arcade);
    }

    public void ScoreArcadeWord(Enemy enemy)
    {
        if (!IsPlaying || !IsArcade) return;
        int previous = arcade.Multiplier;
        arcade.CompleteWord(enemy.CurrentWord.Length, enemy.Type, !enemy.HasNextWord);
        display.Award(arcade, arcade.Multiplier > previous);
    }

    public void ActivatePulse()
    {
        if (!IsPlaying || !IsArcade || !arcade.UsePulse()) return;
        Vector3 origin = tower.transform.position;
        foreach (Enemy enemy in enemySpawner.ActiveEnemies)
            if (enemy != null) enemy.Repel(origin);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayWhoosh();
        display.FirePulse(origin, arcade);
    }

    private Vector3 towerTargetPos;
    private Vector3 towerTargetScale;
    private float towerTargetRotZ;
    private Coroutine introCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (tower == null) tower = FindFirstObjectByType<Tower>();
        if (enemySpawner == null) enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (typingManager == null) typingManager = FindFirstObjectByType<TypingManager>();
        if (difficultyManager == null) difficultyManager = FindFirstObjectByType<DifficultyManager>();
        if (uiManager == null) uiManager = FindFirstObjectByType<UIManager>();

        if (tower != null)
        {
            towerTargetPos = tower.transform.position;
            towerTargetScale = tower.transform.localScale;
            towerTargetRotZ = tower.transform.eulerAngles.z;
        }
    }

    private void OnEnable()
    {
        if (tower != null)
        {
            tower.OnTowerDestroyed += HandleTowerDestroyed;
        }
    }

    private void OnDisable()
    {
        if (tower != null)
        {
            tower.OnTowerDestroyed -= HandleTowerDestroyed;
        }
    }

    private void Start()
    {
        if (display != null) display.SelectMode(Mode);
        PrepareTowerOffscreen();
        SetState(GameState.Menu);
    }

    private void Update()
    {
        if (CurrentState == GameState.Menu)
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) SelectMode(PlayMode.Classic);
            if (Input.GetKeyDown(KeyCode.RightArrow)) SelectMode(PlayMode.Arcade);
        }

        if (IsPlaying && IsArcade && Input.GetKeyDown(KeyCode.Space))
        {
            ActivatePulse();
            return;
        }

        if (CurrentState == GameState.GameOver && Time.frameCount > endedFrame && Input.GetKeyDown(KeyCode.Escape))
        {
            ReturnToMenu();
            return;
        }

        if (CurrentState == GameState.Menu && Input.GetKeyDown(KeyCode.Space))
        {
            // SFX klik play + hentikan semua BGM sebelum animasi intro
            if (AudioManager.Instance != null) AudioManager.Instance.PlayClickPlay();
            StartIntro(fromMenu: true);
        }
        else if (CurrentState == GameState.GameOver && Time.frameCount > endedFrame && Input.GetKeyDown(KeyCode.Space))
        {
            if (IsArcade || uiManager == null || uiManager.IsPlayAgainReady)
            {
                // SFX klik play + hentikan semua BGM sebelum animasi intro
                if (AudioManager.Instance != null) AudioManager.Instance.PlayClickPlay();
                PlayAgain();
            }
        }
    }

    private void PrepareTowerOffscreen()
    {
        if (tower == null)
        {
            return;
        }

        tower.transform.position = GetOffscreenBottomLeftPosition();
        tower.transform.localScale = Vector3.one * towerIntroStartScale;
        tower.gameObject.SetActive(false);
    }

    public void StartIntro(bool fromMenu = true)
    {
        if (introCoroutine != null)
        {
            StopCoroutine(introCoroutine);
        }

        introCoroutine = StartCoroutine(IntroSequenceCoroutine(fromMenu));
    }

    public void PlayAgain()
    {
        if (CurrentState != GameState.GameOver)
        {
            return;
        }

        ResetSession();
        StartIntro(fromMenu: false);
    }

    public void ReturnToMenu()
    {
        if (CurrentState != GameState.GameOver) return;
        ResetSession();
        SetState(GameState.Menu);
    }

    private void ResetSession()
    {
        if (enemySpawner != null)
        {
            enemySpawner.ClearAllEnemies();
        }

        if (typingManager != null)
        {
            typingManager.ResetStats();
        }

        if (difficultyManager != null)
        {
            difficultyManager.ResetProgression();
        }

        if (tower != null)
        {
            tower.ResetHp();
            PrepareTowerOffscreen();
        }

        if (uiManager != null)
        {
            uiManager.HideGameOver();
        }
    }

    private IEnumerator IntroSequenceCoroutine(bool fromMenu)
    {
        if (IsArcade) arcade = new ArcadeRun();
        SetState(GameState.Intro);

        if (fromMenu && uiManager != null)
        {
            uiManager.PlayMenuExitAnimation();
        }

        float waitDelay = fromMenu ? delayBeforeTowerEnter : delayBeforePlayAgainEnter;
        if (waitDelay > 0f)
        {
            yield return new WaitForSeconds(waitDelay);
        }

        if (tower != null)
        {
            Vector3 p0 = GetOffscreenBottomLeftPosition();
            Vector3 p2 = towerTargetPos;
            Vector3 p1 = Vector3.Lerp(p0, p2, 0.5f) + new Vector3(curveControlOffset.x, curveControlOffset.y, 0f);

            Vector3 startScale = Vector3.one * towerIntroStartScale;

            tower.transform.position = p0;
            tower.transform.localScale = startScale;
            tower.transform.rotation = Quaternion.Euler(0f, 0f, towerIntroStartRotationZ);
            tower.gameObject.SetActive(true);

            // SFX whoosh bersamaan saat tower mulai meluncur
            if (AudioManager.Instance != null) AudioManager.Instance.PlayWhoosh();

            float duration = Mathf.Max(0.1f, towerEnterDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Ease-out cubic agar melambat halus saat tiba di tengah
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                // Kurva Bezier kuadratik: B(e) = (1-e)^2 P0 + 2(1-e)e P1 + e^2 P2
                float inv = 1f - eased;
                Vector3 pos = (inv * inv) * p0 + (2f * inv * eased) * p1 + (eased * eased) * p2;

                tower.transform.position = pos;
                tower.transform.localScale = Vector3.Lerp(startScale, towerTargetScale, eased);

                float rotZ = Mathf.LerpAngle(towerIntroStartRotationZ, towerTargetRotZ, eased);
                tower.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);

                yield return null;
            }

            tower.transform.position = p2;
            tower.transform.localScale = towerTargetScale;
            tower.transform.rotation = Quaternion.Euler(0f, 0f, towerTargetRotZ);
        }

        introCoroutine = null;
        SetState(GameState.Playing);
    }

    private Vector3 GetOffscreenBottomLeftPosition()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.orthographic)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 camPos = cam.transform.position;
            return new Vector3(
                camPos.x - halfW - offscreenMargin.x,
                camPos.y - halfH - offscreenMargin.y,
                towerTargetPos.z
            );
        }

        return towerTargetPos + new Vector3(-12f, -8f, 0f);
    }

    public void SetState(GameState newState)
    {
        CurrentState = newState;
        if (display != null) display.ShowState(newState, Mode, arcade);
        OnGameStateChanged?.Invoke(CurrentState);
    }

    private void HandleTowerDestroyed()
    {
        if (CurrentState == GameState.GameOver)
        {
            return;
        }

        endedFrame = Time.frameCount;
        if (IsArcade) arcade.Finish();
        SetState(GameState.GameOver);

        if (enemySpawner != null)
        {
            enemySpawner.ClearAllEnemies();
        }

        if (tower != null)
        {
            tower.gameObject.SetActive(false);
        }

        if (IsArcade)
        {
            display.ShowResult(arcade, difficultyManager.ElapsedPlayTime);
        }
        else if (uiManager != null)
        {
            float survivalSeconds = difficultyManager != null ? difficultyManager.ElapsedPlayTime : 0f;
            float minutes = survivalSeconds / 60f;
            float wpm = (typingManager != null && minutes > 0.001f)
                ? (typingManager.CorrectKeystrokes / 5f) / minutes
                : 0f;
            float accuracy = typingManager != null ? typingManager.AccuracyPercent : 100f;

            uiManager.ShowGameOver(survivalSeconds, wpm, accuracy);
        }
    }
}
