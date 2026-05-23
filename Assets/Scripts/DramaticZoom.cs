using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Zooms dramatiques à la Tarantino — Kage No Hana.
///
/// Singleton DontDestroyOnLoad. Toutes les 22-55 secondes (délai initial 12 s),
/// la caméra zoome doucement vers le personnage (orthographicSize 5 → 3.0),
/// tient 2 s, puis revient progressivement à la normale.
/// Le zoom est annulé si le joueur est mort.
/// </summary>
[DisallowMultipleComponent]
public class DramaticZoom : MonoBehaviour
{
    // ── Singleton ─────────────────────────────────────────────────────────────
    public static DramaticZoom Instance { get; private set; }

    // ── Paramètres ────────────────────────────────────────────────────────────
    [Header("Timing")]
    [SerializeField] private float initialDelay  = 12f;
    [SerializeField] private float intervalMin   = 22f;
    [SerializeField] private float intervalMax   = 55f;

    [Header("Zoom")]
    [SerializeField] private float targetSize    = 3.0f;   // orthographicSize cible
    [SerializeField] private float zoomInTime    = 0.38f;
    [SerializeField] private float holdTime      = 2.0f;
    [SerializeField] private float zoomOutTime   = 0.55f;
    [SerializeField] private float defaultSize   = 5.0f;   // taille par défaut (sera auto-détectée)

    // ── Références runtime ────────────────────────────────────────────────────
    private Camera       cam;
    private PlayerHealth playerHealth;
    private bool         isZooming;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        GrabReferences();
        StartCoroutine(ZoomLoop());
    }

    // ── Rechargement de scène ─────────────────────────────────────────────────

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopAllCoroutines();
        isZooming = false;
        GrabReferences();
        StartCoroutine(ZoomLoop());
    }

    private void GrabReferences()
    {
        cam = Camera.main;
        if (cam != null) defaultSize = cam.orthographicSize;

        var playerGO = GameObject.FindWithTag("Player");
        playerHealth = playerGO != null ? playerGO.GetComponent<PlayerHealth>() : null;
    }

    // ── Boucle principale ─────────────────────────────────────────────────────

    private IEnumerator ZoomLoop()
    {
        yield return new WaitForSeconds(initialDelay);

        while (true)
        {
            float wait = Random.Range(intervalMin, intervalMax);
            yield return new WaitForSeconds(wait);

            // Rafraîchir les références si nécessaire
            if (cam == null) GrabReferences();
            if (cam == null) continue;

            // Ne pas zoomer si le joueur est mort
            if (playerHealth != null && playerHealth.HP <= 0) continue;

            yield return StartCoroutine(DoZoom());
        }
    }

    // ── Animation de zoom ─────────────────────────────────────────────────────

    private IEnumerator DoZoom()
    {
        isZooming = true;
        float startSize = cam.orthographicSize;

        // Zoom in
        float elapsed = 0f;
        while (elapsed < zoomInTime)
        {
            if (cam == null) { isZooming = false; yield break; }
            elapsed += Time.deltaTime;
            float t = elapsed / zoomInTime;
            cam.orthographicSize = Mathf.Lerp(startSize, targetSize, SmoothStep(t));
            yield return null;
        }
        if (cam != null) cam.orthographicSize = targetSize;

        // Hold
        yield return new WaitForSeconds(holdTime);

        // Zoom out
        elapsed = 0f;
        float holdedSize = cam != null ? cam.orthographicSize : targetSize;
        while (elapsed < zoomOutTime)
        {
            if (cam == null) { isZooming = false; yield break; }
            elapsed += Time.deltaTime;
            float t = elapsed / zoomOutTime;
            cam.orthographicSize = Mathf.Lerp(holdedSize, defaultSize, SmoothStep(t));
            yield return null;
        }
        if (cam != null) cam.orthographicSize = defaultSize;

        isZooming = false;
    }

    // SmoothStep cubique : t³(6t²−15t+10)  (ease-in-out)
    private static float SmoothStep(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    // ── API publique ──────────────────────────────────────────────────────────
    public bool IsZooming => isZooming;
}
