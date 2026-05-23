using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Effet cinématique persistant — Kage No Hana.
///
/// Crée un Canvas overlay (Screen Space Overlay, sortingOrder=200) avec :
///
///   ① Letterbox       — barres noires haut/bas (8 % de la hauteur écran).
///                        Slide-in depuis les bords lors de chaque chargement de scène.
///
///   ② Vignette        — gradient radial sombre aux coins.
///                        Texture 256×256 générée procéduralement.
///
///   ③ Grain cinéma    — texture noise 64×64 rafraîchie à 20 fps,
///                        intensité très subtile (0.035 alpha max).
///
///   ④ Camera shake    — secousse caméra appelable statiquement :
///                        CinematicEffect.Shake(duration, magnitude)
///                        Intégrer dans PlayerHealth (dégâts) ou EnemyController (mort).
///
/// Singleton DontDestroyOnLoad — un seul instance survit aux changements de scènes.
/// </summary>
[DisallowMultipleComponent]
public class CinematicEffect : MonoBehaviour
{
    // ── Paramètres Inspector ──────────────────────────────────────────────────

    [Header("Letterbox")]
    [Tooltip("Hauteur de chaque barre en fraction de l'écran (0.08 = 8%)")]
    [SerializeField, Range(0f, 0.20f)] private float barRatio      = 0.08f;
    [SerializeField]                   private float slideInTime    = 1.4f;
    [SerializeField]                   private Color barColor       = Color.black;

    [Header("Vignette")]
    [SerializeField, Range(0f, 1f)]    private float vignetteAlpha  = 0.60f;

    [Header("Grain cinéma")]
    [SerializeField]                   private bool  enableGrain    = false;  // désactivé — supprime le clignotement
    [SerializeField, Range(0f, 0.12f)] private float grainStrength  = 0.035f;
    [SerializeField, Range(8f, 60f)]   private float grainFPS       = 20f;

    [Header("Camera Shake")]
    [SerializeField, Range(0f, 1f)]    private float shakeDecay     = 6f;   // amortissement

    // ── Singleton ─────────────────────────────────────────────────────────────

    public static CinematicEffect Instance { get; private set; }

    // ── Références UI ─────────────────────────────────────────────────────────

    private RectTransform rtTop, rtBottom;
    private Texture2D     grainTex;
    private RawImage      grainImg;
    private float         grainTimer;

    // ── Shake ─────────────────────────────────────────────────────────────────

    private static Vector3  shakeDelta;
    private static float    shakeTimer;
    private static float    shakeMag;
    private static Transform camTransform;
    private static Vector3   camOrigin;
    private static bool      shaking;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        // Singleton strict
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildOverlay();

