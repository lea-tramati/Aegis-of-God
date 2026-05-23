using UnityEngine;

/// <summary>
/// Effets visuels de la Shadow Huntress — palette Aegis of God.
///
/// • Traînée de brume jade/sombre pendant le dash
/// • Poussière or/ambre au sol lors de la course
/// • Halo d'aura subtil en idle (respiration de particules violettes)
///
/// S'ajoute automatiquement si "Tools > Apply Aegis Aesthetic" est lancé.
/// Aucun asset externe requis — tout est procédural.
/// </summary>
[DisallowMultipleComponent]
public class PlayerVisualFX : MonoBehaviour
{
    [Header("Traînée dash (jade)")]
    [SerializeField] private Color  dashColor        = new Color(0.18f, 0.42f, 0.32f, 0.72f); // #2d6b4f
    [SerializeField] private float  dashEmissionRate = 35f;
    [SerializeField] private float  dashLifetime     = 0.35f;

    [Header("Poussière course (or)")]
    [SerializeField] private Color  dustColor        = new Color(0.72f, 0.53f, 0.17f, 0.55f); // #b8862a
    [SerializeField] private float  dustEmissionRate = 10f;
    [SerializeField] private float  dustLifetime     = 0.28f;

    [Header("Aura idle (violet/encre)")]
    [SerializeField] private Color  auraColor        = new Color(0.28f, 0.18f, 0.42f, 0.30f); // violet sombre
    [SerializeField] private float  auraEmissionRate = 4f;
    [SerializeField] private float  auraLifetime     = 1.2f;
    [SerializeField] private bool   enableIdleAura   = true;

    // ── Références ───────────────────────────────────────────────────────────
    private PlayerMovement movement;
    private Rigidbody2D    rb;

    // ── Systèmes de particules ────────────────────────────────────────────────
    private ParticleSystem dashPS;
    private ParticleSystem dustPS;
    private ParticleSystem auraPS;

    private bool wasDashing;
    private bool wasRunning;
    private bool wasIdle;

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        rb       = GetComponent<Rigidbody2D>();

        dashPS = BuildPS("FX_DashTrail",
            dashColor, 0.10f, 0.22f,
            sortOrder: -1, rate: dashEmissionRate,
            lifeMin: dashLifetime * 0.6f, lifeMax: dashLifetime,
            speedMin: 0.05f, speedMax: 0.3f,
            gravity: -0.02f);

        dustPS = BuildPS("FX_FootDust",
            dustColor, 0.04f, 0.09f,
            sortOrder: -2, rate: dustEmissionRate,
            lifeMin: dustLifetime * 0.5f, lifeMax: dustLifetime,
            speedMin: 0.1f, speedMax: 0.4f,
            gravity: 0.12f);

        // Décale la poussière au niveau du sol
        if (dustPS != null) dustPS.transform.localPosition = new Vector3(0f, -0.6f, 0f);

        if (enableIdleAura)
            auraPS = BuildPS("FX_IdleAura",
                auraColor, 0.06f, 0.14f,
                sortOrder: -3, rate: auraEmissionRate,
                lifeMin: auraLifetime * 0.7f, lifeMax: auraLifetime,
                speedMin: 0.02f, speedMax: 0.12f,
                gravity: -0.05f);

        StopAll();
    }

    private void Update()
    {
        bool dashing = movement != null && movement.IsDashing;
        bool grounded = movement != null && movement.IsGrounded;
        float speed = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
        bool running = grounded && speed > 3.0f && !dashing;
        bool idle    = grounded && speed < 0.5f && !dashing;

        // ── Traînée dash (update only on state change) ───────────────────────
        if (dashing != wasDashing)
        {
            wasDashing = dashing;
            SetEmission(dashPS, dashing ? dashEmissionRate : 0f);
        }

        // ── Poussière course (update only on state change) ────────────────────
        if (running != wasRunning)
        {
            wasRunning = running;
            SetEmission(dustPS, running ? dustEmissionRate : 0f);
        }

        // ── Aura idle (update only on state change) ───────────────────────────
        if (enableIdleAura && idle != wasIdle)
        {
            wasIdle = idle;
            SetEmission(auraPS, idle ? auraEmissionRate : 0f);
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void SetEmission(ParticleSystem ps, float rate)
    {
        if (ps == null) return;
        var em      = ps.emission;
        em.enabled  = rate > 0f;
        em.rateOverTime = rate;
        if (rate > 0f && !ps.isPlaying) ps.Play();
        else if (rate <= 0f && ps.isPlaying) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private void StopAll()
    {
        SetEmission(dashPS, 0f);
        SetEmission(dustPS, 0f);
        SetEmission(auraPS, 0f);
    }

    private ParticleSystem BuildPS(string goName, Color color,
                                    float sizeMin, float sizeMax,
                                    int sortOrder, float rate,
                                    float lifeMin, float lifeMax,
                                    float speedMin, float speedMax,
                                    float gravity)
    {
        var child = new GameObject(goName);
        child.transform.SetParent(transform, false);
        child.transform.localPosition = Vector3.zero;

        var ps   = child.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop             = true;
        main.playOnAwake      = false;
        main.simulationSpace  = ParticleSystemSimulationSpace.World;
        main.startLifetime    = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed       = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize        = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation    = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        main.gravityModifier  = new ParticleSystem.MinMaxCurve(gravity);
        main.startColor       = new ParticleSystem.MinMaxGradient(
            new Color(color.r, color.g, color.b, color.a),
            new Color(color.r * 0.65f, color.g * 0.65f, color.b * 0.65f, color.a * 0.5f));

        var em          = ps.emission;
        em.enabled      = false;
        em.rateOverTime = rate;

        var sh       = ps.shape;
        sh.enabled   = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius    = 0.18f;

        // Fondu entrée / sortie
        var colLife     = ps.colorOverLifetime;
        colLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        // Expansion douce
        var sizeLt       = ps.sizeOverLifetime;
        sizeLt.enabled   = true;
        var curve = new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.5f));
        sizeLt.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var rend              = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode       = ParticleSystemRenderMode.Billboard;
        rend.sortingLayerName = "front";
        rend.sortingOrder     = sortOrder;

        // ── Matériau URP obligatoire — sans ça, le renderer génère une erreur chaque frame ──
        // Fallback : Sprites/Default si URP n'est pas trouvé (ne devrait pas arriver)
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default");
        if (shader != null)
            rend.material = new Material(shader);

        return ps;
    }
}
