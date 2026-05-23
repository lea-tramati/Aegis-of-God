using System.Collections;
using UnityEngine;

/// <summary>
/// Gestion de la santé du joueur (ShadowHuntress).
///
/// CORRECTIONS :
///
/// BUG 9 — Boucle infinie de mort : si le joueur tombe sous deathY, TakeDamage(1)
///          est appelé chaque frame dans Update(). Avec HP=1, DieRoutine() est lancé
///          mais isDead ne passe à true qu'à la prochaine frame → TakeDamage peut
///          être rappelé plusieurs fois avant que isDead soit vrai, lançant plusieurs
///          DieRoutine en parallèle. Corrigé : isDead = true IMMÉDIATEMENT dans TakeDamage
///          quand HP atteint 0, avant StartCoroutine.
///
/// BUG 10 — Pas de snap caméra au respawn : la caméra glissait depuis l'ancienne
///           position (souvent hors écran) jusqu'à la position de respawn pendant
///           ~0.5 s, ce qui rendait le jeu illisible. Corrigé : CameraFollow.SnapToTarget()
///           appelé après repositionnement.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int   maxHP          = 3;
    [SerializeField] private float invincibleTime = 1.2f;
    [SerializeField] private float deathY         = -15f;
    [SerializeField] private float respawnDelay   = 1.5f;

    public int   MaxHP  { get; private set; }
    public int   HP     { get; private set; }
    public event System.Action<int, int> OnHealthChanged;
    public event System.Action           OnDead;

    private PlayerMovement movement;
    private Vector3        spawnPoint;
    private bool           isInvincible;
    private bool           isDead;

    private void Awake()
    {
        movement   = GetComponent<PlayerMovement>();
        MaxHP      = maxHP;
        HP         = maxHP;
        spawnPoint = transform.position;
    }

    private void Update()
    {
        // CORRECTION BUG 9 : le check isDead évite le re-déclenchement si la
        // coroutine DieRoutine est déjà en cours mais que le joueur est encore
        // sous deathY (pendant l'animation de mort).
        if (!isDead && transform.position.y < deathY)
            TakeDamage(HP); // retire tous les HP d'un coup → mort directe
    }

    public void SetSpawnPoint(Vector3 pos) => spawnPoint = pos;

    public void TakeDamage(int amount)
    {
        if (isInvincible || isDead) return;

        HP = Mathf.Max(0, HP - amount);
        OnHealthChanged?.Invoke(HP, MaxHP);

        if (HP <= 0)
        {
            // CORRECTION BUG 9 : isDead = true AVANT StartCoroutine pour bloquer
            // tout TakeDamage supplémentaire dans la même frame ou les suivantes.
            isDead = true;
            CinematicEffect.Shake(0.40f, 0.16f);  // shake intense — mort du joueur
            StartCoroutine(DieRoutine());
        }
        else
        {
            movement?.TakeHit();
            CinematicEffect.Shake(0.20f, 0.08f);  // shake moyen — dégâts reçus
            StartCoroutine(InvincibilityFlash());
        }
    }

    private IEnumerator DieRoutine()
    {
        movement?.Die();
        OnDead?.Invoke();

        yield return new WaitForSeconds(respawnDelay);

        // ── Respawn ───────────────────────────────────────────────────────────
        transform.position = spawnPoint;
        GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;

        // CORRECTION BUG 10 : snap caméra immédiat avant de réactiver le joueur
        // → l'écran est déjà centré sur le spawnPoint quand le joueur réapparaît.
        var cam = Camera.main?.GetComponent<CameraFollow>();
        cam?.SnapToTarget();

        isDead = false;
        HP     = MaxHP;
        movement?.Revive();
        OnHealthChanged?.Invoke(HP, MaxHP);
    }

    private IEnumerator InvincibilityFlash()
    {
        isInvincible = true;
        var sr = GetComponent<SpriteRenderer>();
        float elapsed = 0f;

        while (elapsed < invincibleTime)
        {
            if (sr != null)
                sr.color = sr.color.a > 0.5f ? new Color(1, 1, 1, 0.2f) : Color.white;
            elapsed += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }

        if (sr != null) sr.color = Color.white;
        isInvincible = false;
    }
}
