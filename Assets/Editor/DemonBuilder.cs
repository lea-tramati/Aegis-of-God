using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Construit les ennemis RedDemon (niveaux 3-4) et TheDarkRedOne (niveau 5).
///
/// Frames 200×200 px → PPU = 100 → 2 unités par frame en monde Unity.
/// EnemyController requiert les params : Speed (Float), IsHit (Trigger), IsDead (Bool).
/// </summary>
public static class DemonBuilder
{
    // ── RedDemon ───────────────────────────────────────────────────────────────
    private const string RDDir     = "Assets/Sprites/Enemy/RedDemon/";
    private const string RDCtrl    = RDDir + "RedDemon.controller";
    private const int    PPU       = 100;   // 200 px / 100 = 2 unités
    private const int    FrameSize = 200;   // px par frame (carré)

    private static readonly (string file, string name, int count, bool loop)[] RDSheets =
    {
        ("Idle.png",      "RDIdle",   4, true),
        ("Run.png",       "RDRun",    8, true),
        ("Take hit.png",  "RDHit",    3, false),
        ("Death.png",     "RDDeath",  7, false),
    };

    // ── TheDarkRedOne ─────────────────────────────────────────────────────────
    private const string TDDir  = "Assets/Sprites/Enemy/TheDarkRedOne/";
    private const string TDCtrl = TDDir + "TheDarkRedOne.controller";

    private static readonly (string file, string name, int count, bool loop)[] TDSheets =
    {
        ("Idle.png",      "TDIdle",   8, true),
        ("Run.png",       "TDRun",    8, true),
        ("Take Hit.png",  "TDHit",    4, false),
        ("Death.png",     "TDDeath",  6, false),
    };

    // ── Menus ─────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Build RedDemon Enemy")]
    public static void BuildRedDemon()
    {
        Build(RDDir, RDSheets, RDCtrl, "RedDemon");
        Debug.Log("[DemonBuilder] RedDemon prêt.");
    }

    [MenuItem("Tools/Build TheDarkRedOne Enemy")]
    public static void BuildDarkRedOne()
    {
        Build(TDDir, TDSheets, TDCtrl, "TheDarkRedOne");
        Debug.Log("[DemonBuilder] TheDarkRedOne prêt.");
    }

    // ── Pipeline interne ──────────────────────────────────────────────────────

    private static void Build(string dir,
                               (string file, string name, int count, bool loop)[] sheets,
                               string ctrlPath, string prefix)
    {
        // 1. Découper les spritesheets
        foreach (var s in sheets)
            SliceSheet(dir + s.file, s.name, s.count);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 2. Clips
        EnsureClips(dir, sheets);
        foreach (var s in sheets)
            PopulateClip(dir + s.name + ".anim", dir + s.file, s.loop);
        AssetDatabase.SaveAssets();

        // 3. Contrôleur
        BuildController(dir, sheets, ctrlPath, prefix);
        AssetDatabase.Refresh();
    }

    // ── Placement ─────────────────────────────────────────────────────────────

    /// <summary>Spawne des RedDemons aux positions données (Level 3-4).</summary>
    public static void PlaceRedDemonsAt(Vector3[] positions)
    {
        BuildRedDemon();   // garantit que les assets existent
        PlaceAt(positions, RDCtrl, RDDir + "Idle.png", "RedDemon", "Enemies_RD");
    }

    /// <summary>Spawne des TheDarkRedOne aux positions données (Level 5).</summary>
    public static void PlaceDarkRedOnesAt(Vector3[] positions)
    {
        BuildDarkRedOne();
        PlaceAt(positions, TDCtrl, TDDir + "Idle.png", "TheDarkRedOne", "Enemies_TD");
    }

    private static void PlaceAt(Vector3[] positions, string ctrlPath, string idlePath,
                                 string prefixName, string rootName)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
        if (ctrl == null)
        {
            Debug.LogError($"[DemonBuilder] Contrôleur introuvable : {ctrlPath}");
            return;
        }

