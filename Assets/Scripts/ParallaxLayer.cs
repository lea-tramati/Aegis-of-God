using UnityEngine;

/// <summary>
/// Applique un effet parallax à ce GameObject par rapport à la caméra principale.
///
/// parallaxFactor :
///   1.0 → couche fixe dans la vue (ciel très lointain, ne bouge presque pas)
///   0.0 → couche fixe dans le monde  (premier plan, fort décalage apparent)
///
/// CORRECTION : L'axe Y ne suit plus la caméra — le background reste ancré
/// verticalement à sa position initiale dans le monde. Sans ça, chaque couche
/// "flottait" ou "sautait" dès que la caméra montait/descendait, donnant un
/// arrière-plan qui se déplaçait de façon non naturelle.
///
/// Si tu veux un léger parallax vertical aussi, règle parallaxFactorY entre 0 et 1.
///
/// PIXEL-SNAPPING : même si la caméra est déjà snappée (CameraFollow.pixelsPerUnit),
/// le calcul camDelta × parallaxFactor donne des positions sub-pixel (ex. delta 0.03
/// × 0.55 = 0.0165 u — inférieur à 1/32 u). La couche oscille d'un demi-pixel chaque
/// frame → scintillement. Le snap ici l'aligne sur la même grille que la caméra.
/// </summary>
[DefaultExecutionOrder(0)]
public class ParallaxLayer : MonoBehaviour
{
    [Range(0f, 1f)]
    public float parallaxFactor = 0.5f;

    [Range(0f, 1f)]
    [Tooltip("0 = axe Y fixe (recommandé pour les backgrounds). >0 = léger parallax vertical.")]
    public float parallaxFactorY = 0f;

    [Header("Pixel-snapping")]
    [Tooltip("Pixels par unité pour aligner la couche sur la grille pixel (0 = désactivé).\n" +
             "Doit correspondre à CameraFollow.pixelsPerUnit (défaut : 32).")]
    public int pixelsPerUnit = 32;

    private Transform _cam;
    private Vector3   _startPos;
    private float     _startCamX;
    private float     _startCamY;

    private void Start()
    {
        _cam = Camera.main?.transform;
        if (_cam == null) return;

        _startPos  = transform.position;
        _startCamX = _cam.position.x;
        _startCamY = _cam.position.y;
    }

    private void LateUpdate()
    {
        if (_cam == null)
        {
            _cam = Camera.main?.transform;
            return;
        }

        // CORRECTION BUG 1 : on calcule le déplacement depuis la position initiale
        // de la caméra, pas l'offset courant. Évite la dérive cumulative.
        float camDeltaX = _cam.position.x - _startCamX;
        float camDeltaY = _cam.position.y - _startCamY;

        // X : la couche suit la caméra proportionnellement (effet parallax horizontal)
        float x = _startPos.x + camDeltaX * parallaxFactor;

        // Y : CORRIGÉ — reste à sa position Y initiale dans le monde.
        // Avant, le code faisait "y = _cam.position.y + _yOffset" ce qui accrochait
        // le background à la caméra → fond qui monte/descend avec le joueur (bug visuel).
        float y = _startPos.y + camDeltaY * parallaxFactorY;

        // Pixel-snapping : aligne sur la grille pixel pour éviter le scintillement sub-pixel.
        // camDelta × parallaxFactor produit des fractions inférieures au pas pixel
        // → la couche oscille d'un demi-pixel chaque frame sans ce snap.
        if (pixelsPerUnit > 0)
        {
            float pp = 1f / pixelsPerUnit;
            x = Mathf.Round(x / pp) * pp;
            y = Mathf.Round(y / pp) * pp;
        }

        transform.position = new Vector3(x, y, transform.position.z);
    }
}
