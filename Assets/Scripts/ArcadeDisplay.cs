using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ArcadeDisplay : MonoBehaviour
{
    private static readonly Color Cyan = new Color32(105, 242, 255, 255);
    private static readonly Color Violet = new Color32(203, 159, 255, 255);
    [Header("Screens")]
    [SerializeField] private RectTransform menu;
    [SerializeField] private RectTransform hud;
    [SerializeField] private RectTransform results;

    [Header("Mode selection")]
    [SerializeField] private Image classicCard, arcadeCard, classicLine, arcadeLine;
    [SerializeField] private TMP_Text instructions;
    [SerializeField] private Color inactiveCard = new Color32(12, 20, 41, 239);
    [SerializeField] private Color selectedClassic = new Color32(19, 68, 85, 248);
    [SerializeField] private Color selectedArcade = new Color32(62, 40, 91, 248);

    [Header("HUD")]
    [SerializeField] private TMP_Text score, combo;

    [Header("Tower Pulse")]
    [SerializeField] private RectTransform pulseIndicator;
    [SerializeField] private GameObject chargeMeter, readyPrompt;
    [SerializeField] private Image[] segments;
    [SerializeField] private CanvasGroup readyNotice;
    [SerializeField] private Color emptySegment = new Color32(68, 88, 110, 255);
    [SerializeField] private Color fullSegment = new Color32(92, 246, 255, 255);
    [SerializeField, Min(.3f)] private float noticeSeconds = 1.5f;

    private bool pulseReady;
    private Coroutine noticeAnimation;

    [Header("Results")]
    [SerializeField] private TMP_Text finalScore, record, summary;

    private Coroutine flash, wave;
    private LineRenderer ring;
    private Material ringMaterial;
    private Color scoreColor;
    private readonly Vector3[] hudCorners = new Vector3[4];
    private Rect hudWorldRect;
    private int hudFrame = -1;

    private void Awake() => scoreColor = score.color;

    public void SelectMode(PlayMode mode)
    {
        bool classic = mode == PlayMode.Classic;
        instructions.text = classic ? "Type for speed and accuracy." : "Chain clean words. Charge a shockwave every 5 words.";
        classicLine.enabled = classic;
        arcadeLine.enabled = !classic;
        classicCard.color = classic ? selectedClassic : inactiveCard;
        arcadeCard.color = classic ? inactiveCard : selectedArcade;
    }

    public void ShowState(GameState state, PlayMode mode, ArcadeRun run)
    {
        bool playing = mode == PlayMode.Arcade && state == GameState.Playing;
        menu.gameObject.SetActive(state == GameState.Menu);
        HideReadyNotice();
        pulseReady = false;
        pulseIndicator.gameObject.SetActive(playing);
        hud.gameObject.SetActive(playing);
        results.gameObject.SetActive(mode == PlayMode.Arcade && state == GameState.GameOver);
        if (flash != null) StopCoroutine(flash);
        if (wave != null) StopCoroutine(wave);
        if (ring != null) ring.enabled = false;
        score.color = scoreColor;
        if (playing) RefreshHud(run);
    }

    public void RefreshHud(ArcadeRun run)
    {
        score.text = run.Score.ToString("N0");
        combo.text = $"{run.Multiplier}x";
        bool ready = run.Charge == ArcadeRun.FullCharge;
        for (int i = 0; i < segments.Length; i++)
            segments[i].color = i < run.Charge ? fullSegment : emptySegment;
        chargeMeter.SetActive(!ready);
        readyPrompt.SetActive(ready);

        if (ready == pulseReady) return;
        pulseReady = ready;
        if (ready) noticeAnimation = StartCoroutine(ShowReadyNotice());
        else HideReadyNotice();
    }

    private IEnumerator ShowReadyNotice()
    {
        readyNotice.gameObject.SetActive(true);
        for (float t = 0; t < 1f; t += Time.deltaTime / Mathf.Max(.3f, noticeSeconds))
        {
            readyNotice.alpha = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, 1f, t));
            yield return null;
        }
        readyNotice.gameObject.SetActive(false);
        noticeAnimation = null;
    }

    private void HideReadyNotice()
    {
        if (noticeAnimation != null) StopCoroutine(noticeAnimation);
        noticeAnimation = null;
        readyNotice.gameObject.SetActive(false);
    }

    public void Award(ArcadeRun run, bool promoted)
    {
        RefreshHud(run);
        if (flash != null) StopCoroutine(flash);
        flash = StartCoroutine(ScoreFlash(promoted ? Violet : Cyan));
    }

    private IEnumerator ScoreFlash(Color accent)
    {
        for (float t = 0; t < 1; t += Time.deltaTime / .28f)
        {
            score.color = Color.Lerp(accent, scoreColor, t);
            yield return null;
        }
        score.color = scoreColor;
        flash = null;
    }

    public Rect HudWorldBounds(Camera camera)
    {
        if (hudFrame == Time.frameCount) return hudWorldRect;
        hudFrame = Time.frameCount;
        hud.GetWorldCorners(hudCorners);
        Canvas canvas = hud.GetComponentInParent<Canvas>().rootCanvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 min = camera.ScreenToWorldPoint(RectTransformUtility.WorldToScreenPoint(uiCamera, hudCorners[0]));
        Vector2 max = camera.ScreenToWorldPoint(RectTransformUtility.WorldToScreenPoint(uiCamera, hudCorners[2]));
        hudWorldRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return hudWorldRect;
    }

    public void FirePulse(Vector3 origin, ArcadeRun run)
    {
        RefreshHud(run);
        if (ring == null)
        {
            GameObject obj = new GameObject("Pulse wave");
            obj.transform.SetParent(GameManager.Instance.transform, false);
            ring = obj.AddComponent<LineRenderer>();
            ringMaterial = new Material(Shader.Find("Sprites/Default"));
            ring.sharedMaterial = ringMaterial;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 96;
            ring.sortingOrder = 12;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i * 2 * Mathf.PI / ring.positionCount;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0));
            }
        }
        ring.transform.position = origin;
        if (wave != null) StopCoroutine(wave);
        wave = StartCoroutine(ExpandWave());
    }

    private IEnumerator ExpandWave()
    {
        ring.enabled = true;
        for (float t = 0; t < 1; t += Time.deltaTime / .4f)
        {
            float radius = Mathf.Lerp(.25f, ArcadeRun.PulseRadius, 1 - (1 - t) * (1 - t));
            ring.transform.localScale = Vector3.one * radius;
            ring.widthMultiplier = Mathf.Lerp(.12f, .025f, t) / radius;
            Color color = Color.Lerp(Cyan, Violet, t);
            color.a = 1 - t;
            ring.startColor = ring.endColor = color;
            yield return null;
        }
        ring.enabled = false;
        wave = null;
    }

    public void ShowResult(ArcadeRun run, float seconds)
    {
        finalScore.text = run.Score.ToString("N0");
        record.text = (run.NewRecord ? "NEW BEST   /   " : "BEST   /   ") + run.Best.ToString("N0");
        int time = Mathf.FloorToInt(seconds);
        summary.text = $"SURVIVAL   {time / 60:00}:{time % 60:00}      BOSSES   {run.Bosses}";
    }

    private void OnDestroy()
    {
        if (ringMaterial != null) Destroy(ringMaterial);
    }

}
