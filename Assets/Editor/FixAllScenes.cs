using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Corriger tous les personnages
///
/// Parcourt toutes les scènes de jeu et applique :
///
/// JOUEUR
///   • Couche : 8  (Player) — élimine la collision physique avec les ennemis
///     (Physics2D.IgnoreLayerCollision opère sur layer 8 vs 9)
///   • Scale   : (1.35, 1.35, 1) — taille cohérente entre les scènes
///   • Ajuste automatiquement la position Y pour que les pieds restent
///     au même endroit après changement de scale
///   • Matériau physique : No Friction — empêche l'accrochage aux bords
///   • coyoteTime / jumpBufferTime : 0.18 s  (plus de marge pour sauter)
///   • groundLayer : masque Ground (layer 3)
///
/// ENNEMIS (EnemyController)
///   • Scale   : (1.35, 1.35, 1) — même taille que le joueur
///   • Ajuste Y automatiquement
///   • Matériau physique : No Friction
/// </summary>
public static class FixAllScenes
{
    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Tutorial.unity",
        "Assets/Scenes/GameScene.unity",
        "Assets/Scenes/Level2.unity",
        "Assets/Scenes/Level3.unity",
        "Assets/Scenes/Level4.unity",
        "Assets/Scenes/Level5.unity",
    };

    private const float TargetScale = 1.35f;

    // ── Entrée menu ───────────────────────────────────────────────────────────

    [MenuItem("Tools/Corriger tous les personnages")]
    public static void FixAll()
    {
        // Propose de sauvegarder les modifications non sauvegardées
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var noFric = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(
            "Assets/Materials/No Friction.physicsMaterial2D");
        if (noFric == null)
            Debug.LogWarning("[FixScenes] 'No Friction.physicsMaterial2D' introuvable — vérifier le chemin.");

        int playerLayerIdx = LayerMask.NameToLayer("Player");
        if (playerLayerIdx < 0)
        {
            Debug.LogError("[FixScenes] Couche 'Player' introuvable dans TagManager. Créez-la d'abord.");
            return;
        }

        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0)
            Debug.LogWarning("[FixScenes] Couche 'Ground' introuvable — groundLayer ne sera pas mis à jour.");

        int totalFixed = 0;

        foreach (var scenePath in ScenePaths)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool dirty = false;

            // ── Joueur ────────────────────────────────────────────────────────
            var playerGO = GameObject.FindWithTag("Player");
            if (playerGO != null)
            {
                dirty |= EnsureLayer(playerGO, playerLayerIdx,   "Player");
                dirty |= EnsureScale(playerGO, TargetScale,      "Player");
                dirty |= EnsureMaterial(playerGO, noFric,        "Player");
                dirty |= FixMovementParams(playerGO, groundMask, "Player");
            }
            else
                Debug.LogWarning($"[FixScenes] {scenePath} : aucun GameObject tagué 'Player'.");

            // ── Ennemis ───────────────────────────────────────────────────────
            var enemies = Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
            foreach (var ec in enemies)
            {
                string label = $"Ennemi '{ec.gameObject.name}'";
                dirty |= EnsureScale(ec.gameObject,    TargetScale, label);
                dirty |= EnsureMaterial(ec.gameObject, noFric,      label);
            }

            if (dirty)
            {
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[FixScenes] ✓ <b>{System.IO.Path.GetFileNameWithoutExtension(scenePath)}</b> — corrections sauvegardées.");
                totalFixed++;
            }
            else
                Debug.Log($"[FixScenes] — {System.IO.Path.GetFileNameWithoutExtension(scenePath)} déjà correct.");
        }

        Debug.Log($"[FixScenes] Terminé. {totalFixed}/{ScenePaths.Length} scène(s) modifiée(s).");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Assure que le GameObject est sur la bonne couche.</summary>
    private static bool EnsureLayer(GameObject go, int targetLayer, string label)
    {
        if (go.layer == targetLayer) return false;
        Debug.Log($"[FixScenes]   {label} : layer {go.layer} → {targetLayer}");
        go.layer = targetLayer;
        return true;
    }

    /// <summary>
    /// Assure que le GameObject est au scale cible.
    /// Ajuste la position Y pour conserver le bas du collider au même endroit monde.
    /// </summary>
    private static bool EnsureScale(GameObject go, float target, string label)
    {
        var wanted = new Vector3(target, target, 1f);
        if (go.transform.localScale == wanted) return false;

        var col = go.GetComponent<BoxCollider2D>();
        if (col != null)
        {
            float oldHalfH = col.size.y * go.transform.localScale.y * 0.5f;
            float newHalfH = col.size.y * target * 0.5f;
            float dy = newHalfH - oldHalfH;
            go.transform.position += Vector3.up * dy;
            Debug.Log($"[FixScenes]   {label} : scale {go.transform.localScale.y:F2} → {target:F2}  (Y ajusté de {dy:+0.00;-0.00})");
        }
        else
        {
            Debug.Log($"[FixScenes]   {label} : scale {go.transform.localScale.y:F2} → {target:F2}");
        }

        go.transform.localScale = wanted;
        return true;
    }

    /// <summary>Assure que le collider principal a le matériau physique cible.</summary>
    private static bool EnsureMaterial(GameObject go, PhysicsMaterial2D mat, string label)
    {
        if (mat == null) return false;
        var col = go.GetComponent<BoxCollider2D>();
        if (col == null || col.sharedMaterial == mat) return false;
        Debug.Log($"[FixScenes]   {label} : matériau physique → No Friction");
        col.sharedMaterial = mat;
        return true;
    }

    /// <summary>Met à jour les paramètres de PlayerMovement via SerializedObject.</summary>
    private static bool FixMovementParams(GameObject go, int groundMask, string label)
    {
        var pm = go.GetComponent<PlayerMovement>();
        if (pm == null) return false;

        var so    = new SerializedObject(pm);
        bool dirt = false;

        dirt |= SetFloat(so, "coyoteTime",     0.18f, label);
        dirt |= SetFloat(so, "jumpBufferTime", 0.18f, label);
        if (groundMask != 0)
            dirt |= SetLayerMask(so, "groundLayer", groundMask, label);

        if (dirt) so.ApplyModifiedProperties();
        return dirt;
    }

    private static bool SetFloat(SerializedObject so, string propName, float val, string label)
    {
        var p = so.FindProperty(propName);
        if (p == null || Mathf.Approximately(p.floatValue, val)) return false;
        Debug.Log($"[FixScenes]   {label} : {propName} {p.floatValue:F2} → {val:F2}");
        p.floatValue = val;
        return true;
    }

    private static bool SetLayerMask(SerializedObject so, string propName, int val, string label)
    {
        var p = so.FindProperty(propName);
        if (p == null || p.intValue == val) return false;
        Debug.Log($"[FixScenes]   {label} : {propName} bits {p.intValue} → {val}");
        p.intValue = val;
        return true;
    }
}
