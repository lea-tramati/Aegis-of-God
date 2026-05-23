using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using TMPro;

/// <summary>
/// Tools > Build Main Menu
///
/// Construit entièrement le Main Menu dans la scène "Main Menu.unity" :
///   - Camera fond violet nuit (clearFlags SolidColor)
///   - Canvas scale (1,1,1)  — anti-bug scale=0
///   - PAS de fond noir — l'utilisateur peut glisser son propre fond en tant qu'Image
///   - Titre "KAGE NO HANA" (doré) + sous-titre "Shadow Huntress" (violet)
///   - 2 boutons câblés de façon persistante :
///       JOUER   → MainMenu.PlayGame()
///       QUITTER → MainMenu.QuitGame()
///   - AudioSource (loop, playOnAwake) câblé sur Kagenohana-timestrech(1).mp3
///
/// Objets supprimés au nettoyage :
///   MedievalAmbiance, SnowParticles, HUDCanvas, CinematicEffect,
///   MenuCanvas, MenuManager, BackgroundForest, MedievalAmbianceHost
/// </summary>
public static class MenuSceneBuilder
{
    private const string MusicPath = "Assets/Audio/Minna Daredemo.mp3";

    /// <summary>
    /// Câble uniquement les onClick des boutons — sans toucher au reste de la scène.
    /// JOUER → MainMenu.PlayGame   QUITTER → MainMenu.QuitGame   Mute → MenuMuteButton.Toggle
    /// </summary>
    [MenuItem("Tools/Fix Main Menu Buttons")]
    public static void FixMenuButtons()
    {
        var mainMenu  = Object.FindAnyObjectByType<MainMenu>();
        var muteComp  = Object.FindAnyObjectByType<MenuMuteButton>();

        if (mainMenu == null)
        {
            EditorUtility.DisplayDialog("Erreur", "Aucun composant MainMenu trouvé dans la scène.\nOuvre Main Menu.unity d'abord.", "OK");
            return;
        }

        int wired = 0;

        var playBtn  = FindButtonByName("Btn_JOUER");
        var quitBtn  = FindButtonByName("Btn_QUITTER");
        var muteBtn  = FindButtonByName("Btn_Mute");

        if (playBtn  != null) { WireButton(playBtn,  mainMenu, "PlayGame");  wired++; }
        if (quitBtn  != null) { WireButton(quitBtn,  mainMenu, "QuitGame");  wired++; }
        if (muteComp != null && muteBtn != null)
            { WireButton(muteBtn, muteComp, "Toggle"); wired++; }

        if (wired > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[Menu] ✓ {wired} bouton(s) câblé(s). Ctrl+S pour sauvegarder.");
        }
        else
        {
            Debug.LogWarning("[Menu] Aucun bouton trouvé (Btn_JOUER / Btn_QUITTER / Btn_Mute).");
        }
    }

    private static Button FindButtonByName(string goName)
    {
        foreach (var btn in Object.FindObjectsByType<Button>(FindObjectsInactive.Include))
            if (btn.gameObject.name == goName) return btn;
        return null;
    }

