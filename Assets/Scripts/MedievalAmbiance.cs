using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MedievalAmbiance : MonoBehaviour
{
    [Header("Particules (braises / poussière magique)")]
    [SerializeField] private int   particleCount  = 120;
    [SerializeField] private float spawnWidth     = 22f;
    [SerializeField] private float spawnHeight    = 13f;
    [SerializeField] private Color emberColorA    = new Color(1f, 0.65f, 0.1f, 0.9f);
    [SerializeField] private Color emberColorB    = new Color(0.9f, 0.85f, 0.4f, 0.4f);

    [Header("Vignette")]
    [SerializeField] private Canvas  targetCanvas;
    [SerializeField] private float   vignetteAlpha = 0.75f;

    [Header("Titre pulsé")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private Color colorBase  = new Color(0.95f, 0.82f, 0.35f);
    [SerializeField] private Color colorGlow  = new Color(1f,    1f,    0.7f);
    [SerializeField] private float pulseSpeed = 1.2f;

    private ParticleSystem ps;

    private void Start()
    {
        SetupParticles();
        SetupVignette();
    }

    private void Update()
    {
        if (titleText != null)
        {
            float t = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
            titleText.color = Color.Lerp(colorBase, colorGlow, t);
        }
    }

    // ── Particules ──────────────────────────────────────────────────────────

    private void SetupParticles()
    {
        GameObject go = new GameObject("MedievalParticles");
        go.transform.SetParent(transform);
        go.transform.localPosition = Vector3.zero;

        ps = go.AddComponent<ParticleSystem>();
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        // URP : utiliser le shader particules URP ; fallback sur Sprites/Default si absent
        var particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Sprites/Default");
        if (particleShader != null)
            renderer.material = new Material(particleShader);
        renderer.sortingOrder = -50;

        var main = ps.main;
        main.loop             = true;
        main.maxParticles     = particleCount;
        main.startLifetime    = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSpeed       = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startSize        = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
        main.startColor       = new ParticleSystem.MinMaxGradient(emberColorA, emberColorB);
        main.gravityModifier  = -0.03f;
        main.simulationSpace  = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = particleCount / 5f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Rectangle;
        shape.scale     = new Vector3(spawnWidth, spawnHeight, 1f);

        // Dérive douce vers le haut + oscillation latérale (vent)
        // CORRECTION : x, y, z doivent TOUS être dans le même mode MinMaxCurve
        // (ici TwoConstants pour simplicité et cohérence)
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);   // dérive latérale ±
        vel.y = new ParticleSystem.MinMaxCurve( 0.10f, 0.40f);   // montée douce
        vel.z = new ParticleSystem.MinMaxCurve( 0f,    0f);      // pas de profondeur

        // Fondu alpha en entrée et sortie
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f,   0f),
                new GradientAlphaKey(0.8f, 0.15f),
                new GradientAlphaKey(0.8f, 0.7f),
                new GradientAlphaKey(0f,   1f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(g);

        // Rétrécissement en fin de vie
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.8f, 0.8f),
            new Keyframe(1f, 0f)
        ));

        ps.Play();
    }

    // ── Vignette ─────────────────────────────────────────────────────────────

    private void SetupVignette()
    {
        if (targetCanvas == null)
            targetCanvas = FindAnyObjectByType<Canvas>();
        if (targetCanvas == null) return;

        GameObject go = new GameObject("Vignette");
        go.transform.SetParent(targetCanvas.transform, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.AddComponent<Image>();
        img.sprite      = CreateVignetteSprite(256);
        img.color       = Color.white;
        img.raycastTarget = false;

        // Placer la vignette derrière les boutons
        go.transform.SetAsFirstSibling();
    }

    private Sprite CreateVignetteSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(0.5f, 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 uv  = new Vector2((float)x / (size - 1), (float)y / (size - 1));
                float   d   = Vector2.Distance(uv, center) * 2f;
                float   alpha = Mathf.Pow(Mathf.Clamp01(d), 1.8f) * vignetteAlpha;
                // Teinte sépale médiéval (brun-noir)
                pixels[y * size + x] = new Color(0.05f, 0.02f, 0f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f));
    }
}
