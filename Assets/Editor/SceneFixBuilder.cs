using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Fix Scene > ...
///
/// Correcteurs à appliquer sur une scène ouverte SANS rebuild complet :
///   ① Update Coin Sprites        — remplace les anciens sprites par CoinsV2 (18×18 px)
///   ② Remove Snow & Grain        — désactive le grain + supprime particules neige
///   ③ Snap Enemies to Platforms  — repositionne les ennemis sur leurs plateformes
///   ④ Fix Swamp White Background — fond blanc Level 2 → teinte marais sombre
///   ⑤ Fix Background Z-fighting  — désactive Animators fond + sortingOrders uniques
///   ⑥ Fix Player (Shadow Hunteress invisible) — restaure sprite/controller/visibility
///   ⑦ Reset Enemy Count (per level) — respawn le bon nombre d'ennemis par scène
///   ⓪ FIX ALL             — exécute toutes les corrections (sauf ⑦)
/// </summary>
public static class SceneFixBuilder
{
    // ── ① Coins ───────────────────────────────────────────────────────────────

    [MenuItem("Tools/Fix Scene/① Update Coin Sprites")]
    public static void FixCoinSprites()
    {
        const string sheet = "Assets/Coins/CoinsV2_outline_18x18res.png";

        // Importer + découper le spritesheet si nécessaire
        CoinBuilder.ImportSprites();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var sprites = AssetDatabase.LoadAllAssetsAtPath(sheet)
                          .OfType<Sprite>()
                          .OrderBy(s => s.name)
                          .ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogError("[SceneFix] Aucun sprite CoinsV2 trouvé.\n" +
                           "Vérifie que le fichier existe : Assets/Coins/CoinsV2_outline_18x18res.png");
            return;
        }

