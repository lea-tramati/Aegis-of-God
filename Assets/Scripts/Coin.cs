using UnityEngine;

/// <summary>
/// Pièce animée à collecter — palette Aegis of God.
///
/// Trois types :
///   • Bronze  = 1 point   (commun)
///   • Silver  = 5 points  (peu courant)
///   • Gold    = 10 points (rare, souvent caché)
///
/// Chaque pièce a 3 sprites (B1/B2/B3, S1/S2/S3 ou G1/G2/G3) qui tournent
/// en boucle pour simuler l'effet de rotation d'une pièce.
/// Le bob sinusoïdal la rend visible et attrayante.
///
/// La valeur est ajoutée au score via HUDManager.Instance.AddScore().
/// </summary>
public enum CoinType { Bronze = 1, Silver = 5, Gold = 10 }

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class Coin : MonoBehaviour
{
    [Header("Type de pièce")]
    [SerializeField] public CoinType type = CoinType.Bronze;

    [Header("Sprites — 3 frames de rotation")]
    [Tooltip("Assigner B1/B2/B3, S1/S2/S3 ou G1/G2/G3 selon le type")]
    [SerializeField] private Sprite[] frames;

    [Header("Animation")]
    [SerializeField] private float frameRate    = 8f;   // images/seconde
    [SerializeField] private float bobSpeed     = 2.2f;
    [SerializeField] private float bobAmplitude = 0.10f;

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Points accordés au joueur à la collecte.</summary>
    public int Value => (int)type;

    // ─────────────────────────────────────────────────────────────────────────

    private SpriteRenderer sr;
    private Vector3        origin;
    private float          frameTimer;
    private int            frameIndex;

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        origin = transform.position;
        sr     = GetComponent<SpriteRenderer>();

        if (sr != null && frames != null && frames.Length > 0 && frames[0] != null)
            sr.sprite = frames[0];
    }

    private void Update()
    {
        // ── Oscillation verticale (bob) ───────────────────────────────────────
        transform.position = origin + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;

        // ── Cycle de sprites (rotation de pièce) ─────────────────────────────
        if (frames == null || frames.Length < 2 || sr == null) return;

        frameTimer += Time.deltaTime;
        if (frameTimer < 1f / Mathf.Max(1f, frameRate)) return;

        frameTimer  = 0f;
        frameIndex  = (frameIndex + 1) % frames.Length;
        if (frames[frameIndex] != null)
            sr.sprite = frames[frameIndex];
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        HUDManager.Instance?.AddScore(Value);
        Destroy(gameObject);
    }

    // ── Gizmo (Inspector en mode Édition) ────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = type == CoinType.Gold   ? new Color(1.00f, 0.84f, 0.00f, 0.6f) :
                       type == CoinType.Silver  ? new Color(0.75f, 0.75f, 0.75f, 0.6f) :
                                                  new Color(0.80f, 0.50f, 0.20f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, 0.28f);
    }
}
