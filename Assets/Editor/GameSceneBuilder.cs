using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using TMPro;

/// <summary>
/// Tools > Build Game Scene
/// 1. Slice les spritesheets Joan d'Arc (API Unity 6, sans SpriteMetaData obsolète)
/// 2. Peuple les AnimationClip existants avec les sprites
/// 3. Construit les GameObjects de GameScene
/// </summary>
public static class GameSceneBuilder
{
    // Mapping clip → spritesheet source → loop
    // SHADOW Series - The Blind Huntress (80×128 px/frame, PPU=64)
    // Sheets disponibles : Idle, Run, Jump, MidAir, Fall, Dash,
    //   JumpUpAttack, JumpDownAttack, IdleUpAttack,
    //   Attack1, Attack3, DashAttack, SpecialDash, Hit, Death
    // Fallbacks :
    //   Walk → Run    (pas de sheet Walk dans ce pack)
    //   Crouch → Idle (pas de sheet Crouch dans ce pack)
    //   Attack2 → Attack3, Grab → Attack1
    //   IdleFight → IdleUpAttack
    private static readonly (string anim, string sheet, bool loop)[] Clips =
    {
        // ── Locomotion ──────────────────────────────────────────────────────
        ("Assets/Sprites/Player/Anim_Idle.anim",          "Assets/Sprites/Player/Spritesheets/Idle.png",          true),
        ("Assets/Sprites/Player/Anim_Walk.anim",          "Assets/Sprites/Player/Spritesheets/Run.png",           true),
        ("Assets/Sprites/Player/Anim_Run.anim",           "Assets/Sprites/Player/Spritesheets/Run.png",           true),
        ("Assets/Sprites/Player/Anim_Jump.anim",          "Assets/Sprites/Player/Spritesheets/Jump.png",          false),
        ("Assets/Sprites/Player/Anim_MidAir.anim",        "Assets/Sprites/Player/Spritesheets/MidAir.png",        true),
        ("Assets/Sprites/Player/Anim_Fall.anim",          "Assets/Sprites/Player/Spritesheets/Fall.png",          true),
        ("Assets/Sprites/Player/Anim_Crouch.anim",        "Assets/Sprites/Player/Spritesheets/Idle.png",          true),
        // ── Dash ─────────────────────────────────────────────────────────────
        ("Assets/Sprites/Player/Anim_Dash.anim",          "Assets/Sprites/Player/Spritesheets/Dash.png",          false),
        ("Assets/Sprites/Player/Anim_SpecialDash.anim",   "Assets/Sprites/Player/Spritesheets/SpecialDash.png",   false),
        // ── Combat ───────────────────────────────────────────────────────────
        ("Assets/Sprites/Player/Anim_IdleFight.anim",     "Assets/Sprites/Player/Spritesheets/IdleUpAttack.png",  true),
        ("Assets/Sprites/Player/Anim_Attack1.anim",       "Assets/Sprites/Player/Spritesheets/Attack1.png",       false),
        ("Assets/Sprites/Player/Anim_Attack2.anim",       "Assets/Sprites/Player/Spritesheets/Attack3.png",       false),
        ("Assets/Sprites/Player/Anim_DashAttack.anim",    "Assets/Sprites/Player/Spritesheets/DashAttack.png",    false),
        ("Assets/Sprites/Player/Anim_JumpUpAttack.anim",  "Assets/Sprites/Player/Spritesheets/JumpUpAttack.png",  false),
        ("Assets/Sprites/Player/Anim_JumpDownAttack.anim","Assets/Sprites/Player/Spritesheets/JumpDownAttack.png",false),
        // ── Dégâts / mort ───────────────────────────────────────────────────
        ("Assets/Sprites/Player/Anim_Hit.anim",           "Assets/Sprites/Player/Spritesheets/Hit.png",           false),
        ("Assets/Sprites/Player/Anim_Death.anim",         "Assets/Sprites/Player/Spritesheets/Death.png",         false),
        // ── Alias ────────────────────────────────────────────────────────────
        ("Assets/Sprites/Player/Anim_Grab.anim",          "Assets/Sprites/Player/Spritesheets/Attack1.png",       false),
    };

    // ── Entrée principale ──────────────────────────────────────────────────────

    /// <summary>
    /// Reconstruit uniquement les ASSETS (sprites, clips, contrôleurs).
    /// Ne touche PAS à la scène ouverte.
    /// Utilisez "Tools > Rebuild Scene Layout" si vous voulez reconstruire
    /// les GameObjects de la scène (ATTENTION : destructif).
    /// </summary>
    // ── Création des couches Player / Enemy ───────────────────────────────────
    // Appelé au début de chaque build pour s'assurer que les couches existent
    // dans TagManager.asset (requis pour Physics2D.IgnoreLayerCollision).

    public static void EnsureLayers()
    {
        var tagManager = new SerializedObject(
            AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");

        foreach (var layerName in new[] { "Player", "Enemy" })
        {
            bool exists = false;
            for (int i = 0; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == layerName)
                { exists = true; break; }

            if (exists) continue;

            // Premiers slots disponibles côté user (index ≥ 8)
            for (int i = 8; i < layers.arraySize; i++)
            {
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                {
                    layers.GetArrayElementAtIndex(i).stringValue = layerName;
                    Debug.Log($"[GSB] Couche créée : {layerName} → layer {i}");
                    break;
                }
            }
        }
        tagManager.ApplyModifiedProperties();
    }

    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Build Game Assets")]
    public static void BuildGameScene()
    {
        // 0. Couches, pièces + sprites (terrain, spritesheets joueur) + clips
        EnsureLayers();
        EnsureCoinSprites();
        EnsureTerrainSprites();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.EnsureClips();

        // 1. Animations (PNG numérotés déjà découpés — pas de re-slicing)
        foreach (var c in Clips)
            PopulateClip(c.anim, c.sheet, c.loop);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 3. Contrôleur d'animation joueur
        AnimatorBuilder.Build();

        // 4. Sprites + animations + contrôleur goblin
        EnemyBuilder.Build();

        // 5. VFX SpecialDash — import Holy VFX 02 + préfab SpecialDashVFX
        EnsureVFXSprites();
        EnsureVFXPrefab();

        Debug.Log("[GameSceneBuilder] Assets reconstruits. La scène n'a PAS été modifiée.");
        EditorUtility.DisplayDialog("Assets reconstruits !",
            "Sprites, clips et contrôleurs mis à jour.\n\n" +
            "La scène ouverte n'a PAS été touchée.\n\n" +
            "• Tools > Rebuild Scene Layout pour reconstruire\n" +
            "  les GameObjects (destructif — sauvegardez d'abord !)", "OK");
    }

    /// <summary>
    /// Reconstruit uniquement les assets du joueur (spritesheets + clips + contrôleur).
    /// Appelé par SceneFixBuilder.FixPlayer() pour s'assurer que les clips .anim
    /// contiennent de vraies references de sprites avant de lancer le jeu.
    /// Ne touche pas à la scène, ne montre pas de dialog.
    /// </summary>
    public static void RebuildPlayerAnimations()
    {
        Debug.Log("[GameSceneBuilder] RebuildPlayerAnimations — découpe sprites + peuple clips + contrôleur…");
        EnsurePlayerSpritesheets();
        AnimatorBuilder.EnsureClips();
        foreach (var c in Clips)
            PopulateClip(c.anim, c.sheet, c.loop);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        AnimatorBuilder.Build();
        Debug.Log("[GameSceneBuilder] Animations joueur reconstruites (sprites + clips + JoanArc.controller).");
    }

    /// <summary>
    /// DESTRUCTIF — détruit et recrée tous les GameObjects de la scène active.
    /// Sauvegardez votre travail avant de lancer !
    /// </summary>
    [MenuItem("Tools/Rebuild Scene Layout (DESTRUCTIF)")]
    public static void RebuildSceneLayout()
    {
        bool confirm = EditorUtility.DisplayDialog(
            "⚠️  Reconstruire la scène ?",
            "Cette action SUPPRIME tous les GameObjects existants\n" +
            "et recrée la scène depuis zéro.\n\n" +
            "Tout placement manuel sera perdu.\n\n" +
            "Sauvegardez d'abord avec Ctrl+S !",
            "Reconstruire quand même", "Annuler");

        if (!confirm) return;

        // ── 1. Rebuilder tous les ASSETS avant de toucher à la scène ────────────
        // Sans cette passe, les .anim peuvent être vides si Build Game Assets
        // n'a pas encore été lancé → personnage sans animation visible.
        EnsureCoinSprites();
        EnsureTerrainSprites();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.EnsureClips();
        foreach (var c in Clips)
            PopulateClip(c.anim, c.sheet, c.loop);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        AnimatorBuilder.Build();   // reconstruit JoanArc.controller avec les clips frais
        EnemyBuilder.Build();      // reconstruit Goblin.controller + clips goblin
        EnsureVFXSprites();        // import Holy VFX 02 → 16 frames
        EnsureVFXPrefab();         // préfab SpecialDashVFX câblé
        // ─────────────────────────────────────────────────────────────────────

        EnsureGroundTileSprite();  // tuile de pierre 16×16 pour les plateformes

        // ── 2. Reconstruire les GameObjects ──────────────────────────────────
        BuildScene();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[GameSceneBuilder] Scène reconstruite. Ctrl+S pour sauvegarder.");
        EditorUtility.DisplayDialog("Scène reconstruite !",
            "Assets + scène reconstruits depuis zéro.\n\n" +
            "• Ctrl+S pour sauvegarder\n" +
            "• Play pour tester", "OK");
    }

    // ── Remplissage animation clips ────────────────────────────────────────────

    private static void PopulateClip(string clipPath, string sheetPath, bool loop)
    {
        // Force l'import synchrone de la texture pour garantir que les sprites sont indexés
        AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);

        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
            .OfType<Sprite>()
            .OrderBy(s =>
            {
                int p = s.name.LastIndexOf('_');
                return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0;
            })
            .ToArray();

        if (sprites.Length == 0) { Debug.LogWarning($"[GSB] Aucun sprite dans {sheetPath}"); return; }

        // ── Supprimer + recréer le clip ──────────────────────────────────────────
        // Fix Unity 6 : SetObjectReferenceCurve ne persiste pas les PPtrCurves sur un
        // clip existant chargé depuis un fichier vide. Un clip fraîchement créé fonctionne.
        string clipName = Path.GetFileNameWithoutExtension(clipPath);
        if (AssetDatabase.LoadAssetAtPath<Object>(clipPath) != null)
            AssetDatabase.DeleteAsset(clipPath);

        var clip = new AnimationClip { name = clipName };
        AssetDatabase.CreateAsset(clip, clipPath);

        const int fps = 12;
        clip.frameRate = fps;

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys    = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = i / (float)fps, value = sprites[i] };

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        EditorUtility.SetDirty(clip);
        Debug.Log($"[GSB] {clipName} : {sprites.Length} frames.");
    }

    // ── Construction de la scène ───────────────────────────────────────────────

    private static void BuildScene()
    {
        // Nettoyage — supprime TOUS les objets du même nom (évite les doublons)
        foreach (var n in new[] {
            "Main Camera", "Background", "ParallaxLayers", "Lighting", "Platforms", "Player",
            "HUDCanvas", "GameManager", "EventSystem",
            "Collectibles", "Checkpoint", "LevelEnd", "Enemies", "Enemies_RD", "Enemies_TD" })
        {
            // Boucle jusqu'à ce qu'il n'en reste plus aucun
            GameObject found;
            while ((found = GameObject.Find(n)) != null)
                Object.DestroyImmediate(found);
        }

        EnsureTileSprite();          // crée Assets/Tiles/white.png si absent
        EnsureGroundTileSprite();    // crée Assets/Tiles/stone_tile.png (brique tuilée)
        EnsureBackgroundSprite();    // importe les PNG de fond
        EnsureTerrainSprites();      // reconfigure Terrain-and-Props-OLD.png
        EnsurePlayerSpritesheets();  // découpe Spritesheets/ si nécessaire

        // Caméra
        var camGO = BuildCamera();

        // Fond forêt parallax (Niveau 1)
        BuildForestBackground();

        // Musique en jeu (Flowers of Carnage)
        BuildGameAudio();

        // Sol + plateformes — couleur cramoisie #4E0810 (via MakePlatform)
        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3( 5f, -3f,  0), new Vector2(60f, 1f),  "Ground");
        MakePlatform(plat.transform, new Vector3(-3f,  -1f,  0), new Vector2( 6f, 0.5f));
        MakePlatform(plat.transform, new Vector3( 6f,   0.5f,0), new Vector2( 5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(14f,   1.5f,0), new Vector2( 5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(22f,   2f,  0), new Vector2( 5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(30f,   0.5f,0), new Vector2( 6f, 0.5f));
        MakePlatform(plat.transform, new Vector3(40f, -3f,  0), new Vector2(12f, 1f),  "Ground");

        // Joueur
        var player = BuildPlayer();

        // Câbler caméra → joueur + limites niveau
        WireCamera(camGO.GetComponent<CameraFollow>(), player, -20f, 52f, -8f, 9f);

        // HUD
        BuildHUD();

        // GameManager + SceneBootstrap (garantit les singletons au Play direct)
        var gmGO = new GameObject("GameManager");
        gmGO.AddComponent<GameManager>();
        gmGO.AddComponent<SceneBootstrap>();

        // Checkpoint (mi-niveau)
        BuildCheckpoint(new Vector3(14f, -2f, 0));

        // Collectibles (au-dessus des plateformes, atteignables en sautant)
        var colGO = new GameObject("Collectibles");
        MakeCollectible(colGO.transform, new Vector3(-3f,  0.3f, 0));  // plateforme -1
        MakeCollectible(colGO.transform, new Vector3( 6f,  1.8f, 0));  // plateforme 0.5
        MakeCollectible(colGO.transform, new Vector3(14f,  2.8f, 0));  // plateforme 1.5
        MakeCollectible(colGO.transform, new Vector3(22f,  3.3f, 0));  // plateforme 2
        MakeCollectible(colGO.transform, new Vector3(30f,  1.8f, 0));  // plateforme 0.5

        // Pièces (Bronze / Silver / Gold) — sprites coin_00… depuis CoinsV2
        var coinSprites = CoinBuilder.LoadSheetSprites();
        var coinsGO     = new GameObject("Coins");
        CoinBuilder.PlaceCoinsGameScene(coinsGO.transform, coinSprites);

        // Fin de niveau
        BuildLevelEnd(new Vector3(46f, -2f, 0), "Level2");

        // Ennemis goblin — niveau 1 : 2 ennemis
        EnemyBuilder.Build();
        EnemyBuilder.PlaceEnemiesAt(new Vector3[]
        {
            new Vector3(-3f,   0.1f, 0f),   // plateforme 1
            new Vector3( 6f,   1.6f, 0f),   // plateforme 2
        });

        // Lumières
        BuildLighting();

        // Bandes cinématiques (letterbox + vignette)
        CinematicBuilder.EnsureCinematicInScene();

        // DramaticZoom — zooms cinématiques à la Tarantino
        if (GameObject.Find("DramaticZoom") == null)
            new GameObject("DramaticZoom").AddComponent<DramaticZoom>();

        // EventSystem
        if (GameObject.Find("EventSystem") == null)
            new GameObject("EventSystem").AddComponent<EventSystem>();
    }

    // ── Sprite tuile persistant ────────────────────────────────────────────────

    private static void EnsureTileSprite()
    {
        const string path = "Assets/Tiles/white.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return;

        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Tiles"));
        // 4x4 blanc, PPU=4 → sprite = 1 unité monde exactement (= BoxCollider2D.size=Vector2.one)
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) tex.SetPixel(i, j, Color.white);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath, "Tiles", "white.png"), tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Point;
            imp.spritePixelsPerUnit = 4;   // 4px / 4 PPU = 1 unité monde
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
    }

    /// <summary>
    /// Génère Assets/Tiles/stone_tile.png — brique pixel-art 16×16 px, PPU=16.
    /// Répétée avec SpriteDrawMode.Tiled → aucun étirement, rendu pixel-perfect.
    /// </summary>
    private static void EnsureGroundTileSprite()
    {
        const string path = "Assets/Tiles/stone_tile.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return;

        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Tiles"));

        // Palette dark-fantasy (brique de pierre brune sombre)
        var cHigh = new Color(0.42f, 0.38f, 0.33f); // reflet haut
        var cMid  = new Color(0.28f, 0.24f, 0.20f); // face principale
        var cDark = new Color(0.18f, 0.14f, 0.10f); // ombre basse
        var cSeam = new Color(0.10f, 0.08f, 0.06f); // mortier/jointure

        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int x = 0; x < 16; x++)
        for (int y = 0; y < 16; y++)
        {
            bool hSeam = (y == 0) || (y == 8);                     // joints horizontaux
            int  bRow  = y < 8 ? 0 : 1;                            // rang de brique
            bool vSeam = ((x + bRow * 4) % 8 == 0);               // joints verticaux alternés
            Color c;
            if      (hSeam || vSeam)     c = cSeam;
            else if (y >= 14)            c = cHigh;  // reflet sommital
            else if (y <= 1)             c = cDark;  // ombre basale
            else                         c = cMid;
            tex.SetPixel(x, y, c);
        }
        tex.Apply();

        File.WriteAllBytes(
            Path.Combine(Application.dataPath, "Tiles", "stone_tile.png"),
            tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Point;
            imp.spritePixelsPerUnit = 16;
            imp.wrapMode            = TextureWrapMode.Repeat;
            imp.alphaIsTransparency = false;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            Debug.Log("[GSB] stone_tile.png créé (16×16 brique pixel-art, PPU=16, Repeat).");
        }
    }

    private static Sprite LoadGroundTile() =>
        AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Tiles/stone_tile.png");

    private static void EnsureBackgroundSprite()
    {
        // ── Château (Background/) ────────────────────────────────────────────
        const string bgPath = "Assets/Background/HR_CastleOnTheMountains-Valrok.png";
        var bgImp = AssetImporter.GetAtPath(bgPath) as TextureImporter;
        if (bgImp != null && bgImp.textureType != TextureImporterType.Sprite)
        {
            bgImp.textureType         = TextureImporterType.Sprite;
            bgImp.spriteImportMode    = SpriteImportMode.Single;
            bgImp.filterMode          = FilterMode.Bilinear;
            bgImp.alphaIsTransparency = true;
            bgImp.maxTextureSize      = 8192;
            bgImp.SaveAndReimport();
        }

        // ── Sprites de fond (Sprites/Background/) ────────────────────────────
        // Ces PNGs sont les textures brutes des couches parallax.
        // S'ils ne sont pas importés en tant que Sprite, les SpriteRenderers
        // des prefabs ne peuvent pas les afficher correctement.
        var bgSpritePaths = new[]
        {
            "Assets/Sprites/Background/Layer_0000_9.png",
            "Assets/Sprites/Background/Layer_0001_8.png",
            "Assets/Sprites/Background/Layer_0002_7.png",
            "Assets/Sprites/Background/Layer_0003_6.png",
            "Assets/Sprites/Background/Layer_0004_Lights.png",
            "Assets/Sprites/Background/Layer_0005_5.png",
            "Assets/Sprites/Background/Layer_0006_4.png",
            "Assets/Sprites/Background/Layer_0007_Lights.png",
            "Assets/Sprites/Background/Layer_0008_3.png",
            "Assets/Sprites/Background/Layer_0009_2.png",
            "Assets/Sprites/Background/Layer_0010_1.png",
            "Assets/Sprites/Background/Layer_0011_0.png",
        };

        foreach (var path in bgSpritePaths)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            bool needsUpdate =
                imp.textureType      != TextureImporterType.Sprite ||
                imp.spriteImportMode != SpriteImportMode.Single    ||
                imp.filterMode       != FilterMode.Bilinear;

            if (!needsUpdate) continue;

            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize      = 4096;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            Debug.Log($"[GSB] Sprite importé : {path}");
        }
    }

    // ── Sprites terrain ────────────────────────────────────────────────────────

    /// <summary>
    /// Configure Terrain-and-Props-OLD.png pour un affichage pixel-art propre.
    /// PPU=16 + SpriteMeshType.FullRect requis pour SpriteDrawMode.Sliced.
    ///
    /// IMPORTANT — Pourquoi Sliced et pas Tiled ?
    /// Les sprites du terrain sont des formes organiques découpées par auto-détection
    /// d'alpha. Leurs bords gauche/droit ne se répètent pas → SpriteDrawMode.Tiled
    /// produit des jointures visibles. SpriteDrawMode.Sliced (9-slice) préserve les
    /// coins/bords et n'étire que la zone centrale → aucun artefact.
    ///
    /// Borders 9-slice (pixels, convention Unity : left, bottom, right, top) :
    ///   _1 (130×58 — dalle large de sol)      : (15, 8, 15, 20)
    ///   _5 (62×18  — dalle étroite plateforme) : (8,  3,  8,  6)
    /// </summary>
    private static void EnsureTerrainSprites()
    {
        const string path = "Assets/Sprites/Terrain-and-Props-OLD.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;

        const float targetPPU = 16f;

        var texSettings = new TextureImporterSettings();
        imp.ReadTextureSettings(texSettings);

        bool baseNeedsUpdate =
            imp.textureType            != TextureImporterType.Sprite ||
            imp.spriteImportMode       != SpriteImportMode.Multiple  ||
            imp.filterMode             != FilterMode.Point           ||
            texSettings.spriteMeshType != SpriteMeshType.FullRect    ||
            Mathf.Abs(imp.spritePixelsPerUnit - targetPPU) > 0.5f;

        if (baseNeedsUpdate)
        {
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Multiple;
            imp.filterMode          = FilterMode.Point;
            imp.spritePixelsPerUnit = targetPPU;
            imp.alphaIsTransparency = true;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            texSettings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(texSettings);
        }

        // ── Borders 9-slice via SerializedObject ──────────────────────────────
        // On cible précisément _1 (dalle sol) et _5 (dalle plateforme).
        // Les autres sprites sont des props décoratifs → borders laissés à 0.
        var so = new SerializedObject(imp);
        so.Update();
        var spritesArr = so.FindProperty("m_SpriteSheet.m_Sprites");
        bool bordersChanged = false;

        if (spritesArr != null && spritesArr.isArray)
        {
            for (int i = 0; i < spritesArr.arraySize; i++)
            {
                var elem = spritesArr.GetArrayElementAtIndex(i);
                var nameProp   = elem.FindPropertyRelative("m_Name");
                var borderProp = elem.FindPropertyRelative("m_Border");
                if (nameProp == null || borderProp == null) continue;

                string spriteName = nameProp.stringValue;
                Vector4 target;

                if      (spriteName == "Terrain-and-Props-OLD_1")  target = new Vector4(15, 8,  15, 20);
                else if (spriteName == "Terrain-and-Props-OLD_5")  target = new Vector4(8,  3,  8,  6);
                else continue;

                if (borderProp.vector4Value != target)
                {
                    borderProp.vector4Value = target;
                    bordersChanged = true;
                }
            }
        }

        if (bordersChanged) so.ApplyModifiedProperties();

        if (baseNeedsUpdate || bordersChanged)
        {
            imp.SaveAndReimport();
            Debug.Log("[GSB] Terrain-and-Props-OLD.png reconfiguré (PPU=16, FullRect, 9-slice).");
        }
    }

    /// <summary>Charge un sprite du terrain par son nom (ex. "Terrain-and-Props-OLD_5").</summary>
    private static Sprite LoadTerrainSprite(string spriteName) =>
        AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Terrain-and-Props-OLD.png")
            .OfType<Sprite>()
            .FirstOrDefault(s => s.name == spriteName);

    // ── Spritesheets joueur (Assets/Sprites/Player/Spritesheets/) ─────────────
    // Ces fichiers sont des sheets 68×68 px (PPU=32). Si Unity les a importés
    // en Single ou sans découpe, PopulateClip ne trouvera aucun sprite.
    // Cette méthode force leur import en Multiple avec découpe automatique 68×68.

    /// <summary>Découpe toutes les spritesheets joueur (Shadow Huntress 80×128, PPU=64).
    /// Appelable depuis SceneFixBuilder pour réparer un joueur invisible.</summary>
    public static void EnsurePlayerSpritesheets()
    {
        // SHADOW Series - The Blind Huntress : frames 80×128 px, PPU=64
        var paths = new[]
        {
            "Assets/Sprites/Player/Spritesheets/Idle.png",
            "Assets/Sprites/Player/Spritesheets/Run.png",
            "Assets/Sprites/Player/Spritesheets/Jump.png",
            "Assets/Sprites/Player/Spritesheets/MidAir.png",
            "Assets/Sprites/Player/Spritesheets/Fall.png",
            "Assets/Sprites/Player/Spritesheets/Dash.png",
            "Assets/Sprites/Player/Spritesheets/JumpUpAttack.png",
            "Assets/Sprites/Player/Spritesheets/JumpDownAttack.png",
            "Assets/Sprites/Player/Spritesheets/IdleUpAttack.png",
            "Assets/Sprites/Player/Spritesheets/Attack1.png",
            "Assets/Sprites/Player/Spritesheets/Attack3.png",
            "Assets/Sprites/Player/Spritesheets/DashAttack.png",
            "Assets/Sprites/Player/Spritesheets/SpecialDash.png",
            "Assets/Sprites/Player/Spritesheets/Hit.png",
            "Assets/Sprites/Player/Spritesheets/Death.png",
        };

        foreach (var path in paths)
            SlicePlayerSheet(path, 80, 128, 64);
    }

    /// <summary>
    /// Découpe un spritesheet joueur en grille de frames fw×fh.
    /// Toujours re-découpe pour garantir que c'est le bon personnage (pas Joan d'Arc).
    /// </summary>
    private static void SlicePlayerSheet(string path, int fw, int fh, int ppu = 64)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;

        imp.textureType         = TextureImporterType.Sprite;
        imp.spriteImportMode    = SpriteImportMode.Multiple;
        imp.filterMode          = FilterMode.Point;
        imp.spritePixelsPerUnit = ppu;
        imp.alphaIsTransparency = true;
        imp.textureCompression  = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();

        // Charger la texture pour connaître ses dimensions réelles
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null || tex.width < fw || tex.height < fh) return;

        int cols = tex.width  / fw;
        int rows = tex.height / fh;
        if (cols * rows == 0) return;

        string baseName = Path.GetFileNameWithoutExtension(path);

        // Effacer la table interne pour éviter les GUIDs orphelins
        var so = new SerializedObject(imp);
        var table = so.FindProperty("internalIDToNameTable");
        if (table != null && table.isArray) { table.ClearArray(); so.ApplyModifiedProperties(); }

