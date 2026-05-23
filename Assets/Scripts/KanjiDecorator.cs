using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Composition typographique japonaise en arrière-plan — palette Kage No Hana.
///
/// Crée une composition de kanji semi-transparents façon affiche (woodblock print) :
///   • Héros typographiques : 神 盾 影  — très grands, piliers visuels
///   • Composition secondaire : 間 道 闇 光 — équilibre asymétrique
///   • Texture fine : 魂 剣 風 炎 月  — petits détails de fond
///   • Colonnes verticales : 神の盾 / 影の曲者 — texte vertical style impression bois
///
/// La composition suit la caméra (toujours dans l'arrière-plan, quel que soit
/// le défilement). Chaque kanji respire légèrement (animation d'opacité).
///
/// POLICE REQUISE : NotoSerifJP-Regular.ttf → voir README_FONT.md dans Assets/
/// Sans police, les kanji s'afficheront comme □ (tofu) — fonctionnel mais pas beau.
/// </summary>
[DisallowMultipleComponent]
public class KanjiDecorator : MonoBehaviour
{
    [Header("Police japonaise — REQUISE pour afficher les kanji")]
    [Tooltip("Assigner un TMP Font Asset avec glyphes japonais (NotoSerifJP, YuGothic…)")]
    public TMP_FontAsset kanjiFont;

    [Header("Animation")]
    [SerializeField] private bool  breathe      = true;
    [SerializeField] private float breatheSpeed = 0.10f;
    [SerializeField] private float breatheRange = 0.028f;  // variation d'opacité ±

    // ─────────────────────────────────────────────────────────────────────────
    // Composition : x/y relatifs au centre caméra, size = TMP fontSize, a = opacité
    // ─────────────────────────────────────────────────────────────────────────

    private static readonly (string k, float x, float y, float size,
                              float r, float g, float b, float a)[] MainKanji =
    {
        //  kanji   X       Y     size    R     G     B     A       (blanc sur #8C0A14)
        // ── Piliers visuels (très grands) ──────────────────────────────────────
        ( "神",  -0.5f,  1.8f,  36f,  1f, 1f, 1f, 0.180f ),  // kami
        ( "盾",   7.2f, -1.8f,  22f,  1f, 1f, 1f, 0.145f ),  // tate
        ( "影",  -7.8f,  0.4f,  18f,  1f, 1f, 1f, 0.130f ),  // kage

        // ── Composition secondaire ──────────────────────────────────────────
        ( "間",   4.8f,  7.2f,  12f,  1f, 1f, 1f, 0.095f ),  // ma
        ( "道",  -5.2f, -5.2f,  10f,  1f, 1f, 1f, 0.085f ),  // michi
        ( "闇",  11.0f,  4.2f,   9f,  1f, 1f, 1f, 0.100f ),  // yami
        ( "光", -11.5f,  3.8f,   8f,  1f, 1f, 1f, 0.090f ),  // hikari

        // ── Texture fine (petits détails) ────────────────────────────────────
        ( "魂",   2.0f, -8.0f,   6f,  1f, 1f, 1f, 0.065f ),  // âme
        ( "剣",  -3.8f,  6.8f,   5f,  1f, 1f, 1f, 0.060f ),  // lame
        ( "風",   8.8f, -4.2f,   5f,  1f, 1f, 1f, 0.060f ),  // vent
        ( "炎", -10.2f, -3.8f,   5f,  1f, 1f, 1f, 0.060f ),  // flamme
        ( "月",   9.8f,  7.0f,   5f,  1f, 1f, 1f, 0.060f ),  // lune
        ( "星",  -1.5f,  9.5f,   4f,  1f, 1f, 1f, 0.050f ),  // étoile
        ( "水",   6.0f, -7.0f,   4f,  1f, 1f, 1f, 0.050f ),  // eau
        ( "霧",  -8.5f,  8.5f,   4f,  1f, 1f, 1f, 0.045f ),  // brume
    };

