using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// CoinBuilder — Tools > Coins > …
///
/// Source : Assets/Coins/coins/CoinsV2_outline_18x18res.png
///   — Spritesheet tuilé 18×18 px par frame.
///   — Slicé automatiquement selon les dimensions de l'image.
///   — Les frames sont distribuées par type :
///       Bronze → frames [0 .. framesPerType-1]
///       Silver → frames [framesPerType .. 2*framesPerType-1]
///       Gold   → frames [2*framesPerType .. 3*framesPerType-1]
///     Si l'image n'a pas assez de frames pour 3 types, Silver et Gold
///     réutilisent les frames de Bronze (teintées par SpriteRenderer.color).
///
/// ① Import sprites   — configure le spritesheet (PPU=32, Point, slice 18×18)
/// ② Create prefabs   — CoinBronze/Silver/Gold.prefab dans Assets/Prefabs/Coins/
/// ③ Place in scene   — place des pièces dans la scène active
/// </summary>
public static class CoinBuilder
{
    private const string SheetPath  = "Assets/Coins/CoinsV2_outline_18x18res.png";
    private const string PrefabsDir = "Assets/Prefabs/Coins";
    private const int    FrameSize  = 18;   // px par frame

    // Teintes par type (blanc = couleur native du sprite)
    private static readonly Color ColorBronze = new Color(1.00f, 0.75f, 0.35f);  // or-bronze chaud
    private static readonly Color ColorSilver = new Color(0.85f, 0.90f, 0.95f);  // argent froid
    private static readonly Color ColorGold   = new Color(1.00f, 0.95f, 0.30f);  // or lumineux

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

    // ─────────────────────────────────────────────────────────────────────────
    // ① Import
    // ─────────────────────────────────────────────────────────────────────────

    private static bool EnsureSheetExists()
    {
        if (File.Exists(SheetPath)) return true;
        Debug.LogError($"[CoinBuilder] Spritesheet introuvable : {SheetPath}\n" +
                       "Place CoinsV2_outline_18x18res.png dans Assets/Coins/ et relance.");
        return false;
    }

    /// <summary>
    /// Configure le TextureImporter du spritesheet :
    ///   — Type = Sprite, PPU = 32, FilterMode = Point, RGBA32
    ///   — SpriteImportMode = Multiple
    ///   — Slice automatique par cellule 18×18
    /// </summary>
    private static void ConfigureSheet()
    {
        var importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (importer == null) { Debug.LogError("[CoinBuilder] TextureImporter null pour " + SheetPath); return; }

        bool dirty = false;

        if (importer.textureType    != TextureImporterType.Sprite)      { importer.textureType    = TextureImporterType.Sprite; dirty = true; }
        if (importer.spriteImportMode != SpriteImportMode.Multiple)      { importer.spriteImportMode = SpriteImportMode.Multiple; dirty = true; }
        if (importer.spritePixelsPerUnit != 64f)                          { importer.spritePixelsPerUnit = 64f; dirty = true; }
        if (importer.filterMode     != FilterMode.Point)                 { importer.filterMode     = FilterMode.Point; dirty = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

        var ps = importer.GetDefaultPlatformTextureSettings();
        if (ps.format != TextureImporterFormat.RGBA32) { ps.format = TextureImporterFormat.RGBA32; importer.SetPlatformTextureSettings(ps); dirty = true; }

        // Slice par grille 18×18
        if (dirty) { EditorUtility.SetDirty(importer); importer.SaveAndReimport(); }

        // Recalculer les SpriteMetaData (slice grille)
        SliceByGrid(importer);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
    }

    /// <summary>Découpe l'image en cellules 18×18, en remplissant importer.spritesheet.</summary>
    private static void SliceByGrid(TextureImporter importer)
    {
        // Charger la texture raw pour connaître ses dimensions
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
        if (tex == null) { Debug.LogWarning("[CoinBuilder] Texture2D non trouvée pour slice."); return; }

        int cols = Mathf.Max(1, tex.width  / FrameSize);
        int rows = Mathf.Max(1, tex.height / FrameSize);
        int total = cols * rows;

        var metas = new SpriteMetaData[total];
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            int i = r * cols + c;
            metas[i] = new SpriteMetaData
            {
                name   = $"coin_{i:00}",
                rect   = new Rect(c * FrameSize, (rows - 1 - r) * FrameSize, FrameSize, FrameSize),
                pivot  = new Vector2(0.5f, 0.5f),
                alignment = (int)SpriteAlignment.Center,
            };
        }

        importer.spritesheet = metas;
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
        var assets = AssetDatabase.LoadAllAssetsAtPath(SheetPath);
        foreach (var a in assets)
            if (a is Sprite s) list.Add(s);
        list.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        return list;
    }

    private static void EnsurePrefabs(List<Sprite> sprites)
    {
        if (!Directory.Exists(PrefabsDir)) Directory.CreateDirectory(PrefabsDir);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        int total = sprites.Count;
        // Distribuer les frames parmi 3 types
        int framesPerType = Mathf.Max(1, total / 3);
        // Si moins de 3 types disponibles, tous utilisent les frames existantes
        int available = Mathf.Min(total, framesPerType);

        var data = new (string name, CoinType type, int start, int count, Color tint)[]
        {
            ("CoinBronze", CoinType.Bronze, 0,              available, ColorBronze),
            ("CoinSilver", CoinType.Silver, available,      available, ColorSilver),
            ("CoinGold",   CoinType.Gold,   available * 2,  available, ColorGold),
        };

        foreach (var (prefabName, coinType, start, count, tint) in data)
        {
            // Si pas assez de sprites, les types supérieurs réutilisent les premiers
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                int idx = (start + i) % total;  // modulo → réutilise si pas assez
                frames[i] = sprites[idx];
            }

            string prefabPath = $"{PrefabsDir}/{prefabName}.prefab";

            var go = new GameObject(prefabName);

            var sr              = go.AddComponent<SpriteRenderer>();
            sr.sprite           = frames[0];
            sr.color            = tint;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 5 + (int)coinType / 5;   // Bronze=5, Silver=6, Gold=7

            var coin = go.AddComponent<Coin>();
            var so   = new SerializedObject(coin);
            so.FindProperty("type")?.Let(p => p.intValue = (int)coinType);
            var framesProp = so.FindProperty("frames");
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

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            Debug.Log($"[CoinBuilder] {prefabName} : {frames.Length} frame(s) — {prefabPath}");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ③ Placement dans la scène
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
                new( 15f,  4.5f),
                new( 30f, -0.3f),
                new( 40f,  2.2f),
            }),
            ("CoinGold", new Vector2[] {
                new( 20f,  6.5f),
                new( 50f,  2.2f),
            }),
        };

        var root = GameObject.Find("Coins");
        if (root == null) root = new GameObject("Coins");

        int total = 0;
        foreach (var (prefabName, positions) in layout)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{prefabName}.prefab");
            if (prefab == null) { Debug.LogWarning($"[CoinBuilder] Prefab manquant : {prefabName}. Lance d'abord ②."); continue; }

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
}

// ── Extension helper ──────────────────────────────────────────────────────────

internal static class SerializedPropertyExt
{
    /// <summary>Execute an action on a property only if it's non-null (null-safe let).</summary>
    public static void Let(this UnityEditor.SerializedProperty prop,
                           System.Action<UnityEditor.SerializedProperty> action)
    {
        if (prop != null) action(prop);
    }
}
