using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// CinematicBuilder — Tools > Cinematic > …
///
/// ① Add to Active Scene — ajoute CinematicEffect à la scène ouverte.
/// ② Add to ALL Scenes   — ouvre chaque scène du projet et l'y ajoute.
/// ③ Configure Shake     — guide pour câbler le shake dans PlayerHealth / EnemyController.
///
/// CinematicEffect est un Singleton DontDestroyOnLoad :
///   — UN SEUL suffit pour toutes les scènes si présent dans la première scène chargée.
///   — Le plus simple : ajouter dans Main Menu.unity uniquement.
///   — Ou ajouter partout (les doublons se détruisent auto dans Awake).
/// </summary>
public static class CinematicBuilder
{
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

    [MenuItem("Tools/Cinematic/① Add to Active Scene")]
    public static void AddToActiveScene()
    {
        EnsureCinematicInScene();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CinematicBuilder] ✓ CinematicEffect ajouté. Ctrl+S pour sauvegarder.");
    }

    [MenuItem("Tools/Cinematic/② Add to ALL Scenes (batch)")]
    public static void AddToAllScenes()
    {
        var originalPath = EditorSceneManager.GetActiveScene().path;

        foreach (var path in AllScenePaths)
        {
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning($"[CinematicBuilder] Scène absente (ignorée) : {path}");
                continue;
            }

            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(path);
            EnsureCinematicInScene();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[CinematicBuilder] ✓ {path}");
        }

        if (!string.IsNullOrEmpty(originalPath) && System.IO.File.Exists(originalPath))
            EditorSceneManager.OpenScene(originalPath);

        Debug.Log("[CinematicBuilder] ✓ CinematicEffect ajouté à toutes les scènes.");
    }

    [MenuItem("Tools/Cinematic/⓪ Fix Grain — Disable in Active Scene")]
    public static void FixGrainDisable()
    {
        int fixed2 = 0;
#if UNITY_6000_0_OR_NEWER
        var all = Object.FindObjectsByType<CinematicEffect>(FindObjectsInactive.Include);
#else
        var all = Object.FindObjectsOfType<CinematicEffect>(true);
#endif
        foreach (var ce in all)
        {
            var so = new SerializedObject(ce);
            var prop = so.FindProperty("enableGrain");
            if (prop != null && prop.boolValue)
            {
                prop.boolValue = false;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(ce);
                fixed2++;
            }
        }

        if (fixed2 > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[CinematicBuilder] ✓ Grain désactivé sur {fixed2} CinematicEffect(s). Ctrl+S pour sauvegarder.");
        }
        else
        {
            Debug.Log("[CinematicBuilder] Grain déjà désactivé (ou aucun CinematicEffect dans la scène).");
        }
    }

    [MenuItem("Tools/Cinematic/④ Add Dramatic Zoom (Tarantino) to Active Scene")]
    public static void AddDramaticZoomToScene()
    {
        EnsureDramaticZoomInScene();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CinematicBuilder] ✓ DramaticZoom ajouté. Ctrl+S pour sauvegarder.");
    }

    [MenuItem("Tools/Cinematic/⑤ Add Dramatic Zoom to ALL Scenes (batch)")]
    public static void AddDramaticZoomToAllScenes()
    {
        var originalPath = EditorSceneManager.GetActiveScene().path;

        foreach (var path in AllScenePaths)
        {
            if (!System.IO.File.Exists(path))
            { Debug.LogWarning($"[CinematicBuilder] Scène absente (ignorée) : {path}"); continue; }

            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(path);
            EnsureDramaticZoomInScene();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[CinematicBuilder] ✓ DramaticZoom → {path}");
        }

        if (!string.IsNullOrEmpty(originalPath) && System.IO.File.Exists(originalPath))
            EditorSceneManager.OpenScene(originalPath);

        Debug.Log("[CinematicBuilder] ✓ DramaticZoom ajouté à toutes les scènes.");
    }

    [MenuItem("Tools/Cinematic/③ How to integrate Camera Shake")]
    public static void ShowShakeGuide()
    {
        Debug.Log(
            "[CinematicBuilder] ═══ GUIDE INTÉGRATION CAMERA SHAKE ═══\n\n" +

            "① Dégâts joueur (PlayerHealth.cs) :\n" +
            "   Ajoute dans TakeDamage() ou TakeHit() :\n" +
            "   CinematicEffect.Shake(0.18f, 0.07f);\n\n" +

            "② Mort d'ennemi (EnemyController.cs) :\n" +
            "   Ajoute dans Die() :\n" +
            "   CinematicEffect.Shake(0.28f, 0.14f);\n\n" +

            "③ Dash spécial (PlayerMovement.cs) :\n" +
            "   Ajoute dans SpawnSpecialDashVFX() :\n" +
            "   CinematicEffect.Shake(0.12f, 0.05f);\n\n" +

            "④ Atterrissage fort (PlayerMovement.cs, si velY < -8) :\n" +
            "   CinematicEffect.Shake(0.10f, 0.04f);\n\n" +

            "CinematicEffect.Shake(duration, magnitude)\n" +
            "  duration  : secondes (0.10–0.35 selon intensité)\n" +
            "  magnitude : unités monde (0.04 subtil → 0.20 intense)");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────

    private static void EnsureDramaticZoomInScene()
    {
#if UNITY_6000_0_OR_NEWER
        var existing = Object.FindAnyObjectByType<DramaticZoom>(FindObjectsInactive.Include);
#else
        var existing = Object.FindObjectOfType<DramaticZoom>(true);
#endif
        if (existing != null)
        {
            Debug.Log($"[CinematicBuilder] DramaticZoom déjà présent ({existing.gameObject.name}).");
            return;
        }

        var go = new GameObject("DramaticZoom");
        go.AddComponent<DramaticZoom>();
        EditorUtility.SetDirty(go);
        Debug.Log("[CinematicBuilder] DramaticZoom créé dans la scène.");
    }

    private static void EnsureCinematicInScene()
    {
        // Chercher un CinematicEffect existant (y compris les GO inactifs)
#if UNITY_6000_0_OR_NEWER
        var existing = Object.FindAnyObjectByType<CinematicEffect>(FindObjectsInactive.Include);
#else
        var existing = Object.FindObjectOfType<CinematicEffect>(true);
#endif
        if (existing != null)
        {
            Debug.Log($"[CinematicBuilder] CinematicEffect déjà présent dans la scène ({existing.gameObject.name}).");
            return;
        }

        var go = new GameObject("CinematicEffect");
        var ce = go.AddComponent<CinematicEffect>();

        // S'assurer que le grain est désactivé dès la création
        var so   = new SerializedObject(ce);
        var prop = so.FindProperty("enableGrain");
        if (prop != null) { prop.boolValue = false; so.ApplyModifiedProperties(); }

        EditorUtility.SetDirty(go);
        Debug.Log("[CinematicBuilder] CinematicEffect créé dans la scène (grain désactivé).");
    }
}
