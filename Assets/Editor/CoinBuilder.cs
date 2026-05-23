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
    /// Place des pièces aux bons endroits du GameScene (plateformes à y=-1/0.5/1.5/2/0.5).
    /// Supprime d'abord l'ancien parent "Coins" s'il existe pour éviter les doublons.
    /// Utilise les sprites de la feuille CoinsV2 (coin_00, coin_01, …).
    /// </summary>
    [MenuItem("Tools/Coins/⑥ Place Coins in GameScene")]
    public static void PlaceCoinsInGameScene()
    {
        // S'assurer que la feuille est importée + découpée
        if (!EnsureSheetExists()) return;
        ConfigureSheet();

        // Supprimer l'ancien groupe si présent
        var old = GameObject.Find("Coins");
        if (old != null) Object.DestroyImmediate(old);

        var sprites = LoadSlicedSprites();
        var root    = new GameObject("Coins").transform;
        PlaceCoinsGameScene(root, sprites);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CoinBuilder] ✓ Pièces placées dans le GameScene (sprites coin_00…). Ctrl+S pour sauvegarder.");
    }

    /// <summary>
    /// Trouve tous les Coin dans la scène ouverte et assigne automatiquement
    /// les sprites individuels B1-B3 / S1-S3 / G1-G3 selon le type.
    /// Idéal pour câbler des pièces placées manuellement dans l'Inspecteur.
    /// </summary>
    /// <summary>
    /// Trouve tous les GameObjects nommés CoinBronze / CoinSilver / CoinGold
    /// dans la scène active et ajoute le composant Coin + un CircleCollider2D
    /// trigger s'ils sont manquants. Corrige les pièces "inertes" (SpriteRenderer seul).
    /// </summary>
    [MenuItem("Tools/Coins/⑤ Repair CoinBronze/Silver/Gold (add Coin + trigger)")]
    public static void RepairLegacyCoins()
    {
        EnsureIndividualCoinSprites();
        int repaired = 0;

        // Chercher tous les GameObjects de la scène dont le nom contient "Coin"
        var allGOs = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (var t in allGOs)
        {
            string n = t.gameObject.name;
            if (!n.StartsWith("CoinBronze") &&
                !n.StartsWith("CoinSilver")  &&
                !n.StartsWith("CoinGold"))     continue;

            var go = t.gameObject;

            // ── 1. Ajouter le script Coin si absent ──────────────────────────
            if (go.GetComponent<Coin>() == null)
            {
                var coin = go.AddComponent<Coin>();

                // Déterminer le type selon le nom
                var coinSO   = new SerializedObject(coin);
                var typeProp = coinSO.FindProperty("type");
                if (typeProp != null)
                {
                    typeProp.enumValueIndex =
                        n.StartsWith("CoinGold")   ? 2 :   // Gold = 10
                        n.StartsWith("CoinSilver")  ? 1 :   // Silver = 5
                                                     0;     // Bronze = 1
                }
                coinSO.ApplyModifiedProperties();

                // Assigner les sprites B/S/G
                AssignCoinFrames(coin);
            }

            // ── 2. Ajouter un CircleCollider2D trigger si absent ─────────────
            if (go.GetComponent<Collider2D>() == null)
            {
                var col = go.AddComponent<CircleCollider2D>();
                col.radius    = 0.18f;
                col.isTrigger = true;
            }
            else
            {
                // Collider existant → s'assurer qu'il est trigger
                var col = go.GetComponent<Collider2D>();
                if (!col.isTrigger)
                {
                    var cSO = new SerializedObject(col);
                    var tp  = cSO.FindProperty("m_IsTrigger");
                    if (tp != null) { tp.boolValue = true; cSO.ApplyModifiedProperties(); }
                }
            }

            EditorUtility.SetDirty(go);
            repaired++;
        }

        if (repaired > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[CoinBuilder] ✓ {repaired} CoinBronze/Silver/Gold réparés (Coin + trigger). Ctrl+S pour sauvegarder.");
        }
        else
        {
            Debug.Log("[CoinBuilder] Aucune pièce legacy à réparer.");
        }
    }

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

    /// <summary>
    /// Version publique de LoadSlicedSprites — utilisée par GameSceneBuilder.BuildScene().
    /// S'assure que la feuille est importée avant de charger les sprites.
    /// </summary>
    public static List<Sprite> LoadSheetSprites()
    {
        if (EnsureSheetExists()) ConfigureSheet();
        return LoadSlicedSprites();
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
    // Placement GameScene — positions calées sur les plateformes du niveau 1
    //   Sol principal  : y = -3  (x de -25 à +35)
    //   Plateforme 1   : x = -3,  y = -1,   largeur 6
    //   Plateforme 2   : x =  6,  y =  0.5, largeur 5
    //   Plateforme 3   : x = 14,  y =  1.5, largeur 5
    //   Plateforme 4   : x = 22,  y =  2,   largeur 5
    //   Plateforme 5   : x = 30,  y =  0.5, largeur 6
    //   Sol final      : x = 40,  y = -3,   largeur 12
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Place les pièces pour le GameScene.
    /// <paramref name="sheetSprites"/> = sprites slicés de CoinsV2 (coin_00, coin_01, …).
    /// Appelable depuis BuildScene() (sprites déjà chargés) ou depuis ⑥ (les charge lui-même).
    /// </summary>
    public static void PlaceCoinsGameScene(Transform parent, System.Collections.Generic.List<Sprite> sheetSprites = null)
    {
        // Si les sprites ne sont pas fournis, charger la feuille maintenant
        if (sheetSprites == null || sheetSprites.Count == 0)
        {
            if (EnsureSheetExists()) { ConfigureSheet(); sheetSprites = LoadSlicedSprites(); }
        }

        // Bronze — pièces communes, sur le sol et au-dessus des petites plateformes
        SpawnCoin(parent, CoinType.Bronze,  0f,  -2f,   sheetSprites); // sol
        SpawnCoin(parent, CoinType.Bronze, -3f,  -0.7f, sheetSprites); // plateforme 1
        SpawnCoin(parent, CoinType.Bronze, -1f,  -0.7f, sheetSprites);
        SpawnCoin(parent, CoinType.Bronze,  5f,  -2f,   sheetSprites); // sol
        SpawnCoin(parent, CoinType.Bronze,  6f,   0.8f, sheetSprites); // plateforme 2
        SpawnCoin(parent, CoinType.Bronze,  8f,   0.8f, sheetSprites);
        SpawnCoin(parent, CoinType.Bronze, 11f,  -2f,   sheetSprites); // sol
        SpawnCoin(parent, CoinType.Bronze, 14f,   1.8f, sheetSprites); // plateforme 3
        SpawnCoin(parent, CoinType.Bronze, 28f,  -2f,   sheetSprites); // sol
        SpawnCoin(parent, CoinType.Bronze, 30f,   0.8f, sheetSprites); // plateforme 5
        SpawnCoin(parent, CoinType.Bronze, 32f,   0.8f, sheetSprites);
        SpawnCoin(parent, CoinType.Bronze, 38f,  -2f,   sheetSprites); // sol final

        // Silver — récompensent l'exploration des hauteurs
        SpawnCoin(parent, CoinType.Silver, -3f,   1.5f, sheetSprites); // plateforme 1 haute
        SpawnCoin(parent, CoinType.Silver, 16f,   1.8f, sheetSprites); // bout plateforme 3
        SpawnCoin(parent, CoinType.Silver, 22f,   2.3f, sheetSprites); // plateforme 4
        SpawnCoin(parent, CoinType.Silver, 40f,  -2f,   sheetSprites); // sol final

        // Gold — rares, saut requis
        SpawnCoin(parent, CoinType.Gold,   22f,   4f,   sheetSprites); // double-saut pf4
        SpawnCoin(parent, CoinType.Gold,   44f,  -2f,   sheetSprites); // avant la sortie
    }

    private static void SpawnCoin(Transform parent, CoinType coinType, float x, float y,
                                  System.Collections.Generic.List<Sprite> sheetSprites)
    {
        // Sélectionner les frames depuis la feuille slicée (coin_00, coin_01, …)
        // Bronze = premier tiers, Silver = tiers du milieu, Gold = dernier tiers
        Sprite[] frames = System.Array.Empty<Sprite>();
        if (sheetSprites != null && sheetSprites.Count > 0)
        {
            int total          = sheetSprites.Count;
            int framesPerType  = Mathf.Max(1, total / 3);
            int startIdx       = coinType == CoinType.Gold   ? framesPerType * 2 :
                                 coinType == CoinType.Silver  ? framesPerType     : 0;
            int count          = Mathf.Min(framesPerType, total - startIdx);
            frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = sheetSprites[startIdx + i];
        }

        string name = coinType == CoinType.Gold ? "CoinGold" :
                      coinType == CoinType.Silver ? "CoinSilver" : "CoinBronze";

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x, y, 0f);

        // SpriteRenderer
        var sr = go.AddComponent<SpriteRenderer>();
        if (frames.Length > 0 && frames[0] != null) sr.sprite = frames[0];
        sr.sortingLayerName = "front";
        sr.sortingOrder     = 5;
        sr.color = coinType == CoinType.Gold   ? new Color(1.00f, 0.95f, 0.30f) :
                   coinType == CoinType.Silver  ? new Color(0.85f, 0.90f, 0.95f) :
                                                  new Color(1.00f, 0.78f, 0.40f);

        // Collider trigger
        var col   = go.AddComponent<CircleCollider2D>();
        col.radius    = 0.18f;
        col.isTrigger = true;

        // Script Coin
        var coin       = go.AddComponent<Coin>();
        var coinSO     = new SerializedObject(coin);
        var tp         = coinSO.FindProperty("type");
        if (tp != null) tp.enumValueIndex = coinType == CoinType.Gold ? 2 :
                                            coinType == CoinType.Silver ? 1 : 0;
        var framesProp = coinSO.FindProperty("frames");
        if (framesProp != null)
        {
            framesProp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        }
        coinSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(go);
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
