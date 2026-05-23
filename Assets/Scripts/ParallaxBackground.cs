using UnityEngine;

/// <summary>
/// Composant placé sur le parent "ParallaxLayers".
/// Initialise les noms des couches et CORRIGE l'ordre de rendu (Sorting Order)
/// pour garantir que les couches de background ne passent jamais par-dessus
/// le personnage ou les plateformes.
///
/// CORRECTION BUG 2 : Sans attribution explicite du Sorting Order, Unity peut
/// rendre les couches dans un ordre aléatoire selon le Z ou l'ordre de création,
/// ce qui cause des backgrounds qui s'affichent devant le joueur.
///
/// Convention : la couche 0 est la plus lointaine (ciel), la dernière est la plus proche.
/// Le joueur doit être sur Sorting Order 0 (ou une Sorting Layer "Player" dédiée).
/// </summary>
public class ParallaxBackground : MonoBehaviour
{
    [Header("Ordre de rendu de base (couche la plus lointaine)")]
    [Tooltip("Sorting Order attribué à la couche 0 (ciel/fond). Les suivantes sont incrémentées.")]
    [SerializeField] private int baseSortingOrder = -10;

    [Tooltip("Nom de la Sorting Layer à utiliser (laisser vide = utiliser Default).")]
    [SerializeField] private string sortingLayerName = "Background";

    private void Start()
    {
        // ── Nettoyage automatique des Animators sans controller ───────────────
        // Les préfabs Layer_ peuvent avoir des Animator avec runtimeAnimatorController == null.
        // Unity logue "Animator Controller is not valid" CHAQUE FRAME pour chacun d'eux
        // → 42 couches × 60fps = 2520 messages/s → freeze total de l'Editor.
        // On les détruit ICI, avant le premier Update, pour éviter tout log.
        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim.runtimeAnimatorController == null)
            {
                anim.enabled = false;   // IMMÉDIAT — bloque le log avant le 1er Update()
                Destroy(anim);          // suppression propre en fin de frame
            }
        }

        int layerID = SortingLayer.NameToID(sortingLayerName);
        bool layerExists = SortingLayer.IsValid(layerID);

        for (int i = 0; i < transform.childCount; i++)
        {
            var child = transform.GetChild(i);
            var layer = child.GetComponent<ParallaxLayer>();
            if (layer == null) continue;

            // Nom lisible dans la Hierarchy
            child.name = "Layer-" + i;

            // CORRECTION : attribuer le Sorting Order sur TOUS les SpriteRenderers
            // de la couche (y compris les enfants qui ont plusieurs sprites).
            foreach (var sr in child.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sortingOrder = baseSortingOrder + i;

                // Si la Sorting Layer "Background" existe, on l'utilise.
                // Sinon on reste sur Default sans erreur.
                if (layerExists)
                    sr.sortingLayerName = sortingLayerName;
            }
        }
    }
}
