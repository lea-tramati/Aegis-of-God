using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Plateforme réactive au son de la musique.
///
/// Détecte les beats en sondant directement AudioManager.CurrentAmplitude chaque frame :
/// pas de dépendance à l'événement OnBeat (plus robuste si AudioManager s'initialise après).
///
/// Sur chaque beat :
///   • Pulse de scale + couleur cyan
///   • Si beatMove = true → saut vertical léger
///   • Lumière 2D enfant : intensité boost
///
/// Si aucune musique n'est chargée, la plateforme utilise le microphone
/// ou reste passive sans erreur.
/// </summary>
[DisallowMultipleComponent]
public class BeatReactivePlatform : MonoBehaviour
{
    [Header("Pulse visuel")]
    [SerializeField] private Color  beatColor     = new Color(0.55f, 0.88f, 1.00f);
    [SerializeField] private float  pulseDuration = 0.28f;
    [SerializeField] private float  scaleBoost    = 1.10f;

    [Header("Mouvement vertical")]
    public             bool  beatMove      = false;
    [SerializeField]   float moveAmplitude = 0.28f;

    [Header("Lumière (optionnel)")]
    [SerializeField] private Light2D beatLight;
    [SerializeField] private float   lightBoost = 2.5f;
    [SerializeField] private float   lightBase  = 0.5f;

    [Header("Détection beat locale")]
    [SerializeField] private float beatThreshold = 0.05f;   // seuil sur CurrentAmplitude
    [SerializeField] private float beatCooldown  = 0.20f;   // secondes minimum entre deux beats

    // ── État ──────────────────────────────────────────────────────────────────
    private SpriteRenderer sr;
    private Color   baseColor;
    private Vector3 baseScale;
    private Vector2 baseSRSize;   // taille sprite en mode Tiled
    private Vector3 basePosition;
    private bool    isTiled;      // true si le SR utilise SpriteDrawMode.Tiled

    private float pulseTimer;
    private float cooldownTimer;
    private bool  inPulse;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        sr           = GetComponent<SpriteRenderer>();
        baseColor    = sr != null ? sr.color : Color.white;
        baseScale    = transform.localScale;
        basePosition = transform.position;

        // En mode Tiled, on anime sr.size au lieu de localScale
        // pour éviter de changer la taille du BoxCollider2D (qui suit le scale).
        isTiled    = sr != null && sr.drawMode == SpriteDrawMode.Tiled;
        baseSRSize = sr != null ? sr.size : Vector2.one;
    }

    private void Update()
    {
        cooldownTimer -= Time.deltaTime;

        // ── Lecture de l'amplitude depuis AudioManager ────────────────────────
        float amp = AudioManager.Instance != null ? AudioManager.Instance.CurrentAmplitude : 0f;

        // ── Déclenchement d'un beat ───────────────────────────────────────────
        if (!inPulse && cooldownTimer <= 0f && amp > beatThreshold)
        {
            pulseTimer    = pulseDuration;
            cooldownTimer = beatCooldown;
            inPulse       = true;
        }

        // ── Animation du pulse ────────────────────────────────────────────────
        if (inPulse)
        {
            pulseTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(pulseTimer / pulseDuration); // 0→1

            float scaleMult = Mathf.Lerp(scaleBoost, 1f, t);
            if (isTiled && sr != null)
                sr.size = baseSRSize * scaleMult;   // Tiled : agrandit l'image, pas le collider
            else
                transform.localScale = baseScale * scaleMult;

            if (sr != null)
                sr.color = Color.Lerp(beatColor, baseColor, t);

            if (beatMove)
            {
                float yOff = Mathf.Sin(t * Mathf.PI) * moveAmplitude;
                transform.position = basePosition + Vector3.up * yOff;
            }

            if (beatLight != null)
                beatLight.intensity = Mathf.Lerp(lightBase + lightBoost, lightBase, t);

            if (pulseTimer <= 0f)
            {
                inPulse = false;
                // Retour exact à la base
                if (isTiled && sr != null)
                    sr.size = baseSRSize;
                else
                    transform.localScale = baseScale;
                transform.position   = basePosition;
                if (sr != null) sr.color = baseColor;
                if (beatLight != null) beatLight.intensity = lightBase;
            }
        }
        else
        {
            // Respiration subtile en continu sur l'amplitude
            float breathe = 1f + amp * 0.035f;
            if (isTiled && sr != null)
                sr.size = baseSRSize * breathe;  // Tiled : anime sr.size, pas le collider
            else
                transform.localScale = baseScale * breathe;
            if (beatLight != null)
                beatLight.intensity = lightBase + amp * 0.4f;
        }
    }

    /// <summary>
    /// Appeler si la plateforme bouge de manière externe pour resynchroniser la base.
    /// </summary>
    public void RefreshBasePosition() => basePosition = transform.position;
}
