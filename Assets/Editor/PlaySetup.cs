using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

/// <summary>
/// PlaySetup — Tools > Fix Scene For Play
///
/// Répare la scène active pour pouvoir appuyer sur Play directement depuis
/// GameScene ou Level2 (sans passer par le Main Menu).
///
/// Ce que ça fait :
///   ① Ajoute SceneBootstrap sur le GameManager (garantit les singletons au runtime)
///   ② Ajoute les GOs manquants : AudioManager, GameManager, EventSystem,
///      CinematicEffect, DramaticZoom
///   ③ Câble CameraFollow → Player
///   ④ Câble AudioManager.gameMusicClip (cherche le MP3 de jeu dans Assets/Audio)
///   ⑤ Câble PlayerMovement.groundLayer, PlayerMovement.animator
///   ⑥ Câble HUDManager.healthFill et scoreText (cherche dans HUDCanvas)
///   ⑦ Câble EnemyController.groundLayer et animator
///   ⑧ Ajoute GameScene + Level2 au Build Settings si absentes
///   ⑨ Sauvegarde la scène
///
/// Utilisation : ouvrir GameScene ou Level2, puis Tools > Fix Scene For Play.
/// </summary>
public static class PlaySetup
{
    // ── Scènes nécessaires dans le Build Settings ──────────────────────────────
    private static readonly string[] RequiredScenes =
    {
        "Assets/Scenes/Main Menu.unity",
        "Assets/Scenes/Tutorial.unity",
        "Assets/Scenes/GameScene.unity",
        "Assets/Scenes/Level2.unity",
        "Assets/Scenes/Level3.unity",
        "Assets/Scenes/Level4.unity",
        "Assets/Scenes/Level5.unity",
        "Assets/Scenes/EndScreen.unity",
    };

    // ── Candidats pour la musique de jeu ─────────────────────────────────────
    private static readonly string[] GameMusicCandidates =
    {
        "Assets/Audio/Kagenohana-timestrech(1).mp3",
        "Assets/Audio/Minna Daredemo.mp3",
        "Assets/Audio/Meiko Kaji - The Flower Of Carnage.mp3",
        "Assets/Audio/FlowersOfCarnage.mp3",
        "Assets/Audio/Flower Of Carnage.mp3",
        "Assets/Audio/flowers_of_carnage.mp3",
    };

    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Fix Scene For Play ▶ (GameScene / Level2)")]
    public static void FixActiveScene()
    {
        int fixes = 0;
        fixes += CleanDuplicates();          // supprime les GOs dupliqués (nom " (1)", " (2)"…)
        fixes += EnsureSceneBootstrap();
        fixes += EnsureAudioManager();
        fixes += EnsureGameManager();
        fixes += EnsureEventSystem();
        fixes += EnsureCinematicEffect();
        fixes += EnsureDramaticZoom();
        fixes += WireCameraToPlayer();
        fixes += WireAudioClip();
        fixes += WirePlayerMovement();
        fixes += WireAllEnemies();
        fixes += WireHUD();
        fixes += RegisterScenesInBuildSettings();

        if (fixes > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[PlaySetup] ✓ {fixes} correction(s) appliquée(s). Scène sauvegardée. Appuie sur Play !");
        }
        else
        {
            Debug.Log("[PlaySetup] ✓ Scène déjà correctement configurée. Appuie sur Play !");
        }

        EditorUtility.DisplayDialog(
            "Scène prête pour Play ▶",
            $"{fixes} correction(s) appliquée(s).\n\n" +
            "Tu peux maintenant appuyer sur Play depuis cette scène.",
            "OK");
    }

    /// <summary>
    /// Reconstruit Level2 complètement (scène propre, sans doublons).
    /// Utilise le même builder que Tools > Build Level 2.
    /// </summary>
    [MenuItem("Tools/Rebuild Level 2 (scène propre) ▶")]
    public static void RebuildLevel2()
    {
        bool confirm = EditorUtility.DisplayDialog(
            "Reconstruire Level 2 ?",
            "Cela supprime tous les objets de Level2 et recrée la scène depuis zéro.\n\n" +
            "Les objets placés manuellement (pièces, etc.) seront perdus.\n\n" +
            "Continuer ?",
            "Reconstruire", "Annuler");

        if (!confirm) return;

        GameSceneBuilder.BuildLevel2();
        RegisterScenesInBuildSettings();
        Debug.Log("[PlaySetup] ✓ Level2 reconstruit proprement. Appuie sur Play !");
        EditorUtility.DisplayDialog("Level 2 reconstruit ▶",
            "Level2 est reconstruit proprement — plus de doublons.\nAppuie sur Play pour tester.",
            "OK");
    }

