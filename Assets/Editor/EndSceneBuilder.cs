using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Tools > Build End Screen
///
/// Reconstruit entièrement l'EndCanvas dans la scène EndScreen.unity :
///   - Canvas scale (1,1,1) — l'ancien avait scale (0,0,0) → UI invisible
///   - Fond sombre semi-transparent
///   - Titre "VICTOIRE !"  +  sous-titre "Niveau terminé"
///   - 3 boutons câblés de façon persistante :
///       PLAY AGAIN   → EndScreen.ReplayLevel()
///       MAIN MENU    → EndScreen.ReturnToMenu()
///       QUIT         → EndScreen.QuitGame()
///
/// Objets supprimés : EndCanvas, EndScreenManager, SnowParticles, ParallaxLayers (clignotement / ancien fond).
/// Objets préservés : Main Camera (bg → vert marais), GlobalLight, EventSystem, KanjiRain, KanjiDecoration, CinematicEffect.
/// Fond : SwampBG1/2/3 importés et placés en parallax (identique au Main Menu).
/// </summary>
public static class EndSceneBuilder
{
    [MenuItem("Tools/Build End Screen")]
    public static void BuildEndScreen()
    {
        // ── 1. Supprimer l'ancienne UI, le manager, les particules et le fond ────
        foreach (var name in new[] { "EndCanvas", "EndScreenManager", "ParallaxLayers" })
        {
            // Boucle : plusieurs ParallaxLayers peuvent coexister
            GameObject old;
            while ((old = GameObject.Find(name)) != null)
                Object.DestroyImmediate(old);
        }

        // Supprimer SnowParticles (clignotements visuels indésirables sur l'écran de fin)
        foreach (var sp in Object.FindObjectsByType<SnowParticles>(FindObjectsInactive.Include))
        {
            if (sp != null)
            {
                Debug.Log($"[EndSceneBuilder] SnowParticles supprimé : {sp.gameObject.name}");
                Object.DestroyImmediate(sp.gameObject);
            }
        }

        // Supprimer CinematicEffect (barres letterbox + vignette inutiles sur l'écran de fin)
        foreach (var ce in Object.FindObjectsByType<CinematicEffect>(FindObjectsInactive.Include))
        {
            if (ce != null)
            {
                Debug.Log($"[EndSceneBuilder] CinematicEffect supprimé : {ce.gameObject.name}");
                Object.DestroyImmediate(ce.gameObject);
            }
        }

        // ── 2. Caméra principale — fond vert marais (cohérent avec SwampBackground) ──
        var existingCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (existingCam == null)
        {
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags      = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.10f, 0.07f);  // vert marais sombre
            cam.orthographic    = true;
            camGO.AddComponent<AudioListener>();
        }
        else
        {
            existingCam.clearFlags      = CameraClearFlags.SolidColor;
            existingCam.backgroundColor = new Color(0.05f, 0.10f, 0.07f);
        }

        // ── 2b. Fond marais parallax (arbres SwampBG1/2/3) ───────────────────
        GameSceneBuilder.BuildSwampBackground();

