using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Tools > Build Goblin Enemy   — découpe sprites + crée clips + contrôleur
/// Tools > Build Goblin Enemy + Place in Scene — tout en un
/// </summary>
public static class EnemyBuilder
{
    private const string Dir      = "Assets/Sprites/Enemy/";
    private const string Pfx      = "goblin scout - silhouette all animations-";
    private const string CtrlPath = Dir + "Goblin.controller";

    // (fichier source, nom interne, nombre de frames, boucle)
    // Counts vérifiés sur les JSON Aseprite : idle=8 walk=8 run=8 hit=3 death=12
    private static readonly (string file, string name, int count, bool loop)[] Sheets =
    {
        (Pfx + "idle.png",    "GoblinIdle",  8,  true),
        (Pfx + "walk.png",    "GoblinWalk",  8,  true),
        (Pfx + "run.png",     "GoblinRun",   8,  true),
        (Pfx + "hit.png",     "GoblinHit",   3,  false),
        (Pfx + "death 1.png", "GoblinDeath", 12, false),
    };

    // ── Entrées menu ──────────────────────────────────────────────────────────

    [MenuItem("Tools/Build Goblin Enemy")]
    public static void Build()
    {
        // 1. Découper les spritesheets
        foreach (var s in Sheets)
            SliceSheet(Dir + s.file, s.name, s.count);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 2. Créer + remplir les clips d'animation
        EnsureClips();
        foreach (var s in Sheets)
            PopulateClip(Dir + s.name + ".anim", Dir + s.file, s.loop);
        AssetDatabase.SaveAssets();

        // 3. Contrôleur d'animation
        BuildController();

        AssetDatabase.Refresh();
        Debug.Log("[EnemyBuilder] Goblin prêt. Lance 'Build Goblin Enemy + Place in Scene' ou 'Build Game Scene'.");
    }

    /// <summary>
    /// Construit les assets goblin ET place les ennemis dans la scène active.
    /// Raccourci : évite d'avoir à lancer les deux menus séparément.
    /// </summary>
    [MenuItem("Tools/Build Goblin Enemy + Place in Scene")]
    public static void BuildAndPlace()
    {
        Build();
        PlaceEnemies();
    }

    // ── Placement dans la scène ────────────────────────────────────────────────

    /// <summary>
    /// Place les goblins dans la scène active.
    /// Prérequis : Build() doit avoir été appelé avant (GameSceneBuilder le fait automatiquement).
    /// </summary>
    public static void PlaceEnemies()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
        if (ctrl == null)
        {
            Debug.LogError("[EnemyBuilder] Goblin.controller introuvable. Lance d'abord Tools > Build Goblin Enemy.");
            return;
        }

        // Nettoyer les goblins existants
        var existing = GameObject.Find("Enemies");
        if (existing != null) Object.DestroyImmediate(existing);

        var root = new GameObject("Enemies");

        // ── Positions des goblins ──────────────────────────────────────────────
        // Calcul : centreY = platformTop + demi-hauteur_collider (0.8) + epsilon
        // Plateformes définies dans GameSceneBuilder :
        //   x=-3,  y=-1,   taille=(6,0.5)  → top=-0.75  → centreGoblin= 0.05
        //   x=6,   y=0.5,  taille=(5,0.5)  → top= 0.75  → centreGoblin= 1.55
        //   x=22,  y=2,    taille=(5,0.5)  → top= 2.25  → centreGoblin= 3.05
        //   sol principal y=-3, taille=(60,1) → top=-2.5  → centreGoblin=-1.70
        Vector3[] positions =
        {
            new Vector3(-3f,   0.1f, 0f),   // plateforme 1  (top=-0.75)
            new Vector3( 6f,   1.6f, 0f),   // plateforme 2  (top=0.75)
            new Vector3(22f,   3.1f, 0f),   // plateforme 3  (top=2.25)
            new Vector3(32f,  -1.7f, 0f),   // sol principal (top=-2.5)
        };