#pragma warning disable CS0618
        var metas = new SpriteMetaData[cols * rows];
        int idx = 0;
        // Unity : Y=0 en bas → on parcourt les lignes de bas en haut
        for (int r = rows - 1; r >= 0; r--)
        {
            for (int c = 0; c < cols; c++)
            {
                metas[idx] = new SpriteMetaData
                {
                    name      = $"{baseName}_{idx}",
                    rect      = new Rect(c * fw, r * fh, fw, fh),
                    pivot     = new Vector2(0.5f, 0.5f),
                    alignment = (int)SpriteAlignment.Center,
                };
                idx++;
            }
        }
        imp.spritesheet = metas;
#pragma warning restore CS0618

        imp.SaveAndReimport();
        Debug.Log($"[GSB] {baseName} : {idx} frames ({cols}×{rows} grille).");
    }

    private static Sprite LoadTile() =>
        AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Tiles/white.png");

    // ── Caméra ────────────────────────────────────────────────────────────────

    private static GameObject BuildCamera()
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.transform.position = new Vector3(0, 2f, -10f);

        var cam = go.AddComponent<Camera>();
        cam.orthographic     = true;
        cam.orthographicSize = 5f;
        cam.backgroundColor  = new Color(0.07f, 0.05f, 0.12f);
        cam.clearFlags       = CameraClearFlags.SolidColor;

        go.AddComponent<AudioListener>();
        go.AddComponent<CameraFollow>();
        return go;
    }

    // ── Plateformes ───────────────────────────────────────────────────────────

    private static GameObject MakePlatform(Transform parent, Vector3 pos, Vector2 size,
                                            string tag = "Untagged")
    {
        var go = new GameObject("Platform");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.tag = tag;

        int groundLayer = LayerMask.NameToLayer("Ground");
        go.layer = groundLayer >= 0 ? groundLayer : 0;

        // ── Sprite de pierre tuilé (SpriteDrawMode.Tiled) ────────────────────
        // La tuile 16×16 se répète sans aucun étirement → rendu pixel-perfect.
        // SpriteDrawMode.Sliced était abandonné car les bordures 9-slice dépassaient
        // la hauteur cible (p.ex. 1.75u de bordures pour une cible de 1u) → artefacts.
        var stoneTile = LoadGroundTile();
        if (stoneTile == null) stoneTile = LoadTile();   // fallback ultime

        if (stoneTile != null)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite           = stoneTile;
            sr.drawMode         = SpriteDrawMode.Tiled;
            sr.size             = size;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 0;
            // Palette Aegis : pierre sombre chaud — sol plus sombre que les plateformes
            if (tag == "Ground")
                sr.color = new Color(0.18f, 0.016f, 0.032f);  // #2d0508 cramoisie foncé
            else
                sr.color = new Color(0.306f, 0.031f, 0.063f); // #4E0810 cramoisie plateforme
        }

        var col = go.AddComponent<BoxCollider2D>();
        col.size = size;

        return go;
    }

    // ── Joueur ────────────────────────────────────────────────────────────────

    private static GameObject BuildPlayer()
    {
        var go = new GameObject("Player");
        go.tag = "Player";
        // Couche "Player" → Physics2D.IgnoreLayerCollision avec "Enemy" dans EnemyController
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0) go.layer = playerLayer;

        // ── Taille : scale ×1.35 → joueur visiblement plus grand que les goblins ──
        // Goblin : 64×64 px PPU=32 → 2 u, collider (0.7×1.6)
        // Joueur : 68×68 px PPU=32 → ~2.125 u, scale×1.35 → ~2.87 u
        const float PlayerScale = 1.35f;
        go.transform.localScale = new Vector3(PlayerScale, PlayerScale, 1f);

        // Position : centre du joueur = sol_top + demi-hauteur_monde
        // sol_top = -3 + 1/2 = -2.5  |  demi-hauteur_monde = 0.9 * 1.35 = 1.215
        go.transform.position = new Vector3(-8f, -1.3f, 0f);

        var psr = go.AddComponent<SpriteRenderer>();
        psr.sortingLayerName = "front";
        psr.sortingOrder     = 10;
        // Sprite initial = première frame du petit personnage (bandeau noir), PAS Joan d'Arc
        var idleFirst = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Player/Spritesheets/Idle.png")
            .OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
        if (idleFirst != null) psr.sprite = idleFirst;

        var anim = go.AddComponent<Animator>();
        anim.applyRootMotion = false;   // les clips ne font que changer le sprite, pas bouger le GO
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                       "Assets/Sprites/Player/JoanArc.controller");
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        else Debug.LogWarning("[GSB] JoanArc.controller introuvable.");

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation         = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.gravityScale           = 3.5f;

        // Material sans friction → le joueur glisse sur les bords de plateformes
        // au lieu de s'y accrocher pendant le saut.
        var noFric = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(
                         "Assets/Materials/No Friction.physicsMaterial2D");
        var col = go.AddComponent<BoxCollider2D>();
        col.size   = new Vector2(0.9f, 1.8f);    // local space — monde = ×1.35
        col.offset = Vector2.zero;
        if (noFric != null) col.sharedMaterial = noFric;

        // GroundCheck : au bas du collider local (−0.95 = −col.size.y/2 − ε)
        var gc = new GameObject("GroundCheck");
        gc.transform.SetParent(go.transform, false);
        gc.transform.localPosition = new Vector3(0f, -0.95f, 0f);

        // PlayerMovement
        var pm   = go.AddComponent<PlayerMovement>();
        var pmSO = new SerializedObject(pm);
        var gcProp = pmSO.FindProperty("groundCheck");
        if (gcProp != null) gcProp.objectReferenceValue = gc.transform;
        var glProp = pmSO.FindProperty("groundLayer");
        if (glProp != null) glProp.intValue = LayerMask.GetMask("Ground");
        var anProp = pmSO.FindProperty("animator");
        if (anProp != null) anProp.objectReferenceValue = anim;

        // Câbler le préfab SpecialDashVFX (crée/importe si besoin)
        var vfxPrefabPath = EnsureVFXPrefab();
        if (vfxPrefabPath != null)
        {
            var vfxPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>(vfxPrefabPath);
            var vfxProp    = pmSO.FindProperty("specialDashVFXPrefab");
            if (vfxProp != null && vfxPrefab != null)
                vfxProp.objectReferenceValue = vfxPrefab;
        }

        pmSO.ApplyModifiedProperties();

        go.AddComponent<PlayerHealth>();

        // PlatformKanjiBurst — kanji réactifs à l'atterrissage
        go.AddComponent<PlatformKanjiBurst>();

        return go;
    }

    // ── HUD ───────────────────────────────────────────────────────────────────

    private static void BuildHUD()
    {
        var canvasGO = new GameObject("HUDCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        var hud = canvasGO.AddComponent<HUDManager>();

        // Charger les sprites de la barre de vie
        const string hbPath = "Assets/HealthBar-Sheet.png";
        var fillSpr = LoadSpriteByName(hbPath, "HealthBar-Sheet_2");  // rouge
        var bgSpr   = LoadSpriteByName(hbPath, "HealthBar-Sheet_1");  // vide/sombre
        var heartSpr= LoadSpriteByName(hbPath, "HealthBar-Sheet_3");  // cœur

        // ── Portrait Shadow Huntress (haut gauche, avant la barre de vie) ──────
        var portraitSize = 90f;
        var portraitMargin = 20f;

        // Cadre extérieur (bordure rouge-dorée)
        var borderGO = new GameObject("PortraitBorder");
        borderGO.transform.SetParent(canvasGO.transform, false);
        var borderRT = borderGO.AddComponent<RectTransform>();
        borderRT.anchorMin = new Vector2(0, 1); borderRT.anchorMax = new Vector2(0, 1);
        borderRT.pivot     = new Vector2(0, 1);
        borderRT.anchoredPosition = new Vector2(portraitMargin, -portraitMargin);
        borderRT.sizeDelta = new Vector2(portraitSize, portraitSize);
        var borderImg = borderGO.AddComponent<Image>();
        var tile = LoadTile();
        if (tile != null) borderImg.sprite = tile;
        borderImg.color = new Color(0.75f, 0.15f, 0.10f, 1f);   // bordeaux

        // Fond intérieur sombre
        var portBgGO = new GameObject("PortraitBG");
        portBgGO.transform.SetParent(canvasGO.transform, false);
        var portBgRT = portBgGO.AddComponent<RectTransform>();
        portBgRT.anchorMin = new Vector2(0, 1); portBgRT.anchorMax = new Vector2(0, 1);
        portBgRT.pivot     = new Vector2(0, 1);
        portBgRT.anchoredPosition = new Vector2(portraitMargin + 4f, -portraitMargin - 4f);
        portBgRT.sizeDelta = new Vector2(portraitSize - 8f, portraitSize - 8f);
        var portBgImg = portBgGO.AddComponent<Image>();
        if (tile != null) portBgImg.sprite = tile;
        portBgImg.color = new Color(0.05f, 0.03f, 0.08f, 1f);

        // Sprite du personnage (première frame MidAir — portrait dynamique en jeu)
        var idleSprite = AssetDatabase.LoadAllAssetsAtPath(
                "Assets/Sprites/Player/Spritesheets/MidAir.png")
            .OfType<Sprite>()
            .OrderBy(s => { int p = s.name.LastIndexOf('_');
                            return p >= 0 && int.TryParse(s.name[(p+1)..], out int n) ? n : 0; })
            .FirstOrDefault();

        var portSprGO = new GameObject("PortraitSprite");
        portSprGO.transform.SetParent(canvasGO.transform, false);
        var portSprRT = portSprGO.AddComponent<RectTransform>();
        portSprRT.anchorMin = new Vector2(0, 1); portSprRT.anchorMax = new Vector2(0, 1);
        portSprRT.pivot     = new Vector2(0, 1);
        portSprRT.anchoredPosition = new Vector2(portraitMargin + 6f, -portraitMargin - 6f);
        portSprRT.sizeDelta = new Vector2(portraitSize - 12f, portraitSize - 12f);
        var portSprImg = portSprGO.AddComponent<Image>();
        portSprImg.preserveAspect = true;
        if (idleSprite != null)
        {
            portSprImg.sprite = idleSprite;
            portSprImg.color  = Color.white;
        }
        else
        {
            // Fallback couleur si sprite non disponible
            if (tile != null) portSprImg.sprite = tile;
            portSprImg.color = new Color(0.60f, 0.40f, 0.70f, 1f);
        }

        // Conteneur barre de vie — décalé à droite du portrait
        var hpRoot = new GameObject("HealthBarRoot");
        hpRoot.transform.SetParent(canvasGO.transform, false);
        var hpRT = hpRoot.AddComponent<RectTransform>();
        hpRT.anchorMin = new Vector2(0, 1); hpRT.anchorMax = new Vector2(0, 1);
        hpRT.pivot     = new Vector2(0, 1);
        hpRT.anchoredPosition = new Vector2(portraitMargin + portraitSize + 14f, -portraitMargin - 10f);
        hpRT.sizeDelta = new Vector2(380, 70);

        // Fond de la barre (sprite sombre/vide)
        Image fillImg = null;
        if (bgSpr != null)
        {
            var bgGO = new GameObject("HealthBG");
            bgGO.transform.SetParent(hpRoot.transform, false);
            var bgRT = bgGO.AddComponent<RectTransform>();
            bgRT.anchorMin = Vector2.zero; bgRT.anchorMax = Vector2.one;
            bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
            var bgImg = bgGO.AddComponent<Image>();
            bgImg.sprite = bgSpr;
            bgImg.type   = Image.Type.Simple;
        }

        // Remplissage rouge (HP actuel)
        if (fillSpr != null)
        {
            var fGO = new GameObject("HealthFill");
            fGO.transform.SetParent(hpRoot.transform, false);
            var fRT = fGO.AddComponent<RectTransform>();
            fRT.anchorMin = Vector2.zero; fRT.anchorMax = Vector2.one;
            fRT.offsetMin = fRT.offsetMax = Vector2.zero;
            fillImg = fGO.AddComponent<Image>();
            fillImg.sprite     = fillSpr;
            fillImg.type       = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 1f;
            fillImg.color      = new Color(0.9f, 0.1f, 0.1f, 1f);
        }
        else
        {
            // Barre procedural si sprite absent

            var fGO  = new GameObject("HealthFill");
            fGO.transform.SetParent(hpRoot.transform, false);
            var fRT  = fGO.AddComponent<RectTransform>();
            fRT.anchorMin = Vector2.zero; fRT.anchorMax = Vector2.one;
            fRT.offsetMin = fRT.offsetMax = Vector2.zero;
            fillImg = fGO.AddComponent<Image>();
            fillImg.sprite     = tile;
            fillImg.type       = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 1f;
            fillImg.color      = new Color(0.9f, 0.15f, 0.15f, 1f);
        }

        // Câbler healthFill dans HUDManager
        var hudSO = new SerializedObject(hud);
        var fProp = hudSO.FindProperty("healthFill");
        if (fProp != null) fProp.objectReferenceValue = fillImg;

        // Icône cœur
        if (heartSpr != null)
        {
            var hkGO = new GameObject("HeartIcon");
            hkGO.transform.SetParent(hpRoot.transform, false);
            var hkRT = hkGO.AddComponent<RectTransform>();
            hkRT.anchorMin = new Vector2(0, 0.5f); hkRT.anchorMax = new Vector2(0, 0.5f);
            hkRT.pivot = new Vector2(0, 0.5f);
            hkRT.anchoredPosition = new Vector2(-70, 0);
            hkRT.sizeDelta = new Vector2(64, 64);
            hkGO.AddComponent<Image>().sprite = heartSpr;
        }

        // Compteur de score / pièces (haut droit)
        var colGO = new GameObject("ScoreText");
        colGO.transform.SetParent(canvasGO.transform, false);
        var colRT = colGO.AddComponent<RectTransform>();
        colRT.anchorMin = new Vector2(1, 1); colRT.anchorMax = new Vector2(1, 1);
        colRT.pivot     = new Vector2(1, 1);
        colRT.anchoredPosition = new Vector2(-30, -30);
        colRT.sizeDelta = new Vector2(240, 80);

        var colTMP = colGO.AddComponent<TMPro.TextMeshProUGUI>();
        colTMP.text      = "COINS: 0";
        colTMP.fontSize  = 42f;
        colTMP.fontStyle = TMPro.FontStyles.Bold;
        colTMP.alignment = TMPro.TextAlignmentOptions.Right;
        colTMP.color     = new Color(1f, 0.85f, 0.2f);

        // scoreText (HUDManager v2 — remplace collectibleText)
        var ctProp = hudSO.FindProperty("scoreText");
        if (ctProp != null) ctProp.objectReferenceValue = colTMP;
        hudSO.ApplyModifiedProperties();

        // Skill bar supprimée à la demande de l'utilisateur.
    }

    // ── Barre de skills (désactivée — laissée pour référence) ────────────────
#pragma warning disable IDE0051
    private static void BuildSkillBar(GameObject canvasGO)
    {
        // Import des assets si nécessaire
        EnsureUIBorderSprite();
        EnsureIconSprites();

        var borderSpr = AssetDatabase.LoadAssetAtPath<Sprite>(
                            "Assets/UI/Borders/Pxiel Art UI borders.png");
        var icon12    = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Icon12.png");
        var icon17    = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Icon17.png");

        // Root de la barre (bas centre)
        var barRoot = new GameObject("SkillBar");
        barRoot.transform.SetParent(canvasGO.transform, false);
        var barRT = barRoot.AddComponent<RectTransform>();
        barRT.anchorMin = new Vector2(0.5f, 0f);
        barRT.anchorMax = new Vector2(0.5f, 0f);
        barRT.pivot     = new Vector2(0.5f, 0f);
        barRT.anchoredPosition = new Vector2(0f, 20f);
        barRT.sizeDelta = new Vector2(180f, 76f);

        // Ajouter le composant SkillCooldownHUD sur le canvas
        var skillHUD   = canvasGO.AddComponent<SkillCooldownHUD>();
        var skillHUDSO = new SerializedObject(skillHUD);

        Image dashOverlay = null, specialOverlay = null;

        // Créer les deux slots
        for (int i = 0; i < 2; i++)
        {
            bool  isSpecial  = (i == 1);
            float xOffset    = i == 0 ? -44f : 44f;
            var   icon       = isSpecial ? icon17 : icon12;
            string slotName  = isSpecial ? "SkillSlot_Special" : "SkillSlot_Dash";
            string keyHint   = isSpecial ? "Q" : "⇧";

            // ── Conteneur du slot ─────────────────────────────────────────────
            var slotGO = new GameObject(slotName);
            slotGO.transform.SetParent(barRoot.transform, false);
            var slotRT = slotGO.AddComponent<RectTransform>();
            slotRT.anchoredPosition = new Vector2(xOffset, 0f);
            slotRT.sizeDelta        = new Vector2(72f, 72f);

            // ── Cadre pixel-art (fond + bordure) ─────────────────────────────
            var frameGO = new GameObject("Frame");
            frameGO.transform.SetParent(slotGO.transform, false);
            var frameRT = frameGO.AddComponent<RectTransform>();
            frameRT.anchorMin = Vector2.zero; frameRT.anchorMax = Vector2.one;
            frameRT.offsetMin = frameRT.offsetMax = Vector2.zero;
            var frameImg = frameGO.AddComponent<Image>();
            if (borderSpr != null)
            {
                frameImg.sprite = borderSpr;
                frameImg.type   = Image.Type.Sliced;
            }
            else
            {
                // Fallback : rectangle sombre si le sprite n'est pas encore importé
                frameImg.color = new Color(0.08f, 0.06f, 0.12f, 0.92f);
            }

            // ── Icône du skill ────────────────────────────────────────────────
            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(slotGO.transform, false);
            var iconRT = iconGO.AddComponent<RectTransform>();
            iconRT.anchorMin = new Vector2(0.15f, 0.15f);
            iconRT.anchorMax = new Vector2(0.85f, 0.85f);
            iconRT.offsetMin = iconRT.offsetMax = Vector2.zero;
            var iconImg = iconGO.AddComponent<Image>();
            if (icon != null)  iconImg.sprite = icon;
            else               iconImg.color  = new Color(0.8f, 0.75f, 0.3f);

            // ── Overlay de cooldown (Image Filled, radial360) ─────────────────
            var overlayGO = new GameObject("CooldownOverlay");
            overlayGO.transform.SetParent(slotGO.transform, false);
            var overlayRT = overlayGO.AddComponent<RectTransform>();
            overlayRT.anchorMin = Vector2.zero; overlayRT.anchorMax = Vector2.one;
            overlayRT.offsetMin = overlayRT.offsetMax = Vector2.zero;
            var overlayImg = overlayGO.AddComponent<Image>();

            var whiteTile = LoadTile();
            overlayImg.sprite     = whiteTile;
            overlayImg.color      = new Color(0f, 0f, 0f, 0.72f);
            overlayImg.type       = Image.Type.Filled;
            overlayImg.fillMethod = Image.FillMethod.Radial360;
            overlayImg.fillOrigin = (int)Image.Origin360.Top;
            overlayImg.fillClockwise = true;
            overlayImg.fillAmount = 0f;   // 0 = disponible (pas de recharge)
            overlayImg.raycastTarget = false;

            // ── Hint touche (bas du slot) ─────────────────────────────────────
            var hintGO = new GameObject("KeyHint");
            hintGO.transform.SetParent(slotGO.transform, false);
            var hintRT = hintGO.AddComponent<RectTransform>();
            hintRT.anchorMin = new Vector2(0f, 0f); hintRT.anchorMax = new Vector2(1f, 0f);
            hintRT.pivot     = new Vector2(0.5f, 0f);
            hintRT.anchoredPosition = new Vector2(0f, -16f);
            hintRT.sizeDelta = new Vector2(72f, 16f);
            var hintTMP = hintGO.AddComponent<TMPro.TextMeshProUGUI>();
            hintTMP.text      = keyHint;
            hintTMP.fontSize  = 11f;
            hintTMP.alignment = TMPro.TextAlignmentOptions.Center;
            hintTMP.color     = new Color(0.7f, 0.65f, 0.55f, 0.9f);

            if (isSpecial) specialOverlay = overlayImg;
            else           dashOverlay    = overlayImg;
        }

        // Câbler les références dans SkillCooldownHUD
        var dashOverlayProp    = skillHUDSO.FindProperty("dashCooldownOverlay");
        var specialOverlayProp = skillHUDSO.FindProperty("specialDashCooldownOverlay");
        if (dashOverlayProp    != null) dashOverlayProp.objectReferenceValue    = dashOverlay;
        if (specialOverlayProp != null) specialOverlayProp.objectReferenceValue = specialOverlay;
        skillHUDSO.ApplyModifiedProperties();
    }
#pragma warning restore IDE0051

    // ── Checkpoint ────────────────────────────────────────────────────────────

    private static void BuildCheckpoint(Vector3 pos)
    {
        var go = new GameObject("Checkpoint");
        go.transform.position = pos;

        var tile = LoadTile();
        if (tile != null)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite           = tile;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 5;
            sr.color = new Color(0.9f, 0.8f, 0.1f, 0.85f);
        }
        go.transform.localScale = new Vector3(0.4f, 1.5f, 1f);

        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size      = Vector2.one;

        go.AddComponent<Checkpoint>();
    }

    // ── Collectible ───────────────────────────────────────────────────────────

    private static void MakeCollectible(Transform parent, Vector3 pos)
    {
        var go = new GameObject("Collectible");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.tag = "Collectible";

        var tile = LoadTile();
        var coinSprite = LoadCoinSprite();
        var sr2 = go.AddComponent<SpriteRenderer>();
        sr2.sortingLayerName = "front";
        sr2.sortingOrder     = 6;
        if (coinSprite != null)
        {
            sr2.sprite = coinSprite;
        }
        else
        {
            sr2.sprite = LoadTile();
            sr2.color  = new Color(1f, 0.85f, 0.1f);
        }
        // PPU=64 → sprite 18px = 0.28 u — pas besoin de réduire l'échelle
        go.transform.localScale = Vector3.one;

        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size      = Vector2.one * 0.30f;   // collider ajusté aux nouveaux sprites

        go.AddComponent<Collectible>();
    }

    // ── Fin de niveau ─────────────────────────────────────────────────────────

    private static void BuildLevelEnd(Vector3 pos, string nextScene = "EndScreen")
    {
        var go = new GameObject("LevelEnd");
        go.transform.position = pos;

        var tile = LoadTile();
        if (tile != null)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite           = tile;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 5;
            sr.color = new Color(0.2f, 0.9f, 0.3f, 0.5f);
        }
        go.transform.localScale = new Vector3(1f, 3f, 1f);

        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size      = Vector2.one;

        var le   = go.AddComponent<LevelEnd>();
        var leSO = new SerializedObject(le);
        // "nextSceneOverride" est le nom réel du champ sérialisé dans LevelEnd.cs
        var nsProp = leSO.FindProperty("nextSceneOverride");
        if (nsProp != null) nsProp.stringValue = nextScene;
        leSO.ApplyModifiedProperties();
    }

    // ── Fond forêt parallax (prefabs Assets/Background/) ─────────────────────
    // Positions extraites de la scène 13h30 — coordonnées monde exactes

    private static void BuildForestBackground()
    {
        var root = new GameObject("ParallaxLayers");

        // (chemin prefab, x monde, y monde) — 42 instances
        var layout = new (string path, float x, float y)[]
        {
            ("Assets/Background/BG 1 sky.prefab",                      2.4342f,   0.9120f),
            ("Assets/Background/BG 1 sky.prefab",                      2.4342f,   2.9120f),
            ("Assets/Background/B2 sky.prefab",                        3.4000f,  -3.7013f),
            ("Assets/Background/B2 sky.prefab",                        3.4000f,  -1.7013f),
            ("Assets/Background/Layer_0011_0_0.prefab",               -2.5944f,  -1.9249f),
            ("Assets/Background/Layer_0011_0_0.prefab",               -2.5944f,   1.0751f),
            ("Assets/Background/Layer_0010_1_0.prefab",               -2.5247f,   0.9818f),
            ("Assets/Background/Layer_0009_2_0.prefab",               -2.4606f,  -1.0544f),
            ("Assets/Background/Layer_0009_2_0.prefab",               -2.4606f,   1.9456f),
            ("Assets/Background/Layer_0008_3_0.prefab",               -2.4657f,  -1.1467f),
            ("Assets/Background/Layer_0006_4_0.prefab",               -2.4297f,  -0.6156f),
            ("Assets/Background/Layer_0006_4_0.prefab",               -2.4297f,   2.3844f),
            ("Assets/Background/Layer_0005_5_0.prefab",               -2.2562f,  -1.1743f),
            ("Assets/Background/Layer_0004_Lights_0.prefab",          -9.5708f,  -0.3544f),
            ("Assets/Background/Layer_0004_Lights_0 (1).prefab",      -5.9883f,  -0.1497f),
            ("Assets/Background/Layer_0004_Lights_0 (2).prefab",      -1.1726f,   0.2228f),
            ("Assets/Background/Layer_0004_Lights_0 (3).prefab",       5.1795f,   0.1165f),
            ("Assets/Background/Layer_0004_Lights_1.prefab",          -2.2734f,   0.5422f),
            ("Assets/Background/Layer_0003_6_0.prefab",              -10.6090f,  -2.6777f),
            ("Assets/Background/Layer_0003_6_0.prefab",              -10.6090f,   0.3223f),
            ("Assets/Background/Layer_0003_6_0 (1).prefab",           -4.0506f,  -2.6512f),
            ("Assets/Background/Layer_0003_6_0 (2).prefab",           -7.4674f,  -2.6113f),
            ("Assets/Background/Layer_0003_6_0 (3).prefab",           -0.8974f,  -2.5980f),
            ("Assets/Background/Layer_0003_6_1.prefab",              -10.0243f,  -2.3186f),
            ("Assets/Background/Layer_0003_6_1 (1).prefab",          -10.9301f,  -2.3984f),
            ("Assets/Background/Layer_0003_6_1 (2).prefab",           -2.4568f,  -1.7597f),
            ("Assets/Background/Layer_0003_6_2.prefab",               -8.5545f,  -1.2242f),
            ("Assets/Background/Layer_0003_6_2 (1).prefab",            0.8453f,  -1.2408f),
            ("Assets/Background/Layer_0003_6_3.prefab",               -5.7131f,  -1.9327f),
            ("Assets/Background/Layer_0003_6_3 (1).prefab",            2.3150f,  -1.9194f),
            ("Assets/Background/Layer_0003_6_4.prefab",               -4.2569f,  -1.1743f),
            ("Assets/Background/Layer_0003_6_4 (1).prefab",            4.4800f,  -1.1743f),
            ("Assets/Background/Layer_0003_6_5.prefab",               -7.1283f,  -2.8590f),
            ("Assets/Background/Layer_0003_6_5 (1).prefab",           -2.6632f,  -2.8375f),
            ("Assets/Background/Layer_0003_6_5 (2).prefab",            3.4939f,  -2.8907f),
            ("Assets/Background/Layer_0003_6_5 (3).prefab",            5.5349f,  -2.9306f),
            ("Assets/Background/Layer_0003_6_6.prefab",               -2.1243f,  -1.4138f),
            ("Assets/Background/Layer_0002_7_0.prefab",               -2.5090f,   2.5781f),
            ("Assets/Background/Layer_0001_8_0.prefab",               -2.4453f,  -3.4628f),
            ("Assets/Background/Layer_0001_8_0.prefab",               -2.4453f,  -0.4628f),
            ("Assets/Background/Layer_0000_9_0.prefab",               -2.6288f,  -0.4894f),
            ("Assets/Background/Layer_0000_9_0.prefab",               -2.6288f,  -3.4894f),
        };

        // pathCount : pour chaque prefab, on mémorise combien de copies ont déjà été placées.
        // La 2e copie reçoit sortingOrder+1, la 3e +2, etc.
        // → évite le Z-fighting entre copies du même prefab sur le même sorting layer.
        var pathCount = new Dictionary<string, int>();

        for (int i = 0; i < layout.Length; i++)
        {
            var (path, x, y) = layout[i];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning($"[GSB] Prefab absent : {path}"); continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            go.transform.position = new Vector3(x, y, 0f);

            // Offset de tri : 0 pour la 1re copie, +1 pour la 2e, +2 pour la 3e…
            pathCount.TryGetValue(path, out int copyIdx);
            pathCount[path] = copyIdx + 1;
            if (copyIdx > 0)
            {
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>())
                    sr.sortingOrder += copyIdx;
            }

            var pl = go.AddComponent<ParallaxLayer>();
            pl.parallaxFactor = GetParallaxFactor(path);
        }

        // ── Extension du fond sur toute la largeur du niveau (x = 0 → 52) ──────
        // Les couches lointaines (factor ≥ 0.8) suivent la caméra → ok avec 1 instance.
        // Les couches proches (factor < 0.6) restent ancrées dans le monde → elles
        // disparaissent de l'écran quand la caméra défile vers la droite.
        // Solution : dupliquer les couches moyennes/proches à x+15 et x+35.
        var extensionLayout = new (string path, float[] xs, float[] ys)[]
        {
            ("Assets/Background/Layer_0003_6_0.prefab",   new[]{15f, 32f, 48f}, new[]{-2.7f, 0.3f}),
            ("Assets/Background/Layer_0003_6_5.prefab",   new[]{12f, 28f, 46f}, new[]{-2.9f}),
            ("Assets/Background/Layer_0003_6_2.prefab",   new[]{18f, 38f},      new[]{-1.2f}),
            ("Assets/Background/Layer_0003_6_4.prefab",   new[]{20f, 40f},      new[]{-1.2f}),
            ("Assets/Background/Layer_0001_8_0.prefab",   new[]{20f, 40f},      new[]{-3.5f, -0.5f}),
            ("Assets/Background/Layer_0000_9_0.prefab",   new[]{22f, 42f},      new[]{-0.5f, -3.5f}),
            ("Assets/Background/Layer_0008_3_0.prefab",   new[]{15f, 35f},      new[]{-1.1f}),
            ("Assets/Background/Layer_0005_5_0.prefab",   new[]{16f, 36f},      new[]{-1.2f}),
        };

        // pathCount est partagé avec le layout principal : les copies d'extension
        // continuent la numérotation → évite le Z-fighting avec les copies de base
        // ET entre copies d'extension qui partagent le même X (ex. Y=-2.7 et Y=0.3).
        foreach (var (path, xs, ys) in extensionLayout)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            foreach (float xp in xs)
            {
                foreach (float yp in ys)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    go.transform.position = new Vector3(xp, yp, 0f);

                    // Même mécanisme anti-Z-fighting que le layout principal :
                    // la 2e copie reçoit sortingOrder+1, la 3e +2, etc.
                    pathCount.TryGetValue(path, out int extIdx);
                    pathCount[path] = extIdx + 1;
                    if (extIdx > 0)
                    {
                        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>())
                            sr.sortingOrder += extIdx;
                    }

                    go.AddComponent<ParallaxLayer>().parallaxFactor = GetParallaxFactor(path);
                }
            }
        }

        // ── Fond uni toujours visible (derrière tout, couvre l'écran entier) ──
        // Évite le vide de ciel noir si un prefab est absent ou mal positionné.
        var skyTile = LoadTile();
        if (skyTile != null)
        {
            var skyGO = new GameObject("SkyBase");
            skyGO.transform.SetParent(root.transform, false);
            skyGO.transform.position = new Vector3(26f, 4f, 0f);
            var skySR = skyGO.AddComponent<SpriteRenderer>();
            skySR.sprite           = skyTile;
            skySR.sortingLayerName = "front";
            skySR.sortingOrder     = -50;   // derrière tout le reste
            skySR.color            = new Color(0.07f, 0.13f, 0.10f);   // nuit forêt sombre — palette Aegis
            // Mise à l'échelle pour couvrir 120×30 unités monde (niveau + marges)
            skyGO.transform.localScale = new Vector3(120f, 30f, 1f);
            // Suit la caméra à 100 % → paraît fixe dans la vue = ciel toujours visible
            skyGO.AddComponent<ParallaxLayer>().parallaxFactor = 1.0f;
        }

        // ParallaxBackground : nommage des couches uniquement
        root.AddComponent<ParallaxBackground>();
    }

    // ── Reconstruit uniquement le fond parallax (sans toucher au reste) ──────

    /// <summary>
    /// Détruit le parent "ParallaxLayers" s'il existe et le recrée avec les 42 couches.
    /// Accessible via Tools > Rebuild Forest Background Only.
    /// </summary>
    [MenuItem("Tools/Rebuild Forest Background Only")]
    public static void RebuildBackgroundOnly()
    {
        EnsureTileSprite();
        EnsureBackgroundSprite();

        // Supprimer tous les roots ParallaxLayers restants
        bool found = true;
        while (found)
        {
            var old = GameObject.Find("ParallaxLayers");
            if (old != null) Object.DestroyImmediate(old);
            else found = false;
        }

        BuildForestBackground();

        // Nettoie automatiquement les Animator sans controller sur les couches
        AestheticBuilder.FixBackgroundAnimators();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("[GSB] Background forêt reconstruit (42 couches) + animateurs nettoyés.");
    }

    // ── Reconstruit uniquement le fond des niveaux 2-5 ──────────────────────

    private static void RebuildBackgroundGeneric(System.Action buildFn, string label)
    {
        EnsureTileSprite();
        bool found = true;
        while (found)
        {
            var old = GameObject.Find("ParallaxLayers");
            if (old != null) Object.DestroyImmediate(old);
            else found = false;
        }
        buildFn();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[GSB] {label} reconstruit.");
    }

    [MenuItem("Tools/Rebuild Swamp Background Only")]
    public static void RebuildSwampBackgroundOnly()
        => RebuildBackgroundGeneric(BuildSwampBackground, "Fond marais (Level 2)");

    [MenuItem("Tools/Rebuild Mountain Background Only")]
    public static void RebuildMountainBackgroundOnly()
    {
        EnsureGroundTileSprite();
        RebuildBackgroundGeneric(BuildSwampBackground, "Fond marais (Level 3)");
    }

    [MenuItem("Tools/Rebuild Castle Background Only")]
    public static void RebuildCastleBackgroundOnly()
    {
        EnsureGroundTileSprite();
        RebuildBackgroundGeneric(BuildCastleBackground, "Fond château (Level 4)");
    }

    [MenuItem("Tools/Rebuild Throne Background Only")]
    public static void RebuildThroneBackgroundOnly()
    {
        EnsureGroundTileSprite();
        RebuildBackgroundGeneric(BuildThroneBackground, "Fond trône (Level 5)");
    }

    // ── Import sprites marais (Fantasy Swamp Forest) ──────────────────────────

    private static void EnsureSwampSprites()
    {
        var paths = new[]
        {
            "Assets/Background/Swamp/SwampBG1.png",
            "Assets/Background/Swamp/SwampBG2.png",
            "Assets/Background/Swamp/SwampBG3.png",
        };
        foreach (var p in paths)
        {
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            if (imp.textureType == TextureImporterType.Sprite &&
                imp.filterMode  == FilterMode.Bilinear) continue;

            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize      = 4096;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
    }

    // ── Fond marais parallax 3 couches (Level 2) ──────────────────────────────
    // BG1 = ciel/brume lointaine  (parallaxFactor ~0.05)
    // BG2 = arbres du milieu      (parallaxFactor ~0.25)
    // BG3 = premier plan végétal  (parallaxFactor ~0.55)

    public static void BuildSwampBackground()
    {
        EnsureSwampSprites();

        var root = new GameObject("ParallaxLayers");

        // ── Fond d'écran uni (derrière tout, vert sombre) ─────────────────────
        var skyTile = LoadTile();
        if (skyTile != null)
        {
            var skyGO = new GameObject("SwampSkyBase");
            skyGO.transform.SetParent(root.transform, false);
            skyGO.transform.position = new Vector3(26f, 4f, 0f);
            var skySR = skyGO.AddComponent<SpriteRenderer>();
            skySR.sprite           = skyTile;
            skySR.sortingLayerName = "front";
            skySR.sortingOrder     = -50;
            skySR.color            = new Color(0.62f, 0.80f, 0.68f);   // brume claire de marais — fond visible derrière les arbres
            skyGO.transform.localScale = new Vector3(140f, 36f, 1f);
            skyGO.AddComponent<ParallaxLayer>().parallaxFactor = 1.0f;
        }

        // (chemin sprite, facteur parallax, positions monde)
        // CORRECTION : xs démarrent à -20 pour couvrir le bord gauche de la caméra.
        // La caméra (taille ortho 5, 16:9) voit ≈ ±8.9 u en X. Le joueur démarre à x=-8,
        // donc la vue initiale s'étend jusqu'à x≈-17. Tuiles de 20 u espacées de 20 u
        // assurent un carrelage jointif sans trou ni chevauchement excessif.
        var layers = new (string path, float factor, float[] xs, float[] ys, int order)[]
        {
            // BG1 : brume / ciel lointain — 5 tuiles de -20 à +60, pas 20
            ("Assets/Background/Swamp/SwampBG1.png", 0.05f,
             new[] { -20f, 0f, 20f, 40f, 60f }, new[] { 0f }, -30),

            // BG2 : arbres moyens — 4 tuiles de -20 à +40, pas 20
            ("Assets/Background/Swamp/SwampBG2.png", 0.25f,
             new[] { -20f, 0f, 20f, 40f }, new[] { -1.5f }, -20),

            // BG3 : végétation / lianes premier plan — 4 tuiles de -20 à +40, pas 20
            ("Assets/Background/Swamp/SwampBG3.png", 0.55f,
             new[] { -20f, 0f, 20f, 40f }, new[] { -1.5f }, -10),
        };

        foreach (var (path, factor, xs, ys, order) in layers)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) { Debug.LogWarning($"[GSB] Swamp sprite absent : {path}"); continue; }

            foreach (float xp in xs)
            {
                foreach (float yp in ys)
                {
                    var go = new GameObject($"SwampBG_f{factor:F2}");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = new Vector3(xp, yp, 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite           = sprite;
                    sr.sortingLayerName = "front";
                    sr.sortingOrder     = order;

                    // BG1 (ciel/brume) : couleur naturelle du sprite — le SwampSkyBase clair
                    // sert de fond derrière les zones transparentes.
                    // (ancienne teinte sombre supprimée : elle noircissait les arbres)

                    // Étirer le sprite pour qu'il couvre ~20 u de large
                    if (sprite.texture != null)
                    {
                        float worldW = sprite.texture.width  / (float)sprite.pixelsPerUnit;
                        float worldH = sprite.texture.height / (float)sprite.pixelsPerUnit;
                        float scaleX = 20f / Mathf.Max(worldW, 0.01f);
                        float scaleY = 12f / Mathf.Max(worldH, 0.01f);
                        go.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                    }

                    go.AddComponent<ParallaxLayer>().parallaxFactor = factor;
                }
            }
        }

        root.AddComponent<ParallaxBackground>();
    }

    // ── Import sprites Gothic-Platformer (mountains, gothic-background…) ────

    private static void EnsureGothicSprites()
    {
        var paths = new[]
        {
            "Assets/Sprites/Gothic-Platformer/mountains.png",
            "Assets/Sprites/Gothic-Platformer/gothic-background.png",
            "Assets/Sprites/Gothic-Platformer/graveyard.png",
            "Assets/Sprites/Gothic-Platformer/statue.png",
        };
        foreach (var p in paths)
        {
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            bool ok = imp.textureType      == TextureImporterType.Sprite &&
                      imp.spriteImportMode == SpriteImportMode.Single    &&
                      imp.filterMode       == FilterMode.Bilinear;
            if (ok) continue;
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize      = 4096;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            Debug.Log($"[GSB] Gothic sprite importé : {p}");
        }
    }

    // ── Helper : place une image de fond avec ParallaxLayer ───────────────────

    private static void AddBGLayer(Transform root, Sprite sprite, float x, float y,
                                   float worldW, float worldH, int sortOrder, float parallax,
                                   Color tint = default)
    {
        if (sprite == null) return;
        var go = new GameObject(sprite.name + "_bg");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(x, y, 0f);

        float sprW = sprite.texture.width  / (float)sprite.pixelsPerUnit;
        float sprH = sprite.texture.height / (float)sprite.pixelsPerUnit;
        go.transform.localScale = new Vector3(
            worldW / Mathf.Max(sprW, 0.01f),
            worldH / Mathf.Max(sprH, 0.01f), 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite           = sprite;
        sr.sortingLayerName = "front";
        sr.sortingOrder     = sortOrder;
        if (tint != default) sr.color = tint;

        go.AddComponent<ParallaxLayer>().parallaxFactor = parallax;
    }

    // ── Fond montagne (Level 3) ───────────────────────────────────────────────

    private static void BuildMountainBackground()
    {
        // Importer HR_CastleOnTheMountains-Valrok.png en Sprite si nécessaire
        const string mtnPath = "Assets/Background/HR_CastleOnTheMountains-Valrok.png";
        var mtnImp = AssetImporter.GetAtPath(mtnPath) as TextureImporter;
        if (mtnImp != null && mtnImp.textureType != TextureImporterType.Sprite)
        {
            mtnImp.textureType         = TextureImporterType.Sprite;
            mtnImp.spriteImportMode    = SpriteImportMode.Single;
            mtnImp.filterMode          = FilterMode.Bilinear;
            mtnImp.alphaIsTransparency = true;
            mtnImp.maxTextureSize      = 8192;
            mtnImp.textureCompression  = TextureImporterCompression.Uncompressed;
            mtnImp.SaveAndReimport();
        }

        var root = new GameObject("ParallaxLayers").transform;

        // Fond de ciel (bleu-gris froid, montagne enneigée)
        var skyTile = LoadTile();
        if (skyTile != null)
        {
            var skyGO = new GameObject("MountainSkyBase");
            skyGO.transform.SetParent(root, false);
            skyGO.transform.position   = new Vector3(26f, 4f, 0f);
            skyGO.transform.localScale = new Vector3(140f, 36f, 1f);
            var skySR = skyGO.AddComponent<SpriteRenderer>();
            skySR.sprite           = skyTile;
            skySR.sortingLayerName = "front";
            skySR.sortingOrder     = -50;
            skySR.color            = new Color(0.55f, 0.62f, 0.78f);  // bleu-gris froid enneigé
            skyGO.AddComponent<ParallaxLayer>().parallaxFactor = 1.0f;
        }

        var mtnSprite = AssetDatabase.LoadAssetAtPath<Sprite>(mtnPath);

        // Château/montagne lointain — grande instance centrale, teinté bleu-gris froid (neige)
        // parallaxFactor bas → paraît très loin derrière le joueur
        AddBGLayer(root, mtnSprite, 26f, 0.5f, 120f, 14f, -35, 0.92f,
                   new Color(0.65f, 0.72f, 0.90f));  // teinte froide/enneigée

        // Exemplaire gauche pour couvrir le bord quand la caméra démarre à gauche (x ≈ -17)
        AddBGLayer(root, mtnSprite, -94f, 0.5f, 120f, 14f, -35, 0.92f,
                   new Color(0.65f, 0.72f, 0.90f));

        // Décor intermédiaire légèrement plus sombre (profondeur)
        AddBGLayer(root, mtnSprite, 26f, -1.5f, 110f, 10f, -25, 0.68f,
                   new Color(0.50f, 0.55f, 0.72f));
        AddBGLayer(root, mtnSprite, -84f, -1.5f, 110f, 10f, -25, 0.68f,
                   new Color(0.50f, 0.55f, 0.72f));

        root.gameObject.AddComponent<ParallaxBackground>();
    }

    // ── Fond château (Level 4) ────────────────────────────────────────────────

    private static void BuildCastleBackground()
    {
        EnsureGothicSprites();

        // Importer HR_CastleOnTheMountains-Valrok.png si nécessaire
        const string castlePath = "Assets/Background/HR_CastleOnTheMountains-Valrok.png";
        var castleImp = AssetImporter.GetAtPath(castlePath) as TextureImporter;
        if (castleImp != null && castleImp.textureType != TextureImporterType.Sprite)
        {
            castleImp.textureType      = TextureImporterType.Sprite;
            castleImp.spriteImportMode = SpriteImportMode.Single;
            castleImp.filterMode       = FilterMode.Bilinear;
            castleImp.alphaIsTransparency = true;
            castleImp.maxTextureSize   = 8192;
            castleImp.textureCompression = TextureImporterCompression.Uncompressed;
            castleImp.SaveAndReimport();
        }

        var root = new GameObject("ParallaxLayers").transform;

        // Fond de ciel crépuscule (orange-violet)
        var skyTile = LoadTile();
        if (skyTile != null)
        {
            var skyGO = new GameObject("CastleSkyBase");
            skyGO.transform.SetParent(root, false);
            skyGO.transform.position   = new Vector3(26f, 4f, 0f);
            skyGO.transform.localScale = new Vector3(140f, 36f, 1f);
            var skySR = skyGO.AddComponent<SpriteRenderer>();
            skySR.sprite           = skyTile;
            skySR.sortingLayerName = "front";
            skySR.sortingOrder     = -50;
            skySR.color            = new Color(0.52f, 0.30f, 0.18f);  // crépuscule ambré
            skyGO.AddComponent<ParallaxLayer>().parallaxFactor = 1.0f;
        }

        var castleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(castlePath);
        var bgSprite     = AssetDatabase.LoadAssetAtPath<Sprite>(
                               "Assets/Sprites/Gothic-Platformer/gothic-background.png");
        var mtnSprite    = AssetDatabase.LoadAssetAtPath<Sprite>(
                               "Assets/Sprites/Gothic-Platformer/mountains.png");

        // Silhouette montagnes (lointain) — 4 instances (i=-1 à 2), x=-30 à +60
        for (int i = -1; i < 3; i++)
            AddBGLayer(root, mtnSprite, i * 30f, -1.5f, 32f, 10f, -40, 0.92f,
                       new Color(0.60f, 0.38f, 0.22f));

        // Château — taille étendue (120 u large) + factor élevé (0.95) → toujours visible
        // Le sprite suit presque exactement la caméra : jamais de bord vide sur la gauche.
        AddBGLayer(root, castleSprite, 26f, 0.5f, 120f, 13f, -30, 0.95f);

        // Décor gothique intermédiaire — 5 instances (i=-1 à 3), x=-22 à +66
        for (int i = -1; i < 4; i++)
            AddBGLayer(root, bgSprite, i * 22f, -1.5f, 23f, 7f, -20, 0.60f,
                       new Color(0.55f, 0.32f, 0.20f));

        root.gameObject.AddComponent<ParallaxBackground>();
    }

    // ── Fond salle du trône (Level 5) ─────────────────────────────────────────

    private static void BuildThroneBackground()
    {
        EnsureGothicSprites();

        var root = new GameObject("ParallaxLayers").transform;

        // Fond de ciel sombre (rouge sang / or — salle du trône en feu)
        var skyTile = LoadTile();
        if (skyTile != null)
        {
            var skyGO = new GameObject("ThroneSkyBase");
            skyGO.transform.SetParent(root, false);
            skyGO.transform.position   = new Vector3(26f, 4f, 0f);
            skyGO.transform.localScale = new Vector3(140f, 36f, 1f);
            var skySR = skyGO.AddComponent<SpriteRenderer>();
            skySR.sprite           = skyTile;
            skySR.sortingLayerName = "front";
            skySR.sortingOrder     = -50;
            skySR.color            = new Color(0.22f, 0.06f, 0.04f);  // rouge profond
            skyGO.AddComponent<ParallaxLayer>().parallaxFactor = 1.0f;
        }

        var bgSprite    = AssetDatabase.LoadAssetAtPath<Sprite>(
                              "Assets/Sprites/Gothic-Platformer/gothic-background.png");
        var graveyardSpr= AssetDatabase.LoadAssetAtPath<Sprite>(
                              "Assets/Sprites/Gothic-Platformer/graveyard.png");
        var statueSpr   = AssetDatabase.LoadAssetAtPath<Sprite>(
                              "Assets/Sprites/Gothic-Platformer/statue.png");

        // Décor gothique lointain — 6 instances (i=-1 à 4), x=-20 à +80
        for (int i = -1; i < 5; i++)
            AddBGLayer(root, bgSprite, i * 20f, -1.5f, 21f, 9f, -40, 0.90f,
                       new Color(0.65f, 0.30f, 0.18f));

        // Cimetière / ruines intermédiaire — 5 instances (i=-1 à 3), x=-25 à +55
        for (int i = -1; i < 4; i++)
            AddBGLayer(root, graveyardSpr, i * 20f - 5f, -2f, 22f, 7f, -30, 0.65f,
                       new Color(0.50f, 0.20f, 0.12f));

        // Statues / colonnes premier plan — 6 instances (i=-1 à 4), x=-18 à +52
        if (statueSpr != null)
        {
            for (int i = -1; i < 5; i++)
                AddBGLayer(root, statueSpr, i * 14f - 4f, -2.5f, 4f, 6f, -15, 0.35f,
                           new Color(0.45f, 0.18f, 0.10f));
        }

        root.gameObject.AddComponent<ParallaxBackground>();
    }

    // ── AudioManager en jeu (musique Minna Daredemo) ─────────────────────────

    public static void BuildGameAudio()
    {
        var goAM = new GameObject("AudioManager");
        var am   = goAM.AddComponent<AudioManager>();

        // Minna Daredemo en priorité, puis autres fallback
        AudioClip clip = null;
        foreach (var candidate in new[]
        {
            "Assets/Audio/Minna Daredemo.mp3",                     // ← priorité
            "Assets/Audio/Kagenohana-timestrech(1).mp3",
            "Assets/Audio/Meiko Kaji - The Flower Of Carnage.mp3",
            "Assets/Audio/FlowersOfCarnage.mp3",
            "Assets/Audio/Flower Of Carnage.mp3",
            "Assets/Audio/flowers_of_carnage.mp3",
        })
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(candidate);
            if (clip != null) break;
        }

        if (clip != null)
        {
            var amSO = new SerializedObject(am);
            // Câbler les deux slots (menu + game) avec le même clip
            var gameProp = amSO.FindProperty("gameMusicClip");
            var menuProp = amSO.FindProperty("menuMusicClip");
            if (gameProp != null) gameProp.objectReferenceValue = clip;
            if (menuProp != null) menuProp.objectReferenceValue = clip;
            amSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(am);
            Debug.Log($"[GSB] ♪ Musique câblée : {clip.name}");
        }
        else
        {
            Debug.LogWarning("[GSB] ⚠ Aucun clip audio trouvé dans Assets/Audio/.\n" +
                             "Glisse ton MP3 sur AudioManager > GameMusicClip dans l'Inspector.");
        }
    }

    // ── Outil : câble la musique sur l'AudioManager existant dans la scène ──────

    /// <summary>
    /// Wire "Flowers of Carnage" sur l'AudioManager déjà présent dans la scène active,
    /// sans reconstruire la scène entière.
    /// À utiliser si la musique est absente après un Build Game Assets.
    /// </summary>
    [MenuItem("Tools/Fix Audio — Wire Music")]
    public static void FixAudio()
    {
        // Kagenohana en priorité, puis les autres MP3 comme fallback
        AudioClip clip = null;
        foreach (var candidate in new[]
        {
            "Assets/Audio/Minna Daredemo.mp3",                     // ← priorité
            "Assets/Audio/Kagenohana-timestrech(1).mp3",
            "Assets/Audio/Meiko Kaji - The Flower Of Carnage.mp3",
            "Assets/Audio/FlowersOfCarnage.mp3",
            "Assets/Audio/Flower Of Carnage.mp3",
            "Assets/Audio/flowers_of_carnage.mp3",
        })
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(candidate);
            if (clip != null) break;
        }

        if (clip == null)
        {
            // Scanner tout le dossier Assets/Audio/ comme fallback
            foreach (var path in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(path);
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip != null) { Debug.Log($"[FixAudio] Clip trouvé par scan : {p}"); break; }
            }
        }

        if (clip == null)
        {
            Debug.LogError("[FixAudio] Aucun clip audio trouvé dans Assets/Audio/.\n" +
                           "Place ton MP3 dans Assets/Audio/ puis relance Tools > Fix Audio.");
            return;
        }

        // Trouver ou créer l'AudioManager dans la scène