        var existing = GameObject.Find(rootName);
        if (existing != null) Object.DestroyImmediate(existing);

        var root = new GameObject(rootName);
        foreach (var pos in positions)
            SpawnDemon(root.transform, pos, ctrl, idlePath, prefixName);
    }

    // ── Spawn d'un ennemi ─────────────────────────────────────────────────────

    private static void SpawnDemon(Transform parent, Vector3 pos,
                                    RuntimeAnimatorController ctrl,
                                    string idlePath, string prefixName)
    {
        var go = new GameObject(prefixName);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        // Scale ×1.35 → même taille monde que le joueur (200px/PPU100 × 1.35 = 2.7u)
        go.transform.localScale = new Vector3(1.65f, 1.65f, 1f);   // légèrement agrandi (L3-L5)

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) go.layer = enemyLayer;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "front";
        sr.sortingOrder     = 9;

        // Sprite de départ : frame 0 de l'animation Idle
        var idleSprites = AssetDatabase.LoadAllAssetsAtPath(idlePath)
                              .OfType<Sprite>()
                              .OrderBy(s =>
                              {
                                  int p = s.name.LastIndexOf('_');
                                  return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0;
                              })
                              .ToArray();
        if (idleSprites.Length > 0) sr.sprite = idleSprites[0];

        var anim = go.AddComponent<Animator>();
        anim.applyRootMotion = false;
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation         = true;
        rb.gravityScale           = 3.5f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var noFric = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(
                         "Assets/Materials/No Friction.physicsMaterial2D");

        var col = go.AddComponent<BoxCollider2D>();
        col.size   = new Vector2(0.9f, 1.8f);   // local space → ×1.35 = même taille world que le joueur
        col.offset = new Vector2(0f, -0.1f);
        if (noFric != null) col.sharedMaterial = noFric;

        var ec   = go.AddComponent<EnemyController>();
        var ecSO = new SerializedObject(ec);

        var animProp = ecSO.FindProperty("animator");
        if (animProp != null) animProp.objectReferenceValue = anim;

        var glProp = ecSO.FindProperty("groundLayer");
        if (glProp != null) glProp.intValue = LayerMask.GetMask("Ground");

        ecSO.ApplyModifiedProperties();
    }

    // ── Découpage spritesheet ─────────────────────────────────────────────────

    private static void SliceSheet(string path, string name, int count)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogError($"[DemonBuilder] Introuvable : {path}"); return; }

        imp.textureType         = TextureImporterType.Sprite;
        imp.spriteImportMode    = SpriteImportMode.Multiple;
        imp.filterMode          = FilterMode.Bilinear;   // sprites HD → bilinear
        imp.spritePixelsPerUnit = PPU;
        imp.alphaIsTransparency = true;
        imp.textureCompression  = TextureImporterCompression.Uncompressed;

        // Vider la table interne pour éviter les GUIDs fantômes
        var so = new SerializedObject(imp);
        var table = so.FindProperty("internalIDToNameTable");
        if (table != null && table.isArray) { table.ClearArray(); so.ApplyModifiedProperties(); }

#pragma warning disable CS0618
        var metas = new SpriteMetaData[count];
        for (int i = 0; i < count; i++)
        {
            metas[i] = new SpriteMetaData
            {
                name      = $"{name}_{i}",
                rect      = new Rect(i * FrameSize, 0, FrameSize, FrameSize),
                pivot     = new Vector2(0.5f, 0.5f),
                alignment = (int)SpriteAlignment.Center
            };
        }
        imp.spritesheet = metas;
