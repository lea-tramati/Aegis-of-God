using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// CoinBuilder — Tools > Coins > …
///
/// ① Import sprites   — configure le spritesheet CoinsV2 (PPU=64, Point, slice 18×18)
/// ② Create prefabs   — CoinBronze/Silver/Gold.prefab dans Assets/Prefabs/Coins/
/// ③ Place in scene   — place des pièces (via prefabs) dans la scène active
/// ④ Fix Coins in Active Scene — câble les sprites B/S/G aux Coin déjà dans la scène
/// </summary>
public static class CoinBuilder
{
    private const string SheetPath  = "Assets/Coins/CoinsV2_outline_18x18res.png";
    private const string PrefabsDir = "Assets/Prefabs/Coins";
    private const int    FrameSize  = 18;   // px par frame

    // Teintes par type (blanc = couleur native du sprite)
    private static readonly Color ColorBronze = new Color(1.00f, 0.75f, 0.35f);
    private static readonly Color ColorSilver = new Color(0.85f, 0.90f, 0.95f);
    private static readonly Color ColorGold   = new Color(1.00f, 0.95f, 0.30f);

    // Sprites individuels B/S/G (dans Assets/Coins/coins/)
    private static readonly string[] BronzePaths = { "Assets/Coins/coins/B1.png", "Assets/Coins/coins/B2.png", "Assets/Coins/coins/B3.png" };
    private static readonly string[] SilverPaths = { "Assets/Coins/coins/S1.png", "Assets/Coins/coins/S2.png", "Assets/Coins/coins/S3.png" };
    private static readonly string[] GoldPaths   = { "Assets/Coins/coins/G1.png", "Assets/Coins/coins/G2.png", "Assets/Coins/coins/G3.png" };

    // ─────────────────────────────────────────────────────────────────────────
    // Menus
    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Coins/① Import Coin Sprites (CoinsV2)")]
    public static void ImportSprites()
    {
        if (!EnsureSheetExists()) return;
        ConfigureSheet();
        AssetDatabase.SaveAssets();
        Debug.Log("[CoinBuilder] ✓ CoinsV2_outline_18x18res.png importé et découpé (18×18 px, PPU=64).");
    }