        // ── 3. EventSystem (créé si absent) ───────────────────────────────────
        if (GameObject.Find("EventSystem") == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // ── 4. Manager (callbacks uniquement, pas de BuildUI au runtime) ──────
        var mgrGO     = new GameObject("EndScreenManager");
        var endScreen = mgrGO.AddComponent<EndScreen>();

        // ── 5. Canvas ─────────────────────────────────────────────────────────
        var canvasGO = new GameObject("EndCanvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 540);
        scaler.matchWidthOrHeight  = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();

        // S'assurer que le scale est bien (1,1,1) — bug principal de l'ancienne scène
        canvasGO.transform.localScale = Vector3.one;

        // ── 6. Overlay transparent — laisse voir les sprites placés par l'utilisateur ──
        var bgGO  = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform, false);
        var bgRT  = bgGO.AddComponent<RectTransform>();
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.color         = new Color(1f, 1f, 1f, 0f);  // transparent : les sprites scène sont visibles
        bgImg.raycastTarget = false;

        // ── 7. Textes ─────────────────────────────────────────────────────────
        MakeText(canvasGO.transform, "VICTOIRE !",
            fontSize: 80, style: FontStyles.Bold,
            color:    new Color(0.95f, 0.82f, 0.35f),
            pos: new Vector2(0f, 150f), size: new Vector2(700f, 120f));

        MakeText(canvasGO.transform, "Niveau terminé",
            fontSize: 32, style: FontStyles.Normal,
            color:    new Color(0.78f, 0.78f, 0.78f),
            pos: new Vector2(0f, 80f), size: new Vector2(500f, 60f));

        // ── 8. Panneau de boutons ─────────────────────────────────────────────
        var panel = new GameObject("ButtonPanel");
        panel.transform.SetParent(canvasGO.transform, false);
        var pRT  = panel.AddComponent<RectTransform>();
        pRT.anchorMin = pRT.anchorMax = pRT.pivot = new Vector2(0.5f, 0.5f);
        pRT.anchoredPosition = new Vector2(0f, -70f);
        pRT.sizeDelta        = new Vector2(340f, 290f);

        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing              = 18f;
        vlg.childAlignment       = TextAnchor.MiddleCenter;
        vlg.childControlWidth    = true;
        vlg.childForceExpandWidth  = true;
        vlg.childControlHeight   = false;
        vlg.childForceExpandHeight = false;

        // ── 9. Boutons câblés de façon persistante ────────────────────────────
        var replayBtn = MakeButton(panel.transform, "PLAY AGAIN");
        UnityEventTools.AddVoidPersistentListener(replayBtn.onClick, endScreen.ReplayLevel);

        var menuBtn = MakeButton(panel.transform, "MAIN MENU");
        UnityEventTools.AddVoidPersistentListener(menuBtn.onClick, endScreen.ReturnToMenu);

        var quitBtn = MakeButton(panel.transform, "QUIT");
        UnityEventTools.AddVoidPersistentListener(quitBtn.onClick, endScreen.QuitGame);

        // ── Finaliser ─────────────────────────────────────────────────────────
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[EndSceneBuilder] EndCanvas construit — scale 1,1,1 — boutons câblés — neige supprimée.");
        EditorUtility.DisplayDialog("EndScreen prête !",
            "✓ Fond marais (SwampBG1/2/3) importé\n" +
            "✓ Caméra : fond vert marais (plus de rouge)\n" +
            "✓ EndCanvas construit (scale 1,1,1)\n" +
            "✓ Overlay transparent → sprites de scène visibles\n" +
            "✓ Boutons PLAY AGAIN / MAIN MENU / QUIT câblés\n" +
            "✓ Particules de neige + CinematicEffect supprimés\n\n" +
            "Ctrl+S pour sauvegarder la scène.", "OK");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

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
    }

    /// <summary>Crée un bouton stylisé et retourne son composant Button.</summary>
    private static Button MakeButton(Transform parent, string label)
    {
        var go  = new GameObject("Btn_" + label);
        go.transform.SetParent(parent, false);
        var rt  = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(300f, 80f);

        var img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        btn.interactable  = true;
        btn.targetGraphic = img;

        var cb = ColorBlock.defaultColorBlock;
        cb.normalColor      = new Color(0.10f, 0.05f, 0.02f, 0.88f);
        cb.highlightedColor = new Color(0.55f, 0.35f, 0.05f, 1.00f);
        cb.pressedColor     = new Color(0.80f, 0.55f, 0.10f, 1.00f);
        cb.colorMultiplier  = 1f;
        btn.colors = cb;

        // Label centré
        var lGO = new GameObject("Label");
        lGO.transform.SetParent(go.transform, false);
        var lRT = lGO.AddComponent<RectTransform>();
        lRT.anchorMin = Vector2.zero;
        lRT.anchorMax = Vector2.one;
        lRT.offsetMin = lRT.offsetMax = Vector2.zero;

        var tmp = lGO.AddComponent<TextMeshProUGUI>();
        tmp.text      = label;
        tmp.fontSize  = 28f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = new Color(0.95f, 0.82f, 0.35f);

        return btn;
    }
}