    [MenuItem("Tools/Build Main Menu")]
    public static void BuildMenu()
    {
        // ── 1. Supprimer les anciens objets par nom ────────────────────────────
        foreach (var n in new[] {
            "MenuCanvas", "MainMenuCanvas", "MenuManager",
            "BackgroundForest", "MedievalAmbianceHost",
            "HUDCanvas", "AudioManager",
            "ParallaxLayers",            // fond précédent (rebuild propre)
            "Lighting" })                // lumières précédentes
        {
            var found = GameObject.Find(n);
            if (found != null) Object.DestroyImmediate(found);
        }

        // Supprimer les couches de fond parallaxe (préfabs depuis Assets/Background/)
        // : Layer_XXXX, "BG 1 sky", "B2 sky" et tout objet racine lié aux décors de plateforme
        var roots = UnityEditor.SceneManagement.EditorSceneManager
                        .GetActiveScene().GetRootGameObjects();
        foreach (var go in roots)
        {
            if (go == null) continue;
            var gn = go.name;
            bool isBackgroundLayer =
                gn.StartsWith("Layer_", System.StringComparison.OrdinalIgnoreCase) ||
                gn.StartsWith("BG ",    System.StringComparison.OrdinalIgnoreCase) ||
                gn.StartsWith("B2 ",    System.StringComparison.OrdinalIgnoreCase) ||
                gn.IndexOf("sky", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (isBackgroundLayer)
            {
                Debug.Log($"[Menu] Couche de fond supprimée : {gn}");
                Object.DestroyImmediate(go);
            }
        }

        // ── 2. Supprimer les composants indésirables par type ─────────────────

        // Particules de neige
        foreach (var sp in Object.FindObjectsByType<SnowParticles>(FindObjectsInactive.Include))
            if (sp != null) { Debug.Log($"[Menu] SnowParticles supprimé : {sp.gameObject.name}"); Object.DestroyImmediate(sp.gameObject); }

        // Braises médiévales (MedievalAmbiance)
        foreach (var ma in Object.FindObjectsByType<MedievalAmbiance>(FindObjectsInactive.Include))
            if (ma != null) { Debug.Log($"[Menu] MedievalAmbiance supprimé : {ma.gameObject.name}"); Object.DestroyImmediate(ma.gameObject); }

        // CinematicEffect (DontDestroyOnLoad — barres letterbox / vignette)
        foreach (var ce in Object.FindObjectsByType<CinematicEffect>(FindObjectsInactive.Include))
            if (ce != null) { Debug.Log($"[Menu] CinematicEffect supprimé : {ce.gameObject.name}"); Object.DestroyImmediate(ce.gameObject); }

        // HUDManager (barre de vie + compteur de pièces)
        foreach (var hud in Object.FindObjectsByType<HUDManager>(FindObjectsInactive.Include))
            if (hud != null) { Debug.Log($"[Menu] HUDManager supprimé : {hud.gameObject.name}"); Object.DestroyImmediate(hud.gameObject); }

        // Collectibles (pièces visibles dans le menu — résidu de scènes de jeu)
        foreach (var col in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include))
            if (col != null) { Debug.Log($"[Menu] Collectible supprimé : {col.gameObject.name}"); Object.DestroyImmediate(col.gameObject); }

        // EnemyController (ennemis résiduels)
        foreach (var ec in Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include))
            if (ec != null) { Debug.Log($"[Menu] EnemyController supprimé : {ec.gameObject.name}"); Object.DestroyImmediate(ec.gameObject); }

        // GameManager de jeu (différent du MenuManager)
        foreach (var gm in Object.FindObjectsByType<GameManager>(FindObjectsInactive.Include))
            if (gm != null) { Debug.Log($"[Menu] GameManager supprimé : {gm.gameObject.name}"); Object.DestroyImmediate(gm.gameObject); }

        // DramaticZoom (effet cinématique de jeu)
        foreach (var dz in Object.FindObjectsByType<DramaticZoom>(FindObjectsInactive.Include))
            if (dz != null) { Debug.Log($"[Menu] DramaticZoom supprimé : {dz.gameObject.name}"); Object.DestroyImmediate(dz.gameObject); }

        // Anciens scripts MainMenuRuntime
        foreach (var mmr in Object.FindObjectsByType<MainMenuRuntime>(FindObjectsInactive.Include))
            if (mmr != null) Object.DestroyImmediate(mmr.gameObject);

        // ── 3. Caméra ─────────────────────────────────────────────────────────
        var cam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (cam != null)
        {
            cam.gameObject.tag     = "MainCamera";
            cam.clearFlags         = CameraClearFlags.SolidColor;
            cam.backgroundColor    = Color.white;
            cam.orthographic       = true;
            cam.orthographicSize   = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);