#if UNITY_6000_0_OR_NEWER
        var am = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
#else
        var am = UnityEngine.Object.FindObjectOfType<AudioManager>();
#endif
        if (am == null)
        {
            var go = new GameObject("AudioManager");
            am = go.AddComponent<AudioManager>();
            Debug.Log("[FixAudio] AudioManager absent — créé.");
        }

        var amSO = new SerializedObject(am);

        // Câbler gameMusicClip
        var gameProp = amSO.FindProperty("gameMusicClip");
        if (gameProp != null)
        {
            gameProp.objectReferenceValue = clip;
            Debug.Log($"[FixAudio] ♪ gameMusicClip → {clip.name}");
        }

        // Câbler menuMusicClip si non assigné (optionnel)
        var menuProp = amSO.FindProperty("menuMusicClip");
        if (menuProp != null && menuProp.objectReferenceValue == null)
            menuProp.objectReferenceValue = clip;

        amSO.ApplyModifiedProperties();
        EditorUtility.SetDirty(am);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("[FixAudio] ✓ AudioManager câblé. Sauvegarde avec Ctrl+S puis lance Play.");
    }

    // ── Outil : supprime les lumières globales en doublon ────────────────────

    /// <summary>
    /// Garde une seule Light2D de type Global par scène.
    /// Les doublons (souvent dans les prefabs de fond) sont convertis en Point lights
    /// avec intensité 0 pour ne pas modifier la luminosité mais supprimer le warning.
    /// </summary>
    [MenuItem("Tools/Fix Duplicate Global Lights")]
    public static void FixDuplicateGlobalLights()
    {
        // Inclut les GameObjects inactifs (désactivés par une passe précédente)
        var allLights = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include);

        bool keptOne = false;
        int  fixed2  = 0;

        foreach (var l in allLights)
        {
            if (l.lightType != Light2D.LightType.Global) continue;

            if (!keptOne) { keptOne = true; continue; }   // garder la première

            // Changer le type → Point, intensité 0 : plus de Global, le GO reste intact
            // (supprimer le composant sur un prefab instancié crée des "prefab overrides" propres)
            l.lightType  = Light2D.LightType.Point;
            l.intensity  = 0f;
            l.gameObject.SetActive(true);   // réactiver si désactivé par une passe précédente
            EditorUtility.SetDirty(l);
            fixed2++;
            Debug.Log($"[GSB] GlobalLight → Point(0) : {l.gameObject.name} " +
                      $"(parent: {(l.transform.parent != null ? l.transform.parent.name : "root")})");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        if (fixed2 == 0)
            EditorUtility.DisplayDialog("Fix Global Lights",
                "Aucun doublon trouvé.\n(Si les warnings persistent, sauvegarde et relance Play.)", "OK");
        else
            EditorUtility.DisplayDialog("Fix Global Lights",
                $"✓ {fixed2} GlobalLight(s) converti(s) en Point(intensité=0).\n\n" +
                "Ctrl+S pour sauvegarder, puis relance Play.", "OK");
    }

    // ── Outil : supprime les Animators invalides des couches de fond ──────────

    /// <summary>
    /// Retire les composants Animator dont le controller est null ou invalide
    /// sur tous les enfants de "ParallaxLayers" (prefabs de fond style Layer_0004_Lights_0).
    /// Ces Animators sont des résidus inutiles — les couches de fond n'ont pas besoin d'animation.
    /// </summary>
    [MenuItem("Tools/Fix Background Animators")]
    public static void FixBackgroundAnimators()
    {
        int removed = 0;

        // ── Passe 1 : supprimer TOUS les Animators sous ParallaxLayers ──────
        // Les couches de fond n'ont jamais besoin d'Animator ; tout ce qui s'y trouve est résiduel.
        var root = GameObject.Find("ParallaxLayers");
        if (root != null)
        {
            foreach (var anim in root.GetComponentsInChildren<Animator>(includeInactive: true))
            {
                Debug.Log($"[GSB] Animator supprimé (fond) : {anim.gameObject.name}");
                Object.DestroyImmediate(anim);
                removed++;
            }
        }

        // ── Passe 2 : dans toute la scène, supprimer les Animators dont le
        //    controller est null OU porte le même nom qu'un prefab de fond ──
        foreach (var anim in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include))
        {
            if (anim == null) continue;   // peut avoir été détruit à la passe 1

            var ctrl = anim.runtimeAnimatorController;
            if (ctrl == null)
            {
                Debug.Log($"[GSB] Animator sans controller supprimé : {anim.gameObject.name}");
                Object.DestroyImmediate(anim);
                removed++;
                continue;
            }

            // Controller dont le nom contient "Layer_" = résidu de prefab de fond
            if (ctrl.name.StartsWith("Layer_") || ctrl.name.StartsWith("BG ") || ctrl.name.StartsWith("B2 "))
            {
                Debug.Log($"[GSB] Animator prefab-fond supprimé : {anim.gameObject.name} (ctrl: {ctrl.name})");
                Object.DestroyImmediate(anim);
                removed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        if (removed == 0)
            EditorUtility.DisplayDialog("Fix Background Animators",
                "Aucun Animator invalide/résiduel trouvé.\n\n" +
                "Si le warning persiste en Play, sauvegarde (Ctrl+S) et relance.", "OK");
        else
            EditorUtility.DisplayDialog("Fix Background Animators",
                $"✓ {removed} Animator(s) supprimé(s) des couches de fond.\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── Outil : corrige les sorting orders dans la scène ouverte ─────────────
    // Peut être relancé plusieurs fois sans cumul (reset avant de réappliquer).

    [MenuItem("Tools/Fix Background Sort Order")]
    public static void FixBackgroundSortOrder()
    {
        var root = GameObject.Find("ParallaxLayers");
        if (root == null)
        {
            Debug.LogError("[GSB] 'ParallaxLayers' introuvable. Ouvre GameScene.unity.");
            return;
        }

        int fixedCount = 0;

        // ── Passe 1 : reset chaque SpriteRenderer à l'ordre du prefab source ──
        foreach (Transform child in root.transform)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
            if (src == null) continue;
            foreach (var sr in child.GetComponentsInChildren<SpriteRenderer>())
            {
                var srcSr = src.GetComponentInChildren<SpriteRenderer>();
                if (srcSr != null)
                {
                    sr.sortingOrder = srcSr.sortingOrder;
                    EditorUtility.SetDirty(sr);
                }
            }
        }

        // ── Passe 2 : incrémente le sortingOrder pour chaque copie du même prefab ──
        var counts = new Dictionary<string, int>();
        foreach (Transform child in root.transform)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
            string key = src != null ? AssetDatabase.GetAssetPath(src) : child.name;

            counts.TryGetValue(key, out int cnt);
            counts[key] = cnt + 1;

            if (cnt > 0)
            {
                foreach (var sr in child.GetComponentsInChildren<SpriteRenderer>())
                {
                    sr.sortingOrder += cnt;
                    EditorUtility.SetDirty(sr);
                    fixedCount++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[GSB] Fix Background Sort Order : {fixedCount} SpriteRenderer(s) corrigés.");
        EditorUtility.DisplayDialog("Fix Background Sort Order",
            $"✓ {fixedCount} sprite(s) corrigés (copies de prefabs)\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // parallaxFactor : 1.0 = fixe dans la vue (ciel), 0.0 = fixe dans le monde (fort parallax)
    private static float GetParallaxFactor(string path)
    {
        if (path.Contains("sky"))    return 0.97f;
        if (path.Contains("Lights")) return 0.55f;
        var parts = Path.GetFileNameWithoutExtension(path).Split('_');
        // Format "Layer_000X_Y_Z" : Y = profondeur (0=lointain, 9=proche)
        if (parts.Length >= 3 && int.TryParse(parts[2], out int depth))
            return Mathf.Lerp(0.93f, 0.20f, depth / 9f);
        return 0.5f;
    }

    // ── Lumières URP 2D ───────────────────────────────────────────────────────

    private static void BuildLighting()
    {
        var root = new GameObject("Lighting");

        // Lumière globale — jour clair, doré, forêt sacrée
        var globalGO = new GameObject("GlobalLight");
        globalGO.transform.SetParent(root.transform);
        var gl = globalGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 0.75f;
        gl.color     = new Color(1.0f, 0.97f, 0.82f);

        // "Soleil" dominant au-dessus du niveau
        var sunGO = new GameObject("SunLight");
        sunGO.transform.SetParent(root.transform);
        sunGO.transform.position = new Vector3(20f, 18f, 0f);
        var sun = sunGO.AddComponent<Light2D>();
        sun.lightType             = Light2D.LightType.Point;
        sun.color                 = new Color(1.0f, 0.95f, 0.72f);
        sun.intensity             = 0.55f;
        sun.pointLightInnerRadius = 5f;
        sun.pointLightOuterRadius = 28f;

        // Clairières — lumière filtrée vert-doré à travers le feuillage
        Vector3[] clearingPos = {
            new Vector3( 0f, 6f, 0f),
            new Vector3(14f, 6f, 0f),
            new Vector3(28f, 6f, 0f),
            new Vector3(42f, 6f, 0f),
        };
        foreach (var cpos in clearingPos)
        {
            var cGO = new GameObject("ClearingLight");
            cGO.transform.SetParent(root.transform);
            cGO.transform.position = cpos;
            var cl = cGO.AddComponent<Light2D>();
            cl.lightType             = Light2D.LightType.Point;
            cl.color                 = new Color(0.88f, 1.0f, 0.72f);
            cl.intensity             = 0.25f;
            cl.pointLightInnerRadius = 1f;
            cl.pointLightOuterRadius = 5.5f;
        }

        // Sanctuaire sacré à la fin du niveau — lumière ivoire divine
        var shrineGO = new GameObject("ShrineLight");
        shrineGO.transform.SetParent(root.transform);
        shrineGO.transform.position = new Vector3(46f, 1f, 0f);
        var shrine = shrineGO.AddComponent<Light2D>();
        shrine.lightType             = Light2D.LightType.Point;
        shrine.color                 = new Color(1.0f, 0.98f, 0.92f);
        shrine.intensity             = 0.65f;
        shrine.pointLightInnerRadius = 1f;
        shrine.pointLightOuterRadius = 8f;

        // Torches médiévales (accent décoratif, lumière ambrée)
        Vector3[] torchPositions = {
            new Vector3(-5f,  0.8f, 0f),
            new Vector3( 9f,  0.8f, 0f),
            new Vector3(23f,  1.8f, 0f),
            new Vector3(37f, -1.8f, 0f),
        };

        var tile = LoadTile();
        foreach (var pos in torchPositions)
        {
            var torchGO = new GameObject("Torch");
            torchGO.transform.SetParent(root.transform);
            torchGO.transform.position = pos;
            torchGO.transform.localScale = new Vector3(0.12f, 0.3f, 1f);

            if (tile != null)
            {
                var sr = torchGO.AddComponent<SpriteRenderer>();
                sr.sprite           = tile;
                sr.sortingLayerName = "front";
                sr.sortingOrder     = 8;
                sr.color = new Color(0.6f, 0.35f, 0.1f, 0.9f);
            }

            var lightGO = new GameObject("Light");
            lightGO.transform.SetParent(torchGO.transform);
            lightGO.transform.localPosition = new Vector3(0f, 1.5f, 0f);

            var l = lightGO.AddComponent<Light2D>();
            l.lightType             = Light2D.LightType.Point;
            l.color                 = new Color(1f, 0.60f, 0.08f);
            l.intensity             = 0.75f;
            l.pointLightInnerRadius = 0.3f;
            l.pointLightOuterRadius = 3.0f;

            lightGO.AddComponent<TorchFlicker>();
        }
    }

    // ── Pièces (coins) ────────────────────────────────────────────────────────

    private static void EnsureCoinSprites()
    {
        foreach (var path in new[] {
            "Assets/Coins/coins/G1.png",
            "Assets/Coins/coins/G2.png",
            "Assets/Coins/coins/G3.png" })
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null || imp.textureType == TextureImporterType.Sprite) continue;
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Point;
            imp.spritePixelsPerUnit = 16;
            imp.alphaIsTransparency = true;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
    }

    private static Sprite LoadCoinSprite()
    {
        // Priorité : CoinsV2_outline_18x18res.png (PPU=64 → 0.28 u par frame)
        const string sheet = "Assets/Coins/CoinsV2_outline_18x18res.png";
        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheet)
                          .OfType<Sprite>()
                          .OrderBy(s => s.name)
                          .ToArray();
        if (sprites.Length > 0) return sprites[0];

        // Fallback : forcer l'import du CoinsV2 puis réessayer
        CoinBuilder.ImportSprites();
        sprites = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().ToArray();
        if (sprites.Length > 0) return sprites[0];

        // Dernier recours : ancienne pièce G1
        return AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Coins/coins/G1.png");
    }

    // ── Import UI Borders ─────────────────────────────────────────────────────

    /// <summary>
    /// Importe Assets/UI/Borders/Pxiel Art UI borders.png comme spritesheet Multiple.
    /// Conservé pour référence — la barre de skills est désactivée.
    /// </summary>
#pragma warning disable IDE0051
    private static void EnsureUIBorderSprite()
    {
        const string path = "Assets/UI/Borders/Pxiel Art UI borders.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;

        bool needsUpdate = imp.textureType   != TextureImporterType.Sprite ||
                           imp.filterMode    != FilterMode.Point           ||
                           imp.spriteImportMode != SpriteImportMode.Multiple;
        if (!needsUpdate) return;

        imp.textureType         = TextureImporterType.Sprite;
        imp.spriteImportMode    = SpriteImportMode.Multiple;  // auto-slice par alpha
        imp.filterMode          = FilterMode.Point;
        imp.alphaIsTransparency = true;
        imp.spritePixelsPerUnit = 1;   // PPU=1 pour UI — taille contrôlée par RectTransform
        imp.textureCompression  = TextureImporterCompression.Uncompressed;

        // Configurer spriteMeshType=FullRect via TextureImporterSettings
        var ts = new TextureImporterSettings();
        imp.ReadTextureSettings(ts);
        ts.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(ts);

        imp.SaveAndReimport();
        Debug.Log("[GSB] UI/Borders/Pxiel Art UI borders.png importé.");
    }

    // ── Import icônes skills (désactivées) ───────────────────────────────────
    private static void EnsureIconSprites()
    {
        foreach (var p in new[] { "Assets/Icon12.png", "Assets/Icon17.png" })
        {
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null || imp.textureType == TextureImporterType.Sprite) continue;
            imp.textureType         = TextureImporterType.Sprite;
            imp.spriteImportMode    = SpriteImportMode.Single;
            imp.filterMode          = FilterMode.Point;
            imp.spritePixelsPerUnit = 32;
            imp.alphaIsTransparency = true;
            imp.textureCompression  = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
    }
#pragma warning restore IDE0051

    // ── Import Holy VFX 02 (SpecialDash effect) ───────────────────────────────

    private static void EnsureVFXSprites()
    {
        const string vfxPath = "Assets/VFX/Holy VFX 02.png";
        if (!File.Exists(
                Path.Combine(Application.dataPath, "../", vfxPath))) return;

        var imp = AssetImporter.GetAtPath(vfxPath) as TextureImporter;
        if (imp == null) return;

        bool needsUpdate = imp.textureType      != TextureImporterType.Sprite ||
                           imp.spriteImportMode != SpriteImportMode.Multiple;
        if (!needsUpdate) return;

        // 768×48 → 16 frames de 48×48
        imp.textureType         = TextureImporterType.Sprite;
        imp.spriteImportMode    = SpriteImportMode.Multiple;
        imp.filterMode          = FilterMode.Point;
        imp.spritePixelsPerUnit = 48;
        imp.alphaIsTransparency = true;
        imp.textureCompression  = TextureImporterCompression.Uncompressed;

        var ts = new TextureImporterSettings();
        imp.ReadTextureSettings(ts);
        ts.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(ts);
        imp.SaveAndReimport();

        // Découpe grille 48×48
        AssetDatabase.ImportAsset(vfxPath, ImportAssetOptions.ForceSynchronousImport);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(vfxPath);
        if (tex == null) return;
        int cols = tex.width / 48, rows = tex.height / 48;

        var so    = new SerializedObject(imp);
        var table = so.FindProperty("internalIDToNameTable");
        if (table != null && table.isArray) { table.ClearArray(); so.ApplyModifiedProperties(); }

#pragma warning disable CS0618
        var metas = new SpriteMetaData[cols * rows];
        int idx = 0;
        for (int r = rows - 1; r >= 0; r--)
            for (int c = 0; c < cols; c++)
            {
                metas[idx] = new SpriteMetaData
                {
                    name      = $"HolyVFX02_{idx + 1}",
                    rect      = new Rect(c * 48, r * 48, 48, 48),
                    pivot     = new Vector2(0.5f, 0.5f),
                    alignment = (int)SpriteAlignment.Center,
                };
                idx++;
            }
        imp.spritesheet = metas;
#pragma warning restore CS0618

        imp.SaveAndReimport();
        Debug.Log($"[GSB] Holy VFX 02 : {idx} frames découpées.");
    }

    // ── Préfab SpecialDashVFX ─────────────────────────────────────────────────

    private static string EnsureVFXPrefab()
    {
        const string prefabPath = "Assets/VFX/SpecialDashVFX.prefab";
        const string vfxPath    = "Assets/VFX/Holy VFX 02.png";

        EnsureVFXSprites();

        var sprites = AssetDatabase.LoadAllAssetsAtPath(vfxPath)
            .OfType<Sprite>()
            .OrderBy(s =>
            {
                // Nom "HolyVFX02_1" → "HolyVFX02_16"
                int p = s.name.LastIndexOf('_');
                return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0;
            })
            .ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogWarning("[GSB] Holy VFX 02 : aucun sprite trouvé, préfab VFX ignoré.");
            return null;
        }

        // Créer/recréer le préfab
        if (AssetDatabase.LoadAssetAtPath<Object>(prefabPath) != null)
            AssetDatabase.DeleteAsset(prefabPath);

        Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Assets/VFX"));

        var go = new GameObject("SpecialDashVFX");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "front";
        sr.sortingOrder     = 20;
        sr.sprite           = sprites[0];

        var vfx   = go.AddComponent<SpecialDashVFX>();
        var vfxSO = new SerializedObject(vfx);
        var fProp = vfxSO.FindProperty("frames");
        if (fProp != null)
        {
            fProp.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                fProp.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            vfxSO.ApplyModifiedProperties();
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.Refresh();

        return prefab != null ? prefabPath : null;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Sprite LoadSpriteByName(string assetPath, string spriteName) =>
        AssetDatabase.LoadAllAssetsAtPath(assetPath)
            .OfType<Sprite>()
            .FirstOrDefault(s => s.name == spriteName);

    // ══════════════════════════════════════════════════════════════════════════
    // ── Niveaux supplémentaires ───────────────────────────────────────────────
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Construit les 4 niveaux supplémentaires (Level2 → Level5)
    /// et enregistre toutes les scènes dans les Build Settings.
    /// GameScene doit déjà exister et être dans les Build Settings
    /// (lancez d'abord Tools > Build Game Scene et sauvegardez avec Ctrl+S).
    /// </summary>
    [MenuItem("Tools/Build All Levels")]
    public static void BuildAllLevels()
    {
        // Sauvegarder la scène active avant de tout reconstruire
        EditorSceneManager.SaveOpenScenes();

        // Préparer tous les sprites une seule fois avant de créer les scènes
        EnsureTileSprite();
        EnsureBackgroundSprite();
        EnsureTerrainSprites();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.EnsureClips();
        EnemyBuilder.Build();
        EnsureVFXSprites();
        EnsureVFXPrefab();

        BuildTutorial();
        BuildLevel2();
        BuildLevel3();
        BuildLevel4();
        BuildLevel5();

        RegisterAllScenes();

        // Revenir sur GameScene si elle existe
        const string gsPath = "Assets/Scenes/GameScene.unity";
        if (AssetDatabase.LoadAssetAtPath<Object>(gsPath) != null)
            EditorSceneManager.OpenScene(gsPath);

        EditorUtility.DisplayDialog("Build All Levels",
            "✓ Level2, Level3, Level4, Level5 créés.\n" +
            "✓ Build Settings mis à jour.\n\n" +
            "Scène courante : GameScene", "OK");
    }

    // ── Level 2 : Cavernes souterraines ───────────────────────────────────────
    // Plus difficile : plateformes plus petites, écartées ; lumière sombre

    [MenuItem("Tools/Build Level 2")]
    public static void BuildLevel2()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        EnsureTileSprite(); EnsureTerrainSprites(); EnsureBackgroundSprite();
        EnsureGroundTileSprite(); EnsureSwampSprites();
        var camGO = BuildCamera();

        // Fond : marais Fantasy Swamp Forest (BG1, BG2, BG3)
        BuildSwampBackground();

        // Musique en jeu (Flowers of Carnage)
        BuildGameAudio();

        // Plateformes — cavernes : nombreuses petites marches + vides
        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3( 5f,  -3f,  0), new Vector2(60f, 1f), "Ground");
        MakePlatform(plat.transform, new Vector3(-4f,  -1.5f, 0), new Vector2(3.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3( 2f,   0f,   0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3( 8f,   1f,   0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(14f,  -0.5f, 0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3(19f,   1.5f, 0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(24f,   0f,   0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3(29f,   2f,   0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(36f,   0.5f, 0), new Vector2(4f,   0.5f));
        MakePlatform(plat.transform, new Vector3(42f,  -3f,  0), new Vector2(10f,  1f),  "Ground");

        var player = BuildPlayer();
        var cf = camGO.GetComponent<CameraFollow>();
        if (cf != null) WireCamera(cf, player, -20f, 52f, -8f, 9f);

        BuildHUD();
        var gmGO2 = new GameObject("GameManager");
        gmGO2.AddComponent<GameManager>();
        gmGO2.AddComponent<SceneBootstrap>();
        BuildCheckpoint(new Vector3(19f, -2f, 0));

        var colGO = new GameObject("Collectibles");
        MakeCollectible(colGO.transform, new Vector3(-4f,  -0.2f, 0));
        MakeCollectible(colGO.transform, new Vector3( 2f,   1.3f, 0));
        MakeCollectible(colGO.transform, new Vector3( 8f,   2.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(19f,   2.8f, 0));
        MakeCollectible(colGO.transform, new Vector3(29f,   3.3f, 0));

        BuildLevelEnd(new Vector3(47f, -2f, 0), "Level3");

        // 4 ennemis — niveau 2
        EnemyBuilder.Build();
        EnemyBuilder.PlaceEnemiesAt(new Vector3[]
        {
            new Vector3(-4f,  -0.6f, 0f),
            new Vector3( 2f,   0.8f, 0f),
            new Vector3( 8f,   1.8f, 0f),
            new Vector3(14f,   0.3f, 0f),
        });

        BuildLightingLevel2();

        // Bandes cinématiques (letterbox + vignette)
        CinematicBuilder.EnsureCinematicInScene();

        if (GameObject.Find("DramaticZoom") == null)
            new GameObject("DramaticZoom").AddComponent<DramaticZoom>();

        if (GameObject.Find("EventSystem") == null)
            new GameObject("EventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>();

        const string path = "Assets/Scenes/Level2.unity";
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        Debug.Log("[GSB] Level2 sauvegardé → " + path);
    }

    private static void BuildLightingLevel2()
    {
        var root = new GameObject("Lighting");

        // Lumière globale faible — ambiance grotte
        var globalGO = new GameObject("GlobalLight");
        globalGO.transform.SetParent(root.transform);
        var gl = globalGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 0.35f;
        gl.color     = new Color(0.55f, 0.65f, 0.90f);

        // Cristaux luminescents (accent bleu-violet)
        Vector3[] crystalPos = {
            new Vector3(0f, 2f, 0f), new Vector3(12f, 1f, 0f),
            new Vector3(22f, 2f, 0f), new Vector3(34f, 2f, 0f),
        };
        foreach (var p in crystalPos)
        {
            var cGO = new GameObject("CrystalLight");
            cGO.transform.SetParent(root.transform);
            cGO.transform.position = p;
            var cl = cGO.AddComponent<Light2D>();
            cl.lightType             = Light2D.LightType.Point;
            cl.color                 = new Color(0.4f, 0.55f, 1.0f);
            cl.intensity             = 0.7f;
            cl.pointLightInnerRadius = 0.5f;
            cl.pointLightOuterRadius = 5f;
        }

        // Portail de fin
        var shrineGO = new GameObject("PortalLight");
        shrineGO.transform.SetParent(root.transform);
        shrineGO.transform.position = new Vector3(47f, 1f, 0f);
        var shrine = shrineGO.AddComponent<Light2D>();
        shrine.lightType             = Light2D.LightType.Point;
        shrine.color                 = new Color(0.6f, 1f, 0.7f);
        shrine.intensity             = 0.8f;
        shrine.pointLightInnerRadius = 1f;
        shrine.pointLightOuterRadius = 8f;
    }

    // ── Level 3 : Passage de montagne ─────────────────────────────────────────
    // Hauteurs importantes, vents de plateforme ; 8 ennemis

    [MenuItem("Tools/Build Level 3")]
    public static void BuildLevel3()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        EnsureTileSprite(); EnsureTerrainSprites(); EnsureBackgroundSprite();
        EnsureGroundTileSprite();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.Build();
        var camGO = BuildCamera();
        BuildSwampBackground();      // ← marais (Level 3)
        BuildGameAudio();

        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3( 5f,  -3f,  0), new Vector2(60f, 1f), "Ground");
        // Montée en escalier serré
        MakePlatform(plat.transform, new Vector3(-5f,  -1f,   0), new Vector2(4f,   0.5f));
        MakePlatform(plat.transform, new Vector3( 0f,   0.5f, 0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3( 5f,   2f,   0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3(10f,   3f,   0), new Vector2(2.5f, 0.5f));
        // Descente abrupte avec plateformes flottantes
        MakePlatform(plat.transform, new Vector3(15f,   1.5f, 0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3(19f,  -0.5f, 0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(23f,   1f,   0), new Vector2(3f,   0.5f));
        // Série rapide
        MakePlatform(plat.transform, new Vector3(27f,   2.5f, 0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3(31f,   1f,   0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3(35f,   2.5f, 0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3(42f,  -3f,  0), new Vector2(10f,  1f),  "Ground");

        var player = BuildPlayer();
        WireCamera(camGO.GetComponent<CameraFollow>(), player, -20f, 52f, -8f, 10f);

        BuildHUD();
        { var gmGO3 = new GameObject("GameManager"); gmGO3.AddComponent<GameManager>(); gmGO3.AddComponent<SceneBootstrap>(); }
        BuildCheckpoint(new Vector3(19f, -2f, 0));

        var colGO = new GameObject("Collectibles");
        MakeCollectible(colGO.transform, new Vector3(-5f,  0.3f, 0));
        MakeCollectible(colGO.transform, new Vector3( 0f,  1.8f, 0));
        MakeCollectible(colGO.transform, new Vector3( 5f,  3.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(10f,  4.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(23f,  2.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(35f,  3.8f, 0));

        BuildLevelEnd(new Vector3(47f, -2f, 0), "Level4");

        // Level 3 : 6 RedDemons (remplace les goblins)
        DemonBuilder.PlaceRedDemonsAt(new Vector3[]
        {
            new Vector3(-5f,  -0.2f, 0f),
            new Vector3( 0f,   1.3f, 0f),
            new Vector3( 5f,   2.8f, 0f),
            new Vector3(10f,   3.8f, 0f),
            new Vector3(15f,   2.3f, 0f),
            new Vector3(23f,   1.8f, 0f),
        });

        BuildLightingLevel3();

        // Bandes cinématiques (letterbox + vignette)
        CinematicBuilder.EnsureCinematicInScene();

        if (GameObject.Find("DramaticZoom") == null)
            new GameObject("DramaticZoom").AddComponent<DramaticZoom>();

        if (GameObject.Find("EventSystem") == null)
            new GameObject("EventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>();

        const string path = "Assets/Scenes/Level3.unity";
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        Debug.Log("[GSB] Level3 sauvegardé → " + path);
    }

    private static void BuildLightingLevel3()
    {
        var root = new GameObject("Lighting");

        var globalGO = new GameObject("GlobalLight");
        globalGO.transform.SetParent(root.transform);
        var gl = globalGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 0.55f;
        gl.color     = new Color(0.85f, 0.90f, 1.0f);   // froid, montagne

        var sunGO = new GameObject("SunLight");
        sunGO.transform.SetParent(root.transform);
        sunGO.transform.position = new Vector3(20f, 20f, 0f);
        var sun = sunGO.AddComponent<Light2D>();
        sun.lightType             = Light2D.LightType.Point;
        sun.color                 = new Color(0.95f, 0.98f, 1.0f);
        sun.intensity             = 0.7f;
        sun.pointLightInnerRadius = 3f;
        sun.pointLightOuterRadius = 32f;

        var shrineGO = new GameObject("PortalLight");
        shrineGO.transform.SetParent(root.transform);
        shrineGO.transform.position = new Vector3(47f, 1f, 0f);
        var shrine = shrineGO.AddComponent<Light2D>();
        shrine.lightType             = Light2D.LightType.Point;
        shrine.color                 = new Color(1.0f, 0.85f, 0.4f);
        shrine.intensity             = 0.8f;
        shrine.pointLightInnerRadius = 1f;
        shrine.pointLightOuterRadius = 8f;
    }

    // ── Level 4 : Remparts du château ─────────────────────────────────────────
    // Plateformes étroites, combat dense ; 10 ennemis

    [MenuItem("Tools/Build Level 4")]
    public static void BuildLevel4()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        EnsureTileSprite(); EnsureTerrainSprites(); EnsureBackgroundSprite();
        EnsureGroundTileSprite(); EnsureSwampSprites();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.Build();
        var camGO = BuildCamera();
        BuildSwampBackground();     // ← marais (Level 4 — arbres swamp visibles)
        BuildGameAudio();

        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3( 5f,  -3f,  0), new Vector2(60f, 1f), "Ground");
        // Rempart bas
        MakePlatform(plat.transform, new Vector3(-4f,  -1f,   0), new Vector2(5f,   0.5f));
        MakePlatform(plat.transform, new Vector3( 3f,   0f,   0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3( 7f,   1f,   0), new Vector2(2f,   0.5f));
        // Tour centrale (hautes merlons)
        MakePlatform(plat.transform, new Vector3(12f,   2f,   0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3(16f,   3f,   0), new Vector2(2f,   0.5f));
        MakePlatform(plat.transform, new Vector3(20f,   2f,   0), new Vector2(2f,   0.5f));
        // Descente vers cour intérieure
        MakePlatform(plat.transform, new Vector3(24f,   0.5f, 0), new Vector2(4f,   0.5f));
        MakePlatform(plat.transform, new Vector3(29f,  -1f,   0), new Vector2(3f,   0.5f));
        // Rempart opposé
        MakePlatform(plat.transform, new Vector3(33f,   0.5f, 0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(37f,   2f,   0), new Vector2(2.5f, 0.5f));
        MakePlatform(plat.transform, new Vector3(41f,   0.5f, 0), new Vector2(3f,   0.5f));
        MakePlatform(plat.transform, new Vector3(47f,  -3f,  0), new Vector2(8f,   1f),  "Ground");

        var player = BuildPlayer();
        WireCamera(camGO.GetComponent<CameraFollow>(), player, -20f, 55f, -8f, 10f);

        BuildHUD();
        { var gmGO3 = new GameObject("GameManager"); gmGO3.AddComponent<GameManager>(); gmGO3.AddComponent<SceneBootstrap>(); }
        BuildCheckpoint(new Vector3(24f, -2f, 0));

        var colGO = new GameObject("Collectibles");
        MakeCollectible(colGO.transform, new Vector3(-4f,  0.3f, 0));
        MakeCollectible(colGO.transform, new Vector3( 7f,  2.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(12f,  3.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(16f,  4.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(20f,  3.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(29f,  0.3f, 0));
        MakeCollectible(colGO.transform, new Vector3(37f,  3.3f, 0));

        BuildLevelEnd(new Vector3(51f, -2f, 0), "Level5");

        // Level 4 : 8 RedDemons (remplace les goblins)
        DemonBuilder.PlaceRedDemonsAt(new Vector3[]
        {
            new Vector3(-4f,  -0.2f, 0f),
            new Vector3( 3f,   0.8f, 0f),
            new Vector3( 7f,   1.8f, 0f),
            new Vector3(12f,   2.8f, 0f),
            new Vector3(16f,   3.8f, 0f),
            new Vector3(20f,   2.8f, 0f),
            new Vector3(24f,   1.3f, 0f),
            new Vector3(29f,  -0.2f, 0f),
        });

        BuildLightingLevel4();

        // Bandes cinématiques (letterbox + vignette)
        CinematicBuilder.EnsureCinematicInScene();

        if (GameObject.Find("DramaticZoom") == null)
            new GameObject("DramaticZoom").AddComponent<DramaticZoom>();

        if (GameObject.Find("EventSystem") == null)
            new GameObject("EventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>();

        const string path = "Assets/Scenes/Level4.unity";
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        Debug.Log("[GSB] Level4 sauvegardé → " + path);
    }

    private static void BuildLightingLevel4()
    {
        var root = new GameObject("Lighting");

        var globalGO = new GameObject("GlobalLight");
        globalGO.transform.SetParent(root.transform);
        var gl = globalGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 0.45f;
        gl.color     = new Color(1.0f, 0.85f, 0.6f);   // crépuscule ambré

        var sunGO = new GameObject("SunLight");
        sunGO.transform.SetParent(root.transform);
        sunGO.transform.position = new Vector3(25f, 15f, 0f);
        var sun = sunGO.AddComponent<Light2D>();
        sun.lightType             = Light2D.LightType.Point;
        sun.color                 = new Color(1.0f, 0.7f, 0.3f);
        sun.intensity             = 0.65f;
        sun.pointLightInnerRadius = 4f;
        sun.pointLightOuterRadius = 35f;

        // Torches de rempart
        foreach (var p in new Vector3[] {
            new Vector3(-2f, 0.8f, 0f), new Vector3(8f, 2f, 0f),
            new Vector3(18f, 4f, 0f),   new Vector3(28f, 0.5f, 0f),
            new Vector3(39f, 3f, 0f) })
        {
            var tGO = new GameObject("TorchLight");
            tGO.transform.SetParent(root.transform);
            tGO.transform.position = p;
            var l = tGO.AddComponent<Light2D>();
            l.lightType             = Light2D.LightType.Point;
            l.color                 = new Color(1f, 0.55f, 0.05f);
            l.intensity             = 0.8f;
            l.pointLightInnerRadius = 0.3f;
            l.pointLightOuterRadius = 3.5f;
        }

        var shrineGO = new GameObject("PortalLight");
        shrineGO.transform.SetParent(root.transform);
        shrineGO.transform.position = new Vector3(51f, 1f, 0f);
        var shrine = shrineGO.AddComponent<Light2D>();
        shrine.lightType             = Light2D.LightType.Point;
        shrine.color                 = new Color(0.8f, 0.4f, 1.0f);
        shrine.intensity             = 0.9f;
        shrine.pointLightInnerRadius = 1f;
        shrine.pointLightOuterRadius = 9f;
    }

    // ── Level 5 : Salle du trône — défi final ─────────────────────────────────
    // 12 ennemis, plateformes très espacées → "LevelEnd" → EndScreen

    [MenuItem("Tools/Build Level 5")]
    public static void BuildLevel5()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        EnsureTileSprite(); EnsureTerrainSprites(); EnsureBackgroundSprite();
        EnsureGroundTileSprite();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.Build();
        var camGO = BuildCamera();
        BuildThroneBackground();     // ← salle du trône rouge/or (spécifique Level 5)
        BuildGameAudio();

        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3( 5f,  -3f,  0), new Vector2(60f, 1f), "Ground");
        // Gauntlet : escalier difficile
        MakePlatform(plat.transform, new Vector3(-6f,  -1f,   0), new Vector2(3f,  0.5f));
        MakePlatform(plat.transform, new Vector3(-1f,   0.5f, 0), new Vector2(2.5f,0.5f));
        MakePlatform(plat.transform, new Vector3( 4f,   2f,   0), new Vector2(2f,  0.5f));
        MakePlatform(plat.transform, new Vector3( 9f,   3.5f, 0), new Vector2(2f,  0.5f));
        // Pont étroit central
        MakePlatform(plat.transform, new Vector3(14f,   2f,   0), new Vector2(6f,  0.5f));
        // Gauntlet final : séquence rapide
        MakePlatform(plat.transform, new Vector3(22f,   0.5f, 0), new Vector2(2f,  0.5f));
        MakePlatform(plat.transform, new Vector3(26f,   2f,   0), new Vector2(2f,  0.5f));
        MakePlatform(plat.transform, new Vector3(30f,   3f,   0), new Vector2(2f,  0.5f));
        MakePlatform(plat.transform, new Vector3(34f,   1.5f, 0), new Vector2(2f,  0.5f));
        MakePlatform(plat.transform, new Vector3(38f,   3f,   0), new Vector2(2.5f,0.5f));
        // Estrade finale (trône)
        MakePlatform(plat.transform, new Vector3(44f,   0f,   0), new Vector2(8f,  0.5f));
        MakePlatform(plat.transform, new Vector3(50f,  -3f,  0), new Vector2(8f,  1f),  "Ground");

        var player = BuildPlayer();
        WireCamera(camGO.GetComponent<CameraFollow>(), player, -20f, 58f, -8f, 11f);

        BuildHUD();
        { var gmGO3 = new GameObject("GameManager"); gmGO3.AddComponent<GameManager>(); gmGO3.AddComponent<SceneBootstrap>(); }
        BuildCheckpoint(new Vector3(14f, 1f, 0));

        var colGO = new GameObject("Collectibles");
        MakeCollectible(colGO.transform, new Vector3(-6f,  0.3f,  0));
        MakeCollectible(colGO.transform, new Vector3(-1f,  1.8f,  0));
        MakeCollectible(colGO.transform, new Vector3( 4f,  3.3f,  0));
        MakeCollectible(colGO.transform, new Vector3( 9f,  4.8f,  0));
        MakeCollectible(colGO.transform, new Vector3(14f,  3.3f,  0));
        MakeCollectible(colGO.transform, new Vector3(26f,  3.3f,  0));
        MakeCollectible(colGO.transform, new Vector3(30f,  4.3f,  0));
        MakeCollectible(colGO.transform, new Vector3(38f,  4.3f,  0));

        BuildLevelEnd(new Vector3(54f, -2f, 0), "EndScreen");

        // Level 5 : 10 TheDarkRedOne — boss final (remplace les goblins)
        DemonBuilder.PlaceDarkRedOnesAt(new Vector3[]
        {
            new Vector3(-6f,  -0.2f, 0f),
            new Vector3(-1f,   1.3f, 0f),
            new Vector3( 4f,   2.8f, 0f),
            new Vector3( 9f,   4.3f, 0f),
            new Vector3(14f,   2.8f, 0f),
            new Vector3(16f,   2.8f, 0f),  // 2 sur le pont
            new Vector3(18f,   2.8f, 0f),
            new Vector3(22f,   1.3f, 0f),
            new Vector3(26f,   2.8f, 0f),
            new Vector3(30f,   3.8f, 0f),
        });

        BuildLightingLevel5();

        // Bandes cinématiques (letterbox + vignette)
        CinematicBuilder.EnsureCinematicInScene();

        if (GameObject.Find("DramaticZoom") == null)
            new GameObject("DramaticZoom").AddComponent<DramaticZoom>();

        if (GameObject.Find("EventSystem") == null)
            new GameObject("EventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>();

        const string path = "Assets/Scenes/Level5.unity";
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        Debug.Log("[GSB] Level5 sauvegardé → " + path);
    }

    private static void BuildLightingLevel5()
    {
        var root = new GameObject("Lighting");

        // Ambiance trône : rouge sombre et doré — plus éclairé
        var globalGO = new GameObject("GlobalLight");
        globalGO.transform.SetParent(root.transform);
        var gl = globalGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 0.62f;   // augmenté (0.30 → 0.62) — niveau 5 plus lisible
        gl.color     = new Color(0.95f, 0.60f, 0.35f);

        // Trône en feu au fond
        var throneGO = new GameObject("ThroneLight");
        throneGO.transform.SetParent(root.transform);
        throneGO.transform.position = new Vector3(44f, 3f, 0f);
        var throne = throneGO.AddComponent<Light2D>();
        throne.lightType             = Light2D.LightType.Point;
        throne.color                 = new Color(1.0f, 0.4f, 0.1f);
        throne.intensity             = 1.0f;
        throne.pointLightInnerRadius = 2f;
        throne.pointLightOuterRadius = 14f;

        // Colonnes lumineuses
        foreach (var p in new Vector3[] {
            new Vector3(0f, 4f, 0f), new Vector3(10f, 4f, 0f),
            new Vector3(20f, 4f, 0f), new Vector3(30f, 4f, 0f) })
        {
            var cGO = new GameObject("ColumnLight");
            cGO.transform.SetParent(root.transform);
            cGO.transform.position = p;
            var cl = cGO.AddComponent<Light2D>();
            cl.lightType             = Light2D.LightType.Point;
            cl.color                 = new Color(1.0f, 0.80f, 0.35f);
            cl.intensity             = 0.85f;   // colonnes plus lumineuses
            cl.pointLightInnerRadius = 0.5f;
            cl.pointLightOuterRadius = 6.0f;
        }

        // Portail victoire
        var shrineGO = new GameObject("VictoryLight");
        shrineGO.transform.SetParent(root.transform);
        shrineGO.transform.position = new Vector3(54f, 1f, 0f);
        var shrine = shrineGO.AddComponent<Light2D>();
        shrine.lightType             = Light2D.LightType.Point;
        shrine.color                 = new Color(1.0f, 1.0f, 0.5f);
        shrine.intensity             = 1.1f;
        shrine.pointLightInnerRadius = 1.5f;
        shrine.pointLightOuterRadius = 10f;
    }

    // ── Helper : câbler CameraFollow ──────────────────────────────────────────

    private static void WireCamera(CameraFollow cf, GameObject player,
                                    float minX, float maxX, float minY, float maxY)
    {
        if (cf == null) return;
        var so = new SerializedObject(cf);
        var tp  = so.FindProperty("target");
        var mnx = so.FindProperty("minX");
        var mxx = so.FindProperty("maxX");
        var mny = so.FindProperty("minY");
        var mxy = so.FindProperty("maxY");
        if (tp  != null) tp.objectReferenceValue = player.transform;
        if (mnx != null) mnx.floatValue = minX;
        if (mxx != null) mxx.floatValue = maxX;
        if (mny != null) mny.floatValue = minY;
        if (mxy != null) mxy.floatValue = maxY;
        so.ApplyModifiedProperties();
    }

    // ── Niveau Tutorial ────────────────────────────────────────────────────────

    /// <summary>
    /// Construit la scène Tutorial.unity :
    ///   - Fond marais (même background que le Main Menu)
    ///   - Sol plat
    ///   - Panneau flottant par commande (déplacer, accroupir, sauter, dash, attaque, combat)
    ///   - Portail de sortie → GameScene
    /// </summary>
    [MenuItem("Tools/Build Tutorial Level")]
    public static void BuildTutorial()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Assets joueur
        EnsureTileSprite();
        EnsureTerrainSprites();
        EnsureSwampSprites();
        EnsurePlayerSpritesheets();
        AnimatorBuilder.EnsureClips();
        foreach (var c in Clips)
            PopulateClip(c.anim, c.sheet, c.loop);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        AnimatorBuilder.Build();

        // Caméra + fond marais
        var camGO = BuildCamera();
        BuildSwampBackground();
        BuildGameAudio();

        // Éclairage rouge (identique au Main Menu)
        var lightRoot = new GameObject("Lighting");
        var glGO      = new GameObject("GlobalLight");
        glGO.transform.SetParent(lightRoot.transform);
        var gl = glGO.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.intensity = 1.4f;
        gl.color     = new Color(1f, 0.12f, 0.12f);

        // Sol unique long — le joueur marche de gauche à droite
        var plat = new GameObject("Platforms");
        MakePlatform(plat.transform, new Vector3(15f, -3f, 0), new Vector2(54f, 1f), "Ground");

        // Joueur (position par défaut x=-8, y=-1.3)
        var player = BuildPlayer();
        WireCamera(camGO.GetComponent<CameraFollow>(), player, -12f, 42f, -6f, 5f);

        BuildHUD();
        { var gmGO3 = new GameObject("GameManager"); gmGO3.AddComponent<GameManager>(); gmGO3.AddComponent<SceneBootstrap>(); }

        // ── Panneaux de tutoriel ──────────────────────────────────────────────
        float panelY = 0.8f;
        MakeTutorialHint(new Vector3( 0f, panelY, 0f),
            "← → / A D",   "Se déplacer");
        MakeTutorialHint(new Vector3( 6f, panelY, 0f),
            "S  /  ↓",     "S'accroupir");
        MakeTutorialHint(new Vector3(12f, panelY, 0f),
            "Espace",       "Sauter");
        MakeTutorialHint(new Vector3(18f, panelY, 0f),
            "Shift",        "Dash rapide\nQ = Dash Spécial");
        MakeTutorialHint(new Vector3(24f, panelY, 0f),
            "F  /  Clic G.",    "Attaquer\nG / Clic D. = 2ème attaque");
        MakeTutorialHint(new Vector3(30f, panelY, 0f),
            "Maintenir  E", "Mode Combat");

        // Portail de sortie vers GameScene
        BuildLevelEnd(new Vector3(38f, -2.5f, 0), "GameScene");

        // EventSystem
        if (GameObject.Find("EventSystem") == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        const string path = "Assets/Scenes/Tutorial.unity";
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.Refresh();
        Debug.Log("[GSB] Tutorial sauvegardé → " + path);
        EditorUtility.DisplayDialog("Tutorial créé !",
            "✓ Sol plat + 6 panneaux de commandes\n" +
            "✓ Fond marais + lumières rouges\n" +
            "✓ Portail de sortie → GameScene\n\n" +
            "Pense à lancer Tools > Register All Scenes in Build Settings\n" +
            "pour mettre à jour l'ordre des scènes.", "OK");
    }

    /// <summary>Crée un panneau flottant avec une touche (doré) et une description (blanc).</summary>
    private static void MakeTutorialHint(Vector3 worldPos, string keyText, string descText)
    {
        // Fond opaque semi-transparent (tuile blanche teintée)
        var tile = LoadTile();
        if (tile != null)
        {
            var bg  = new GameObject("HintBG");
            bg.transform.position   = worldPos;
            bg.transform.localScale = new Vector3(4.2f, 2.2f, 1f);
            var sr = bg.AddComponent<SpriteRenderer>();
            sr.sprite           = tile;
            sr.sortingLayerName = "front";
            sr.sortingOrder     = 7;
            sr.color            = new Color(0.04f, 0.04f, 0.10f, 0.88f);
        }

        // Bordure fine (tuile blanche teintée rouge)
        if (tile != null)
        {
            var border  = new GameObject("HintBorder");
            border.transform.position   = worldPos;
            border.transform.localScale = new Vector3(4.3f, 2.3f, 1f);
            var sr2 = border.AddComponent<SpriteRenderer>();
            sr2.sprite           = tile;
            sr2.sortingLayerName = "front";
            sr2.sortingOrder     = 6;
            sr2.color            = new Color(0.85f, 0.10f, 0.10f, 0.70f);
        }

        // Canvas WorldSpace contenant les textes
        var canvasGO = new GameObject("HintCanvas");
        canvasGO.transform.position   = worldPos;
        canvasGO.transform.localScale = new Vector3(0.012f, 0.012f, 1f);
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode     = RenderMode.WorldSpace;
        canvas.sortingLayerName = "front";
        canvas.sortingOrder   = 10;
        canvasGO.AddComponent<GraphicRaycaster>();

        var rt = canvasGO.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(320f, 170f);

        // Touche (haut, doré)
        MakeHintLabel(canvasGO.transform, keyText,
            new Vector2(0f, 32f), new Vector2(300f, 56f),
            32f, FontStyles.Bold, new Color(0.95f, 0.82f, 0.35f));

        // Séparateur
        var sep = new GameObject("Sep");
        sep.transform.SetParent(canvasGO.transform, false);
        var sepRT = sep.AddComponent<RectTransform>();
        sepRT.anchorMin = sepRT.anchorMax = sepRT.pivot = new Vector2(0.5f, 0.5f);
        sepRT.anchoredPosition = new Vector2(0f, 6f);
        sepRT.sizeDelta        = new Vector2(270f, 2f);
        var sepImg = sep.AddComponent<Image>();
        sepImg.color         = new Color(0.80f, 0.10f, 0.10f, 0.75f);
        sepImg.raycastTarget = false;

        // Description (bas, blanc)
        MakeHintLabel(canvasGO.transform, descText,
            new Vector2(0f, -38f), new Vector2(300f, 70f),
            18f, FontStyles.Normal, new Color(0.90f, 0.90f, 0.90f));
    }

    private static void MakeHintLabel(Transform parent, string text,
        Vector2 pos, Vector2 size, float fontSize, FontStyles style, Color color)
    {
        var go = new GameObject("Lbl");
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta        = size;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text             = text;
        tmp.fontSize         = fontSize;
        tmp.fontStyle        = style;
        tmp.alignment        = TextAlignmentOptions.Center;
        tmp.color            = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
    }

    // ── Enregistrement Build Settings ────────────────────────────────────────

    [MenuItem("Tools/Register All Scenes in Build Settings")]
    public static void RegisterAllScenes()
    {
        var scenePaths = new[]
        {
            "Assets/Scenes/Main Menu.unity",   // index 0 → première scène au lancement
            "Assets/Scenes/Tutorial.unity",    // index 1 → niveau introductif
            "Assets/Scenes/GameScene.unity",
            "Assets/Scenes/Level2.unity",
            "Assets/Scenes/Level3.unity",
            "Assets/Scenes/Level4.unity",
            "Assets/Scenes/Level5.unity",
            "Assets/Scenes/EndScreen.unity",
        };

        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        foreach (var sp in scenePaths)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(sp) != null)
                scenes.Add(new EditorBuildSettingsScene(sp, true));
            else
                Debug.LogWarning($"[GSB] Scène absente (ignorée) : {sp}");
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[GSB] Build Settings : {scenes.Count} scène(s) enregistrée(s).");
    }
}