    [MenuItem("Tools/Fix ALL Game Scenes For Play ▶")]
    public static void FixAllGameScenes()
    {
        RegisterScenesInBuildSettings();

        var gamePaths = new[]
        {
            "Assets/Scenes/GameScene.unity",
            "Assets/Scenes/Level2.unity",
            "Assets/Scenes/Level3.unity",
            "Assets/Scenes/Level4.unity",
            "Assets/Scenes/Level5.unity",
        };

        string originalPath = EditorSceneManager.GetActiveScene().path;
        int totalFixes = 0;

        foreach (var path in gamePaths)
        {
            if (!System.IO.File.Exists(path))
            { Debug.LogWarning($"[PlaySetup] Scène absente (ignorée) : {path}"); continue; }

            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(path);

            int f = 0;
            f += EnsureSceneBootstrap();
            f += EnsureAudioManager();
            f += EnsureGameManager();
            f += EnsureEventSystem();
            f += EnsureCinematicEffect();
            f += EnsureDramaticZoom();
            f += WireCameraToPlayer();
            f += WireAudioClip();
            f += WirePlayerMovement();
            f += WireAllEnemies();
            f += WireHUD();

            if (f > 0)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }

            totalFixes += f;
            Debug.Log($"[PlaySetup] {path} → {f} correction(s).");
        }

        if (!string.IsNullOrEmpty(originalPath) && System.IO.File.Exists(originalPath))
            EditorSceneManager.OpenScene(originalPath);

        Debug.Log($"[PlaySetup] ✓ TOUTES les scènes corrigées. Total : {totalFixes} correction(s).");
        EditorUtility.DisplayDialog("Toutes les scènes prêtes ▶",
            $"{totalFixes} correction(s) au total.\nToutes les scènes peuvent être jouées.",
            "OK");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ① SceneBootstrap
    // ─────────────────────────────────────────────────────────────────────────

    private static int EnsureSceneBootstrap()
    {
        // Attacher SceneBootstrap au GameManager si présent, sinon créer un GO dédié
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<SceneBootstrap>() != null) return 0;
#else
        if (Object.FindObjectOfType<SceneBootstrap>() != null) return 0;
#endif
        var gm = GameObject.Find("GameManager");
        var target = gm != null ? gm : new GameObject("SceneBootstrap");
        target.AddComponent<SceneBootstrap>();
        EditorUtility.SetDirty(target);
        Debug.Log($"[PlaySetup] SceneBootstrap ajouté sur '{target.name}'.");
        return 1;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ② Singletons manquants
    // ─────────────────────────────────────────────────────────────────────────

    private static int EnsureAudioManager()
    {
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<AudioManager>() != null) return 0;
#else
        if (Object.FindObjectOfType<AudioManager>() != null) return 0;
#endif
        var go = new GameObject("AudioManager");
        go.AddComponent<AudioManager>();
        EditorUtility.SetDirty(go);
        Debug.Log("[PlaySetup] AudioManager créé.");
        return 1;
    }

    private static int EnsureGameManager()
    {
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<GameManager>() != null) return 0;
#else
        if (Object.FindObjectOfType<GameManager>() != null) return 0;
#endif
        var go = new GameObject("GameManager");
        go.AddComponent<GameManager>();
        EditorUtility.SetDirty(go);
        Debug.Log("[PlaySetup] GameManager créé.");
        return 1;
    }

    private static int EnsureEventSystem()
    {
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<EventSystem>() != null) return 0;
#else
        if (Object.FindObjectOfType<EventSystem>() != null) return 0;
