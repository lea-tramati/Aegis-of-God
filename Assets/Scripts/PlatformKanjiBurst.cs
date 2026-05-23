using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Kanji fugaces à l'atterrissage sur une plateforme — Kage No Hana.
///
/// Ce composant vit sur le Player. Chaque fois que le personnage atterrit
/// (contact par le bas avec une surface solide + vitesse descendante suffisante),
/// 3-5 kanji apparaissent à ses pieds, s'élèvent doucement et disparaissent
/// en 0.75 s. Aucun kanji n'est affiché en dehors d'un atterrissage.
///
/// POLICE : assigne le même TMP Font Asset japonais que l'ancien KanjiDecorator.
/// Sans police, les kanji s'affichent en "tofu" □ — fonctionnel mais moins beau.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlatformKanjiBurst : MonoBehaviour
{
    [Header("Police japonaise")]
    [Tooltip("Même TMP Font Asset que les anciens KanjiDecorator (NotoSerifJP…)")]
    public TMP_FontAsset kanjiFont;

    [Header("Éclat")]
    [SerializeField] private int   kanjiCount         = 4;     // kanji par atterrissage
    [SerializeField] private float spreadX            = 1.4f;  // dispersion horizontale (u)
    [SerializeField] private float riseHeight         = 1.6f;  // montée verticale (u)
    [SerializeField] private float fadeDuration       = 0.75f; // durée de vie (s)
    [SerializeField] private float fontSizeBase       = 6f;    // taille de base (unités TMP)
    [SerializeField] private float minImpactVelocity  = 1.2f;  // seuil pour déclencher

    // Kanji liés à l'impact / la force / le sol
    private static readonly string[] BurstPool =
    {
        "着", "地", "力", "響", "振", "震",
        "足", "衝", "撃", "嵐", "烈", "大"
    };

    private Rigidbody2D rb;

    private void Awake() => rb = GetComponent<Rigidbody2D>();

    // ─────────────────────────────────────────────────────────────────────────

    private void OnCollisionEnter2D(Collision2D col)
    {
        // Vérifier vitesse descendante suffisante
        if (rb == null) return;
        if (Mathf.Abs(rb.linearVelocity.y) < minImpactVelocity) return;

        // Contact par le bas du personnage (normal du sol pointe vers le haut)
        bool isLanding = false;
        for (int i = 0; i < col.contactCount; i++)
        {
            if (col.GetContact(i).normal.y > 0.5f) { isLanding = true; break; }
        }
        if (!isLanding) return;

        // Sans police, l'effet est désactivé pour éviter les carrés blancs TMP
        if (kanjiFont == null) return;

        // Lancer l'éclat
        for (int i = 0; i < kanjiCount; i++)
            StartCoroutine(AnimateOne());
    }

    // ─────────────────────────────────────────────────────────────────────────

    private IEnumerator AnimateOne()
    {
        string k     = BurstPool[Random.Range(0, BurstPool.Length)];
        float  xOff  = Random.Range(-spreadX * 0.5f, spreadX * 0.5f);
        float  yOff  = Random.Range(0f, 0.25f);
        float  size  = fontSizeBase * Random.Range(0.65f, 1.40f);
        float  alpha = Random.Range(0.55f, 0.92f);

        Vector3 startPos  = transform.position + new Vector3(xOff, yOff, 0f);
        Vector3 targetPos = startPos + Vector3.up * riseHeight;
        var     col0      = new Color(1f, 1f, 1f, alpha);

        // Créer le TextMeshPro world-space
        var go  = new GameObject("KanjiBurst");
        go.transform.position = startPos;

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text      = k;
        tmp.fontSize  = size;
        tmp.color     = col0;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;

        if (kanjiFont != null)
        {
            try { tmp.font = kanjiFont; }
            catch { /* police absente — tofu acceptable */ }
        }

        // Sorting pour s'afficher devant les backgrounds, derrière le HUD
        var rend = go.GetComponent<MeshRenderer>();
        if (rend != null)
        {
            rend.sortingLayerName = "front";
            rend.sortingOrder     = 30;
        }

        // Monter + fondre
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            if (go == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / fadeDuration;

            go.transform.position = Vector3.Lerp(startPos, targetPos, t);
            var c = col0;
            c.a      = Mathf.Lerp(alpha, 0f, Mathf.Pow(t, 0.45f));
            tmp.color = c;
            yield return null;
        }

        Destroy(go);
    }
}
