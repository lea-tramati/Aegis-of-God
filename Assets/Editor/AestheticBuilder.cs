using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using System.IO;
using System.Linq;
using TMPro;

/// <summary>
/// Tools > Apply Aegis Aesthetic — Japanese Dark Fantasy
///
/// Applique d'un clic la palette chromatique complète à la scène active :
///
///   ① Plateformes      → pierre sombre #3d2a18 (chaud, pas trop noir)
///   ② Lumière globale  → ambre japonais (0.92, 0.82, 0.62), intensité 0.55
///   ③ Fond caméra      → encre nuit #0e0c09
///   ④ Joueur           → teinte ombre jade-violet + PlayerVisualFX (dash trail, foot dust, aura)
///   ⑤ Neige blanche    → SnowParticles ajouté à la scène (remplace sakura)
///   ⑥ Fonds de niveau  → teinture des couches parallax selon la palette
///
/// Répétable sans doublon. Marque la scène dirty → Ctrl+S requis après.
/// </summary>
public static class AestheticBuilder
{
    // ── Palette Kage No Hana — Version 2 : fond cramoisie + neige + kanji blancs ──

    // #4E0810 = R:78 G:8 B:16
    static readonly Color CrimsonPlat   = new Color(0.306f, 0.031f, 0.063f); // plateformes
    static readonly Color CrimsonGround = new Color(0.18f,  0.016f, 0.032f); // sol (plus sombre)
    // #8C0A14 = R:140 G:10 B:20
    static readonly Color CrimsonBg    = new Color(0.549f, 0.039f, 0.078f); // fond / ciel
    static readonly Color JadeTint     = new Color(0.870f, 0.840f, 0.960f); // teinte joueur
    static readonly Color AmbLight     = new Color(0.920f, 0.820f, 0.620f); // lumière ambre

    // Noms de toutes les scènes du projet (pour "Apply to All Levels")
    private static readonly string[] AllScenePaths =
    {
        "Assets/Scenes/Main Menu.unity",
        "Assets/Scenes/GameScene.unity",
        "Assets/Scenes/Level2.unity",
        "Assets/Scenes/Level3.unity",
        "Assets/Scenes/Level4.unity",
        "Assets/Scenes/Level5.unity",
        "Assets/Scenes/EndScreen.unity",
    };

    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Apply Aegis Aesthetic — Japanese Dark Fantasy")]
    public static void ApplyAesthetic()
    {
        ApplyAestheticToActiveScene();
    }

    /// <summary>Applique l'esthétique à la scène courante.</summary>
    public static void ApplyAestheticToActiveScene()
    {
        FixMissingScripts();            // ① scripts manquants
        FixBackgroundAnimators();       // ② Animators invalides sur fonds
        RemoveBeatReactivePlatforms();  // ③ supprime BeatReactivePlatform + applique #4E0810
        ApplyPlatformColors();          // ④ couleurs des autres plateformes / sol
        ApplyGlobalLighting();          // ⑤ lumière ambre
        ApplyCameraBackground();        // ⑥ fond caméra cramoisie #8C0A14
        ApplyPlayerAesthetic();         // ⑦ teinte joueur + PlayerVisualFX
        EnsureSnowParticles();          // ⑧ neige blanche (remplace sakura)
        PaintCrimsonBackground();       // ⑨ fond uni cramoisie #8C0A14 sur tous les sprites de fond
        RemoveKanjiEffects();           // ⑩ nettoyer les anciens kanji permanents (KanjiDecorator + KanjiRain)

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[AestheticBuilder] ✓ Palette cramoisie + neige appliqués. Ctrl+S pour sauvegarder.");
    }

    /// <summary>
    /// Applique l'esthétique à TOUS les niveaux du projet en sequence.
    /// Ouvre chaque scène, applique, sauvegarde, puis revient à la scène d'origine.
    /// </summary>
    [MenuItem("Tools/Aegis — Apply to ALL Levels (batch)")]
    public static void ApplyToAllLevels()
    {
        var originalScene = EditorSceneManager.GetActiveScene().path;

        foreach (var path in AllScenePaths)
        {
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning($"[AestheticBuilder] Scène absente (ignorée) : {path}");
                continue;
            }

            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(path);
            ApplyAestheticToActiveScene();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[AestheticBuilder] ✓ {path} traité.");
        }