        foreach (var pos in positions)
            SpawnGoblin(root.transform, pos, ctrl);
    }

    // ── Placement dans la scène (positions personnalisées) ────────────────────

    /// <summary>Spawne des goblins aux positions données dans le parent "Enemies".</summary>
    public static void PlaceEnemiesAt(Vector3[] positions)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
        if (ctrl == null)
        {
            Debug.LogError("[EnemyBuilder] Goblin.controller introuvable. Lance d'abord Tools > Build Goblin Enemy.");
            return;
        }

        var existing = GameObject.Find("Enemies");
        if (existing != null) Object.DestroyImmediate(existing);

        var root = new GameObject("Enemies");
        foreach (var pos in positions)
            SpawnGoblin(root.transform, pos, ctrl);
    }

    // ── Création d'un goblin ───────────────────────────────────────────────────

    public static void SpawnGoblin(Transform parent, Vector3 pos,
                                    RuntimeAnimatorController ctrl)
    {
        var go = new GameObject("Goblin");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        // Couche "Enemy" → Physics2D.IgnoreLayerCollision avec "Player" dans EnemyController
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) go.layer = enemyLayer;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "front";
        sr.sortingOrder     = 9;

        // Sprite de départ : GoblinIdle_0 → visible immédiatement avant que l'Animator joue
        var idleSprites = AssetDatabase.LoadAllAssetsAtPath(Dir + Pfx + "idle.png")
                              .OfType<Sprite>()
                              .OrderBy(s => { int p = s.name.LastIndexOf('_');
                                              return p >= 0 && int.TryParse(s.name[(p+1)..], out int n) ? n : 0; })
                              .ToArray();
        if (idleSprites.Length > 0) sr.sprite = idleSprites[0];

        var anim = go.AddComponent<Animator>();
        anim.applyRootMotion = false;   // les clips ne contiennent que m_Sprite, pas de root motion
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation         = true;
        rb.gravityScale           = 3.5f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        // Material sans friction → le goblin ne s'accroche plus sur les bords de plateformes
        var noFric = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(
                         "Assets/Materials/No Friction.physicsMaterial2D");
        var col = go.AddComponent<BoxCollider2D>();
        col.size   = new Vector2(0.7f, 1.6f);
        col.offset = Vector2.zero;
        if (noFric != null) col.sharedMaterial = noFric;

        var ec   = go.AddComponent<EnemyController>();
        var ecSO = new SerializedObject(ec);

        // Câbler l'Animator
        var animProp = ecSO.FindProperty("animator");
        if (animProp != null) animProp.objectReferenceValue = anim;

        // Câbler le layer Ground pour la détection de bords
        var glProp = ecSO.FindProperty("groundLayer");
        if (glProp != null) glProp.intValue = LayerMask.GetMask("Ground");

        ecSO.ApplyModifiedProperties();
    }

    // ── Découpage spritesheet ─────────────────────────────────────────────────

    private static void SliceSheet(string path, string name, int count)
    {
        const int fw = 64, fh = 64;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogError($"[EnemyBuilder] Introuvable : {path}"); return; }

        imp.textureType         = TextureImporterType.Sprite;
        imp.spriteImportMode    = SpriteImportMode.Multiple;
        imp.filterMode          = FilterMode.Point;
        imp.spritePixelsPerUnit = 32;
        imp.alphaIsTransparency = true;
        imp.textureCompression  = TextureImporterCompression.Uncompressed;

        // Vider internalIDToNameTable avant de définir les nouveaux sprites.
        // Sans ce nettoyage, les anciens FileIDs (longs) persistent en parallèle
        // des nouveaux (courts), ce qui crée une incohérence : LoadAllAssetsAtPath
        // ne retrouve plus les sprites référencés dans les clips → animation vide.
        var so = new SerializedObject(imp);
        var table = so.FindProperty("internalIDToNameTable");
        if (table != null && table.isArray)
        {
            table.ClearArray();
            so.ApplyModifiedProperties();
        }

