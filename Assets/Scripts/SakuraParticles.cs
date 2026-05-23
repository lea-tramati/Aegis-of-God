using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pétales de cerisier pixel art — palette Kage No Hana.
///
/// Utilise un POOL de SpriteRenderer (pas de ParticleSystem) pour éviter
/// les problèmes de shader URP/particles (rendu rose magenta).
///
/// Le sprite de pétale est généré procéduralement :
///   • Texture 16×16 px, FilterMode.Point (pixel art pur)
///   • Forme ovale avec léger cran en haut (sakura stylisé)
///   • Couleur blanche → teintée par SpriteRenderer.color au runtime
///
/// Les pétales suivent la caméra (spawn toujours dans le champ de vue),
/// tombent avec une dérive sinusoïdale (vent d'encre) et tournent lentement.
/// </summary>
[DisallowMultipleComponent]
public class SakuraParticles : MonoBehaviour
{
    [Header("Pool")]
    [SerializeField] private int   poolSize    = 55;

    [Header("Chute")]
    [SerializeField] private float fallMin     = 0.30f;
    [SerializeField] private float fallMax     = 0.75f;
    [SerializeField] private float windDrift   = 0.18f;   // amplitude de dérive horizontale
    [SerializeField] private float rotSpeedMax = 65f;     // °/s max

    [Header("Zone de spawn")]
    [SerializeField] private float spawnWidth  = 26f;     // largeur horizontale (unités monde)
    [SerializeField] private float spawnAbove  = 9f;      // unités au-dessus du centre caméra
    [SerializeField] private float despawnY    = 9f;      // unités sous le centre caméra

    [Header("Taille des pétales")]
    [SerializeField] private float sizeMin     = 0.20f;   // unités monde (PPU=16 → 1u=16px)
    [SerializeField] private float sizeMax     = 0.48f;

    [Header("Opacité")]
    [SerializeField] private float alphaMin    = 0.55f;
    [SerializeField] private float alphaMax    = 0.95f;

    // ─────────────────────────────────────────────────────────────────────────

    // Couleurs cerisier — variations subtiles dans la palette Aegis
    private static readonly Color[] PetalColors =
    {
        new Color(0.784f, 0.471f, 0.565f),  // #c87890 cerisier principal
        new Color(0.831f, 0.600f, 0.690f),  // rose doux
        new Color(0.740f, 0.435f, 0.530f),  // cerisier profond
        new Color(0.855f, 0.698f, 0.745f),  // rose pâle
    };

    // ─────────────────────────────────────────────────────────────────────────

    private class Petal
    {
        public Transform  t;
        public SpriteRenderer sr;
        public float      speed;
        public float      drift;
        public float      driftPhase;
        public float      rotSpeed;
    }