    // Colonnes verticales — style gravure sur bois — blanc sur cramoisie
    private static readonly (string text, float x, float y, float size,
                              float r, float g, float b, float a)[] Columns =
    {
        //  texte             X        Y    size  R   G   B     A
        ( "神\nの\n盾",  -14.0f,  6.0f,  4.2f, 1f, 1f, 1f, 0.380f ),  // Shield of God
        ( "影\nの\n曲\n者", 13.5f, 6.5f, 3.8f, 1f, 1f, 1f, 0.340f ),  // Shadow Hunter
    };

    // ─────────────────────────────────────────────────────────────────────────

    private class Entry { public TextMeshPro tmp; public Color baseColor; public float phase; }
    private readonly List<Entry> entries = new();
    private Transform camT;

    // Throttle breathing : rebuild TMP mesh seulement toutes les N frames
    // (chaque e.tmp.color = c force un rebuild mesh complet — coûteux × 17 entries)
    private const int BreatheInterval = 4;   // 1 rebuild/4 frames = 15Hz à 60fps
    private int breatheFrame;

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        if (Camera.main != null) camT = Camera.main.transform;
        BuildComposition();
    }

    private void LateUpdate()
    {
        // Suit la caméra — les kanji restent toujours dans l'arrière-plan visible
        if (camT != null)
            transform.position = new Vector3(camT.position.x, camT.position.y,
                                             transform.position.z);

        // Throttle : ne rebuild pas les meshes TMP à chaque frame (coûteux × 17)
        if (!breathe) return;
        breatheFrame = (breatheFrame + 1) % BreatheInterval;
        if (breatheFrame != 0) return;

        float t = Time.time * breatheSpeed;
        foreach (var e in entries)
        {
            if (e.tmp == null) continue;
            var c = e.baseColor;
            c.a = Mathf.Clamp01(e.baseColor.a * (1f + Mathf.Sin(t + e.phase) * breatheRange));
            e.tmp.color = c;
        }
    }

    // ── Construction de la composition ────────────────────────────────────────

    private void BuildComposition()
    {
        int sortBase = -20;

        // ── Kanji principaux ──────────────────────────────────────────────────
        for (int i = 0; i < MainKanji.Length; i++)
        {
            var e   = MainKanji[i];
            var col = new Color(e.r, e.g, e.b, e.a);
            var tmp = SpawnTMP($"K_{e.k}", new Vector3(e.x, e.y, 0f),
                               e.k, e.size, col, sortBase + (i % 6));
            if (tmp != null)
                entries.Add(new Entry { tmp = tmp, baseColor = col, phase = i * 1.3f });
        }

        // ── Colonnes verticales ───────────────────────────────────────────────
        for (int i = 0; i < Columns.Length; i++)
        {
            var c   = Columns[i];
            var col = new Color(c.r, c.g, c.b, c.a);
            var tmp = SpawnTMP($"Col_{i}", new Vector3(c.x, c.y, 0f),
                               c.text, c.size, col, sortBase + 7 + i);
            if (tmp != null)
            {
                tmp.lineSpacing   = -22f;   // serrage typographique vertical
                tmp.characterSpacing = 2f;
                entries.Add(new Entry { tmp = tmp, baseColor = col, phase = (MainKanji.Length + i) * 1.3f });
            }
        }
    }

    private TextMeshPro SpawnTMP(string goName, Vector3 localPos, string text,
                                  float size, Color color, int sortOrder)
    {
        var go = new GameObject(goName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;

        var tmp       = go.AddComponent<TextMeshPro>();
        tmp.text      = text;
        tmp.fontSize  = size;
        tmp.color     = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;

        if (kanjiFont != null)
        {
            try { tmp.font = kanjiFont; }
            catch (System.Exception e)
            {
                // Font asset corrompu (texture atlas manquante) — utiliser la police TMP par défaut
                Debug.LogWarning($"[KanjiDecorator] Font asset invalide : {e.Message}\n" +
                                 "Relance Tools > Aegis — ★ Auto-Install Japanese Font pour le corriger.");
                kanjiFont = null;
            }
        }

        var rend = go.GetComponent<MeshRenderer>();
        if (rend != null)
        {
            rend.sortingLayerName = "front";
            rend.sortingOrder     = sortOrder;
        }
        return tmp;
    }
}
