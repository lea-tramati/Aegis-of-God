using UnityEngine;
using UnityEngine.Rendering.Universal;

public class TorchFlicker : MonoBehaviour
{
    [Header("Intensité")]
    [SerializeField] private float baseIntensity  = 1.2f;
    [SerializeField] private float flickerAmount  = 0.4f;

    [Header("Vitesse")]
    [SerializeField] private float flickerSpeed   = 8f;
    [SerializeField] private float noiseSpeed     = 2.3f;

    [Header("Couleur")]
    [SerializeField] private Color colorWarm      = new Color(1f,   0.55f, 0.1f);
    [SerializeField] private Color colorHot       = new Color(1f,   0.85f, 0.3f);

    private Light2D light2D;
    private float   seed;

    private void Awake()
    {
        light2D = GetComponent<Light2D>();
        seed    = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (light2D == null) return;

        float noise  = Mathf.PerlinNoise(seed + Time.time * noiseSpeed, seed * 0.5f);
        float flicker= Mathf.Sin(Time.time * flickerSpeed) * 0.3f
                     + Mathf.Sin(Time.time * flickerSpeed * 1.7f) * 0.2f;

        light2D.intensity = baseIntensity + (noise + flicker) * flickerAmount;
        light2D.color     = Color.Lerp(colorWarm, colorHot, noise);
    }
}
