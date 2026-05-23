using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Fix Player Sprites
/// Reconstruit les clips d'animation du joueur à partir des PNG numérotés
/// (1 - Idle.png … 15 - death.png) déjà découpés par Unity, puis recrée
/// JoanArc.controller et met à jour le joueur dans la scène.
/// </summary>
public static class PlayerSpriteFixer
{
    private const string CtrlPath = "Assets/Sprites/Player/JoanArc.controller";

    // PNG numérotés déjà découpés par Unity (internalIDToNameTable correct).
    // Pas besoin de les re-slicer : LoadAllAssetsAtPath retourne les sprites directement.
    private static readonly (string anim, string sheet, bool loop)[] Clips =
    {
        ("Assets/Sprites/Player/Anim_Idle.anim",      "Assets/Sprites/Player/1 - Idle.png",           true),
        ("Assets/Sprites/Player/Anim_Walk.anim",      "Assets/Sprites/Player/2 - Run.png",            true),
        ("Assets/Sprites/Player/Anim_Run.anim",       "Assets/Sprites/Player/2 - Run.png",            true),
        ("Assets/Sprites/Player/Anim_Jump.anim",      "Assets/Sprites/Player/3 - jump.png",           false),
        ("Assets/Sprites/Player/Anim_Crouch.anim",    "Assets/Sprites/Player/4 - mid-air.png",        true),
        ("Assets/Sprites/Player/Anim_Death.anim",     "Assets/Sprites/Player/15 - death.png",         false),
        ("Assets/Sprites/Player/Anim_IdleFight.anim", "Assets/Sprites/Player/9 - idle-up-attack.png", true),
        ("Assets/Sprites/Player/Anim_Grab.anim",      "Assets/Sprites/Player/10 - attack 1.png",      false),
    };

    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Fix Player Sprites")]
    public static void FixPlayerSprites()
    {
        // ── Étape 1 : Recréer les clips d'animation ───────────────────────────
        // Les PNG numérotés sont déjà découpés → pas de re-slicing nécessaire.
        for (int i = 0; i < Clips.Length; i++)
        {
            var c = Clips[i];
            EditorUtility.DisplayProgressBar("Fix Player Sprites",
                $"Clip : {Path.GetFileNameWithoutExtension(c.anim)}", i / (float)Clips.Length * 0.5f);
            PopulateClip(c.anim, c.sheet, c.loop);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // ── Étape 2 : Rebuild JoanArc.controller ─────────────────────────────
        EditorUtility.DisplayProgressBar("Fix Player Sprites", "Rebuild JoanArc.controller…", 0.65f);
        AnimatorBuilder.Build();
        AssetDatabase.Refresh();

        // ── Étape 3 : Mettre à jour le joueur dans la scène ──────────────────
        EditorUtility.DisplayProgressBar("Fix Player Sprites", "Réassignation controller + sprite…", 0.85f);
        FixPlayerInScene();

        EditorUtility.ClearProgressBar();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log("[PlayerSpriteFixer] Terminé.");
        EditorUtility.DisplayDialog("Player Sprites corrigés !",
            "✓ Clips d'animation peuplés (nouveaux sprites)\n" +
            "✓ JoanArc.controller reconstruit\n" +
            "✓ Animator du joueur mis à jour\n" +
            "✓ Sprite Idle_0 assigné\n\n" +
            "Ctrl+S pour sauvegarder la scène.", "OK");
    }

    // ── Mise à jour du joueur dans la scène ──────────────────────────────────

    private static void FixPlayerInScene()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("[PSF] Joueur introuvable dans la scène active.");
            return;
        }

        // Réassigner le controller par chemin (pas par GUID)
        var anim = player.GetComponent<Animator>();
        if (anim != null)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
            if (ctrl != null)
            {
                var animSO = new SerializedObject(anim);
                animSO.FindProperty("m_Controller").objectReferenceValue = ctrl;
                animSO.ApplyModifiedProperties();
                Debug.Log("[PSF] Controller réassigné sur l'Animator.");
            }
            else Debug.LogWarning($"[PSF] Controller introuvable à {CtrlPath}");
        }
        else Debug.LogWarning("[PSF] Pas d'Animator sur le joueur.");

        // Assigner Idle_0 sur le SpriteRenderer
        var sr = player.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            var idleSprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Player/1 - Idle.png")
                .OfType<Sprite>()
                .OrderBy(s => {
                    int p = s.name.LastIndexOf('_');
                    return p >= 0 && int.TryParse(s.name.Substring(p + 1), out int n) ? n : 0;
                })
                .FirstOrDefault();

            if (idleSprite != null)
            {
                var srSO = new SerializedObject(sr);
                srSO.FindProperty("m_Sprite").objectReferenceValue = idleSprite;
                srSO.ApplyModifiedProperties();
                Debug.Log($"[PSF] Sprite '{idleSprite.name}' assigné.");
            }
            else Debug.LogWarning("[PSF] Aucun sprite dans '1 - Idle.png'.");

            sr.sortingLayerName = "front";
            sr.sortingOrder     = 10;
            sr.color            = Color.white;
            EditorUtility.SetDirty(sr);
        }
        else Debug.LogWarning("[PSF] Pas de SpriteRenderer sur le joueur.");

        EditorUtility.SetDirty(player);
    }

    // ── Remplissage clip (supprime + recrée pour contourner bug Unity 6) ──────

    private static void PopulateClip(string clipPath, string sheetPath, bool loop)
    {
        AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);

        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
            .OfType<Sprite>()
            .OrderBy(s => {
                int p = s.name.LastIndexOf('_');
                return p >= 0 && int.TryParse(s.name.Substring(p + 1), out int n) ? n : 0;
            })
            .ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogWarning($"[PSF] Aucun sprite dans {sheetPath}.");
            return;
        }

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
        Debug.Log($"[PSF] {clipName} : {sprites.Length} frames.");
    }
}
