using UnityEngine;

/// <summary>
/// Composant placé sur le parent "ParallaxLayers".
/// CORRIGE uniquement l'ordre de rendu (Sorting Order) à l'exécution.
///
/// ⚠ On ne touche PLUS à la Sorting Layer (nom) des sprites :
///   changer la layer au runtime déplaçait les sprites vers une layer
///   non couverte par le GlobalLight → voile noir au Play.
///   La Sorting Layer est assignée dans l'éditeur et reste inchangée.
///
/// Convention : la couche 0 est la plus lointaine (ciel), la dernière est la plus proche.
/// </summary>
public class ParallaxBackground : MonoBehaviour
{
    [Header("Ordre de rendu de base (couche la plus lointaine)")]
    [Tooltip("Sorting Order attribué à la couche 0 (ciel/fond). Les suivantes sont incrémentées.")]
    [SerializeField] private int baseSortingOrder = -10;

    private void Start()
    {
        // ── Nettoyage automatique des Animators sans controller ───────────────
        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim.runtimeAnimatorController == null)
            {
                anim.enabled = false;
                Destroy(anim);
            }
        }

        // ── Correction du Sorting Order uniquement ───────────────────────────
        // La Sorting Layer assignée dans l'éditeur est PRÉSERVÉE (on ne la change pas).
        for (int i = 0; i < transform.childCount; i++)
        {
            var child = transform.GetChild(i);
            if (child.GetComponent<ParallaxLayer>() == null) continue;

            foreach (var sr in child.GetComponentsInChildren<SpriteRenderer>(true))
                sr.sortingOrder = baseSortingOrder + i;
        }
    }
}