#pragma warning disable CS0618
        var metas = new SpriteMetaData[count];
        for (int i = 0; i < count; i++)
        {
            metas[i] = new SpriteMetaData
            {
                name      = $"{name}_{i}",
                rect      = new Rect(i * fw, 0, fw, fh),
                pivot     = new Vector2(0.5f, 0.5f),
                alignment = (int)SpriteAlignment.Center
            };
        }
        imp.spritesheet = metas;
#pragma warning restore CS0618

        imp.SaveAndReimport();
        Debug.Log($"[EnemyBuilder] {name} : {count} frames.");
    }

    // ── Clips d'animation ─────────────────────────────────────────────────────

    private static void EnsureClips()
    {
        foreach (var s in Sheets)
        {
            var p = Dir + s.name + ".anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(p) != null) continue;
            var c = new AnimationClip { name = s.name };
            AssetDatabase.CreateAsset(c, p);
        }
        AssetDatabase.SaveAssets();
    }

    private static void PopulateClip(string clipPath, string sheetPath, bool loop)
    {
        // Import synchrone obligatoire pour garantir que les sprites sont prêts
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
            Debug.LogWarning($"[EnemyBuilder] Aucun sprite dans {sheetPath} — relance le build.");
            return;
        }

        // Fix Unity 6 : supprimer + recréer le clip garantit que SetObjectReferenceCurve
        // persiste les PPtrCurves. Modifier un clip existant chargé de disque échoue silencieusement.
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
        Debug.Log($"[EnemyBuilder] {clipName} : {sprites.Length} frames.");
    }

    // ── Contrôleur Animator ───────────────────────────────────────────────────

    private static void BuildController()
    {
        // Charge l'existant si présent (évite de recréer un nouveau GUID)
        AnimatorController ctrl;
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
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
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        }

        var sm   = ctrl.layers[0].stateMachine;
        foreach (var cs in sm.states) sm.RemoveState(cs.state);

        ctrl.AddParameter("Speed",  AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsHit",  AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

        var sIdle  = AddState(sm, "Idle",  Dir + "GoblinIdle.anim",  new Vector3(250,   0, 0));
        var sWalk  = AddState(sm, "Walk",  Dir + "GoblinWalk.anim",  new Vector3(250,  80, 0));
        var sRun   = AddState(sm, "Run",   Dir + "GoblinRun.anim",   new Vector3(250, 160, 0));
        var sHit   = AddState(sm, "Hit",   Dir + "GoblinHit.anim",   new Vector3(480,  50, 0));
        var sDeath = AddState(sm, "Death", Dir + "GoblinDeath.anim", new Vector3(480, -80, 0));

        sm.defaultState = sIdle;

        // AnyState → Death (priorité absolue)
        var td = sm.AddAnyStateTransition(sDeath);
        td.hasExitTime = false; td.duration = 0f;
        td.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
        td.canTransitionToSelf = false;

        // AnyState → Hit
        var th = sm.AddAnyStateTransition(sHit);
        th.hasExitTime = false; th.duration = 0f;
        th.AddCondition(AnimatorConditionMode.If, 0, "IsHit");
        th.canTransitionToSelf = false;

        // Hit → Idle (fin animation)
        var t = sHit.AddTransition(sIdle);
        t.hasExitTime = true; t.exitTime = 0.9f; t.duration = 0.05f;

        // Idle ↔ Walk
        t = sIdle.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        t = sWalk.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Walk ↔ Run (vitesse de chasse = 4, seuil à 3)
        t = sWalk.AddTransition(sRun);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Greater, 3f, "Speed");

        t = sRun.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 3f, "Speed");
        t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        t = sRun.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        AssetDatabase.SaveAssets();
        Debug.Log("[EnemyBuilder] Goblin.controller créé.");
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name,
                                           string clipPath, Vector3 pos)
    {
        var state = sm.AddState(name, pos);
        var clip  = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip != null) state.motion = clip;
        else Debug.LogWarning($"[EnemyBuilder] Clip absent : {clipPath}");
        return state;
    }
}
