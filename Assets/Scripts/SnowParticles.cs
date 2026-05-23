using UnityEngine;

/// <summary>
/// Neige pixel art — palette Kage No Hana (fonds cramoisie #8C0A14).
///
/// Pool de SpriteRenderer (pas de ParticleSystem) — évite les artefacts URP.
/// Les flocons sont blancs, tombent presque droit avec une légère dérive,
/// et scintillent légèrement (variation d'opacité, impression de relief de neige).
///
/// Sprite généré procéduralement : point rond 4×4 px, blanc.
/// Suit la caméra — spawn toujours dans le champ de vue.
///
/// CORRECTION — Bug "neige devant le HUD" :
///   sortingOrder abaissé à -5 (entre les fonds parallax à -50 et les plateformes à 0).
///   La neige tombe "dans l'atmosphère" derrière le joueur et les plateformes.
///   Le Canvas HUDCanvas (ScreenSpaceOverlay, sortingOrder=100) reste toujours au-dessus.
/// </summary>
[DisallowMultipleComponent]
public class SnowParticles : MonoBehaviour
{
    [Header("Pool")]
    [SerializeField] private int   poolSize    = 90;

    [Header("Chute")]
    [SerializeField] private float fallMin     = 0.55f;
    [SerializeField] private float fallMax     = 1.60f;
    [SerializeField] private float windDrift   = 0.06f;   // dérive horizontale faible (neige calme)

    [Header("Zone de spawn")]
    [SerializeField] private float spawnWidth  = 28f;
    [SerializeField] private float spawnAbove  = 9f;
    [SerializeField] private float despawnY    = 9f;

    [Header("Taille des flocons")]
    [SerializeField] private float sizeMin     = 0.05f;   // petits flocons
    [SerializeField] private float sizeMax     = 0.18f;

    [Header("Opacité")]
    [SerializeField] private float alphaMin    = 0.45f;
    [SerializeField] private float alphaMax    = 0.90f;

    // ─────────────────────────────────────────────────────────────────────────

    private class Flake
    {
        public Transform      t;
        public SpriteRenderer sr;
        public float          speed;
        public float          drift;
        public float          driftPhase;
        public float          alphaBase;
        public float          twinklePhase;   // scintillement léger
    }

    private Flake[]  pool;
    private Sprite   flakeSprite;
    private Transform camT;

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        if (Camera.main != null) camT = Camera.main.transform;
        flakeSprite = CreateFlakeSprite();
        BuildPool();
    }

    private void Update()
    {
        if (pool == null) return;

        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;
        float time = Time.time;

        foreach (var f in pool)
        {
            if (f.t == null) continue;

            var pos = f.t.position;

            // Chute verticale
            pos.y -= f.speed * Time.deltaTime;

            // Légère dérive horizontale sinusoïdale (vent doux)
            pos.x += Mathf.Sin(time * 0.25f + f.driftPhase) * f.drift * Time.deltaTime;

            f.t.position = pos;

            // Scintillement d'opacité (flocon qui tourne vers la lumière)
            float alpha = f.alphaBase + Mathf.Sin(time * 1.8f + f.twinklePhase) * 0.12f;
            alpha = Mathf.Clamp(alpha, 0.1f, 1f);
            f.sr.color = new Color(1f, 1f, 1f, alpha);

            // Réinitialise quand le flocon sort par le bas
            if (pos.y < camY - despawnY)
                ResetFlake(f, camX, camY);
        }
    }

    // ── Construction du pool ──────────────────────────────────────────────────

    private void BuildPool()
    {
        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;

        pool = new Flake[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject($"Snow_{i:00}");
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite           = flakeSprite;
            sr.sortingLayerName = "front";
            // sortingOrder = -5 : derrière plateformes (0-5) et joueur (10),
            // devant fonds parallax (-50). Fix : neige ne recouvre plus le HUD.
            sr.sortingOrder     = -5;

            var f = new Flake
            {
                t            = go.transform,
                sr           = sr,
                speed        = Random.Range(fallMin, fallMax),
                drift        = Random.Range(0.005f, windDrift),
                driftPhase   = Random.Range(0f, Mathf.PI * 2f),
                alphaBase    = Random.Range(alphaMin, alphaMax),
                twinklePhase = Random.Range(0f, Mathf.PI * 2f),
            };
            pool[i] = f;

            // Position initiale échelonnée
            ResetFlake(f, camX, camY);
            var pos = f.t.position;
            pos.y   = Random.Range(camY - despawnY, camY + spawnAbove);
            f.t.position = pos;
        }
    }

    // ── Réinitialisation d'un flocon ─────────────────────────────────────────

    private void ResetFlake(Flake f, float camX, float camY)
    {
        float s = Random.Range(sizeMin, sizeMax);
        f.t.localScale   = Vector3.one * s;
        f.speed          = Random.Range(fallMin, fallMax);
        f.alphaBase      = Random.Range(alphaMin, alphaMax);

        f.t.position = new Vector3(
            camX + Random.Range(-spawnWidth * 0.5f, spawnWidth * 0.5f),
            camY + spawnAbove + Random.Range(0f, 3f),
            0f);
    }

    // ── Sprite flocon (cercle 4×4 px, blanc) ─────────────────────────────────

    private static Sprite CreateFlakeSprite()
    {
        const int W = 4, H = 4, PPU = 16;

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp,
        };

        // Cercle 4×4 : 2×2 pixels pleins au centre, coins transparents
        //  · X X ·
        //  X X X X
        //  X X X X
        //  · X X ·
        Color w = Color.white;
        Color c = Color.clear;

        tex.SetPixel(0, 0, c); tex.SetPixel(1, 0, w); tex.SetPixel(2, 0, w); tex.SetPixel(3, 0, c);
        tex.SetPixel(0, 1, w); tex.SetPixel(1, 1, w); tex.SetPixel(2, 1, w); tex.SetPixel(3, 1, w);
        tex.SetPixel(0, 2, w); tex.SetPixel(1, 2, w); tex.SetPixel(2, 2, w); tex.SetPixel(3, 2, w);
        tex.SetPixel(0, 3, c); tex.SetPixel(1, 3, w); tex.SetPixel(2, 3, w); tex.SetPixel(3, 3, c);

        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
    }
}
