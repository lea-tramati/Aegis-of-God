using UnityEngine;

/// <summary>
/// Effet parallax sur le fond du Main Menu, réactif à la souris.
///
/// CORRECTION BUG 11 — screenHalf calculé une seule fois dans Start() :
/// si la résolution change (mode fenêtré, redimensionnement), le centre de l'écran
/// n'était plus correct → l'effet parallax décalait les couches de façon asymétrique.
/// screenHalf est maintenant recalculé chaque frame, ce qui est négligeable en coût.
/// </summary>
public class MainMenuParallax : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public Transform target;
        [Range(0f, 2f)]  public float parallaxStrength = 0.3f;
        [Range(0f, 0.5f)] public float windStrength    = 0.08f;
        [Range(0.3f, 3f)] public float windSpeed       = 1f;
    }

    [Header("Couches de background")]
    [SerializeField] private Layer[] layers;

    [Header("Paramètres globaux")]
    [SerializeField] private float smoothing = 4f;

    private Vector3[] origins;

    private void Start()
    {
        origins = new Vector3[layers.Length];
        for (int i = 0; i < layers.Length; i++)
            if (layers[i].target != null)
                origins[i] = layers[i].target.localPosition;
    }

    private void Update()
    {
        // CORRECTION BUG 11 : recalcul chaque frame pour gérer le redimensionnement
        Vector2 screenHalf = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        // Évite une division par zéro si la fenêtre est réduite à 0
        if (screenHalf.x < 1f || screenHalf.y < 1f) return;

        Vector2 mouse = ((Vector2)Input.mousePosition - screenHalf) / screenHalf;
        // Clamp pour éviter les décalages extrêmes en plein écran ultra-large
        mouse = Vector2.ClampMagnitude(mouse, 1f);

        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i].target == null) continue;

            Layer l = layers[i];

            Vector3 parallax = new Vector3(
                mouse.x * l.parallaxStrength,
                mouse.y * l.parallaxStrength * 0.4f,
                0f
            );

            float wind = Mathf.Sin(Time.time * l.windSpeed + i * 1.3f) * l.windStrength;
            parallax.x += wind;

            Vector3 targetPos = origins[i] + parallax;
            l.target.localPosition = Vector3.Lerp(l.target.localPosition, targetPos, smoothing * Time.deltaTime);
        }
    }
}
