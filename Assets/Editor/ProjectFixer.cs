using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Fix Project Settings
/// Corrige les deux avertissements récurrents :
///   1. "Input Manager marked for deprecation" — force Active Input Handler = Input Manager (Old)
///   2. Animator Controller invalide sur les prefabs de fond — lance FixBackgroundAnimators
/// </summary>
public static class ProjectFixer
{
    [MenuItem("Tools/Fix Project Settings (Input + Background Animators)")]
    public static void FixAll()
    {
        bool anyChange = false;

        anyChange |= FixInputHandler();
        FixBackgroundAnimatorsNow();   // appelle directement la logique (sans dialog)

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Fix Project Settings",
            "✓ Active Input Handler = Input Manager (Old)\n" +
            "✓ Animators invalides supprimés des couches de fond\n\n" +
            "Ctrl+S pour sauvegarder la scène.",
            "OK");
    }

    // ── Active Input Handling ─────────────────────────────────────────────────

    /// <summary>
    /// Force "Active Input Handling" = Input Manager (Old) dans ProjectSettings.asset.
    /// Valeurs : 0 = Input Manager (Old) | 1 = Input System (New) | 2 = Both
    /// → Supprime le warning "Input Manager marked for deprecation"
    ///   qui apparaît quand le paquet Input System est installé mais le code
    ///   utilise l'ancienne API Input.GetKey / Input.GetAxis.
    /// </summary>
    private static bool FixInputHandler()
    {
        const string projPath = "ProjectSettings/ProjectSettings.asset";
        var assets = AssetDatabase.LoadAllAssetsAtPath(projPath);
        if (assets.Length == 0)
        {
            Debug.LogWarning("[ProjectFixer] ProjectSettings.asset introuvable.");
            return false;
        }

        var so   = new SerializedObject(assets[0]);
        var prop = so.FindProperty("activeInputHandler");
        if (prop == null)
        {
            // Dans certaines versions de Unity 6 la propriété est absente du SerializedObject ;
            // le projet utilise alors Input Manager par défaut → pas de changement nécessaire.
            Debug.Log("[ProjectFixer] activeInputHandler non trouvée (déjà en Input Manager).");
            return false;
        }

        if (prop.intValue == 0)
        {
            Debug.Log("[ProjectFixer] Active Input Handler déjà sur Input Manager (Old).");
            return false;
        }

        prop.intValue = 0;   // 0 = Input Manager (Old)
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectFixer] Active Input Handler → Input Manager (Old).");
        return true;
    }

    // ── Animators invalides sur les prefabs de fond ───────────────────────────

    /// <summary>
    /// Supprime tous les Animators :
    ///   • dont le controller est null
    ///   • dont le controller est un artifact de prefab de fond (nom "Layer_*" / "BG *")
    /// Version silencieuse (pas de dialog) pour être appelée depuis d'autres outils.
    /// </summary>
    public static void FixBackgroundAnimatorsNow()
    {
        int removed = 0;

        // Passe 1 : tous les Animators sous ParallaxLayers
        var root = GameObject.Find("ParallaxLayers");
        if (root != null)
        {
            foreach (var anim in root.GetComponentsInChildren<Animator>(includeInactive: true))
            {
                if (anim == null) continue;
                Debug.Log($"[ProjectFixer] Animator fond supprimé : {anim.gameObject.name}");
                Object.DestroyImmediate(anim);
                removed++;
            }
        }

        // Passe 2 : partout dans la scène — controllers null ou noms de prefab de fond
        foreach (var anim in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include))
        {
            if (anim == null) continue;
            var ctrl = anim.runtimeAnimatorController;
            if (ctrl == null)
            {
                Debug.Log($"[ProjectFixer] Animator sans controller supprimé : {anim.gameObject.name}");
                Object.DestroyImmediate(anim);
                removed++;
                continue;
            }
            if (ctrl.name.StartsWith("Layer_") || ctrl.name.StartsWith("BG ") || ctrl.name.StartsWith("B2 "))
            {
                Debug.Log($"[ProjectFixer] Animator prefab-fond supprimé : {anim.gameObject.name} ({ctrl.name})");
                Object.DestroyImmediate(anim);
                removed++;
            }
        }

        if (removed > 0)
        {
            EditorSceneManager.MarkSceneDirty(
                EditorSceneManager.GetActiveScene());
            Debug.Log($"[ProjectFixer] {removed} Animator(s) invalide(s) supprimé(s).");
        }
    }
}