#pragma warning restore CS0618

        imp.SaveAndReimport();
        Debug.Log($"[DemonBuilder] {name} : {count} frames.");
    }

    // ── Clips ─────────────────────────────────────────────────────────────────

    private static void EnsureClips(string dir,
                                     (string file, string name, int count, bool loop)[] sheets)
    {
        foreach (var s in sheets)
        {
            var p = dir + s.name + ".anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(p) != null) continue;
            AssetDatabase.CreateAsset(new AnimationClip { name = s.name }, p);
        }
        AssetDatabase.SaveAssets();
    }

    private static void PopulateClip(string clipPath, string sheetPath, bool loop)
    {
        AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);

        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
            .OfType<Sprite>()
            .OrderBy(s =>
            {
                int p = s.name.LastIndexOf('_');
                return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0;
            })
            .ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogWarning($"[DemonBuilder] Aucun sprite dans {sheetPath}.");
            return;
        }

        string clipName = Path.GetFileNameWithoutExtension(clipPath);
        if (AssetDatabase.LoadAssetAtPath<Object>(clipPath) != null)
            AssetDatabase.DeleteAsset(clipPath);

        var clip = new AnimationClip { name = clipName };
        AssetDatabase.CreateAsset(clip, clipPath);

        const int fps = 10;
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
        Debug.Log($"[DemonBuilder] {clipName} : {sprites.Length} frames.");
    }

    // ── Contrôleur ────────────────────────────────────────────────────────────

    private static void BuildController(string dir,
                                         (string file, string name, int count, bool loop)[] sheets,
                                         string ctrlPath, string prefix)
    {
        AnimatorController ctrl;
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (existing != null)
        {
            ctrl = existing;
            while (ctrl.parameters.Length > 0) ctrl.RemoveParameter(0);
            var smClean = ctrl.layers[0].stateMachine;
            foreach (var cs in smClean.states) smClean.RemoveState(cs.state);
            foreach (var at in smClean.anyStateTransitions) smClean.RemoveAnyStateTransition(at);
            EditorUtility.SetDirty(ctrl);
        }
        else
        {
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        }

        var sm = ctrl.layers[0].stateMachine;
        foreach (var cs in sm.states) sm.RemoveState(cs.state);

        ctrl.AddParameter("Speed",  AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsHit",  AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

        // Retrouver les noms de clips correspondants
        string idleName  = sheets.First(s => s.file.StartsWith("Idle")).name;
        string runName   = sheets.First(s => s.file.StartsWith("Run")).name;
        string hitName   = sheets.First(s => s.file.ToLower().StartsWith("take")).name;
        string deathName = sheets.First(s => s.file.StartsWith("Death")).name;

        var sIdle  = AddState(sm, "Idle",  dir + idleName  + ".anim", new Vector3(250,   0, 0));
        var sRun   = AddState(sm, "Run",   dir + runName   + ".anim", new Vector3(250,  80, 0));
        var sHit   = AddState(sm, "Hit",   dir + hitName   + ".anim", new Vector3(480,  50, 0));
        var sDeath = AddState(sm, "Death", dir + deathName + ".anim", new Vector3(480, -80, 0));

        sm.defaultState = sIdle;

        // AnyState → Death
        var td = sm.AddAnyStateTransition(sDeath);
        td.hasExitTime = false; td.duration = 0f;
        td.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
        td.canTransitionToSelf = false;

        // AnyState → Hit
        var th = sm.AddAnyStateTransition(sHit);
        th.hasExitTime = false; th.duration = 0f;
        th.AddCondition(AnimatorConditionMode.If, 0, "IsHit");
        th.canTransitionToSelf = false;

        // Hit → Idle
        var t = sHit.AddTransition(sIdle);
        t.hasExitTime = true; t.exitTime = 0.9f; t.duration = 0.05f;

        // Idle ↔ Run
        t = sIdle.AddTransition(sRun);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        t = sRun.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        AssetDatabase.SaveAssets();
        Debug.Log($"[DemonBuilder] {prefix}.controller créé.");
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name,
                                           string clipPath, Vector3 pos)
    {
        var state = sm.AddState(name, pos);
        var clip  = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip != null) state.motion = clip;
        else Debug.LogWarning($"[DemonBuilder] Clip absent : {clipPath}");
        return state;
    }
}
