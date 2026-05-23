using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
///
/// AUTO-LOAD : si frames[] n'est pas assigné dans l'Inspector, la pièce
/// cherche automatiquement ses sprites dans Assets/Coins/coins/ selon
/// son type (B1-B3 / S1-S3 / G1-G3).
/// </summary>
public enum CoinType { Bronze = 1, Silver = 5, Gold = 10 }

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class Coin : MonoBehaviour
{
    [Header("Type de pièce")]
    [SerializeField] public CoinType type = CoinType.Bronze;

    [Header("Sprites — 3 frames de rotation")]
    [Tooltip("Laisser vide : la pièce charge automatiquement B1-B3 / S1-S3 / G1-G3")]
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

    private void Awake()
    {
        // Auto-chargement des sprites si frames[] est vide ou non assigné
        if (frames == null || frames.Length == 0)
            TryAutoLoadFrames();
    }

    private void Start()
    {
        origin = transform.position;
        sr     = GetComponent<SpriteRenderer>();

        // Dernier recours si Awake n'a pas trouvé les sprites
        if (frames == null || frames.Length == 0)
            TryAutoLoadFrames();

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

    // ── Auto-chargement sprites ───────────────────────────────────────────────

    private void TryAutoLoadFrames()
    {
        string prefix = type == CoinType.Gold   ? "G" :
                        type == CoinType.Silver  ? "S" : "B";

#if UNITY_EDITOR
        // En mode éditeur : charge directement depuis Assets/
        var loaded = new Sprite[3];
        bool ok = true;
        for (int i = 1; i <= 3; i++)
        {
            string path = $"Assets/Coins/coins/{prefix}{i}.png";
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (spr == null) { ok = false; break; }
            loaded[i - 1] = spr;
        }
        if (ok) frames = loaded;
#else
        // En build : charge depuis Resources/Coins/ (si les sprites y sont copiés)
        var loaded = new System.Collections.Generic.List<Sprite>();
        for (int i = 1; i <= 3; i++)
        {
            var spr = Resources.Load<Sprite>($"Coins/{prefix}{i}");
            if (spr != null) loaded.Add(spr);
        }
        if (loaded.Count > 0) frames = loaded.ToArray();
#endif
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
