using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tools > Replace Characters
/// Supprime tous les objets Player et Enemies existants (quel que soit leur état),
/// puis recrée un Player propre + 4 gobelins, câblés correctement.
/// Ne touche pas aux plateformes, background, caméra, HUD.
/// </summary>
public static class ReplaceCharacters
{
    [MenuItem("Tools/Replace Characters (Joan + Gobelins)")]
    public static void Replace()
    {
        // ── 0. Corriger le PPU des sprites joueur ─────────────────────────────
        // Les PNGs numérotés ont 100 PPU par défaut → sprites de 0.17×0.41 unités.
        // On force 16 PPU → 1.06×2.56 unités (visible dans la scène).
        FixPlayerSpritePPU();

        // ── 1. Rebuild assets en premier ──────────────────────────────────────
        GameSceneBuilder.BuildGameScene();   // sprites + clips + controllers

        // ── 2. Supprimer TOUS les objets Player (peu importe le nom) ──────────
        foreach (var pm in Object.FindObjectsByType<PlayerMovement>())
            Object.DestroyImmediate(pm.gameObject);

        // Supprimer le GO "Enemies" s'il existe
        bool found = true;
        while (found) { var e = GameObject.Find("Enemies"); if (e) Object.DestroyImmediate(e); else found = false; }

        // ── 3. Créer un Player propre ─────────────────────────────────────────
        var player = BuildPlayer();

        // ── 4. Câbler la caméra → nouveau Player ──────────────────────────────
        var cf = Object.FindAnyObjectByType<CameraFollow>();
        if (cf != null)
        {
            var so = new SerializedObject(cf);
            var tp = so.FindProperty("target");
            if (tp != null) { tp.objectReferenceValue = player.transform; so.ApplyModifiedProperties(); EditorUtility.SetDirty(cf); }
        }

        // ── 5. Placer les gobelins ─────────────────────────────────────────────
        EnemyBuilder.PlaceEnemies();

        // ── 6. Remettre les plateformes sur le layer Ground ───────────────────
        FixPlatformLayers();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog("Personnages recréés !",
            "✓ Joan d'Arc créée (échelle 1, controller câblé).\n" +
            "✓ 4 gobelins placés.\n" +
            "✓ Caméra recâblée.\n\n" +
            "Ctrl+S pour sauvegarder, puis Play.", "OK");
    }

    // ── Correction PPU sprites joueur ────────────────────────────────────────

    /// <summary>
    /// Force spritePixelsPerUnit = 16 sur tous les PNG multiples de Assets/Sprites/Player/.
    /// 17 px / 16 PPU = 1.06 unités de large  |  41 px / 16 PPU = 2.56 unités de haut.
    /// </summary>
    private static void FixPlayerSpritePPU()
    {
        const int targetPPU = 16;
        var dir = System.IO.Path.Combine(Application.dataPath, "Sprites", "Player");
        if (!System.IO.Directory.Exists(dir)) return;

        foreach (var fullPath in System.IO.Directory.GetFiles(dir, "*.png"))
        {
            string assetPath = "Assets" + fullPath
                .Substring(Application.dataPath.Length)
                .Replace('\\', '/');

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null || imp.spriteImportMode != SpriteImportMode.Multiple) continue;
            if (imp.spritePixelsPerUnit == targetPPU) continue;

            imp.spritePixelsPerUnit = targetPPU;
            imp.SaveAndReimport();
            Debug.Log($"[ReplaceCharacters] PPU → {targetPPU} : {assetPath}");
        }
    }

    // ── Construction du Player ────────────────────────────────────────────────

    private static GameObject BuildPlayer()
    {
        var go = new GameObject("Player");
        go.tag = "Player";
        go.transform.position = new Vector3(-8f, -1.6f, 0f);
        // Échelle 1 : les sprites 68×68 à 32 PPU font 2.125 unités monde — visible et correct

        // SpriteRenderer
        var psr = go.AddComponent<SpriteRenderer>();
        psr.sortingLayerName = "front";
        psr.sortingOrder     = 10;
        // Sprite initial : premier sprite de la feuille Idle (si disponible)
        var idleFirst = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Player/1 - Idle.png")
            .OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
        if (idleFirst != null) psr.sprite = idleFirst;
        else Debug.LogWarning("[ReplaceCharacters] Idle sprites introuvables : vérifier 'Assets/Sprites/Player/1 - Idle.png'.");

        // Animator + controller câblé par CHEMIN
        var anim = go.AddComponent<Animator>();
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                       "Assets/Sprites/Player/JoanArc.controller");
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        else Debug.LogWarning("[ReplaceCharacters] JoanArc.controller introuvable.");

        // Rigidbody2D
        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation         = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.gravityScale           = 3.5f;

        // Matériau sans friction
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/Materials/No Friction.physicsMaterial2D");

        // BoxCollider2D
        var col = go.AddComponent<BoxCollider2D>();
        col.size   = new Vector2(0.9f, 1.8f);
        col.offset = Vector2.zero;
        if (mat != null) col.sharedMaterial = mat;

        // GroundCheck (enfant)
        var gc = new GameObject("GroundCheck");
        gc.transform.SetParent(go.transform, false);
        gc.transform.localPosition = new Vector3(0f, -0.95f, 0f);

        // PlayerMovement — câblé via SerializedObject
        var pm   = go.AddComponent<PlayerMovement>();
        var pmSO = new SerializedObject(pm);
        var gcProp = pmSO.FindProperty("groundCheck");
        if (gcProp  != null) gcProp.objectReferenceValue = gc.transform;
        var glProp = pmSO.FindProperty("groundLayer");
        if (glProp  != null) glProp.intValue = LayerMask.GetMask("Ground");
        var anProp = pmSO.FindProperty("animator");
        if (anProp  != null) anProp.objectReferenceValue = anim;
        pmSO.ApplyModifiedProperties();

        go.AddComponent<PlayerHealth>();

        Debug.Log("[ReplaceCharacters] Player créé à (-8, -1.6) échelle 1.");
        return go;
    }

    // ── Layer Ground sur les plateformes ─────────────────────────────────────

    private static void FixPlatformLayers()
    {
        int groundIdx = LayerMask.NameToLayer("Ground");
        if (groundIdx < 0) return;
        var root = GameObject.Find("Platforms");
        if (root == null) return;
        root.layer = groundIdx;
        foreach (Transform child in root.transform)
        {
            child.gameObject.layer = groundIdx;
            EditorUtility.SetDirty(child.gameObject);
        }
    }
}
