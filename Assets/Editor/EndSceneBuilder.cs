using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using TMPro;

/// <summary>
/// Tools > Build End Screen
///
/// Reconstruit UNIQUEMENT l'UI (EndCanvas + boutons) dans la scène EndScreen.unity.
/// La caméra, le fond, et tous les sprites placés manuellement sont préservés
/// tels quels — ce que tu vois dans la Scene view est ce que tu verras en jeu.
///
/// Objets supprimés (UI seulement) : EndCanvas, EndScreenManager, SnowParticles, CinematicEffect.
/// Objets PRÉSERVÉS : Main Camera (position + bg inchangés), fond/sprites placés, GlobalLight, EventSystem.
///
/// Titre "VICTOIRE !"  +  sous-titre "Niveau terminé"
/// 3 boutons câblés de façon persistante :
///     PLAY AGAIN   → EndScreen.ReplayLevel()
///     MAIN MENU    → EndScreen.ReturnToMenu()
///     QUIT         → EndScreen.QuitGame()
/// </summary>
public static class EndSceneBuilder
{
    [MenuItem("Tools/Build End Screen")]
    public static void BuildEndScreen()
    {
        // ── 1. Supprimer UNIQUEMENT l'ancienne UI et les effets parasites ────────
        // ⚠ On NE supprime PAS ParallaxLayers ni la caméra :
        //   l'utilisateur a positionné sa scène manuellement → on la préserve.
        foreach (var name in new[] { "EndCanvas", "EndScreenManager" })
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        // Particules de neige (clignotements visuels indésirables)
        foreach (var sp in Object.FindObjectsByType<SnowParticles>(FindObjectsInactive.Include))
            if (sp != null) { Debug.Log($"[End] SnowParticles supprimé : {sp.gameObject.name}"); Object.DestroyImmediate(sp.gameObject); }

        // CinematicEffect (barres letterbox inutiles sur l'écran de fin)
        foreach (var ce in Object.FindObjectsByType<CinematicEffect>(FindObjectsInactive.Include))
            if (ce != null) { Debug.Log($"[End] CinematicEffect supprimé : {ce.gameObject.name}"); Object.DestroyImmediate(ce.gameObject); }

        // ── 2. GlobalLight (recréé proprement) ───────────────────────────────
        // On supprime l'ancien GlobalLight s'il existe, puis on en recrée un
        // qui couvre TOUTES les sorting layers du projet → aucun voile au Play.
        var oldLight = GameObject.Find("GlobalLight");
        if (oldLight != null) Object.DestroyImmediate(oldLight);

        var lightGO = new GameObject("GlobalLight");
        var light2d = lightGO.AddComponent<Light2D>();
        light2d.lightType = Light2D.LightType.Global;
        light2d.color     = Color.white;
        light2d.intensity = 1f;

        // Appliquer à TOUTES les sorting layers existantes via SerializedObject
        var so   = new SerializedObject(light2d);
        var prop = so.FindProperty("m_ApplyToSortingLayers");
        var layers = SortingLayer.layers;
        prop.arraySize = layers.Length;
        for (int i = 0; i < layers.Length; i++)
            prop.GetArrayElementAtIndex(i).intValue = layers[i].id;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ── 3. EventSystem (créé si absent) ───────────────────────────────────
        if (GameObject.Find("EventSystem") == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // ── 4. Manager (callbacks uniquement) ────────────────────────────────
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
        canvasGO.transform.localScale = Vector3.one;   // anti-bug scale=0

        // Overlay totalement transparent : ta scène (fond, arbres…) est visible dessous
        var bgGO  = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform, false);
        var bgRT  = bgGO.AddComponent<RectTransform>();
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.color         = new Color(0f, 0f, 0f, 0f);   // 100 % transparent
        bgImg.raycastTarget = false;

        // ── 6. Textes ─────────────────────────────────────────────────────────
        MakeText(canvasGO.transform, "VICTOIRE !",
            fontSize: 80, style: FontStyles.Bold,
            color:    new Color(0.95f, 0.82f, 0.35f),
            pos: new Vector2(0f, 150f), size: new Vector2(700f, 120f));

        MakeText(canvasGO.transform, "Niveau terminé",
            fontSize: 32, style: FontStyles.Normal,
            color:    new Color(0.78f, 0.78f, 0.78f),
            pos: new Vector2(0f, 80f), size: new Vector2(500f, 60f));

        // ── 7. Panneau de boutons ─────────────────────────────────────────────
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

        // ── 8. Boutons câblés de façon persistante ────────────────────────────
        var replayBtn = MakeButton(panel.transform, "PLAY AGAIN");
        UnityEventTools.AddVoidPersistentListener(replayBtn.onClick, endScreen.ReplayLevel);

        var menuBtn = MakeButton(panel.transform, "MAIN MENU");
        UnityEventTools.AddVoidPersistentListener(menuBtn.onClick, endScreen.ReturnToMenu);

        var quitBtn = MakeButton(panel.transform, "QUIT");
        UnityEventTools.AddVoidPersistentListener(quitBtn.onClick, endScreen.QuitGame);

        // ── Finaliser ─────────────────────────────────────────────────────────
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[EndSceneBuilder] EndCanvas reconstruit. Caméra + fond préservés.");
        EditorUtility.DisplayDialog("EndScreen prête !",
            "✓ GlobalLight recréé — couvre toutes les sorting layers\n" +
            "✓ Ta scène (fond, sprites, caméra) : inchangée\n" +
            "✓ EndCanvas reconstruit (scale 1,1,1)\n" +
            "✓ Overlay transparent → ta scène visible en jeu\n" +
            "✓ Boutons PLAY AGAIN / MAIN MENU / QUIT câblés\n" +
            "✓ SnowParticles + CinematicEffect supprimés\n\n" +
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