        var coinSprite = sprites[0]; // première frame de la planche
        var collectibles = Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include);
        int count = 0;

        foreach (var c in collectibles)
        {
            var sr = c.GetComponent<SpriteRenderer>();
            if (sr == null) continue;

            sr.sprite = coinSprite;
            c.transform.localScale = Vector3.one;  // PPU=64, 18 px → 0.28 u (pas besoin de scale)

            var bc = c.GetComponent<BoxCollider2D>();
            if (bc != null) bc.size = Vector2.one * 0.30f;

            EditorUtility.SetDirty(c.gameObject);
            count++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg = count > 0
            ? $"✓ {count} pièce(s) mise(s) à jour avec CoinsV2."
            : "Aucun Collectible trouvé dans la scène.";
        Debug.Log("[SceneFix] " + msg);
    }

    // ── ② Neige / Grain ───────────────────────────────────────────────────────

    [MenuItem("Tools/Fix Scene/② Remove Snow & Grain")]
    public static void FixSnowAndGrain()
    {
        int fixCount = 0;

        // a) Désactiver le grain dans CinematicEffect
        foreach (var ce in Object.FindObjectsByType<CinematicEffect>(FindObjectsInactive.Include))
        {
            var so   = new SerializedObject(ce);
            var prop = so.FindProperty("enableGrain");
            if (prop != null && prop.boolValue)
            {
                prop.boolValue = false;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(ce);
                fixCount++;
                Debug.Log($"[SceneFix] Grain désactivé : {ce.gameObject.name}");
            }
        }

        // b) Supprimer les composants SnowParticles custom (MonoBehaviour, pas ParticleSystem)
        //    Correction bug : l'ancienne version cherchait des ParticleSystem Unity, mais
        //    SnowParticles est un MonoBehaviour custom — il n'était donc jamais détecté.
        foreach (var sp in Object.FindObjectsByType<SnowParticles>(FindObjectsInactive.Include))
        {
            if (sp == null) continue;
            Debug.Log($"[SceneFix] SnowParticles supprimé : {sp.gameObject.name}");
            Object.DestroyImmediate(sp.gameObject);
            fixCount++;
        }

        // c) Supprimer les systèmes de particules Unity nommés "neige / snow"
        //    (pour les scènes qui utiliseraient un ParticleSystem natif)
        string[] snowKeywords = { "Snow", "Neige", "MedievalParticles",
                                   "SnowEffect", "FilmGrain", "Grain" };

        var allPS = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include);
        foreach (var ps in allPS)
        {
            if (ps == null) continue;
            string n = ps.gameObject.name;
            bool isSnow = snowKeywords.Any(k =>
                n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (!isSnow) continue;

            Debug.Log($"[SceneFix] Particules supprimées : {n}");
            Object.DestroyImmediate(ps.gameObject);
            fixCount++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg = fixCount > 0
            ? $"✓ {fixCount} effet(s) grain/neige supprimé(s) ou désactivé(s)."
            : "Aucun effet grain/neige trouvé — déjà propre.";
        Debug.Log("[SceneFix] " + msg);
        EditorUtility.DisplayDialog("Fix Snow & Grain", msg + "\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── ③ Ennemis flottants ───────────────────────────────────────────────────

    [MenuItem("Tools/Fix Scene/③ Snap Enemies to Platforms")]
    public static void SnapEnemiesToPlatforms()
    {
        // Collecter les bounds de toutes les plateformes (BoxCollider2D non-trigger)
        var platforms = new List<Bounds>();
        foreach (var col in Object.FindObjectsByType<BoxCollider2D>(FindObjectsInactive.Include))
        {
            if (col.isTrigger)                               continue;
            if (col.GetComponent<EnemyController>() != null) continue;
            if (col.GetComponent<PlayerMovement>()  != null) continue;
            platforms.Add(col.bounds);
        }

        int moved = 0;
        foreach (var ec in Object.FindObjectsByType<EnemyController>(FindObjectsInactive.Include))
        {
            var go   = ec.gameObject;
            var eCol = go.GetComponent<BoxCollider2D>();
            if (eCol == null) continue;

            // Dimensions réelles en world space
            float scaleY    = go.transform.lossyScale.y;
            float halfH     = eCol.size.y * scaleY * 0.5f;
            float offsetY   = eCol.offset.y * scaleY;       // positif = vers le haut
            float enemyX    = go.transform.position.x;

            // Chercher la plateforme la plus haute directement sous l'ennemi
            float bestTop = float.MinValue;
            bool  found   = false;
            foreach (var pb in platforms)
            {
                // Overlap en X (avec marge de 0.1 u)
                if (enemyX < pb.min.x - 0.1f || enemyX > pb.max.x + 0.1f) continue;
                float platTop = pb.max.y;
                // Ne prendre que les plateformes sous le centre du collider ennemi
                if (platTop > go.transform.position.y + offsetY + halfH) continue;
                if (platTop > bestTop) { bestTop = platTop; found = true; }
            }

            if (!found) continue;

            // Y correct : base du collider = sommet de la plateforme
            // pos.y + offsetY - halfH = bestTop  →  pos.y = bestTop + halfH - offsetY
            float correctY = bestTop + halfH - offsetY;
            if (Mathf.Abs(go.transform.position.y - correctY) > 0.02f)
            {
                var pos = go.transform.position;
                pos.y = correctY;
                go.transform.position = pos;
                EditorUtility.SetDirty(go);
                moved++;
                Debug.Log($"[SceneFix] {go.name} snapé → Y={correctY:F2} (plateau top={bestTop:F2})");
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg = moved > 0
            ? $"✓ {moved} ennemi(s) repositionné(s) sur leurs plateformes."
            : "Aucun ennemi flottant détecté (ou aucun ennemi dans la scène).";
        Debug.Log("[SceneFix] " + msg);
        EditorUtility.DisplayDialog("Snap Enemies", msg + "\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── ④ Rectangle blanc Level 2 — ciel marais ──────────────────────────────

    /// <summary>
    /// Supprime le rectangle blanc visible en arrière-plan de Level 2 (marais).
    ///
    /// Cause : SwampBG1.png (couche de ciel, parallaxFactor≈0.05) a un fond clair/blanc
    /// et sa teinte SpriteRenderer était blanche neutre (r=g=b=1) → fond blanc visible.
    ///
    /// Correction : applique une teinte vert-marais sombre à toutes les instances
    /// de la couche ciel (SwampBG_f0,05 / SwampBG_f0.05).
    /// </summary>
    [MenuItem("Tools/Fix Scene/④ Fix Swamp White Background (Level 2)")]
    public static void FixSwampWhiteBackground()
    {
        // Teinte cible : vert marais nocturne (cache le ciel blanc du PNG)
        var swampNight = new Color(0.10f, 0.22f, 0.14f, 1f);
        int fixed2 = 0;

        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
        {
            // Cibler les couches de ciel : nommées "SwampBG_f0,05" ou "SwampBG_f0.05"
            // (la virgule/point dépend de la locale Windows au moment de la construction)
            string n = go.name;
            bool isSkyLayer = n.StartsWith("SwampBG_f0,0") || n.StartsWith("SwampBG_f0.0");
            if (!isSkyLayer) continue;

            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) continue;

            // Appliquer la teinte sombre quelle que soit la couleur actuelle
            sr.color = swampNight;
            EditorUtility.SetDirty(sr);
            fixed2++;
            Debug.Log($"[SceneFix] Teinte marais appliquée : {n}");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg = fixed2 > 0
            ? $"✓ {fixed2} couche(s) de ciel assombrie(s) — rectangle blanc supprimé."
            : "Aucune couche SwampBG_f0.0x trouvée dans cette scène.";
        Debug.Log("[SceneFix] " + msg);
        EditorUtility.DisplayDialog("Fix Swamp Background", msg + "\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── ⑤ Clignotement des fonds (Z-fighting + animations trop rapides) ────────

    /// <summary>
    /// Deux causes de clignotement dans les fonds :
    ///
    /// A) Animation de sprite trop rapide : les objets SwampBG1_0 possèdent un Animator
    ///    (New Animation.anim) qui alterne 3 sprites (SwampBG1/2/3) à 12 fps → fond
    ///    "clignote" à 4 Hz. Correction : désactive l'Animator sur tous les sprites
    ///    NON situés sur le layer "front" (fonds ne doivent pas animer leurs sprites).
    ///
    /// B) Z-fighting : plusieurs copies du même sprite partagent le même sortingOrder
    ///    sur le même sorting layer → Unity change l'ordre de rendu chaque frame.
    ///    Correction : réattribue des sortingOrders uniques au sein de chaque groupe.
    /// </summary>
    [MenuItem("Tools/Fix Scene/⑤ Fix Background Z-fighting (Level 1 flicker)")]
    public static void FixParallaxZFighting()
    {
        var allSR = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include);
        int frontLayerID = SortingLayer.NameToID("front");

        // ── A) Désactiver les Animators des sprites de fond ───────────────────
        // Un Animator qui anime le m_Sprite à 12 fps crée un "clignote" visuel.
        // Les sprites sur le layer "front" (joueur, ennemis, pièces) sont épargnés.
        int disabledAnims = 0;
        foreach (var sr in allSR)
        {
            if (sr.sortingLayerID == frontLayerID) continue;   // game sprites → skip
            var anim = sr.GetComponent<Animator>();
            if (anim == null || !anim.enabled) continue;
            anim.enabled = false;
            EditorUtility.SetDirty(anim);
            disabledAnims++;
            Debug.Log($"[SceneFix] Animator désactivé (fond) : {sr.gameObject.name}");
        }

        // ── B) Corriger le Z-fighting par sortingOrder unique ─────────────────
        var groups = new Dictionary<(Sprite spr, int layerID), List<SpriteRenderer>>();
        foreach (var sr in allSR)
        {
            if (sr.sprite == null) continue;
            var key = (sr.sprite, sr.sortingLayerID);
            if (!groups.TryGetValue(key, out var list))
                groups[key] = list = new List<SpriteRenderer>();
            list.Add(sr);
        }

        int fixedOrder = 0;
        foreach (var kvp in groups)
        {
            var srs = kvp.Value;
            if (srs.Count < 2) continue;

            bool hasConflict = srs.GroupBy(s => s.sortingOrder).Any(g => g.Count() > 1);
            if (!hasConflict) continue;

            srs.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
            int baseOrder = srs.Min(s => s.sortingOrder);
            for (int i = 0; i < srs.Count; i++)
            {
                int newOrder = baseOrder + i;
                if (srs[i].sortingOrder != newOrder)
                {
                    Debug.Log($"[SceneFix] {srs[i].gameObject.name} " +
                              $"({srs[i].sprite.name}) : sortingOrder {srs[i].sortingOrder} → {newOrder}");
                    srs[i].sortingOrder = newOrder;
                    EditorUtility.SetDirty(srs[i]);
                    fixedOrder++;
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string summary =
            (disabledAnims > 0 ? $"✓ {disabledAnims} Animator(s) de fond désactivé(s) (stop clignotement sprite).\n" : "") +
            (fixedOrder  > 0 ? $"✓ {fixedOrder} sprite(s) réordonnés (anti-Z-fighting).\n" : "") +
            (disabledAnims == 0 && fixedOrder == 0 ? "Aucun problème détecté." : "");

        Debug.Log("[SceneFix] " + summary);
        EditorUtility.DisplayDialog("Fix Background Flickering", summary + "\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── ⑥ Shadow Hunteress (joueur invisible / disparu) ──────────────────────

    /// <summary>
    /// Restaure le joueur Shadow Hunteress s'il est invisible ou a disparu :
    ///   - Réassigne le sprite Idle_0 si le SpriteRenderer est vide
    ///   - Réassigne JoanArc.controller si l'Animator n'a pas de contrôleur
    ///   - Remet sortingLayer="front", order=10, color=blanc, enabled=true
    ///   - Active le GameObject si désactivé
    ///
    /// Ne recrée PAS le joueur s'il est totalement absent de la scène ;
    /// dans ce cas, lance "Tools > Rebuild Scene Layout" (destructif).
    /// </summary>
    [MenuItem("Tools/Fix Scene/⑥ Fix Player (Shadow Hunteress invisible)")]
    public static void FixPlayer()
    {
        // ── 0. Reconstruire les animations joueur ─────────────────────────────
        // Les clips .anim doivent contenir de vraies références de sprites ;
        // sinon l'Animator écrase le SpriteRenderer.sprite à null chaque frame
        // pendant le Play et le personnage reste invisible.
        Debug.Log("[SceneFix] Reconstruction sprites + clips + JoanArc.controller…");
        GameSceneBuilder.RebuildPlayerAnimations();

        var player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("Player");

        if (player == null)
        {
            EditorUtility.DisplayDialog("Fix Player",
                "Aucun objet Player trouvé dans la scène.\n\n" +
                "Si le joueur a été supprimé, utilise :\n" +
                "Tools > Rebuild Scene Layout (DESTRUCTIF)", "OK");
            return;
        }

        int fixCount = 0;

        // ── Activer le GameObject ──────────────────────────────────────────────
        if (!player.activeSelf)
        {
            player.SetActive(true);
            fixCount++;
            Debug.Log("[SceneFix] Player réactivé (SetActive true).");
        }

        // ── SpriteRenderer ────────────────────────────────────────────────────
        var sr = player.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            bool dirty = false;

            if (!sr.enabled)
            {
                sr.enabled = true;
                dirty = true;
                Debug.Log("[SceneFix] SpriteRenderer du joueur réactivé.");
            }

            if (sr.color.a < 0.95f || sr.color != Color.white)
            {
                sr.color = Color.white;
                dirty = true;
                Debug.Log("[SceneFix] Couleur joueur remise à blanc opaque.");
            }

            if (sr.sortingLayerName != "front" || sr.sortingOrder != 10)
            {
                sr.sortingLayerName = "front";
                sr.sortingOrder     = 10;
                dirty = true;
                Debug.Log("[SceneFix] Sorting layer/order du joueur corrigés.");
            }

            // Réassigner le sprite si null (référence perdue ou spritesheet non découpée)
            if (sr.sprite == null)
            {
                const string sheetPath = "Assets/Sprites/Player/Spritesheets/Idle.png";

                // Si la spritesheet n'a pas encore été découpée en frames, le faire maintenant
                // (même logique que GameSceneBuilder.EnsurePlayerSpritesheets)
                var idleSprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToArray();
                if (idleSprites.Length == 0)
                {
                    Debug.Log("[SceneFix] Idle.png non découpée — découpe en cours (80×128, PPU=64)…");
                    GameSceneBuilder.EnsurePlayerSpritesheets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    idleSprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToArray();
                }

                var idleSprite = idleSprites
                    .OrderBy(s => { int p = s.name.LastIndexOf('_');
                                    return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0; })
                    .FirstOrDefault();

                // Fallback : PNG numéroté (1 - Idle.png) utilisé par PlayerSpriteFixer
                if (idleSprite == null)
                    idleSprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Player/1 - Idle.png")
                        .OfType<Sprite>()
                        .OrderBy(s => { int p = s.name.LastIndexOf('_');
                                        return p >= 0 && int.TryParse(s.name[(p + 1)..], out int n) ? n : 0; })
                        .FirstOrDefault();

                if (idleSprite != null)
                {
                    sr.sprite = idleSprite;
                    dirty = true;
                    Debug.Log($"[SceneFix] Sprite joueur réassigné : {idleSprite.name}");
                }
                else
                {
                    Debug.LogWarning("[SceneFix] Sprite Idle introuvable même après découpe. " +
                                     "Vérifie que Assets/Sprites/Player/Spritesheets/Idle.png existe.");
                }
            }

            if (dirty)
            {
                EditorUtility.SetDirty(sr);
                fixCount++;
            }
        }
        else
        {
            Debug.LogWarning("[SceneFix] Aucun SpriteRenderer sur le joueur.");
        }

        // ── Animator ──────────────────────────────────────────────────────────
        var anim = player.GetComponent<Animator>();
        if (anim != null)
        {
            bool dirty = false;

            if (!anim.enabled)
            {
                anim.enabled = true;
                dirty = true;
                Debug.Log("[SceneFix] Animator du joueur réactivé.");
            }

            if (anim.runtimeAnimatorController == null)
            {
                const string ctrlPath = "Assets/Sprites/Player/JoanArc.controller";
                var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
                if (ctrl != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                    dirty = true;
                    Debug.Log("[SceneFix] JoanArc.controller réassigné sur le joueur.");
                }
                else
                {
                    Debug.LogWarning("[SceneFix] JoanArc.controller introuvable. " +
                                     "Lance Tools > Build Game Assets puis réessaie.");
                }
            }

            if (dirty)
            {
                EditorUtility.SetDirty(anim);
                fixCount++;
            }
        }

        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg = fixCount > 0
            ? $"✓ Joueur restauré ({fixCount} correction(s))."
            : "Joueur déjà visible — aucune correction nécessaire.";
        Debug.Log("[SceneFix] " + msg);
        EditorUtility.DisplayDialog("Fix Player — Shadow Hunteress",
            msg + "\n\n" +
            "✓ Sprites découpés\n" +
            "✓ Clips .anim peuplés (Idle, Run, Jump…)\n" +
            "✓ JoanArc.controller reconstruit\n\n" +
            "Ctrl+S pour sauvegarder, puis Play pour tester.", "OK");
    }

    // ── ⑦ Nombre d'ennemis par niveau ────────────────────────────────────────

    /// <summary>
    /// Supprime les ennemis existants et replace exactement le bon nombre
    /// selon la scène active :
    ///   GameScene → 2 goblins
    ///   Level2    → 4 goblins
    ///   Level3    → 6 RedDemons
    ///   Level4    → 8 RedDemons
    ///   Level5    → 10 TheDarkRedOne
    ///
    /// Les ennemis des autres scènes (nommées autrement) sont ignorés.
    /// </summary>
    [MenuItem("Tools/Fix Scene/⑦ Reset Enemy Count (per level)")]
    public static void ResetEnemyCount()
    {
        var sceneName = EditorSceneManager.GetActiveScene().name;

        // Supprimer tous les groupes d'ennemis existants
        foreach (var groupName in new[] { "Enemies", "Enemies_RD", "Enemies_TD" })
        {
            var existing = GameObject.Find(groupName);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        int count;
        switch (sceneName)
        {
            // ── Niveau 1 : 2 goblins ──────────────────────────────────────────
            case "GameScene":
                EnemyBuilder.Build();
                EnemyBuilder.PlaceEnemiesAt(new[]
                {
                    new Vector3(-3f,  0.1f, 0f),   // plateforme 1 (top = -0.75)
                    new Vector3( 6f,  1.6f, 0f),   // plateforme 2 (top =  0.75)
                });
                count = 2;
                break;

            // ── Niveau 2 : 4 goblins ──────────────────────────────────────────
            case "Level2":
                EnemyBuilder.Build();
                EnemyBuilder.PlaceEnemiesAt(new[]
                {
                    new Vector3(-4f, -0.6f, 0f),
                    new Vector3( 2f,  0.8f, 0f),
                    new Vector3( 8f,  1.8f, 0f),
                    new Vector3(14f,  0.3f, 0f),
                });
                count = 4;
                break;

            // ── Niveau 3 : 6 RedDemons ────────────────────────────────────────
            case "Level3":
                DemonBuilder.PlaceRedDemonsAt(new[]
                {
                    new Vector3(-5f, -0.2f, 0f),
                    new Vector3( 0f,  1.3f, 0f),
                    new Vector3( 5f,  2.8f, 0f),
                    new Vector3(10f,  3.8f, 0f),
                    new Vector3(15f,  2.3f, 0f),
                    new Vector3(23f,  1.8f, 0f),
                });
                count = 6;
                break;

            // ── Niveau 4 : 8 RedDemons ────────────────────────────────────────
            case "Level4":
                DemonBuilder.PlaceRedDemonsAt(new[]
                {
                    new Vector3(-4f, -0.2f, 0f),
                    new Vector3( 3f,  0.8f, 0f),
                    new Vector3( 7f,  1.8f, 0f),
                    new Vector3(12f,  2.8f, 0f),
                    new Vector3(16f,  3.8f, 0f),
                    new Vector3(20f,  2.8f, 0f),
                    new Vector3(24f,  1.3f, 0f),
                    new Vector3(29f, -0.2f, 0f),
                });
                count = 8;
                break;

            // ── Niveau 5 : 10 TheDarkRedOne ───────────────────────────────────
            case "Level5":
                DemonBuilder.PlaceDarkRedOnesAt(new[]
                {
                    new Vector3(-6f, -0.2f, 0f),
                    new Vector3(-1f,  1.3f, 0f),
                    new Vector3( 4f,  2.8f, 0f),
                    new Vector3( 9f,  4.3f, 0f),
                    new Vector3(14f,  2.8f, 0f),
                    new Vector3(16f,  2.8f, 0f),
                    new Vector3(18f,  2.8f, 0f),
                    new Vector3(22f,  1.3f, 0f),
                    new Vector3(26f,  2.8f, 0f),
                    new Vector3(30f,  3.8f, 0f),
                });
                count = 10;
                break;

            default:
                EditorUtility.DisplayDialog("Reset Enemy Count",
                    $"Scène « {sceneName} » non reconnue.\n\n" +
                    "Ouvre une scène de jeu (GameScene, Level2 … Level5)\n" +
                    "puis relance cette action.", "OK");
                return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg = $"✓ {count} ennemi(s) placé(s) dans {sceneName}.";
        Debug.Log("[SceneFix] " + msg);
        EditorUtility.DisplayDialog("Reset Enemy Count", msg + "\n\nCtrl+S pour sauvegarder.", "OK");
    }

    // ── ⓪ Tout en un ─────────────────────────────────────────────────────────

    [MenuItem("Tools/Fix Scene/⓪ FIX ALL — Coins + Snow + Player + Enemies + BG")]
    public static void FixAll()
    {
        FixCoinSprites();
        FixSnowAndGrain();
        FixPlayer();                     // restaure Shadow Hunteress si invisible
        SnapEnemiesToPlatforms();
        FixSwampWhiteBackground();       // fond marais blanc Level 2
        FixParallaxZFighting();          // scintillement fond Level 1
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Fix All — Done",
            "✓ Pièces CoinsV2 appliquées\n" +
            "✓ Grain / neige supprimés\n" +
            "✓ Shadow Hunteress restaurée\n" +
            "✓ Ennemis repositionnés sur leurs plateformes\n" +
            "✓ Fond marais blanc corrigé (Level 2)\n" +
            "✓ Z-fighting fond parallax corrigé (Level 1)\n\n" +
            "Pour réinitialiser le nombre d'ennemis par niveau :\n" +
            "  Tools > Fix Scene > ⑦ Reset Enemy Count\n\n" +
            "Ctrl+S pour sauvegarder, puis Play pour tester.", "OK");
    }
}
