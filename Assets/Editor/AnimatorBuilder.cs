using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.IO;

/// <summary>
/// Tools > Build Animator Controller
/// Crée JoanArc.controller avec 17 états couvrant toutes les spritesheets du joueur :
///   Idle, Walk, Run, Jump, MidAir, Fall, Crouch, Dash, SpecialDash,
///   IdleFight, Attack1, Attack2, JumpUpAttack, JumpDownAttack, DashAttack,
///   Hit, Death
/// </summary>
public static class AnimatorBuilder
{
    public const string CtrlPath = "Assets/Sprites/Player/JoanArc.controller";

    // ── Chemins clips ─────────────────────────────────────────────────────────
    // Convention : Assets/Sprites/Player/Anim_<Nom>.anim
    private static string C(string name) => $"Assets/Sprites/Player/Anim_{name}.anim";

    // ── Entrée menu ───────────────────────────────────────────────────────────

    [MenuItem("Tools/Build Animator Controller")]
    public static void Build()
    {
        EnsureClips();

        // Charge ou crée le contrôleur (on ne supprime JAMAIS le fichier :
        // le GUID doit rester stable pour ne pas briser les références de scène).
        AnimatorController ctrl;
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (existing != null)
        {
            ctrl = existing;
            // Purger les paramètres et états existants
            while (ctrl.parameters.Length > 0)
                ctrl.RemoveParameter(0);
            var smClean = ctrl.layers[0].stateMachine;
            foreach (var cs in smClean.states)             smClean.RemoveState(cs.state);
            foreach (var at in smClean.anyStateTransitions) smClean.RemoveAnyStateTransition(at);
            EditorUtility.SetDirty(ctrl);
        }
        else
        {
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        }

        var sm = ctrl.layers[0].stateMachine;
        // Purger le state par défaut si le contrôleur vient d'être créé
        foreach (var cs in sm.states) sm.RemoveState(cs.state);

        // ── Paramètres ────────────────────────────────────────────────────────
        ctrl.AddParameter("Speed",       AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsGrounded",  AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Jump",        AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("VelocityY",   AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsDead",      AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsFighting",  AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Attack",      AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Attack2",     AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Dash",        AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("DashAttack",  AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("JumpAttack",  AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("SpecialDash", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("IsHit",       AnimatorControllerParameterType.Trigger);

        // ── Création des états ────────────────────────────────────────────────
        // Colonne 1 : locomotion
        var sIdle     = AddState(sm, "Idle",          C("Idle"),          new Vector3(250,    0, 0));
        var sWalk     = AddState(sm, "Walk",          C("Walk"),          new Vector3(250,   80, 0));
        var sRun      = AddState(sm, "Run",           C("Run"),           new Vector3(250,  160, 0));
        var sCrouch   = AddState(sm, "Crouch",        C("Crouch"),        new Vector3(250,  -80, 0));
        // Colonne 2 : air
        var sJump     = AddState(sm, "Jump",          C("Jump"),          new Vector3(500,    0, 0));
        var sMidAir   = AddState(sm, "MidAir",        C("MidAir"),        new Vector3(500,   80, 0));
        var sFall     = AddState(sm, "Fall",          C("Fall"),          new Vector3(500,  160, 0));
        // Colonne 3 : combat
        var sIdleFight    = AddState(sm, "IdleFight",     C("IdleFight"),     new Vector3(750,    0, 0));
        var sAttack1      = AddState(sm, "Attack1",       C("Attack1"),       new Vector3(750,   80, 0));
        var sAttack2      = AddState(sm, "Attack2",       C("Attack2"),       new Vector3(750,  160, 0));
        var sJumpUpAtk    = AddState(sm, "JumpUpAttack",  C("JumpUpAttack"),  new Vector3(750,  240, 0));
        var sJumpDownAtk  = AddState(sm, "JumpDownAttack",C("JumpDownAttack"),new Vector3(750,  320, 0));
        var sDashAtk      = AddState(sm, "DashAttack",    C("DashAttack"),    new Vector3(750,  400, 0));
        // Colonne 4 : mouvements spéciaux
        var sDash         = AddState(sm, "Dash",          C("Dash"),          new Vector3(  0,    0, 0));
        var sSpecialDash  = AddState(sm, "SpecialDash",   C("SpecialDash"),   new Vector3(  0,   80, 0));
        // Colonne 5 : états négatifs
        var sHit          = AddState(sm, "Hit",           C("Hit"),           new Vector3(  0,  160, 0));
        var sDeath        = AddState(sm, "Death",         C("Death"),         new Vector3(  0,  240, 0));

        sm.defaultState = sIdle;

        // ══════════════════════════════════════════════════════════════════════
        // ── AnyState transitions (priorité décroissante : death > hit > combat)
        // ══════════════════════════════════════════════════════════════════════

        // Death (priorité absolue)
        var td = sm.AddAnyStateTransition(sDeath);
        td.hasExitTime = false; td.duration = 0f;
        td.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
        td.canTransitionToSelf = false;

        // Hit
        var th = sm.AddAnyStateTransition(sHit);
        th.hasExitTime = false; th.duration = 0f;
        th.AddCondition(AnimatorConditionMode.If, 0, "IsHit");
        th.canTransitionToSelf = false;

        // DashAttack
        var tda = sm.AddAnyStateTransition(sDashAtk);
        tda.hasExitTime = false; tda.duration = 0f;
        tda.AddCondition(AnimatorConditionMode.If, 0, "DashAttack");
        tda.canTransitionToSelf = false;

        // SpecialDash
        var tsd = sm.AddAnyStateTransition(sSpecialDash);
        tsd.hasExitTime = false; tsd.duration = 0f;
        tsd.AddCondition(AnimatorConditionMode.If, 0, "SpecialDash");
        tsd.canTransitionToSelf = false;

        // Dash
        var td2 = sm.AddAnyStateTransition(sDash);
        td2.hasExitTime = false; td2.duration = 0f;
        td2.AddCondition(AnimatorConditionMode.If, 0, "Dash");
        td2.canTransitionToSelf = false;

        // JumpUpAttack (VelocityY > 0.5 → montée)
        var tjua = sm.AddAnyStateTransition(sJumpUpAtk);
        tjua.hasExitTime = false; tjua.duration = 0f;
        tjua.AddCondition(AnimatorConditionMode.If, 0,    "JumpAttack");
        tjua.AddCondition(AnimatorConditionMode.Greater, 0.5f, "VelocityY");
        tjua.canTransitionToSelf = false;

        // JumpDownAttack (VelocityY ≤ 0.5 → descente ou apex)
        var tjda = sm.AddAnyStateTransition(sJumpDownAtk);
        tjda.hasExitTime = false; tjda.duration = 0f;
        tjda.AddCondition(AnimatorConditionMode.If, 0,   "JumpAttack");
        tjda.AddCondition(AnimatorConditionMode.Less, 0.5f, "VelocityY");
        tjda.canTransitionToSelf = false;

        // Attack2
        var ta2 = sm.AddAnyStateTransition(sAttack2);
        ta2.hasExitTime = false; ta2.duration = 0f;
        ta2.AddCondition(AnimatorConditionMode.If, 0, "Attack2");
        ta2.canTransitionToSelf = false;

        // Attack1
        var ta1 = sm.AddAnyStateTransition(sAttack1);
        ta1.hasExitTime = false; ta1.duration = 0f;
        ta1.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        ta1.canTransitionToSelf = false;

        // Jump
        var tj = sm.AddAnyStateTransition(sJump);
        tj.hasExitTime = false; tj.duration = 0f;
        tj.AddCondition(AnimatorConditionMode.If, 0, "Jump");
        tj.canTransitionToSelf = false;

        // ══════════════════════════════════════════════════════════════════════
        // ── Transitions de locomotion ─────────────────────────────────────────
        // ══════════════════════════════════════════════════════════════════════

        AnimatorStateTransition t;

        // Idle → Walk (vitesse faible, debout)
        t = sIdle.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Greater,  0.1f, "Speed");
        t.AddCondition(AnimatorConditionMode.IfNot,    0,    "IsCrouching");

        // Idle → Crouch
        t = sIdle.AddTransition(sCrouch);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If, 0, "IsCrouching");

        // Idle → Fall (quitte le sol sans sauter)
        t = sIdle.AddTransition(sFall);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");

        // Idle ↔ IdleFight
        t = sIdle.AddTransition(sIdleFight);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If, 0, "IsFighting");