        // Revenir à la scène d'origine si elle existe encore
        if (!string.IsNullOrEmpty(originalScene) && System.IO.File.Exists(originalScene))
            EditorSceneManager.OpenScene(originalScene);

        Debug.Log("[AestheticBuilder] ✓ Tous les niveaux mis à jour.");
    }

    // ── ③ Supprimer BeatReactivePlatform + appliquer #4E0810 ─────────────────

    [MenuItem("Tools/Aegis — Remove Beat Reactive Platforms")]
    public static void RemoveBeatReactivePlatforms()
    {
        int removed = 0, colored = 0;
#if UNITY_6000_0_OR_NEWER
        var allBRPs = Object.FindObjectsByType<BeatReactivePlatform>(FindObjectsInactive.Include);
#else
        var allBRPs = Object.FindObjectsOfType<BeatReactivePlatform>(true);
#endif
        foreach (var brp in allBRPs)
        {
            // Appliquer la couleur cramoisie avant de supprimer
            var sr = brp.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = brp.CompareTag("Ground") ? CrimsonGround : CrimsonPlat;
                EditorUtility.SetDirty(sr);
                colored++;
            }
            EditorUtility.SetDirty(brp.gameObject);
            Object.DestroyImmediate(brp);
            removed++;
        }
        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[AestheticBuilder] {removed} BeatReactivePlatform(s) supprimé(s), {colored} colorés #4E0810.");
        }
        else
            Debug.Log("[AestheticBuilder] Aucun BeatReactivePlatform dans cette scène.");
    }

    // ── ④ Plateformes → cramoisie #4E0810 ────────────────────────────────────

    static void ApplyPlatformColors()
    {
        var root = GameObject.Find("Platforms");
        if (root == null) return;  // silencieux si absent (tous niveaux n'ont pas Platforms)

        int n = 0;
        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>())
        {
            // Les sols (tag Ground) sont plus sombres
            sr.color = sr.gameObject.CompareTag("Ground") ? CrimsonGround : CrimsonPlat;
            EditorUtility.SetDirty(sr);
            n++;
        }
        if (n > 0) Debug.Log($"[AestheticBuilder] {n} plateformes/sols → cramoisie #4E0810.");
    }

    // ── ② Lumière globale → ambre japonais ───────────────────────────────────

    static void ApplyGlobalLighting()
    {
#if UNITY_6000_0_OR_NEWER
        var lights = Object.FindObjectsByType<Light2D>();
#else
        var lights = Object.FindObjectsOfType<Light2D>();
#endif
        bool foundGlobal = false;
        foreach (var l in lights)
        {
            if (l.lightType != Light2D.LightType.Global) continue;

            if (foundGlobal)
            {
                // Doublon → éteindre (ne pas supprimer, ça pourrait casser des références)
                l.intensity = 0f;
                EditorUtility.SetDirty(l);
                continue;
            }
            foundGlobal  = true;
            l.color      = AmbLight;
            l.intensity  = 0.55f;
            EditorUtility.SetDirty(l);
        }

        if (!foundGlobal)
        {
            var go = new GameObject("GlobalLight_Aegis");
            var l  = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Global;
            l.color     = AmbLight;
            l.intensity = 0.55f;
            Debug.Log("[AestheticBuilder] GlobalLight créé (aucun trouvé dans la scène).");
        }
        Debug.Log("[AestheticBuilder] Lumière globale → ambre 0.55 (#ebd19e).");
    }

    // ── ⑥ Caméra → cramoisie #8C0A14 ─────────────────────────────────────────

    static void ApplyCameraBackground()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[AestheticBuilder] Camera.main introuvable.");
            return;
        }
        cam.backgroundColor = CrimsonBg;
        EditorUtility.SetDirty(cam);
        Debug.Log("[AestheticBuilder] Fond caméra → cramoisie (#8C0A14).");
    }

    // ── ⑨ Peindre tous les sprites de fond en cramoisie #8C0A14 ──────────────

    static void PaintCrimsonBackground()
    {
        int n = 0;

        // Chercher le root des fonds parallax
        var parallaxRoot = GameObject.Find("ParallaxLayers");
        if (parallaxRoot != null)
        {
            foreach (var sr in parallaxRoot.GetComponentsInChildren<SpriteRenderer>())
            {
                sr.color = CrimsonBg;
                EditorUtility.SetDirty(sr);
                n++;
            }
        }

        // Chercher aussi les objets nommés Background, SkyBase, Sky, BG*
#if UNITY_6000_0_OR_NEWER
        foreach (var go in Object.FindObjectsByType<GameObject>())
#else
        foreach (var go in Object.FindObjectsOfType<GameObject>())
#endif
        {
            string name = go.name;
            bool isBg = name.Contains("SkyBase") || name.Contains("Sky")
                     || name.Contains("Background") || name.StartsWith("BG");
            if (!isBg) continue;

            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) continue;

            sr.color = CrimsonBg;
            EditorUtility.SetDirty(sr);
            n++;
        }

        if (n > 0) Debug.Log($"[AestheticBuilder] {n} sprite(s) de fond → cramoisie #8C0A14.");
    }

    // ── ④ Joueur → teinte ombre + FX ─────────────────────────────────────────

    static void ApplyPlayerAesthetic()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            Debug.LogWarning("[AestheticBuilder] Joueur introuvable (tag 'Player').");
            return;
        }

        // Teinte SpriteRenderer : ombre jade-violet très légère
        var sr = player.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = JadeTint;
            EditorUtility.SetDirty(sr);
        }

        // Ajouter PlayerVisualFX si absent
        if (player.GetComponent<PlayerVisualFX>() == null)
        {
            player.AddComponent<PlayerVisualFX>();
            EditorUtility.SetDirty(player);
            Debug.Log("[AestheticBuilder] PlayerVisualFX ajouté au joueur (dash trail, foot dust, idle aura).");
        }
        else
        {
            Debug.Log("[AestheticBuilder] PlayerVisualFX déjà présent.");
        }
    }

    // ── ⑧ Neige blanche (remplace SakuraParticles) ───────────────────────────

    static void EnsureSnowParticles()
    {
        // Supprimer l'ancien SakuraParticles s'il existe
        var old = GameObject.Find("SakuraParticles");
        if (old != null) { Object.DestroyImmediate(old); Debug.Log("[AestheticBuilder] SakuraParticles supprimé."); }

        if (GameObject.Find("SnowParticles") != null)
        {
            Debug.Log("[AestheticBuilder] SnowParticles déjà présent.");
            return;
        }
        var go = new GameObject("SnowParticles");
        go.transform.position = new Vector3(0f, 8f, 0f);
        go.AddComponent<SnowParticles>();
        EditorUtility.SetDirty(go);
        Debug.Log("[AestheticBuilder] SnowParticles créé (neige blanche, suit la caméra).");
    }

    // ── (ancienne TintParallaxLayers — remplacée par PaintCrimsonBackground) ──
    // Laissée vide pour éviter les appels fantômes depuis d'anciens scripts.
    static void TintParallaxLayers() { /* remplacé par PaintCrimsonBackground() */ }

    // ── ⑨ Suppression des scripts manquants (MonoBehaviour null) ──────────────

    /// <summary>
    /// Parcourt tous les GameObjects de la scène et supprime les composants
    /// MonoBehaviour dont le script source est manquant ("Unknown" dans l'Inspector).
    /// Cause : scripts supprimés ou renommés dont la référence reste dans la scène.
    /// </summary>
    [MenuItem("Tools/Aegis — Fix Missing Scripts")]
    public static void FixMissingScripts()
    {
        int total = 0;
#if UNITY_6000_0_OR_NEWER
        var allGOs = Object.FindObjectsByType<GameObject>();
#else
        var allGOs = Object.FindObjectsOfType<GameObject>();
#endif
        foreach (var go in allGOs)
        {
            int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            if (removed > 0)
            {
                EditorUtility.SetDirty(go);
                total += removed;
            }
        }

        if (total > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[AestheticBuilder] {total} script(s) manquant(s) supprimé(s). Ctrl+S pour sauvegarder.");
        }
        else
        {
            Debug.Log("[AestheticBuilder] Aucun script manquant trouvé.");
        }
    }

    // ── ⑩ Correction des Animator Controllers invalides sur les fonds ─────────

    /// <summary>
    /// Les couches de fond parallax (Layer_0004_Lights_0, etc.) ont parfois
    /// un composant Animator avec un contrôleur invalide ou absent.
    /// Cette méthode retire les Animator components de tous les objets fils
    /// de "ParallaxLayers" (ils n'ont pas besoin d'animation).
    /// </summary>
    [MenuItem("Tools/Aegis — Fix Background Animators")]
    public static void FixBackgroundAnimators()
    {
        var root = GameObject.Find("ParallaxLayers");
        if (root == null)
        {
            // Essayer de trouver les objets par préfixe de nom
            int n = 0;
#if UNITY_6000_0_OR_NEWER
            foreach (var go in Object.FindObjectsByType<GameObject>())
#else
            foreach (var go in Object.FindObjectsOfType<GameObject>())
#endif
            {
                if (!go.name.StartsWith("Layer_") && !go.name.StartsWith("BG")
                    && !go.name.StartsWith("Lights")) continue;

                var anim = go.GetComponent<Animator>();
                if (anim == null) continue;

                // Contrôleur null ou invalide → retirer le composant
                if (anim.runtimeAnimatorController == null)
                {
                    Object.DestroyImmediate(anim);
                    EditorUtility.SetDirty(go);
                    n++;
                }
            }
            if (n > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[AestheticBuilder] {n} Animator(s) invalide(s) retiré(s) des couches de fond.");
            }
            return;
        }

        int count = 0;
        foreach (var anim in root.GetComponentsInChildren<Animator>(includeInactive: true))
        {
            if (anim.runtimeAnimatorController != null) continue;
            var go = anim.gameObject;
            Object.DestroyImmediate(anim);
            EditorUtility.SetDirty(go);
            count++;
        }

        if (count > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[AestheticBuilder] {count} Animator(s) invalide(s) retiré(s) de ParallaxLayers.");
        }
        else
        {
            Debug.Log("[AestheticBuilder] Pas d'Animator invalide dans ParallaxLayers.");
        }
    }

    // ── ⑩ Nettoyage des kanji permanents ─────────────────────────────────────

    /// <summary>
    /// Supprime les anciens effets kanji permanents (KanjiDecorator + KanjiRain)
    /// qui ont été remplacés par PlatformKanjiBurst (kanji réactifs à l'atterrissage).
    /// </summary>
    [MenuItem("Tools/Aegis — Remove Kanji Effects (cleanup)")]
    public static void RemoveKanjiEffects()
    {
        int removed = 0;

        // Supprimer par nom de GameObject
        foreach (var name in new[] { "KanjiDecoration", "KanjiRain" })
        {
            var go = GameObject.Find(name);
            if (go != null) { Object.DestroyImmediate(go); removed++; }
        }

        // Supprimer par composant (robustesse si renommé)
        foreach (var kd in Object.FindObjectsByType<KanjiDecorator>(FindObjectsInactive.Include))
        { Object.DestroyImmediate(kd.gameObject); removed++; }

        foreach (var kr in Object.FindObjectsByType<KanjiRain>(FindObjectsInactive.Include))
        { Object.DestroyImmediate(kr.gameObject); removed++; }

        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[AestheticBuilder] {removed} effet(s) kanji permanents supprimés " +
                      "(remplacés par PlatformKanjiBurst sur le joueur).");
        }
        else
        {
            Debug.Log("[AestheticBuilder] Aucun effet kanji permanent trouvé dans cette scène.");
        }
    }

    // ── ⑨ Composition typographique japonaise (poster) ───────────────────────

    /// <summary>
    /// Crée le GO KanjiDecorator avec la composition de grands kanji en arrière-plan.
    /// Si une police japonaise TMP est trouvée dans le projet, elle est assignée.
    /// </summary>
    static void EnsureKanjiDecoration()
    {
        if (GameObject.Find("KanjiDecoration") != null)
        {
            Debug.Log("[AestheticBuilder] KanjiDecoration déjà présent.");
            return;
        }

        var go   = new GameObject("KanjiDecoration");
        var comp = go.AddComponent<KanjiDecorator>();

        var font = FindJapaneseFont();
        if (font != null)
        {
            comp.kanjiFont = font;
            var so   = new SerializedObject(comp);
            var prop = so.FindProperty("kanjiFont");
            if (prop != null) { prop.objectReferenceValue = font; so.ApplyModifiedProperties(); }
            Debug.Log($"[AestheticBuilder] KanjiDecoration — police japonaise : {font.name}");
        }
        else
        {
            PrintFontInstructions();
        }

        EditorUtility.SetDirty(go);
        Debug.Log("[AestheticBuilder] KanjiDecoration créé (composition poster japonais).");
    }

    // ── ⑩ Pluie de kanji d'encre ─────────────────────────────────────────────

    /// <summary>
    /// Crée le GO KanjiRain avec un pool de kanji tombant lentement.
    /// </summary>
    static void EnsureKanjiRain()
    {
        if (GameObject.Find("KanjiRain") != null)
        {
            Debug.Log("[AestheticBuilder] KanjiRain déjà présent.");
            return;
        }

        var go   = new GameObject("KanjiRain");
        var comp = go.AddComponent<KanjiRain>();

        var font = FindJapaneseFont();
        if (font != null)
        {
            comp.kanjiFont = font;
            var so   = new SerializedObject(comp);
            var prop = so.FindProperty("kanjiFont");
            if (prop != null) { prop.objectReferenceValue = font; so.ApplyModifiedProperties(); }
        }

        EditorUtility.SetDirty(go);
        Debug.Log("[AestheticBuilder] KanjiRain créé (pluie d'encre, 18 kanji en pool).");
    }

    // ── Recherche de police japonaise dans le projet ──────────────────────────

    /// <summary>
    /// Cherche un TMP Font Asset avec support japonais dans Assets/.
    /// Mots-clés : noto, jp, gothic, mincho, meiryo, yu, japanese, kanji.
    /// </summary>
    static TMP_FontAsset FindJapaneseFont()
    {
        var guids    = AssetDatabase.FindAssets("t:TMP_FontAsset");
        var keywords = new[] { "noto", "jp", "gothic", "mincho", "meiryo", "yu", "japanese", "kanji", "hiragana" };

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid).ToLower();
            if (keywords.Any(kw => path.Contains(kw)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                                AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
        }
        return null;
    }

    /// <summary>Affiche dans la console le guide d'installation de la police japonaise.</summary>
    static void PrintFontInstructions()
    {
        Debug.LogWarning(
            "[AestheticBuilder] ⚠ Aucune police japonaise TMP trouvée.\n\n" +
            "GUIDE D'INSTALLATION (5 minutes) :\n" +
            "① fonts.google.com → cherche « Noto Serif JP » → Download family\n" +
            "② Copie NotoSerifJP-Regular.ttf dans Assets/Fonts/\n" +
            "③ Dans Unity : Window > TextMeshPro > Font Asset Creator\n" +
            "④ Source Font File : NotoSerifJP-Regular\n" +
            "⑤ Sampling Point Size : 36   |   Atlas : 2048×2048\n" +
            "⑥ Character Set : Custom Characters → colle ces caractères :\n" +
            "   神盾影道光闇魂剣風炎月星水天地武力霧間美のを曲者\n" +
            "⑦ Generate Font Atlas → Save\n" +
            "⑧ Relance Tools > Apply Aegis Aesthetic (la police sera trouvée auto.)\n\n" +
            "Sans police : les kanji s'affichent comme □ — le jeu fonctionne quand même.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Menus séparés
    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Aegis — Recolor Platforms Only (#4E0810)")]
    public static void RecolorPlatformsOnly()
    {
        RemoveBeatReactivePlatforms();
        ApplyPlatformColors();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Aegis — Paint Crimson Background (#8C0A14)")]
    public static void PaintCrimsonBgOnly()
    {
        ApplyCameraBackground();
        PaintCrimsonBackground();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Aegis — Add Snow Particles")]
    public static void AddSnowParticlesOnly()
    {
        EnsureSnowParticles();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Aegis — Add Kanji Decoration (Poster)")]
    public static void AddKanjiDecorationOnly()
    {
        EnsureKanjiDecoration();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Aegis — Add Kanji Rain (Ink)")]
    public static void AddKanjiRainOnly()
    {
        EnsureKanjiRain();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("Tools/Aegis — Font Setup Instructions")]
    public static void ShowFontInstructions()
    {
        PrintFontInstructions();
        Debug.Log("[AestheticBuilder] Instructions affichées dans la console.");
    }

    // ── ★ Auto-installation de la police japonaise depuis Windows ─────────────

    /// <summary>
    /// Installe automatiquement une police japonaise depuis les polices système
    /// Windows (Yu Mincho, MS Mincho, Meiryo) et crée un TMP Font Asset SDF
    /// avec tous les kanji utilisés dans le jeu.
    ///
    /// Aucun téléchargement requis — utilise les polices déjà présentes sur Windows.
    /// À lancer UNE fois, puis relancer Apply Aegis Aesthetic.
    /// </summary>
    [MenuItem("Tools/Aegis — ★ Auto-Install Japanese Font (Yu Mincho)")]
    public static void AutoInstallJapaneseFont()
    {
        // ── 1. Chercher une police japonaise dans les polices système Windows ──
        var candidates = new[]
        {
            (@"C:\Windows\Fonts\yumin.ttf",   "YuMincho"),     // Yu Mincho Regular (belle!)
            (@"C:\Windows\Fonts\yuminl.ttf",  "YuMinchoLight"),// Yu Mincho Light
            (@"C:\Windows\Fonts\yumindb.ttf", "YuMinchoBold"), // Yu Mincho DemiBold
            (@"C:\Windows\Fonts\msgothic.ttc","MSGothic"),     // MS Gothic (fallback)
            (@"C:\Windows\Fonts\meiryo.ttc",  "Meiryo"),       // Meiryo (fallback)
        };

        string srcPath = null, fontName = null;
        foreach (var (path, name) in candidates)
        {
            if (!File.Exists(path)) continue;
            srcPath  = path;
            fontName = name;
            break;
        }

        if (srcPath == null)
        {
            Debug.LogError(
                "[AestheticBuilder] Aucune police japonaise trouvée dans C:\\Windows\\Fonts\\.\n" +
                "Télécharge NotoSerifJP-Regular.ttf depuis fonts.google.com\n" +
                "et place-le dans Assets/Fonts/, puis relance l'outil.");
            return;
        }

        Debug.Log($"[AestheticBuilder] Police trouvée : {srcPath}");

        // ── 2. Copier le .ttf dans Assets/Fonts/ ──────────────────────────────
        const string fontsDir = "Assets/Fonts";
        if (!Directory.Exists(fontsDir)) Directory.CreateDirectory(fontsDir);

        // .ttc → renommer en .ttf pour Unity (Unity gère le premier face d'un TTC)
        string ext     = Path.GetExtension(srcPath).ToLower();
        string destRel = $"{fontsDir}/{fontName}.ttf";
        string destAbs = Path.GetFullPath(destRel);

        if (!File.Exists(destRel))
        {
            File.Copy(srcPath, destAbs);
            Debug.Log($"[AestheticBuilder] Copié → {destRel}");
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // ── 3. Charger la police legacy ───────────────────────────────────────
        var legacyFont = AssetDatabase.LoadAssetAtPath<Font>(destRel);
        if (legacyFont == null)
        {
            Debug.LogError($"[AestheticBuilder] Impossible de charger {destRel}. " +
                           "Assure-toi que le fichier est bien dans Assets/Fonts/.");
            return;
        }

        // ── 4. Créer le TMP Font Asset (SDF, atlas 2048×2048) ─────────────────
        string assetPath = $"{fontsDir}/{fontName} SDF.asset";

        // Si le font asset existe mais que sa texture atlas est manquante → le supprimer et recréer
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
        {
            bool atlasOk = existing.atlasTextures != null
                        && existing.atlasTextures.Length > 0
                        && existing.atlasTextures[0] != null;
            if (!atlasOk)
            {
                Debug.LogWarning($"[AestheticBuilder] Font Asset existant corrompu (texture atlas manquante). Recréation...");
                AssetDatabase.DeleteAsset(assetPath);
                existing = null;
            }
        }

        TMP_FontAsset tmpFont;
        if (existing != null)
        {
            tmpFont = existing;
            Debug.Log($"[AestheticBuilder] Font Asset existant valide rechargé : {assetPath}");
        }
        else
        {
            tmpFont = TMP_FontAsset.CreateFontAsset(
                legacyFont,
                samplingPointSize : 36,
                atlasPadding      : 5,
                renderMode        : GlyphRenderMode.SDFAA,
                atlasWidth        : 2048,
                atlasHeight       : 2048);

            if (tmpFont == null)
            {
                Debug.LogError("[AestheticBuilder] CreateFontAsset a échoué. " +
                               "Essaie Window > TextMeshPro > Font Asset Creator manuellement.");
                return;
            }

            // Sauvegarder le font asset principal
            AssetDatabase.CreateAsset(tmpFont, assetPath);

            // ── CRITIQUE : sauvegarder la texture atlas comme sous-asset ────────
            // Sans ça, la texture est en RAM uniquement → détruite au rechargement
            // → MissingReferenceException au runtime sur m_AtlasTextures.
            if (tmpFont.atlasTextures != null)
            {
                foreach (var tex in tmpFont.atlasTextures)
                {
                    if (tex != null)
                    {
                        tex.name = $"{fontName} Atlas";
                        AssetDatabase.AddObjectToAsset(tex, assetPath);
                    }
                }
            }

            // Sauvegarder aussi le matériau comme sous-asset
            if (tmpFont.material != null)
            {
                tmpFont.material.name = $"{fontName} Material";
                AssetDatabase.AddObjectToAsset(tmpFont.material, assetPath);
            }
        }

        // ── 5. Ajouter les glyphes japonais ───────────────────────────────────
        // Tous les caractères utilisés dans KanjiDecorator + KanjiRain
        const string kanjiSet =
            "神盾影道光闇魂剣風炎月星水天地武力霧間美のをの曲者" +
            "天地人和美力道剣水火風雷光闇空夢幻絵詩音色形線点" + // set étendu
            "あいうえおかきくけこさしすせそたちつてとなにぬねの" +
            "はひふへほまみむめもやゆよらりるれろわゐゑをん";    // hiragana basics

        if (tmpFont.TryAddCharacters(kanjiSet, out string missing))
        {
            Debug.Log("[AestheticBuilder] Tous les glyphes ajoutés avec succès.");
        }
        else if (!string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning($"[AestheticBuilder] Glyphes manquants dans cette police : {missing}\n" +
                             "(Normal pour les caractères rares — les kanji principaux sont présents)");
        }

        // ── 6. Sauvegarder ────────────────────────────────────────────────────
        EditorUtility.SetDirty(tmpFont);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[AestheticBuilder] ✓ TMP Font Asset créé : {assetPath}");

        // ── 7. Assigner aux composants KanjiDecorator + KanjiRain ─────────────
        AssignFontToKanjiComponents(tmpFont);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[AestheticBuilder] ✓ Police japonaise installée et assignée. Ctrl+S pour sauvegarder.");
    }

    /// <summary>Assigne le TMP Font Asset aux composants KanjiDecorator et KanjiRain de la scène.</summary>
    static void AssignFontToKanjiComponents(TMP_FontAsset font)
    {
        if (font == null) return;

        // KanjiDecorator
        var decorator = Object.FindAnyObjectByType<KanjiDecorator>();
        if (decorator != null)
        {
            var so   = new SerializedObject(decorator);
            var prop = so.FindProperty("kanjiFont");
            if (prop != null)
            {
                prop.objectReferenceValue = font;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(decorator);
                Debug.Log("[AestheticBuilder] Police assignée → KanjiDecorator.");
            }
        }

        // KanjiRain
        var rain = Object.FindAnyObjectByType<KanjiRain>();
        if (rain != null)
        {
            var so   = new SerializedObject(rain);
            var prop = so.FindProperty("kanjiFont");
            if (prop != null)
            {
                prop.objectReferenceValue = font;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(rain);
                Debug.Log("[AestheticBuilder] Police assignée → KanjiRain.");
            }
        }

        if (decorator == null && rain == null)
            Debug.LogWarning("[AestheticBuilder] KanjiDecorator et KanjiRain absents de la scène. " +
                             "Lance d'abord Tools > Apply Aegis Aesthetic.");
    }
}