#endif
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<StandaloneInputModule>();
        EditorUtility.SetDirty(go);
        Debug.Log("[PlaySetup] EventSystem créé.");
        return 1;
    }

    private static int EnsureCinematicEffect()
    {
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<CinematicEffect>() != null) return 0;
#else
        if (Object.FindObjectOfType<CinematicEffect>() != null) return 0;
#endif
        var go = new GameObject("CinematicEffect");
        var ce = go.AddComponent<CinematicEffect>();
        // Grain désactivé pour éviter le clignotement
        var so   = new SerializedObject(ce);
        var prop = so.FindProperty("enableGrain");
        if (prop != null) { prop.boolValue = false; so.ApplyModifiedProperties(); }
        EditorUtility.SetDirty(go);
        Debug.Log("[PlaySetup] CinematicEffect créé (grain off).");
        return 1;
    }

    private static int EnsureDramaticZoom()
    {
#if UNITY_6000_0_OR_NEWER
        if (Object.FindAnyObjectByType<DramaticZoom>() != null) return 0;
#else
        if (Object.FindObjectOfType<DramaticZoom>() != null) return 0;
#endif
        var go = new GameObject("DramaticZoom");
        go.AddComponent<DramaticZoom>();
        EditorUtility.SetDirty(go);
        Debug.Log("[PlaySetup] DramaticZoom créé.");
        return 1;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ③ Caméra → Player
    // ─────────────────────────────────────────────────────────────────────────

    private static int WireCameraToPlayer()
    {
        var camGO = GameObject.FindWithTag("MainCamera");
        if (camGO == null) return 0;

        var cf = camGO.GetComponent<CameraFollow>();
        if (cf == null) return 0;

        var so     = new SerializedObject(cf);
        var tProp  = so.FindProperty("target");
        if (tProp == null) return 0;

        // Déjà câblé ?
        if (tProp.objectReferenceValue != null) return 0;

        var playerGO = GameObject.FindWithTag("Player");
        if (playerGO == null) { Debug.LogWarning("[PlaySetup] Joueur introuvable (tag 'Player')."); return 0; }

        tProp.objectReferenceValue = playerGO.transform;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(cf);
        Debug.Log($"[PlaySetup] CameraFollow.target → {playerGO.name}.");
        return 1;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ④ AudioManager.gameMusicClip
    // ─────────────────────────────────────────────────────────────────────────

    private static int WireAudioClip()
    {
#if UNITY_6000_0_OR_NEWER
        var am = Object.FindAnyObjectByType<AudioManager>();
#else
        var am = Object.FindObjectOfType<AudioManager>();
#endif
        if (am == null) return 0;

        var so   = new SerializedObject(am);
        var prop = so.FindProperty("gameMusicClip");
        if (prop == null || prop.objectReferenceValue != null) return 0;

        AudioClip clip = null;
        foreach (var path in GameMusicCandidates)
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) break;
        }
        if (clip == null) return 0;

        prop.objectReferenceValue = clip;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(am);
        Debug.Log($"[PlaySetup] AudioManager.gameMusicClip → {clip.name}.");
        return 1;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ⑤ PlayerMovement
    // ─────────────────────────────────────────────────────────────────────────

    private static int WirePlayerMovement()
    {
        var playerGO = GameObject.FindWithTag("Player");
        if (playerGO == null) return 0;

        int fixes = 0;
        var pm = playerGO.GetComponent<PlayerMovement>();
        if (pm == null) return 0;

        var pmSO = new SerializedObject(pm);

        // groundLayer
        var glProp = pmSO.FindProperty("groundLayer");
        if (glProp != null && glProp.intValue == 0)
        {
            int mask = LayerMask.GetMask("Ground");
            if (mask != 0) { glProp.intValue = mask; fixes++; }
        }

        // animator
        var anProp = pmSO.FindProperty("animator");
        if (anProp != null && anProp.objectReferenceValue == null)
        {
            var anim = playerGO.GetComponent<Animator>();
            if (anim != null) { anProp.objectReferenceValue = anim; fixes++; }
        }

        // groundCheck
        var gcProp = pmSO.FindProperty("groundCheck");
        if (gcProp != null && gcProp.objectReferenceValue == null)
        {
            var gc = playerGO.transform.Find("GroundCheck");
            if (gc != null) { gcProp.objectReferenceValue = gc; fixes++; }
        }

        if (fixes > 0)
        {
            pmSO.ApplyModifiedProperties();
            EditorUtility.SetDirty(pm);
            Debug.Log($"[PlaySetup] PlayerMovement : {fixes} référence(s) câblée(s).");
        }
        return fixes > 0 ? 1 : 0;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ⑦ EnemyController (tous les ennemis de la scène)
    // ─────────────────────────────────────────────────────────────────────────

    private static int WireAllEnemies()
    {
#if UNITY_6000_0_OR_NEWER
        var enemies = Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include);
#else
        var enemies = Object.FindObjectsOfType<EnemyController>(true);
#endif
        int fixed2 = 0;
        foreach (var ec in enemies)
        {
            var ecSO = new SerializedObject(ec);
            bool dirty = false;

            var glProp = ecSO.FindProperty("groundLayer");
            if (glProp != null && glProp.intValue == 0)
            {
                int mask = LayerMask.GetMask("Ground");
                if (mask != 0) { glProp.intValue = mask; dirty = true; }
            }

            var anProp = ecSO.FindProperty("animator");
            if (anProp != null && anProp.objectReferenceValue == null)
            {
                var anim = ec.GetComponent<Animator>();
                if (anim != null) { anProp.objectReferenceValue = anim; dirty = true; }
            }

            if (dirty)
            {
                ecSO.ApplyModifiedProperties();
                EditorUtility.SetDirty(ec);
                fixed2++;
            }
        }
        if (fixed2 > 0) Debug.Log($"[PlaySetup] {fixed2} EnemyController(s) corrigé(s).");
        return fixed2 > 0 ? 1 : 0;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ⑥ HUDManager — healthFill et scoreText
    // ─────────────────────────────────────────────────────────────────────────

    private static int WireHUD()
    {
#if UNITY_6000_0_OR_NEWER
        var hud = Object.FindAnyObjectByType<HUDManager>();
#else
        var hud = Object.FindObjectOfType<HUDManager>();
#endif
        if (hud == null) return 0;

        var so    = new SerializedObject(hud);
        int fixes = 0;

        // healthFill → chercher dans HUDCanvas/HealthBarRoot/HealthFill
        var fProp = so.FindProperty("healthFill");
        if (fProp != null && fProp.objectReferenceValue == null)
        {
            var fill = FindComponentInChildren<UnityEngine.UI.Image>(hud.gameObject, "HealthFill");
            if (fill != null) { fProp.objectReferenceValue = fill; fixes++; }
        }

        // scoreText → chercher dans HUDCanvas/ScoreText
        var sProp = so.FindProperty("scoreText");
        if (sProp != null && sProp.objectReferenceValue == null)
        {
            var txt = FindComponentInChildren<TMPro.TextMeshProUGUI>(hud.gameObject, "ScoreText");
            if (txt != null) { sProp.objectReferenceValue = txt; fixes++; }
        }

        if (fixes > 0)
        {
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hud);
            Debug.Log($"[PlaySetup] HUDManager : {fixes} référence(s) câblée(s).");
        }
        return fixes > 0 ? 1 : 0;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ⑧ Build Settings
    // ─────────────────────────────────────────────────────────────────────────

    private static int RegisterScenesInBuildSettings()
    {
        var existing = EditorBuildSettings.scenes.ToList();
        int added = 0;

        foreach (var path in RequiredScenes)
        {
            if (!System.IO.File.Exists(path)) continue;
            bool alreadyIn = existing.Any(s => s.path == path);
            if (!alreadyIn)
            {
                existing.Add(new EditorBuildSettingsScene(path, true));
                added++;
                Debug.Log($"[PlaySetup] Build Settings : ajouté {path}.");
            }
        }

        if (added > 0)
        {
            EditorBuildSettings.scenes = existing.ToArray();
            Debug.Log($"[PlaySetup] {added} scène(s) ajoutée(s) au Build Settings.");
        }
        return added > 0 ? 1 : 0;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helper : cherche un composant T dans les enfants par nom de GO
    // ─────────────────────────────────────────────────────────────────────────

    private static T FindComponentInChildren<T>(GameObject root, string goName)
        where T : Component
    {
        foreach (var t in root.GetComponentsInChildren<T>(true))
            if (t.gameObject.name == goName) return t;
        return null;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Nettoyage des GameObjects dupliqués (noms " (1)", " (2)"…)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Supprime les GameObjects dont le nom se termine par " (N)" s'il existe
    /// déjà un GO avec le nom de base (sans le suffixe).
    ///
    /// Exemples nettoyés : "AudioManager (1)", "HUDCanvas (2)", "Lighting (1)"…
    ///
    /// EXCEPTION : les GOs de type Coin/CoinBronze/CoinSilver/CoinGold sont
    /// conservés même avec un suffixe (ce sont souvent des pièces placées manuellement).
    ///
    /// Si le seul GO existant a un suffixe (ex: "Main Camera (1)" sans "Main Camera"),
    /// il est renommé vers le nom de base + le tag MainCamera est restauré.
    /// </summary>
    private static int CleanDuplicates()
    {
        // Noms de base à TOUJOURS conserver (même en double) — pièces placées manuellement
        var preserved = new HashSet<string> { "Coin", "CoinBronze", "CoinSilver", "CoinGold",
                                               "Coin_Bronze", "Coin_Silver", "Coin_Gold",
                                               "Collectible" };

        // GOs de la scène racine (sans profondeur = tous les GOs racine + enfants possibles)
        // On travaille sur tous les GOs de la scène active
        var allGOs = new List<GameObject>(
            Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include));

        // Regrouper les GOs par "nom de base" (sans le suffixe " (N)")
        var byBaseName = new Dictionary<string, List<GameObject>>(System.StringComparer.Ordinal);
        var duplicateSuffix = new System.Text.RegularExpressions.Regex(@"^(.+) \(\d+\)$");

        foreach (var go in allGOs)
        {
            if (go == null) continue;
            var m = duplicateSuffix.Match(go.name);
            string baseName = m.Success ? m.Groups[1].Value : go.name;

            if (!byBaseName.TryGetValue(baseName, out var list))
            { list = new List<GameObject>(); byBaseName[baseName] = list; }
            list.Add(go);
        }

        int removed = 0;
        foreach (var kvp in byBaseName)
        {
            string baseName = kvp.Key;
            var gos        = kvp.Value;

            // Passer les GOs protégés
            if (preserved.Any(p => baseName.StartsWith(p, System.StringComparison.OrdinalIgnoreCase)))
                continue;

            // Séparer : ceux SANS suffixe (originaux) et ceux AVEC suffixe (doublons)
            var originals  = gos.Where(g => g.name == baseName).ToList();
            var duplicates = gos.Where(g => g.name != baseName).ToList();

            if (originals.Count > 0 && duplicates.Count > 0)
            {
                // Il existe un original → supprimer tous les doublons
                foreach (var dup in duplicates)
                {
                    Debug.Log($"[PlaySetup] Suppression doublon : '{dup.name}'");
                    Object.DestroyImmediate(dup);
                    removed++;
                }
            }
            else if (originals.Count == 0 && duplicates.Count == 1)
            {
                // Seul un doublon existe → le renommer en nom de base
                var only = duplicates[0];
                Debug.Log($"[PlaySetup] Renommage '{only.name}' → '{baseName}'");
                only.name = baseName;

                // Cas spécial : caméra → s'assurer du tag MainCamera
                if (baseName == "Main Camera" && only.GetComponent<Camera>() != null)
                    only.tag = "MainCamera";

                EditorUtility.SetDirty(only);
                removed++;
            }
            else if (originals.Count > 1)
            {
                // Plusieurs originaux avec le même nom exact → garder le premier, supprimer les autres
                for (int i = 1; i < originals.Count; i++)
                {
                    Debug.Log($"[PlaySetup] Suppression original en double : '{originals[i].name}'");
                    Object.DestroyImmediate(originals[i]);
                    removed++;
                }
            }
        }

        if (removed > 0)
            Debug.Log($"[PlaySetup] {removed} objet(s) dupliqué(s) supprimés/renommés.");

        return removed > 0 ? 1 : 0;
    }
}