        // Walk → Idle
        t = sWalk.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Walk → Run
        t = sWalk.AddTransition(sRun);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Greater, 5.5f, "Speed");

        // Walk → Fall
        t = sWalk.AddTransition(sFall);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");

        // Run → Walk
        t = sRun.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less,    5.5f, "Speed");
        t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        // Run → Idle
        t = sRun.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Run → Fall
        t = sRun.AddTransition(sFall);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");

        // Crouch → Idle
        t = sCrouch.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsCrouching");

        // ══════════════════════════════════════════════════════════════════════
        // ── Transitions de saut / air ─────────────────────────────────────────
        // ══════════════════════════════════════════════════════════════════════

        // Jump → atterrissage rapide (avant la fin de l'anim)
        t = sJump.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If,   0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Less,  0.1f, "Speed");

        t = sJump.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If,      0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Greater,  0.1f, "Speed");

        // Jump → MidAir (apex : velocité < 2, encore en l'air)
        t = sJump.AddTransition(sMidAir);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Less,  2.0f, "VelocityY");

        // MidAir → Fall (chute rapide)
        t = sMidAir.AddTransition(sFall);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0,     "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Less,  -3.0f, "VelocityY");

        // MidAir → Atterrissage
        t = sMidAir.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If,  0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        t = sMidAir.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.If,      0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Greater,  0.1f, "Speed");

        // Fall → Idle
        t = sFall.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.1f;
        t.AddCondition(AnimatorConditionMode.If,  0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Fall → Walk
        t = sFall.AddTransition(sWalk);
        t.hasExitTime = false; t.duration = 0.1f;
        t.AddCondition(AnimatorConditionMode.If,      0,    "IsGrounded");
        t.AddCondition(AnimatorConditionMode.Greater,  0.1f, "Speed");

        // ══════════════════════════════════════════════════════════════════════
        // ── IdleFight ─────────────────────────────────────────────────────────
        // ══════════════════════════════════════════════════════════════════════

        t = sIdleFight.AddTransition(sIdle);
        t.hasExitTime = false; t.duration = 0.05f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsFighting");

        // ══════════════════════════════════════════════════════════════════════
        // ── Retours vers Idle (fin d'animation, hasExitTime) ──────────────────
        // ══════════════════════════════════════════════════════════════════════

        AddExitToIdle(sAttack1,     sIdle, 0.9f);
        AddExitToIdle(sAttack2,     sIdle, 0.9f);
        AddExitToIdle(sJumpUpAtk,   sIdle, 0.9f);
        AddExitToIdle(sJumpDownAtk, sIdle, 0.9f);
        AddExitToIdle(sDashAtk,     sIdle, 0.9f);
        AddExitToIdle(sDash,        sIdle, 0.9f);
        AddExitToIdle(sSpecialDash, sIdle, 0.9f);
        AddExitToIdle(sHit,         sIdle, 0.9f);

        // Death → Idle (après résurrection, joue jusqu'au bout avant de passer)
        t = sDeath.AddTransition(sIdle);
        t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.1f;
        t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");

        // ══════════════════════════════════════════════════════════════════════

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[AnimatorBuilder] JoanArc.controller recréé — 17 états (petit perso, bandeau noir).");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static AnimatorState AddState(AnimatorStateMachine sm, string name,
                                           string clipPath, Vector3 pos)
    {
        var state = sm.AddState(name, pos);
        var clip  = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip != null) state.motion = clip;
        else Debug.LogWarning($"[AnimatorBuilder] Clip absent : {clipPath}");
        return state;
    }

    private static void AddExitToIdle(AnimatorState from, AnimatorState idle,
                                       float exitTime, float duration = 0.05f)
    {
        var t = from.AddTransition(idle);
        t.hasExitTime = true;
        t.exitTime    = exitTime;
        t.duration    = duration;
    }

    // ── EnsureClips ───────────────────────────────────────────────────────────
    // Crée les fichiers .anim vides si absents.
    // GameSceneBuilder.PopulateClip() les remplit ensuite.

    public static void EnsureClips()
    {
        string[] names = {
            "Idle", "Walk", "Run", "Jump", "MidAir", "Fall", "Crouch",
            "Dash", "SpecialDash",
            "IdleFight", "Attack1", "Attack2",
            "JumpUpAttack", "JumpDownAttack", "DashAttack",
            "Hit", "Death",
            // Compatibilité ancienne : Grab = Attack1
            "Grab",
        };

        string dir = Path.GetDirectoryName(CtrlPath) + "/";
        bool changed = false;

        foreach (var n in names)
        {
            var path = dir + "Anim_" + n + ".anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) continue;
            var clip = new AnimationClip { name = "Anim_" + n };
            AssetDatabase.CreateAsset(clip, path);
            changed = true;
        }

        if (changed) AssetDatabase.SaveAssets();
    }
}