            // ⚠ Retirer CameraFollow : s'il reste actif sans joueur,
            //   il lance une NullReferenceException chaque frame qui sature
            //   l'EventSystem et empêche les boutons de répondre aux clics.
            var cf = cam.GetComponent<CameraFollow>();
            if (cf != null) Object.DestroyImmediate(cf);
        }
        else
        {
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.transform.position = new Vector3(0f, 0f, -10f);
            var c = camGO.AddComponent<Camera>();
            c.clearFlags       = CameraClearFlags.SolidColor;
            c.backgroundColor  = Color.white;
            c.orthographic     = true;
            c.orthographicSize = 5f;
            camGO.AddComponent<AudioListener>();
        }

        // ── 3b. Fond Swamp parallaxe ───────────────────────────────────────────
        GameSceneBuilder.BuildSwampBackground();

        // ── 4. EventSystem — supprimé puis recréé proprement ─────────────────
        // Forcer la recréation évite de garder un EventSystem corrompu ou
        // désactivé hérité d'une scène de jeu précédente.
        var oldES = GameObject.Find("EventSystem");
        if (oldES != null) Object.DestroyImmediate(oldES);
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        // ── 4b. MenuManager — callbacks + musique ─────────────────────────────
        var mgrGO    = new GameObject("MenuManager");
        var mainMenu = mgrGO.AddComponent<MainMenu>();

        // Câbler la scène cible : Tutorial si elle existe, GameScene sinon
        // (évite l'échec silencieux de LoadScene sur une scène non enregistrée)
        var soMM = new SerializedObject(mainMenu);
        bool tutorialExists = System.IO.File.Exists(
            System.IO.Path.Combine(Application.dataPath, "Scenes", "Tutorial.unity"));
        soMM.FindProperty("gameSceneName").stringValue =
            tutorialExists ? "Tutorial" : "GameScene";
        soMM.ApplyModifiedProperties();
        EditorUtility.SetDirty(mainMenu);
        Debug.Log($"[Menu] JOUER → {(tutorialExists ? "Tutorial" : "GameScene")}");


        // ── AudioSource pour la musique de menu (loop, démarre tout seul)
        var audioSrc       = mgrGO.AddComponent<AudioSource>();
        audioSrc.loop      = true;
        audioSrc.playOnAwake = true;
        audioSrc.volume    = 0.72f;
        audioSrc.spatialBlend = 0f;   // 2D (pas de spatialisation)

        var menuClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
        if (menuClip != null)
        {
            audioSrc.clip = menuClip;
            EditorUtility.SetDirty(audioSrc);
            Debug.Log($"[Menu] ♪ Musique câblée : {menuClip.name}");
        }
        else
        {
            Debug.LogWarning($"[Menu] ⚠ Clip audio non trouvé : {MusicPath}");
        }

        // Composant mute — câblé sur l'AudioSource locale
        var muteComp = mgrGO.AddComponent<MenuMuteButton>();
        var soMute   = new SerializedObject(muteComp);
        soMute.FindProperty("musicSource").objectReferenceValue = audioSrc;
        soMute.ApplyModifiedProperties();
        EditorUtility.SetDirty(muteComp);

        // ── 6. Canvas ─────────────────────────────────────────────────────────
        var canvasGO = new GameObject("MenuCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        canvasGO.transform.localScale = Vector3.one;   // anti-bug scale=0

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // ── 7. Overlay transparent — laisse voir les arbres/marais derrière ────
        var bgGO = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform, false);
        var bgRT = bgGO.AddComponent<RectTransform>();
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.color         = new Color(1f, 1f, 1f, 0f);  // transparent : le fond marais (arbres) est visible
        bgImg.raycastTarget = false;
        bgGO.transform.SetAsFirstSibling();   // derrière tous les autres éléments

        // ── 8. Bandes dorées (haut / bas) ────────────────────────────────────
        MakeStrip(canvasGO.transform, top: true);
        MakeStrip(canvasGO.transform, top: false);

        // ── 8b. Bouton mute — coin supérieur droit ────────────────────────────
        var muteGO  = new GameObject("Btn_Mute");
        muteGO.transform.SetParent(canvasGO.transform, false);
        var muteRT  = muteGO.AddComponent<RectTransform>();
        muteRT.anchorMin        = new Vector2(1f, 1f);   // coin haut-droit
        muteRT.anchorMax        = new Vector2(1f, 1f);
        muteRT.pivot            = new Vector2(1f, 1f);
        muteRT.anchoredPosition = new Vector2(-28f, -28f);
        muteRT.sizeDelta        = new Vector2(140f, 60f);

        var muteImg = muteGO.AddComponent<Image>();
        muteImg.color = new Color(0.08f, 0.03f, 0.03f, 0.90f);

        var muteBtn = muteGO.AddComponent<Button>();
        muteBtn.interactable  = true;
        muteBtn.targetGraphic = muteImg;

        var muteCB = ColorBlock.defaultColorBlock;
        muteCB.normalColor      = new Color(0.08f, 0.03f, 0.03f, 0.90f);
        muteCB.highlightedColor = new Color(0.55f, 0.05f, 0.05f, 1.00f);
        muteCB.pressedColor     = new Color(0.85f, 0.10f, 0.10f, 1.00f);
        muteCB.colorMultiplier  = 1f;
        muteBtn.colors = muteCB;

        // Label texte (mis à jour par MenuMuteButton.RefreshLabel via Start)
        var muteLblGO  = new GameObject("Label");
        muteLblGO.transform.SetParent(muteGO.transform, false);
        var muteLblRT  = muteLblGO.AddComponent<RectTransform>();
        muteLblRT.anchorMin = Vector2.zero;
        muteLblRT.anchorMax = Vector2.one;
        muteLblRT.offsetMin = muteLblRT.offsetMax = Vector2.zero;
        var muteTMP = muteLblGO.AddComponent<TextMeshProUGUI>();
        muteTMP.text      = "♪  ON";
        muteTMP.fontSize  = 22f;
        muteTMP.fontStyle = FontStyles.Bold;
        muteTMP.alignment = TextAlignmentOptions.Center;
        muteTMP.color     = new Color(0.95f, 0.82f, 0.35f);

        // Câbler le label sur MenuMuteButton + le clic sur Toggle()
        var soMute2 = new SerializedObject(muteComp);
        soMute2.FindProperty("buttonLabel").objectReferenceValue = muteTMP;
        soMute2.ApplyModifiedProperties();
        EditorUtility.SetDirty(muteComp);

        WireButton(muteBtn, muteComp, "Toggle");
        EditorUtility.SetDirty(muteGO);

        // ── 9. Panneau central semi-transparent ───────────────────────────────
        // Fond sombre derrière le titre et les boutons pour garantir la lisibilité
        // sur n'importe quel background.
        var centerBgGO = new GameObject("CenterPanel");
        centerBgGO.transform.SetParent(canvasGO.transform, false);
        var centerRT = centerBgGO.AddComponent<RectTransform>();
        centerRT.anchorMin = centerRT.anchorMax = centerRT.pivot = new Vector2(0.5f, 0.5f);
        centerRT.anchoredPosition = new Vector2(0f, 0f);
        centerRT.sizeDelta        = new Vector2(700f, 700f);
        var centerImg = centerBgGO.AddComponent<Image>();
        centerImg.color         = new Color(0.02f, 0.02f, 0.06f, 0.72f);
        centerImg.raycastTarget = false;

        // Bordure rouge du panneau
        var borderGO = new GameObject("CenterBorder");
        borderGO.transform.SetParent(canvasGO.transform, false);
        var borderRT = borderGO.AddComponent<RectTransform>();
        borderRT.anchorMin = borderRT.anchorMax = borderRT.pivot = new Vector2(0.5f, 0.5f);
        borderRT.anchoredPosition = new Vector2(0f, 0f);
        borderRT.sizeDelta        = new Vector2(706f, 706f);
        var borderImg = borderGO.AddComponent<Image>();
        borderImg.color         = new Color(0.80f, 0.10f, 0.10f, 0.55f);
        borderImg.raycastTarget = false;
        // Mettre la bordure derrière le panneau
        borderGO.transform.SetSiblingIndex(centerBgGO.transform.GetSiblingIndex() - 1);

        // ── 9. Titre + sous-titre ─────────────────────────────────────────────
        MakeText(canvasGO.transform, "KAGE NO HANA",
            fontSize: 110, style: FontStyles.Bold,
            color:    new Color(0.95f, 0.82f, 0.35f),
            pos:  new Vector2(0f, 230f),
            size: new Vector2(650f, 160f));

        MakeText(canvasGO.transform, "Shadow Huntress",
            fontSize: 36, style: FontStyles.Italic,
            color:    new Color(0.80f, 0.50f, 0.90f),
            pos:  new Vector2(0f, 120f),
            size: new Vector2(600f, 60f));

        // Séparateur rouge-doré
        var sepGO = new GameObject("Separator");
        sepGO.transform.SetParent(canvasGO.transform, false);
        var sepRT = sepGO.AddComponent<RectTransform>();
        sepRT.anchorMin = sepRT.anchorMax = sepRT.pivot = new Vector2(0.5f, 0.5f);
        sepRT.anchoredPosition = new Vector2(0f, 70f);
        sepRT.sizeDelta        = new Vector2(580f, 3f);
        var sepImg = sepGO.AddComponent<Image>();
        sepImg.color         = new Color(0.85f, 0.20f, 0.20f, 0.80f);
        sepImg.raycastTarget = false;

        // ── 10. Panneau boutons — centré en bas du panneau ────────────────────
        var panel = new GameObject("ButtonPanel");
        panel.transform.SetParent(canvasGO.transform, false);
        var pRT  = panel.AddComponent<RectTransform>();
        pRT.anchorMin = pRT.anchorMax = pRT.pivot = new Vector2(0.5f, 0.5f);
        pRT.anchoredPosition = new Vector2(0f, -110f);
        pRT.sizeDelta        = new Vector2(560f, 280f);

        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing               = 30f;
        vlg.childAlignment        = TextAnchor.MiddleCenter;
        vlg.childControlWidth     = true;
        vlg.childForceExpandWidth = true;
        vlg.childControlHeight    = false;
        vlg.childForceExpandHeight= false;

        // ── 11. Boutons câblés ────────────────────────────────────────────────
        var playBtn = MakeButton(panel.transform, "JOUER",   110f);
        WireButton(playBtn, mainMenu, "PlayGame");

        var quitBtn = MakeButton(panel.transform, "QUITTER", 110f);
        WireButton(quitBtn, mainMenu, "QuitGame");

        // ── Finaliser ─────────────────────────────────────────────────────────
        // Enregistrer automatiquement l'ordre des scènes (Main Menu en index 0)
        GameSceneBuilder.RegisterAllScenes();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[MenuSceneBuilder] Main Menu construit.");

        bool hasClip = menuClip != null;
        EditorUtility.DisplayDialog("Main Menu prêt !",
            "✓ Fond marais (SwampBG1/2/3)\n" +
            "✓ Lumière rouge globale (pas de torches)\n" +
            "✓ Pièces / ennemis / DramaticZoom supprimés\n" +
            "✓ CameraFollow retiré → boutons cliquables\n" +
            "✓ EventSystem recréé proprement\n" +
            "✓ Bouton JOUER → Tutorial\n" +
            "✓ Bouton QUITTER câblé\n" +
            (hasClip ? "✓ Musique : Kagenohana-timestrech(1).mp3\n" : "⚠ Clip audio non trouvé\n") +
            "✓ Build Settings mis à jour (Main Menu = index 0)\n\n" +
            "Ctrl+S pour sauvegarder.  Play pour tester.", "OK");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void MakeStrip(Transform parent, bool top)
    {
        var go  = new GameObject(top ? "GoldStripTop" : "GoldStripBot");
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
        rt.pivot     = new Vector2(0.5f, top ? 1f : 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta        = new Vector2(0f, 6f);
        var img = go.AddComponent<Image>();
        img.color         = new Color(0.85f, 0.65f, 0.15f, 0.9f);
        img.raycastTarget = false;
    }

    private static void MakeText(Transform parent, string text,
        float fontSize, FontStyles style, Color color,
        Vector2 pos, Vector2 size)
    {
        var go  = new GameObject("TXT_" + text[..Mathf.Min(8, text.Length)]);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta        = size;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = color;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>
    /// Câble un listener persistant sur un Button via SerializedProperty.
    /// Plus fiable qu'UnityEventTools.AddVoidPersistentListener quand le
    /// component target vient d'être créé dans la même frame (évite m_Target=0).
    /// </summary>
    private static void WireButton(Button btn, Object target, string methodName)
    {
        var so    = new SerializedObject(btn);
        var calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");

        // Supprimer les entrées dupliquées pour cette méthode
        for (int i = calls.arraySize - 1; i >= 0; i--)
        {
            var existing = calls.GetArrayElementAtIndex(i);
            if (existing.FindPropertyRelative("m_MethodName").stringValue == methodName)
                calls.DeleteArrayElementAtIndex(i);
        }

        calls.arraySize++;
        var call = calls.GetArrayElementAtIndex(calls.arraySize - 1);
        call.FindPropertyRelative("m_Target").objectReferenceValue             = target;
        call.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue      =
            $"{target.GetType().FullName}, {target.GetType().Assembly.GetName().Name}";
        call.FindPropertyRelative("m_MethodName").stringValue                  = methodName;
        call.FindPropertyRelative("m_Mode").intValue                           = 1; // Void
        call.FindPropertyRelative("m_CallState").intValue                      = 2; // RuntimeOnly
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(btn.gameObject);
    }

    private static Button MakeButton(Transform parent, string label, float height)
    {
        var go  = new GameObject("Btn_" + label);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(520f, height);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.08f, 0.03f, 0.03f, 0.95f);  // fond très sombre rouge

        var btn = go.AddComponent<Button>();
        btn.interactable  = true;
        btn.targetGraphic = img;

        // Normal : fond sombre / Survol : rouge foncé allumé / Clic : rouge vif
        var cb = ColorBlock.defaultColorBlock;
        cb.normalColor      = new Color(0.08f, 0.03f, 0.03f, 0.95f);
        cb.highlightedColor = new Color(0.55f, 0.05f, 0.05f, 1.00f);
        cb.pressedColor     = new Color(0.85f, 0.10f, 0.10f, 1.00f);
        cb.selectedColor    = new Color(0.55f, 0.05f, 0.05f, 1.00f);
        cb.colorMultiplier  = 1f;
        btn.colors = cb;

        var lGO = new GameObject("Label");
        lGO.transform.SetParent(go.transform, false);
        var lRT = lGO.AddComponent<RectTransform>();
        lRT.anchorMin = Vector2.zero;
        lRT.anchorMax = Vector2.one;
        lRT.offsetMin = lRT.offsetMax = Vector2.zero;

        var tmp = lGO.AddComponent<TextMeshProUGUI>();
        tmp.text      = label;
        tmp.fontSize  = 50f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = new Color(0.95f, 0.82f, 0.35f);  // doré

        return btn;
    }
}
