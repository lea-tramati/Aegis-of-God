using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Fix Scene State — répare tous les problèmes de visibilité des personnages
/// et du background en une seule passe.
/// </summary>
public static class FixSceneState
{
    private const string JoanCtrlPath   = "Assets/Sprites/Player/JoanArc.controller";
    private const string GoblinCtrlPath = "Assets/Sprites/Enemy/Goblin.controller";

    [MenuItem("Tools/Fix Scene State (Player + Background + Ennemis)")]
    public static void Fix()
    {
        // 1. Rebuilder tous les assets (sprites, clips, controllers) EN PREMIER
        //    → garantit que les controllers et clips sont à jour avant de les câbler
        GameSceneBuilder.BuildGameScene();   // Build Game Assets

        // 2. Supprimer les doublons de Player
        int removedPlayers = RemoveDuplicatePlayers();

        // 3. Câbler le controller JoanArc par chemin (contourne le pb de GUID)
        int wiredAnimators = WireAnimatorControllers();

        // 4. Câbler l'Animator dans PlayerMovement
        FixPlayerComponents();

        // 5. Recâbler la caméra
        WireCameraToPlayer();

        // 6. Remettre les plateformes sur le layer Ground
        int fixedPlatforms = FixPlatformLayers();

        // 7. Nettoyer le background dupliqué
        int removedBG = RebuildBackground();

        // 8. Placer les ennemis si absents
        bool hadEnemies = GameObject.Find("Enemies") != null;
        if (!hadEnemies)
            EnemyBuilder.PlaceEnemies();   // Build() déjà fait au step 1

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg = "✓ Assets sprites/clips/controllers reconstruits.\n"
                   + $"✓ {wiredAnimators} Animator(s) recâblé(s) avec le bon controller.\n"
                   + $"✓ {removedPlayers} doublon(s) de Player supprimé(s).\n"
                   + $"✓ Background nettoyé (42 couches).\n"
                   + $"✓ {fixedPlatforms} plateforme(s) remise(s) sur layer Ground.\n"
                   + (hadEnemies ? "✓ Ennemis déjà présents.\n" : "✓ 4 gobelins placés.\n")
                   + "\nCtrl+S pour sauvegarder.";

        Debug.Log("[FixSceneState] " + msg.Replace("\n", " "));
        EditorUtility.DisplayDialog("Fix Scene State — Terminé", msg, "OK");
    }

    // ── Câble les controllers par CHEMIN (pas par GUID) ───────────────────────
    // C'est la seule méthode fiable : Unity peut régénérer les GUIDs mais le
    // chemin reste stable. SerializedObject met à jour la référence dans la scène.

    private static int WireAnimatorControllers()
    {
        var joanCtrl   = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(JoanCtrlPath);
        var goblinCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(GoblinCtrlPath);
        int count = 0;

        if (joanCtrl == null)
            Debug.LogWarning($"[FixSceneState] Controller introuvable : {JoanCtrlPath}");
        if (goblinCtrl == null)
            Debug.LogWarning($"[FixSceneState] Controller introuvable : {GoblinCtrlPath}");

        foreach (var anim in Object.FindObjectsByType<Animator>())
        {
            // Déterminer quel controller assigner selon la présence de PlayerMovement
            bool isPlayer = anim.GetComponent<PlayerMovement>() != null;
            bool isEnemy  = anim.GetComponent<EnemyController>() != null;

            RuntimeAnimatorController target = null;
            if      (isPlayer && joanCtrl   != null) target = joanCtrl;
            else if (isEnemy  && goblinCtrl != null) target = goblinCtrl;
            else continue;   // Animator inconnu → ignorer

            if (anim.runtimeAnimatorController == target) continue;  // déjà ok

            var so   = new SerializedObject(anim);
            var prop = so.FindProperty("m_Controller");
            if (prop != null)
            {
                prop.objectReferenceValue = target;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(anim);
                count++;
            }
        }

        AssetDatabase.SaveAssets();
        return count;
    }

    // ── Supprime les doublons de Player ───────────────────────────────────────

    private static int RemoveDuplicatePlayers()
    {
        var all = Object.FindObjectsByType<PlayerMovement>();
        if (all.Length <= 1) return 0;

        int removed = 0;
        for (int i = 1; i < all.Length; i++)
        {
            Debug.Log($"[FixSceneState] Suppression doublon : '{all[i].gameObject.name}'");
            Object.DestroyImmediate(all[i].gameObject);
            removed++;
        }
        return removed;
    }

    // ── Câble l'Animator dans PlayerMovement ──────────────────────────────────

    private static void FixPlayerComponents()
    {
        var pm = Object.FindAnyObjectByType<PlayerMovement>();
        if (pm == null) return;

        var so       = new SerializedObject(pm);
        var animProp = so.FindProperty("animator");
        if (animProp != null && animProp.objectReferenceValue == null)
        {
            var anim = pm.GetComponent<Animator>();
            if (anim != null)
            {
                animProp.objectReferenceValue = anim;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(pm);
            }
        }

        if (!pm.enabled)
        {
            pm.enabled = true;
            EditorUtility.SetDirty(pm);
        }
    }

    // ── Remet les plateformes sur le layer Ground ─────────────────────────────

    private static int FixPlatformLayers()
    {
        int groundIdx = LayerMask.NameToLayer("Ground");
        if (groundIdx < 0) return 0;

        int count = 0;
        var root = GameObject.Find("Platforms");
        if (root != null)
        {
            if (root.layer != groundIdx) { root.layer = groundIdx; EditorUtility.SetDirty(root); }
            foreach (Transform child in root.transform)
            {
                if (child.gameObject.layer == groundIdx) continue;
                child.gameObject.layer = groundIdx;
                EditorUtility.SetDirty(child.gameObject);
                count++;
            }
        }
        return count;
    }

    // ── Recâble la caméra vers le bon Player ──────────────────────────────────

    private static void WireCameraToPlayer()
    {
        var cf = Object.FindAnyObjectByType<CameraFollow>();
        if (cf == null) return;
        var pm = Object.FindAnyObjectByType<PlayerMovement>();
        if (pm == null) return;

        var so = new SerializedObject(cf);
        var tp = so.FindProperty("target");
        if (tp == null) return;
        var cur = tp.objectReferenceValue as Transform;
        if (cur != null && cur.GetComponent<PlayerMovement>() != null) return;

        tp.objectReferenceValue = pm.transform;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(cf);
    }

    // ── Nettoie les doublons de background et reconstruit ────────────────────

    private static int RebuildBackground()
    {
        int before = Object.FindObjectsByType<ParallaxLayer>().Length;

        bool found = true;
        while (found)
        {
            var old = GameObject.Find("ParallaxLayers");
            if (old != null) Object.DestroyImmediate(old);
            else found = false;
        }

        GameSceneBuilder.RebuildBackgroundOnly();

        int after = Object.FindObjectsByType<ParallaxLayer>().Length;
        return Mathf.Max(0, before - after);
    }
}
