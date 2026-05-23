using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Script autonome pour le Main Menu.
/// Détruit tout Canvas existant avant de recréer la scène UI → aucun doublon.
/// Boutons : JOUER · QUITTER
/// </summary>
public class MainMenuRuntime : MonoBehaviour
{
    [Header("Scènes")]
    [SerializeField] private string gameSceneName = "GameScene";

    [Header("Polices")]
    [SerializeField] public TMP_FontAsset titleFont;
    [SerializeField] public TMP_FontAsset buttonFont;

    private AudioSource musicSrc;
    private AudioSource sfxSrc;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        musicSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc   = gameObject.AddComponent<AudioSource>();
        musicSrc.loop        = true;
        musicSrc.playOnAwake = false;
        sfxSrc.playOnAwake   = false;
    }

    private void Start()
    {
        // ── Nettoyer tous les Canvas déjà présents dans la scène ──────────────
        // (évite les doublons si le MenuManager est en DontDestroyOnLoad
        //  ou si la scène YAML contient un Canvas sauvegardé)
        foreach (var c in FindObjectsByType<Canvas>())
        {
            if (c.gameObject != gameObject)
                Destroy(c.gameObject);
        }

        BuildUI();

        // Musique de menu : utilise AudioManager si présent, sinon mélodie interne
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayMenuMusic();
        else
        {
            musicSrc.clip = GenerateMelody();
            musicSrc.Play();
        }
    }

    // ── Construction UI ───────────────────────────────────────────────────────

    private void BuildUI()
    {
        var canvasGO = new GameObject("MenuCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // Titre
        var titleGO = MakeText(canvasGO.transform, "KAGE NO HANA",
            120, FontStyles.Bold, new Color(0.95f, 0.82f, 0.35f),
            new Vector2(0, 320), new Vector2(1200, 220), titleFont);
        StartCoroutine(PulseTitle(titleGO.GetComponent<TextMeshProUGUI>()));

        // Panneau boutons — centré, liste verticale
        var panel = new GameObject("ButtonPanel");
        panel.transform.SetParent(canvasGO.transform, false);
        var pRT = panel.AddComponent<RectTransform>();
        pRT.anchorMin = pRT.anchorMax = pRT.pivot = new Vector2(0.5f, 0.5f);
        pRT.anchoredPosition = new Vector2(0, -60);
        pRT.sizeDelta        = new Vector2(500, 240);
        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing            = 24;
        vlg.childAlignment     = TextAnchor.MiddleCenter;
        vlg.childControlWidth  = vlg.childForceExpandWidth  = true;
        vlg.childControlHeight = vlg.childForceExpandHeight = false;

        // Exactement deux boutons : JOUER et QUITTER
        MakeButton(panel.transform, "JOUER",   100, OnPlay,  buttonFont);
        MakeButton(panel.transform, "QUITTER", 100, OnQuit,  buttonFont);

        // Titre au premier plan
        titleGO.transform.SetAsLastSibling();
    }

    // ── Callbacks ─────────────────────────────────────────────────────────────

    private void OnPlay()
    {
        sfxSrc.PlayOneShot(GenerateClick());
        SceneManager.LoadScene(gameSceneName);
    }

    private void OnQuit()
    {
        sfxSrc.PlayOneShot(GenerateClick());
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ── Pulse titre ───────────────────────────────────────────────────────────

    private IEnumerator PulseTitle(TextMeshProUGUI tmp)
    {
        var colorBase = new Color(0.95f, 0.82f, 0.35f);
        var colorGlow = new Color(1f,    1f,    0.7f);
        while (true)
        {
            float t = (Mathf.Sin(Time.time * 1.2f) + 1f) * 0.5f;
            if (tmp != null) tmp.color = Color.Lerp(colorBase, colorGlow, t);
            yield return null;
        }
    }

    // ── Helpers UI ────────────────────────────────────────────────────────────

    private static GameObject MakeText(Transform parent, string text, float size,
        FontStyles style, Color color, Vector2 pos, Vector2 sizeDelta,
        TMP_FontAsset font = null)
    {
        var go = new GameObject("TXT_" + text[..Mathf.Min(6, text.Length)]);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text; tmp.fontSize = size; tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center; tmp.color = color;
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        if (font != null) tmp.font = font;
        return go;
    }

    private static GameObject MakeButton(Transform parent, string label,
        float height, UnityEngine.Events.UnityAction callback,
        TMP_FontAsset font = null)
    {
        var go  = new GameObject("Btn_" + label);
        go.transform.SetParent(parent, false);

        var rt  = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(480, height);

        var img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        btn.interactable  = true;
        btn.targetGraphic = img;
        btn.onClick.AddListener(callback);

        var cb = ColorBlock.defaultColorBlock;
        cb.normalColor      = new Color(0.10f, 0.05f, 0.02f, 0.88f);
        cb.highlightedColor = new Color(0.55f, 0.35f, 0.05f, 1.00f);
        cb.pressedColor     = new Color(0.80f, 0.55f, 0.10f, 1.00f);
        cb.selectedColor    = new Color(0.55f, 0.35f, 0.05f, 1.00f);
        cb.colorMultiplier  = 1f;
        btn.colors = cb;

        var lGO = new GameObject("Label");
        lGO.transform.SetParent(go.transform, false);
        var lRT = lGO.AddComponent<RectTransform>();
        lRT.anchorMin = Vector2.zero; lRT.anchorMax = Vector2.one;
        lRT.offsetMin = lRT.offsetMax = Vector2.zero;
        var tmp = lGO.AddComponent<TextMeshProUGUI>();
        tmp.text      = label;
        tmp.fontSize  = 38f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = new Color(0.95f, 0.82f, 0.35f);
        if (font != null) tmp.font = font;

        return go;
    }

    // ── Audio procédural (fallback sans AudioManager) ─────────────────────────

    private static AudioClip GenerateClick()
    {
        const int sr = 44100;
        int n = (int)(sr * 0.07f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            d[i] = Mathf.Sin(2f * Mathf.PI * 900f * t) * (1f - t / 0.07f) * 0.5f;
        }
        var c = AudioClip.Create("Click", n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    private static AudioClip GenerateMelody()
    {
        const int sr = 44100;
        float[] notes = { 392f, 440f, 493.88f, 587.33f, 659.25f,
                          587.33f, 493.88f, 440f, 392f, 392f,
                          493.88f, 587.33f, 659.25f, 659.25f, 587.33f, 392f };
        float nd = 0.38f;
        int total = (int)(sr * notes.Length * nd);
        var d = new float[total];
        for (int ni = 0; ni < notes.Length; ni++)
        {
            float freq = notes[ni];
            int start  = (int)(ni * nd * sr);
            int len    = (int)(nd * sr);
            for (int i = 0; i < len && start + i < total; i++)
            {
                float t   = (float)i / sr;
                float env = (t < 0.02f) ? t / 0.02f
                          : (t > nd - 0.07f) ? (nd - t) / 0.07f : 1f;
                d[start + i] += (Mathf.Sin(2 * Mathf.PI * freq * t) * 0.5f
                               + Mathf.Sin(2 * Mathf.PI * freq * 2 * t) * 0.25f
                               + Mathf.Sin(2 * Mathf.PI * freq * 3 * t) * 0.12f)
                               * env * 0.28f;
            }
        }
        var c = AudioClip.Create("Melody", total, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }
}