    private Petal[]   pool;
    private Sprite    petalSprite;
    private Transform camT;

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        if (Camera.main != null) camT = Camera.main.transform;
        petalSprite = CreatePetalSprite();
        BuildPool();
    }

    private void Update()
    {
        if (pool == null) return;

        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;
        float time = Time.time;

        foreach (var p in pool)
        {
            if (p.t == null) continue;

            var pos = p.t.position;

            // Chute verticale
            pos.y -= p.speed * Time.deltaTime;

            // Dérive horizontale sinusoïdale (impression de vent doux)
            pos.x += Mathf.Sin(time * 0.38f + p.driftPhase) * p.drift * Time.deltaTime;

            p.t.position = pos;

            // Rotation lente (pétale qui tourne sur lui-même)
            p.t.Rotate(0f, 0f, p.rotSpeed * Time.deltaTime);

            // Réinitialise le pétale quand il sort par le bas
            if (pos.y < camY - despawnY)
                ResetPetal(p, camX, camY, false);
        }
    }

    // ── Construction du pool ──────────────────────────────────────────────────

    private void BuildPool()
    {
        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;

        pool = new Petal[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject($"Petal_{i:00}");
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite           = petalSprite;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 20;

            var p = new Petal
            {
                t          = go.transform,
                sr         = sr,
                speed      = Random.Range(fallMin, fallMax),
                drift      = Random.Range(0.02f, windDrift),
                driftPhase = Random.Range(0f, Mathf.PI * 2f),
                rotSpeed   = Random.Range(-rotSpeedMax, rotSpeedMax),
            };
            pool[i] = p;

            // Position initiale échelonnée sur toute la hauteur de la zone
            ResetPetal(p, camX, camY, false);
            var pos = p.t.position;
            pos.y   = Random.Range(camY - despawnY, camY + spawnAbove);
            p.t.position = pos;
        }
    }

    // ── Réinitialisation d'un pétale ─────────────────────────────────────────

    private void ResetPetal(Petal p, float camX, float camY, bool atTop = true)
    {
        // Taille aléatoire
        float s = Random.Range(sizeMin, sizeMax);
        p.t.localScale = Vector3.one * s;

        // Couleur cerisier aléatoire dans la palette
        Color c   = PetalColors[Random.Range(0, PetalColors.Length)];
        p.sr.color = new Color(c.r, c.g, c.b, Random.Range(alphaMin, alphaMax));

        // Nouvelle vitesse (évite la synchronisation visuelle)
        p.speed    = Random.Range(fallMin, fallMax);
        p.rotSpeed = Random.Range(-rotSpeedMax, rotSpeedMax);

        // Position de spawn
        float spawnY = atTop
            ? camY + spawnAbove + Random.Range(0f, 2.5f)
            : camY + spawnAbove;

        p.t.position = new Vector3(
            camX + Random.Range(-spawnWidth * 0.5f, spawnWidth * 0.5f),
            spawnY,
            0f);

        // Rotation initiale aléatoire
        p.t.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
    }

    // ── Génération du sprite pétale (pixel art 16×16) ─────────────────────────

    /// <summary>
    /// Crée un sprite 16×16 en forme de pétale de cerisier pixel art.
    /// Forme ovale avec un léger cran au sommet (silhouette sakura stylisée).
    /// Blanc pur → SpriteRenderer.color applique la teinte cerisier.
    /// FilterMode.Point → pixels nets, pas de flou bilinéaire.
    /// </summary>
    private static Sprite CreatePetalSprite()
    {
        const int W = 16, H = 16;
        const int PPU = 16; // 1 sprite = 1 unité monde

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp,
        };

        // Pixel layout : pétale de cerisier — ovale avec un V au sommet
        // Coordonnées : y=0 = bas, y=15 = haut
        // 1 = blanc opaque, 0 = transparent
        byte[,] mask =
        {
            // x: 0  1  2  3  4  5  6  7  8  9 10 11 12 13 14 15   y
            {   0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, // 0
            {   0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0 }, // 1
            {   0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0 }, // 2
            {   0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0 }, // 3
            {   0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0 }, // 4
            {   0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0 }, // 5
            {   0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0 }, // 6
            {   0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0 }, // 7
            {   0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0 }, // 8
            {   1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, // 9
            {   1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, // 10
            {   0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0 }, // 11
            {   0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0 }, // 12
            {   0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0 }, // 13
            {   0, 0, 0, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 0, 0, 0 }, // 14 ← cran sakura
            {   0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, // 15
        };

        // Pixel de surbrillance (cœur du pétale légèrement plus clair)
        // Simplement un pixel blanc semi-transparent supplémentaire sur le centre
        Color white      = Color.white;
        Color highlight  = new Color(1f, 1f, 1f, 1.0f);
        Color transparent= Color.clear;

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                tex.SetPixel(x, y, mask[y, x] == 1 ? white : transparent);

        // Pixel central légèrement plus clair (surbrillance pixel art)
        tex.SetPixel(8, 10, highlight);
        tex.SetPixel(9, 10, highlight);
        tex.SetPixel(8,  9, highlight);

        tex.Apply();

        return Sprite.Create(tex,
            new Rect(0, 0, W, H),
            new Vector2(0.5f, 0.5f),
            PPU);
    }
}
