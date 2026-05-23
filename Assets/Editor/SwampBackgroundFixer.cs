using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Remet le bon fond sur chaque niveau (écrase les fonds marais génériques incorrects).
/// Menu : Tools/FIX — Restore Correct Backgrounds per Level
/// À supprimer après utilisation.
/// </summary>
public static class SwampBackgroundFixer
{
    // Association scène → méthode de fond correcte
    static readonly (string scene, System.Action build, string label)[] Levels = new[]
    {
        ("Assets/Scenes/GameScene.unity",   (System.Action)GameSceneBuilder.RebuildBackgroundOnly,       "Forêt (Level 1)"),
        ("Assets/Scenes/Level2.unity",      (System.Action)GameSceneBuilder.RebuildSwampBackgroundOnly,  "Marais (Level 2)"),
        ("Assets/Scenes/Level3.unity",      (System.Action)GameSceneBuilder.RebuildMountainBackgroundOnly,"Montagne rouge (Level 3)"),
        ("Assets/Scenes/Level4.unity",      (System.Action)GameSceneBuilder.RebuildCastleBackgroundOnly, "Château/Rouge (Level 4)"),
        ("Assets/Scenes/Level5.unity",      (System.Action)GameSceneBuilder.RebuildThroneBackgroundOnly, "Trône/Cramoisi (Level 5)"),
        ("Assets/Scenes/Tutorial.unity",    (System.Action)GameSceneBuilder.RebuildSwampBackgroundOnly,  "Marais (Tutorial)"),
    };

    [MenuItem("Tools/FIX — Restore Correct Backgrounds per Level")]
    public static void RestoreAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        int count = 0;
        foreach (var (scenePath, buildFn, label) in Levels)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(scenePath) == null)
            {
                Debug.LogWarning($"[BGFix] Absent : {scenePath}");
                continue;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            buildFn();   // appelle RebuildBackgroundOnly / RebuildSwamp... etc.
            EditorSceneManager.SaveScene(scene);
            count++;
            Debug.Log($"[BGFix] ✓ {label} → {scenePath}");
        }

        AssetDatabase.Refresh();
        Debug.Log($"[BGFix] Terminé — {count} scène(s) corrigée(s).");
        EditorUtility.DisplayDialog("Background Fix",
            $"Backgrounds restaurés sur {count} scène(s).\n\n" +
            "• Level 1 : Forêt\n• Level 2 : Marais\n• Level 3 : Montagne (rouge-brun)\n" +
            "• Level 4 : Château (ambre/rouge)\n• Level 5 : Trône (cramoisi/or)\n• Tutorial : Marais",
            "OK");
    }
}
