using TMPro;
using UnityEngine;

/// <summary>
/// Pluie de kanji tombant lentement en arrière-plan — palette Aegis of God.
///
/// Pool de N TextMeshPro world-space qui chutent et se réinitialisent en haut
/// lorsqu'ils sortent de l'écran. Vitesses, tailles et opacités aléatoires
/// pour un rendu organique (pas la "matrix" digitale — plutôt l'encre qui coule
/// sur du papier wasabi).
///
/// Kanji utilisés : 神盾影道光闇魂剣風炎月星水天地武力霧間美
/// (choix lié au thème : divinité, ombre, force, nature, cycle)
///
/// POLICE : même TMP Font Asset japonais que KanjiDecorator.
/// </summary>
[DisallowMultipleComponent]
public class KanjiRain : MonoBehaviour
{
    [Header("Police")]
    [Tooltip("Même TMP Font Asset que KanjiDecorator")]
    public TMP_FontAsset kanjiFont;

    [Header("Pool")]
    [SerializeField] private int   poolSize    = 18;

    [Header("Vitesse de chute")]
    [SerializeField] private float fallMin     = 0.35f;
    [SerializeField] private float fallMax     = 0.85f;

    [Header("Zone de spawn")]
    [SerializeField] private float spawnWidth  = 22f;   // largeur au-dessus de la caméra
    [SerializeField] private float spawnAbove  = 10f;   // unités au-dessus du centre caméra
    [SerializeField] private float despawnBelow= 10f;   // unités sous le centre caméra

    [Header("Taille des kanji")]
    [SerializeField] private float sizeMin     = 2.8f;
    [SerializeField] private float sizeMax     = 7.5f;

    [Header("Opacité")]
    [SerializeField] private float alphaMin    = 0.06f;
    [SerializeField] private float alphaMax    = 0.20f;

    // ─────────────────────────────────────────────────────────────────────────

    private static readonly string[] KanjiPool =
    {
        "神","盾","影","道","光","闇","魂","剣","風",
        "炎","月","星","水","天","地","武","力","霧","間","美"
    };

    // Blanc sur fond cramoisie #8C0A14 — variations légèrement chaudes/froides
    private static readonly Color32[] Palette =
    {
        new Color32(255, 255, 255, 255),  // blanc pur
        new Color32(255, 248, 240, 255),  // blanc chaud (légère teinte crème)
        new Color32(240, 245, 255, 255),  // blanc froid (légère teinte lunaire)
        new Color32(255, 255, 255, 255),  // blanc pur
        new Color32(230, 230, 235, 255),  // blanc grisé subtil
    };

    // ─────────────────────────────────────────────────────────────────────────

    private class Drop
    {
        public TextMeshPro tmp;
        public float       speed;
        public float       drift;   // léger mouvement horizontal (vent)
        public float       driftPhase;
    }

    private Drop[]    pool;
    private Transform camT;

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        if (Camera.main != null) camT = Camera.main.transform;
        BuildPool();
    }

    private void Update()
    {
        if (pool == null) return;

        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;
        float t    = Time.time;

        foreach (var drop in pool)
        {
            if (drop == null || drop.tmp == null) continue;   // guard: pool partiellement initialisé

            // Chute
            var pos = drop.tmp.transform.position;
            pos.y -= drop.speed * Time.deltaTime;

            // Légère dérive horizontale sinusoïdale (impression d'air / vent d'encre)
            pos.x += Mathf.Sin(t * 0.4f + drop.driftPhase) * drop.drift * Time.deltaTime;

            drop.tmp.transform.position = pos;

            // Réinitialise quand le kanji sort en bas de l'écran
            if (pos.y < camY - despawnBelow)
                ResetDrop(drop, camX, camY);
        }
    }

    // ── Construction du pool ──────────────────────────────────────────────────

    private void BuildPool()
    {
        float camY = camT != null ? camT.position.y : 0f;
        float camX = camT != null ? camT.position.x : 0f;

        pool = new Drop[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject($"KDrop_{i:00}");
            go.transform.SetParent(transform, false);

            var tmp       = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            if (kanjiFont != null)
            {
                try { tmp.font = kanjiFont; }
                catch (System.Exception e)
                {
                    // Font asset corrompu (texture atlas manquante) — utiliser la police TMP par défaut
                    Debug.LogWarning($"[KanjiRain] Font asset invalide : {e.Message}\n" +
                                     "Relance Tools > Aegis — ★ Auto-Install Japanese Font pour le corriger.");
                    kanjiFont = null;   // évite de réessayer sur les prochains drops
                }
            }

            var rend              = go.GetComponent<MeshRenderer>();
            rend.sortingLayerName = "front";
            rend.sortingOrder     = -18;  // derrière tout le gameplay

            var drop = new Drop
            {
                tmp        = tmp,
                speed      = Random.Range(fallMin, fallMax),
                drift      = Random.Range(0.02f, 0.06f),
                driftPhase = Random.Range(0f, Mathf.PI * 2f),
            };
            pool[i] = drop;

            // Position de départ échelonnée pour éviter un rideau d'apparition
            ResetDrop(drop, camX, camY);
            drop.tmp.transform.position = new Vector3(
                drop.tmp.transform.position.x,
                Random.Range(camY - despawnBelow, camY + spawnAbove),
                0f);
        }
    }

    // ── Réinitialisation d'un kanji ───────────────────────────────────────────

    private void ResetDrop(Drop drop, float camX, float camY)
    {
        // Nouveau kanji
        drop.tmp.text     = KanjiPool[Random.Range(0, KanjiPool.Length)];
        drop.tmp.fontSize = Random.Range(sizeMin, sizeMax);

        // Couleur depuis la palette Aegis
        Color32 pal  = Palette[Random.Range(0, Palette.Length)];
        float   a    = Random.Range(alphaMin, alphaMax);
        drop.tmp.color = new Color(pal.r / 255f, pal.g / 255f, pal.b / 255f, a);

        // Nouvelle vitesse (variation par reset)
        drop.speed = Random.Range(fallMin, fallMax);

        // Position en haut, largeur aléatoire
        drop.tmp.transform.position = new Vector3(
            camX + Random.Range(-spawnWidth * 0.5f, spawnWidth * 0.5f),
            camY + spawnAbove + Random.Range(0f, 2f),
            0f);
    }
}