        // Ré-animer les barres à chaque chargement de scène
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene _, LoadSceneMode __)
    {
        // Reset la caméra cible (peut changer entre scènes)
        shaking = false;
        camTransform = null;

        StopAllCoroutines();
        StartCoroutine(AnimateBars());
    }

    // ─────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        // ── Grain cinéma ─────────────────────────────────────────────────────
        if (enableGrain && grainImg != null && grainTex != null)
        {
            grainTimer += Time.unscaledDeltaTime;
            if (grainTimer >= 1f / grainFPS)
            {
                grainTimer = 0f;
                RefreshGrain();
            }
        }

        // ── Camera shake ─────────────────────────────────────────────────────
        if (!shaking) return;

        if (camTransform == null)
            camTransform = Camera.main?.transform;

        if (camTransform == null) { shaking = false; return; }

        shakeTimer -= Time.deltaTime * shakeDecay;
        if (shakeTimer <= 0f)
        {
            camTransform.position = camOrigin;
            shaking = false;
            return;
        }

        float t = Mathf.Clamp01(shakeTimer);
        camTransform.position = camOrigin + (Vector3)Random.insideUnitCircle * shakeMag * t;
    }

    // ── API publique shake ────────────────────────────────────────────────────

    /// <summary>
    /// Déclenche un tremblement de caméra cinématique.
    /// Appeler depuis PlayerHealth.TakeDamage ou EnemyController.Die.
    ///   durée   : secondes (~0.15 dégâts léger, ~0.35 mort d'ennemi)
    ///   force   : amplitude en unités monde (~0.06 dégâts, ~0.18 explosion)
    /// </summary>
    public static void Shake(float duration = 0.18f, float magnitude = 0.08f)
    {
        if (Camera.main == null) return;

        camTransform = Camera.main.transform;

        // Si déjà en shake, on prend le max (évite de couper un shake plus fort)
        if (shaking && magnitude < shakeMag) return;

        camOrigin  = camTransform.position;
        shakeTimer = duration;
        shakeMag   = magnitude;
        shaking    = true;
    }

    // ── Construction du Canvas overlay ────────────────────────────────────────

    private void BuildOverlay()
    {
        // Canvas racine
        var canvasGO  = new GameObject("CinematicCanvas");
        canvasGO.transform.SetParent(transform, false);

        var canvas                  = canvasGO.AddComponent<Canvas>();
        canvas.renderMode           = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder         = 200;   // par-dessus tout le jeu

        var scaler                  = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode          = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution  = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight   = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>().enabled = false; // pas interactif

        // ① Grain (en dessous de la vignette)
        if (enableGrain)
            BuildGrain(canvasGO);

        // ② Vignette
        BuildVignette(canvasGO);

        // ③ Barres letterbox
        rtTop    = BuildBar(canvasGO, top: true);
        rtBottom = BuildBar(canvasGO, top: false);

        // Lancer l'animation initiale
        StartCoroutine(AnimateBars());
    }

    // ── ① Grain ───────────────────────────────────────────────────────────────

    private void BuildGrain(GameObject parent)
    {
        grainTex            = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Repeat,
        };
        RefreshGrain();

        var go  = new GameObject("CinGrain");
        go.transform.SetParent(parent.transform, false);

        var rt      = go.AddComponent<RectTransform>();
        rt.anchorMin  = Vector2.zero;
        rt.anchorMax  = Vector2.one;
        rt.offsetMin  = Vector2.zero;
        rt.offsetMax  = Vector2.zero;

        grainImg            = go.AddComponent<RawImage>();
        grainImg.texture    = grainTex;
        grainImg.color      = new Color(1f, 1f, 1f, 1f);  // alpha géré par la texture
        grainImg.raycastTarget = false;
    }

    private void RefreshGrain()
    {
        int w = grainTex.width, h = grainTex.height;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float v = Random.value;
            // Distribution sparse : seulement les valeurs > 0.55 sont visibles
            float a = v < 0.55f ? 0f : (v - 0.55f) / 0.45f * grainStrength;
            grainTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        grainTex.Apply(false);
    }

    // ── ② Vignette ────────────────────────────────────────────────────────────

    private void BuildVignette(GameObject parent)
    {
        const int SIZE = 256;
        var tex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode   = TextureWrapMode.Clamp,
        };

        for (int y = 0; y < SIZE; y++)
        for (int x = 0; x < SIZE; x++)
        {
            // Coordonnées normalisées [-1, 1]
            float nx = (x / (float)(SIZE - 1)) * 2f - 1f;
            float ny = (y / (float)(SIZE - 1)) * 2f - 1f;

            // Distance elliptique (légèrement élargie horizontalement)
            float d = Mathf.Sqrt(nx * nx * 0.70f + ny * ny);

            // Courbe douce : transparent au centre, sombre aux coins
            float t = Mathf.Clamp01((d - 0.45f) / 0.65f);
            float a = Mathf.Pow(t, 1.8f) * vignetteAlpha;

            tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
        }
        tex.Apply();

        var go = new GameObject("CinVignette");
        go.transform.SetParent(parent.transform, false);

        var rt        = go.AddComponent<RectTransform>();
        rt.anchorMin  = Vector2.zero;
        rt.anchorMax  = Vector2.one;
        rt.offsetMin  = Vector2.zero;
        rt.offsetMax  = Vector2.zero;

        var img             = go.AddComponent<Image>();
        img.sprite          = Sprite.Create(tex,
                                new Rect(0, 0, SIZE, SIZE), new Vector2(0.5f, 0.5f));
        img.raycastTarget   = false;
        img.color           = Color.white;
        img.preserveAspect  = false;
    }

    // ── ③ Barres letterbox ────────────────────────────────────────────────────

    private RectTransform BuildBar(GameObject parent, bool top)
    {
        var go = new GameObject(top ? "CinTopBar" : "CinBottomBar");
        go.transform.SetParent(parent.transform, false);

        var img             = go.AddComponent<Image>();
        img.color           = barColor;
        img.raycastTarget   = false;

        var rt              = go.GetComponent<RectTransform>();

        if (top)
        {
            rt.anchorMin    = new Vector2(0f, 1f);
            rt.anchorMax    = new Vector2(1f, 1f);
            rt.pivot        = new Vector2(0.5f, 1f);
        }
        else
        {
            rt.anchorMin    = new Vector2(0f, 0f);
            rt.anchorMax    = new Vector2(1f, 0f);
            rt.pivot        = new Vector2(0.5f, 0f);
        }

        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 0f); // commence à hauteur 0 (hors écran)

        return rt;
    }

    // ── Animation d'entrée des barres ─────────────────────────────────────────

    private IEnumerator AnimateBars()
    {
        if (rtTop == null || rtBottom == null) yield break;

        // Hauteur cible en pixels (fraction de la hauteur écran de référence)
        float targetH = 1080f * barRatio;   // référence 1080p → CanvasScaler l'adapte

        // Commencer à 0 (invisible)
        rtTop.sizeDelta    = new Vector2(0f, 0f);
        rtBottom.sizeDelta = new Vector2(0f, 0f);

        // Courte pause (laisser la scène s'initialiser)
        yield return new WaitForSecondsRealtime(0.05f);

        float elapsed = 0f;
        while (elapsed < slideInTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / slideInTime);  // ease-in-out
            float h = Mathf.Lerp(0f, targetH, t);
            rtTop.sizeDelta    = new Vector2(0f, h);
            rtBottom.sizeDelta = new Vector2(0f, h);
            yield return null;
        }

        rtTop.sizeDelta    = new Vector2(0f, targetH);
        rtBottom.sizeDelta = new Vector2(0f, targetH);
    }
}