    [MenuItem("Tools/Coins/② Create Coin Prefabs")]
    public static void CreatePrefabs()
    {
        if (!EnsureSheetExists()) return;
        ConfigureSheet();
        var sprites = LoadSlicedSprites();
        if (sprites.Count == 0) { Debug.LogError("[CoinBuilder] Aucun sprite trouvé après slice. Relance ①."); return; }
        EnsurePrefabs(sprites);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CoinBuilder] ✓ Prefabs créés dans {PrefabsDir} ({sprites.Count} sprites au total).");
    }

    [MenuItem("Tools/Coins/③ Place Coins in Active Scene (demo)")]
    public static void PlaceCoinsInScene()
    {
        if (!EnsureSheetExists()) return;
        ConfigureSheet();
        var sprites = LoadSlicedSprites();
        if (sprites.Count == 0) { Debug.LogError("[CoinBuilder] Aucun sprite trouvé après slice. Relance ①."); return; }
        EnsurePrefabs(sprites);
        PlaceCoins();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CoinBuilder] ✓ Pièces placées dans la scène. Ctrl+S pour sauvegarder.");
    }

    /// <summary>
    /// Trouve tous les Coin dans la scène ouverte et assigne automatiquement
    /// les sprites individuels B1-B3 / S1-S3 / G1-G3 selon le type.
    /// Idéal pour câbler des pièces placées manuellement dans l'Inspecteur.
    /// </summary>
    [MenuItem("Tools/Coins/④ Fix Coins in Active Scene (assign B/S/G sprites)")]
    public static void FixCoinsInActiveScene()
    {
        EnsureIndividualCoinSprites();

        int fixed2 = 0;
#if UNITY_6000_0_OR_NEWER
        var coins = Object.FindObjectsByType<Coin>(FindObjectsInactive.Include);
#else
        var coins = Object.FindObjectsOfType<Coin>(true);
#endif
        foreach (var coin in coins)
            if (AssignCoinFrames(coin)) fixed2++;

        if (fixed2 > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[CoinBuilder] ✓ {fixed2} pièce(s) câblée(s) (B/S/G). Ctrl+S pour sauvegarder.");
        }
        else
        {
            Debug.Log("[CoinBuilder] Aucune pièce à corriger (toutes déjà câblées ou aucune dans la scène).");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ① Import spritesheet
    // ─────────────────────────────────────────────────────────────────────────

    private static bool EnsureSheetExists()
    {
        if (File.Exists(SheetPath)) return true;
        Debug.LogError($"[CoinBuilder] Spritesheet introuvable : {SheetPath}\n" +
                       "Place CoinsV2_outline_18x18res.png dans Assets/Coins/ et relance.");
        return false;
    }

    private static void ConfigureSheet()
    {
        var importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (importer == null) { Debug.LogError("[CoinBuilder] TextureImporter null pour " + SheetPath); return; }

        bool dirty = false;
        if (importer.textureType         != TextureImporterType.Sprite)            { importer.textureType         = TextureImporterType.Sprite;        dirty = true; }
        if (importer.spriteImportMode    != SpriteImportMode.Multiple)             { importer.spriteImportMode    = SpriteImportMode.Multiple;          dirty = true; }
        if (importer.spritePixelsPerUnit != 64f)                                    { importer.spritePixelsPerUnit = 64f;                                dirty = true; }
        if (importer.filterMode          != FilterMode.Point)                      { importer.filterMode          = FilterMode.Point;                   dirty = true; }
        if (importer.textureCompression  != TextureImporterCompression.Uncompressed){ importer.textureCompression  = TextureImporterCompression.Uncompressed; dirty = true; }

        var ps = importer.GetDefaultPlatformTextureSettings();
        if (ps.format != TextureImporterFormat.RGBA32) { ps.format = TextureImporterFormat.RGBA32; importer.SetPlatformTextureSettings(ps); dirty = true; }

        if (dirty) { EditorUtility.SetDirty(importer); importer.SaveAndReimport(); }
        SliceByGrid(importer);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }

    private static void SliceByGrid(TextureImporter importer)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
        if (tex == null) { Debug.LogWarning("[CoinBuilder] Texture2D non trouvée pour slice."); return; }

        int cols  = Mathf.Max(1, tex.width  / FrameSize);
        int rows  = Mathf.Max(1, tex.height / FrameSize);
        int total = cols * rows;

#pragma warning disable CS0618
        var metas = new SpriteMetaData[total];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            int i = r * cols + c;
            metas[i] = new SpriteMetaData
            {
                name      = $"coin_{i:00}",
                rect      = new Rect(c * FrameSize, (rows - 1 - r) * FrameSize, FrameSize, FrameSize),
                pivot     = new Vector2(0.5f, 0.5f),
                alignment = (int)SpriteAlignment.Center,
            };
        }
        importer.spritesheet = metas;
#pragma warning restore CS0618

        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"[CoinBuilder] Slice : {cols}×{rows} = {total} sprites (image {tex.width}×{tex.height}px).");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ② Prefabs
    // ─────────────────────────────────────────────────────────────────────────

    private static List<Sprite> LoadSlicedSprites()
    {
        var list = new List<Sprite>();
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(SheetPath))
            if (a is Sprite s) list.Add(s);
        list.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        return list;
    }

    private static void EnsurePrefabs(List<Sprite> sprites)
    {
        if (!Directory.Exists(PrefabsDir)) Directory.CreateDirectory(PrefabsDir);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        int total         = sprites.Count;
        int framesPerType = Mathf.Max(1, total / 3);
        int available     = Mathf.Min(total, framesPerType);

        var data = new (string name, CoinType type, int start, int count, Color tint)[]
        {
            ("CoinBronze", CoinType.Bronze, 0,              available, ColorBronze),
            ("CoinSilver", CoinType.Silver, available,      available, ColorSilver),
            ("CoinGold",   CoinType.Gold,   available * 2,  available, ColorGold),
        };

        foreach (var (prefabName, coinType, start, count, tint) in data)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = sprites[(start + i) % total];

            var go              = new GameObject(prefabName);
            var sr              = go.AddComponent<SpriteRenderer>();
            sr.sprite           = frames[0];
            sr.color            = tint;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 5 + (int)coinType / 5;

            var coin        = go.AddComponent<Coin>();
            var so          = new SerializedObject(coin);
            var typeProp    = so.FindProperty("type");
            if (typeProp != null) typeProp.intValue = (int)coinType;
            var framesProp  = so.FindProperty("frames");
            if (framesProp != null)
            {
                framesProp.ClearArray();
                framesProp.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
            so.ApplyModifiedProperties();

            var col       = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius    = 0.18f;

            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabsDir}/{prefabName}.prefab");
            Object.DestroyImmediate(go);
            Debug.Log($"[CoinBuilder] {prefabName} : {frames.Length} frame(s)");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ③ Placement dans la scène via prefabs
    // ─────────────────────────────────────────────────────────────────────────

    private static void PlaceCoins()
    {
        var layout = new (string prefab, Vector2[] positions)[]
        {
            ("CoinBronze", new Vector2[] {
                new(  4f, -0.3f), new(  5f, -0.3f), new(  6f, -0.3f),
                new( 12f,  2.2f), new( 13f,  2.2f),
                new( 22f, -0.3f), new( 23f, -0.3f), new( 24f, -0.3f),
            }),
            ("CoinSilver", new Vector2[] {
                new( 15f,  4.5f), new( 30f, -0.3f), new( 40f,  2.2f),
            }),
            ("CoinGold", new Vector2[] {
                new( 20f,  6.5f), new( 50f,  2.2f),
            }),
        };

        var root = GameObject.Find("Coins") ?? new GameObject("Coins");
        int total = 0;
        foreach (var (prefabName, positions) in layout)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{prefabName}.prefab");
            if (prefab == null) { Debug.LogWarning($"[CoinBuilder] Prefab manquant : {prefabName}."); continue; }
            foreach (var pos in positions)
            {
                var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (inst == null) continue;
                inst.transform.SetParent(root.transform);
                inst.transform.position = new Vector3(pos.x, pos.y, 0f);
                EditorUtility.SetDirty(inst);
                total++;
            }
        }
        Debug.Log($"[CoinBuilder] {total} pièce(s) placée(s) (parent : Coins).");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ④ Fix sprites individuels B/S/G sur les Coin déjà dans la scène
    // ─────────────────────────────────────────────────────────────────────────

    private static void EnsureIndividualCoinSprites()
    {
        var allPaths = BronzePaths.Concat(SilverPaths).Concat(GoldPaths).ToArray();
        int reimported = 0;
        foreach (var path in allPaths)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (imp.textureType         != TextureImporterType.Sprite)             { imp.textureType         = TextureImporterType.Sprite;        dirty = true; }
            if (imp.spriteImportMode    != SpriteImportMode.Single)                { imp.spriteImportMode    = SpriteImportMode.Single;            dirty = true; }
            if (imp.filterMode          != FilterMode.Point)                       { imp.filterMode          = FilterMode.Point;                   dirty = true; }
            if (imp.spritePixelsPerUnit != 64)                                      { imp.spritePixelsPerUnit = 64;                                 dirty = true; }
            if (imp.textureCompression  != TextureImporterCompression.Uncompressed) { imp.textureCompression  = TextureImporterCompression.Uncompressed; dirty = true; }
            if (dirty) { imp.SaveAndReimport(); reimported++; }
        }
        if (reimported > 0) AssetDatabase.Refresh();
    }

    private static bool AssignCoinFrames(Coin coin)
    {
        string[] paths = coin.type == CoinType.Gold   ? GoldPaths   :
                         coin.type == CoinType.Silver  ? SilverPaths :
                                                         BronzePaths;

        var sprites = paths.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
        if (sprites.Any(s => s == null)) return false;

        var so         = new SerializedObject(coin);
        var framesProp = so.FindProperty("frames");
        if (framesProp == null) return false;

        // Déjà câblé correctement ?
        if (framesProp.arraySize == sprites.Length)
        {
            bool ok = true;
            for (int i = 0; i < sprites.Length; i++)
                if (framesProp.GetArrayElementAtIndex(i).objectReferenceValue == null) { ok = false; break; }
            if (ok) return false;
        }

        framesProp.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++)
            framesProp.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        so.ApplyModifiedProperties();

        // Sprite initial sur le SpriteRenderer si absent
        var sr = coin.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite == null)
        {
            var srSO = new SerializedObject(sr);
            var sp   = srSO.FindProperty("m_Sprite");
            if (sp != null) { sp.objectReferenceValue = sprites[0]; srSO.ApplyModifiedProperties(); }
        }

        // S'assurer que le Collider est un trigger
        var col = coin.GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
        {
            var cSO = new SerializedObject(col);
            var tp  = cSO.FindProperty("m_IsTrigger");
            if (tp != null) { tp.boolValue = true; cSO.ApplyModifiedProperties(); }
        }

        EditorUtility.SetDirty(coin.gameObject);
        return true;
    }
}

// ── Extension helper ──────────────────────────────────────────────────────────

internal static class SerializedPropertyExt
{
    /// <summary>Execute an action on a property only if non-null.</summary>
    public static void Let(this SerializedProperty prop,
                           System.Action<SerializedProperty> action)
    {
        if (prop != null) action(prop);
    }
}
