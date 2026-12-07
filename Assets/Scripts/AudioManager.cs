using System.Collections;
using UnityEngine;

/// <summary>
/// Mengelola seluruh BGM dan SFX permainan.
/// BGM utama: menu (juga diputar saat game over) dan gameplay.
/// SFX: klik play, whoosh tower, tembak, musuh mati, game over.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    // ─── BGM ───────────────────────────────────────────────────────────────
    [Header("BGM")]
    [Tooltip("AudioSource untuk BGM Main Menu / Game Over")]
    [SerializeField] private AudioSource bgmMenuSource;
    [Tooltip("AudioSource untuk BGM Gameplay")]
    [SerializeField] private AudioSource bgmGameSource;
    [Tooltip("Klip BGM Main Menu (loop)")]
    [SerializeField] private AudioClip bgmMenuClip;
    [Tooltip("Klip BGM Gameplay (loop)")]
    [SerializeField] private AudioClip bgmGameClip;

    [Header("Pengaturan Transisi BGM")]
    [Tooltip("Durasi fade-in BGM gameplay saat game dimulai")]
    [SerializeField] private float bgmGameFadeInDuration = 1.5f;
    [Tooltip("Volume penuh BGM gameplay")]
    [Range(0f, 1f)]
    [SerializeField] private float bgmGameMaxVolume = 0.75f;
    [Tooltip("Volume penuh BGM menu")]
    [Range(0f, 1f)]
    [SerializeField] private float bgmMenuMaxVolume = 0.8f;
    [Tooltip("Jeda (detik) setelah SFX game over sebelum BGM menu kembali diputar")]
    [SerializeField] private float menuBgmResumeDelay = 2.5f;

    // ─── SFX ───────────────────────────────────────────────────────────────
    [Header("SFX Clips & Volume")]
    [Tooltip("Suara tombol Space ditekan saat main menu / game over")]
    [SerializeField] private AudioClip sfxClickPlay;
    [Range(0f, 1f)] [SerializeField] private float sfxClickPlayVolume = 1f;

    [Tooltip("Suara whoosh saat tower bergerak masuk ke tengah layar")]
    [SerializeField] private AudioClip sfxWhoosh;
    [Range(0f, 1f)] [SerializeField] private float sfxWhooshVolume = 1f;

    [Tooltip("Suara laser tembak saat satu kata selesai diketik")]
    [SerializeField] private AudioClip sfxShoot;
    [Range(0f, 1f)] [SerializeField] private float sfxShootVolume = 1f;

    [Tooltip("Suara musuh hancur oleh ketikan pemain")]
    [SerializeField] private AudioClip sfxEnemyDie;
    [Range(0f, 1f)] [SerializeField] private float sfxEnemyDieVolume = 1f;

    [Tooltip("Suara stinger saat game over")]
    [SerializeField] private AudioClip sfxGameOver;
    [Range(0f, 1f)] [SerializeField] private float sfxGameOverVolume = 1f;

    [Header("SFX AudioSource")]
    [Tooltip("AudioSource khusus SFX (PlayOneShot — bisa tumpang tindih)")]
    [SerializeField] private AudioSource sfxSource;

    // ─── State Internal ─────────────────────────────────────────────────────
    private Coroutine bgmFadeCoroutine;
    private Coroutine menuResumeCoroutine;

    // ═══════════════════════════════════════════════════════════════════════
    //  Lifecycle
    // ═══════════════════════════════════════════════════════════════════════

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Buat AudioSource default secara otomatis jika tidak di-assign di Inspector
        if (bgmMenuSource == null) bgmMenuSource = CreateBgmSource("BGM_Menu");
        if (bgmGameSource == null) bgmGameSource = CreateBgmSource("BGM_Game");
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }
    }

    private void OnEnable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }

        // SFX tembak: dengarkan event OnWordCompleted dari TypingManager
        TypingManager.OnWordCompleted += HandleWordCompleted;

        // SFX musuh mati: dengarkan event dari EnemySpawner
        EnemySpawner.OnAnyEnemyKilledByPlayer += HandleEnemyKilledByPlayer;
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }

        TypingManager.OnWordCompleted -= HandleWordCompleted;
        EnemySpawner.OnAnyEnemyKilledByPlayer -= HandleEnemyKilledByPlayer;
    }

    private void Start()
    {
        // Pastikan GameManager sudah ready saat Start()
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
            ApplyStateAudio(GameManager.Instance.CurrentState);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  Public API — dipanggil dari GameManager pada momen yang tepat
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Putar SFX klik play dan hentikan semua BGM secara instan.</summary>
    public void PlayClickPlay()
    {
        StopAllBgm(instant: true);
        PlaySfx(sfxClickPlay, sfxClickPlayVolume);
    }

    /// <summary>Putar SFX whoosh saat tower mulai bergerak ke tengah.</summary>
    public void PlayWhoosh()
    {
        PlaySfx(sfxWhoosh, sfxWhooshVolume);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  Event Handlers
    // ═══════════════════════════════════════════════════════════════════════

    private void HandleGameStateChanged(GameState newState)
    {
        ApplyStateAudio(newState);
    }

    private void HandleWordCompleted(Enemy enemy, Vector3 pos)
    {
        PlaySfx(sfxShoot, sfxShootVolume);
    }

    private void HandleEnemyKilledByPlayer()
    {
        PlaySfx(sfxEnemyDie, sfxEnemyDieVolume);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  Logika Audio per State
    // ═══════════════════════════════════════════════════════════════════════

    private void ApplyStateAudio(GameState state)
    {
        switch (state)
        {
            case GameState.Menu:
                // Kembali ke BGM menu jika belum memutar (bisa dari awal atau play again)
                StopBgm(bgmGameSource, instant: true);
                StartMenuBgm(delay: 0f);
                break;

            case GameState.Intro:
                // BGM sudah dimatikan oleh PlayClickPlay() saat Space ditekan.
                // Tidak ada yang perlu dilakukan di sini.
                break;

            case GameState.Playing:
                // Fade in BGM gameplay; pastikan menu BGM berhenti
                StopBgm(bgmMenuSource, instant: true);
                FadeInBgm(bgmGameSource, bgmGameClip, bgmGameMaxVolume, bgmGameFadeInDuration);
                break;

            case GameState.GameOver:
                // Hentikan BGM gameplay, putar SFX game over, lalu tunda resume BGM menu
                StopBgm(bgmGameSource, instant: true);
                StopBgm(bgmMenuSource, instant: true);
                PlaySfx(sfxGameOver, sfxGameOverVolume);

                if (menuResumeCoroutine != null) StopCoroutine(menuResumeCoroutine);
                menuResumeCoroutine = StartCoroutine(ResumeMenuBgmAfterDelay(menuBgmResumeDelay));
                break;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  Coroutine helpers
    // ═══════════════════════════════════════════════════════════════════════

    private void StartMenuBgm(float delay)
    {
        if (bgmMenuSource == null || bgmMenuClip == null) return;

        if (bgmMenuSource.isPlaying && bgmMenuSource.clip == bgmMenuClip) return;

        bgmMenuSource.clip = bgmMenuClip;
        bgmMenuSource.loop = true;
        bgmMenuSource.volume = bgmMenuMaxVolume;
        bgmMenuSource.Play();
    }

    private void FadeInBgm(AudioSource source, AudioClip clip, float targetVolume, float duration)
    {
        if (source == null || clip == null) return;

        if (bgmFadeCoroutine != null) StopCoroutine(bgmFadeCoroutine);
        bgmFadeCoroutine = StartCoroutine(FadeInBgmCoroutine(source, clip, targetVolume, duration));
    }

    private IEnumerator FadeInBgmCoroutine(AudioSource source, AudioClip clip, float targetVolume, float duration)
    {
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        source.Play();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            source.volume = Mathf.Lerp(0f, targetVolume, elapsed / duration);
            yield return null;
        }

        source.volume = targetVolume;
        bgmFadeCoroutine = null;
    }

    private void StopBgm(AudioSource source, bool instant)
    {
        if (source == null) return;

        if (instant)
        {
            source.Stop();
            source.volume = 0f;
        }
    }

    private void StopAllBgm(bool instant)
    {
        if (bgmFadeCoroutine != null)
        {
            StopCoroutine(bgmFadeCoroutine);
            bgmFadeCoroutine = null;
        }

        if (menuResumeCoroutine != null)
        {
            StopCoroutine(menuResumeCoroutine);
            menuResumeCoroutine = null;
        }

        StopBgm(bgmMenuSource, instant);
        StopBgm(bgmGameSource, instant);
    }

    private IEnumerator ResumeMenuBgmAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        menuResumeCoroutine = null;

        // Hanya lanjutkan jika masih di state GameOver (belum play again)
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.GameOver)
        {
            StartMenuBgm(delay: 0f);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  Utility
    // ═══════════════════════════════════════════════════════════════════════

    private void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.PlayOneShot(clip, volume);
    }

    private AudioSource CreateBgmSource(string sourceName)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.name = sourceName;
        src.loop = true;
        src.playOnAwake = false;
        src.volume = 0f;
        return src;
    }
}
