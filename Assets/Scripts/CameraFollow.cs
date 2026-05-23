using UnityEngine;

/// <summary>
/// Suit le joueur avec lissage et clamp sur les bords du niveau.
///
/// CORRECTIONS :
/// BUG 3 — Clamp inversé quand halfW > (maxX-minX)/2 : si le niveau est plus étroit
///          que deux demi-largeurs d'écran, le clamp donnait minX+halfW > maxX-halfW
///          → la caméra se téléportait ou oscillait. On sécurise avec un center fixe.
///
/// BUG 4 — FindWithTag dans LateUpdate chaque frame si target est null → coûteux
///          et peut renvoyer un objet détruit. On le limite avec un flag.
/// </summary>
[DefaultExecutionOrder(-50)]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float     smoothSpeed = 5f;
    // offset.x = 0 (pas de décalage latéral — évite de montrer trop peu devant)
    // offset.y = 2.2 = camera centrée sur le haut du personnage (sprite ~2.7u de haut)
    [SerializeField] private Vector2   offset      = new Vector2(0f, 2.2f);

    [Header("Pixel-snapping anti-shimmer")]
    [Tooltip("PPU du projet (100 pour les backgrounds Swamp, 32 par défaut).\n" +
             "0 = désactivé. Doit correspondre aux sprites les plus petits utilisés.")]
    [SerializeField] private int pixelsPerUnit = 32;

    [Header("Limites du niveau")]
    [SerializeField] private float minX = -10f;
    [SerializeField] private float maxX = 50f;
    [SerializeField] private float minY = -5f;
    [SerializeField] private float maxY = 10f;

    private Camera cam;
    private bool   searchedAndFailed; // CORRECTION BUG 4 : évite Find() en boucle

    private void Awake() => cam = GetComponent<Camera>();

    private void LateUpdate()
    {
        // CORRECTION BUG 4 : on ne cherche le joueur qu'une seule fois par frame,
        // et on mémorise l'échec pour ne pas rappeler Find() chaque frame.
        if (target == null)
        {
            if (searchedAndFailed) return;
            var p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                target = p.transform;
                searchedAndFailed = false;
            }
            else
            {
                searchedAndFailed = true;
                return;
            }
        }
        else
        {
            // Reset si le joueur réapparaît après avoir été détruit
            searchedAndFailed = false;
        }

        float halfH = cam != null ? cam.orthographicSize : 5f;
        float halfW = cam != null ? cam.orthographicSize * cam.aspect : 8f;

        float desiredX = target.position.x + offset.x;
        float desiredY = target.position.y + offset.y;

        // CORRECTION BUG 3 : si le niveau est plus étroit que l'écran, on centre
        // la caméra sur le milieu du niveau au lieu de produire un clamp invalide.
        float clampedX, clampedY;

        float levelCenterX = (minX + maxX) * 0.5f;
        float levelCenterY = (minY + maxY) * 0.5f;

        if (minX + halfW >= maxX - halfW)
            clampedX = levelCenterX;  // niveau trop étroit : centrer
        else
            clampedX = Mathf.Clamp(desiredX, minX + halfW, maxX - halfW);

        if (minY + halfH >= maxY - halfH)
            clampedY = levelCenterY;  // niveau trop bas : centrer
        else
            clampedY = Mathf.Clamp(desiredY, minY + halfH, maxY - halfH);

        Vector3 targetPos = new Vector3(clampedX, clampedY, transform.position.z);
        Vector3 smoothed  = Vector3.Lerp(transform.position, targetPos, smoothSpeed * Time.deltaTime);

        // Pixel-snapping : aligne la caméra sur la grille pixel après le lissage.
        // Sans ça, Lerp produit des positions sub-pixel (ex. 3.27 u) → les couches
        // parallax oscillent d'un demi-pixel chaque frame → scintillement visible.
        if (pixelsPerUnit > 0)
        {
            float pp = 1f / pixelsPerUnit;
            smoothed.x = Mathf.Round(smoothed.x / pp) * pp;
            smoothed.y = Mathf.Round(smoothed.y / pp) * pp;
        }
        transform.position = smoothed;
    }

    /// <summary>
    /// Appeler quand le joueur respawn pour forcer la caméra sur sa nouvelle position
    /// sans interpolation (évite un "glissement" visuel depuis l'ancienne position).
    /// </summary>
    public void SnapToTarget()
    {
        if (target == null) return;
        float x = Mathf.Clamp(target.position.x + offset.x,
                               minX + (cam != null ? cam.orthographicSize * cam.aspect : 8f),
                               maxX - (cam != null ? cam.orthographicSize * cam.aspect : 8f));
        float y = Mathf.Clamp(target.position.y + offset.y,
                               minY + (cam != null ? cam.orthographicSize : 5f),
                               maxY - (cam != null ? cam.orthographicSize : 5f));

        // Pixel-snapping identique à LateUpdate (cohérence visuelle au respawn)
        if (pixelsPerUnit > 0)
        {
            float pp = 1f / pixelsPerUnit;
            x = Mathf.Round(x / pp) * pp;
            y = Mathf.Round(y / pp) * pp;
        }
        transform.position = new Vector3(x, y, transform.position.z);
    }
}
