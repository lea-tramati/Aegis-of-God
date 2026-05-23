using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyController : MonoBehaviour
{
    [Header("Stats")]
    [SerializeField] private int   maxHp          = 3;
    [SerializeField] private float walkSpeed      = 2f;
    [SerializeField] private float chaseSpeed     = 4f;
    [SerializeField] private float agroRange      = 5f;
    [SerializeField] private float attackRange    = 0.9f;
    [SerializeField] private float attackCooldown = 1.2f;
    [SerializeField] private int   attackDamage   = 1;
    [SerializeField] private float patrolRadius   = 3f;
    [SerializeField] private float ledgeCheckDist = 0.55f;

    [Header("Références")]
    [SerializeField] private Animator  animator;
    [SerializeField] private LayerMask groundLayer;

    private static readonly int HashSpeed  = Animator.StringToHash("Speed");
    private static readonly int HashIsHit  = Animator.StringToHash("IsHit");
    private static readonly int HashIsDead = Animator.StringToHash("IsDead");

    private Rigidbody2D     rb;
    private SpriteRenderer  sr;
    private Transform       player;
    private PlayerHealth    playerHealth;
    private int   hp;
    private bool  isDead;
    private bool  isHit;
    private float attackTimer;
    private float patrolDir      = 1f;
    private float originX;
    private float ledgeTurnCooldown;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();
        if (groundLayer == 0)  groundLayer = LayerMask.GetMask("Ground");
    }

    private void Start()
    {
        hp      = maxHp;
        originX = transform.position.x;

        var go = GameObject.FindWithTag("Player");
        if (go != null)
        {
            player       = go.transform;
            playerHealth = go.GetComponent<PlayerHealth>();
        }

        // ── Empêcher toute collision physique entre joueur et ennemi ────────────
        // Le joueur ne peut PAS sauter dessus ; les dégâts sont détectés
        // par mesure de distance dans Update(), pas par OnCollision.
        int playerLayerIdx = LayerMask.NameToLayer("Player");
        int enemyLayerIdx  = LayerMask.NameToLayer("Enemy");
        if (playerLayerIdx >= 0 && enemyLayerIdx >= 0 && playerLayerIdx != enemyLayerIdx)
            Physics2D.IgnoreLayerCollision(playerLayerIdx, enemyLayerIdx, true);

        // Fallback : si les couches n'existent pas encore, ignorer via Collider
        if (playerLayerIdx < 0 || enemyLayerIdx < 0)
        {
            var playerCol = go?.GetComponent<Collider2D>();
            var myCol     = GetComponent<Collider2D>();
            if (playerCol != null && myCol != null)
                Physics2D.IgnoreCollision(myCol, playerCol, true);
        }
    }

    private void Update()
    {
        if (isDead || isHit) return;

        attackTimer       -= Time.deltaTime;
        ledgeTurnCooldown -= Time.deltaTime;

        float dist = player != null
            ? Vector2.Distance(transform.position, player.position)
            : float.MaxValue;

        // ── Dégâts par proximité (remplace OnCollisionStay2D) ─────────────────
        // Fonctionne indépendamment de la physique → même sans collision physique.
        if (attackTimer <= 0f && dist <= attackRange)
        {
            attackTimer = attackCooldown;
            playerHealth?.TakeDamage(attackDamage);
        }

        // ── IA de déplacement ─────────────────────────────────────────────────
        if (dist <= attackRange)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        else if (dist <= agroRange)
            Chase();
        else
            Patrol();

        UpdateAnim();
        Flip();
    }

    // ── Comportement ──────────────────────────────────────────────────────────

    private void Chase()
    {
        float dir = Mathf.Sign(player.position.x - transform.position.x);
        rb.linearVelocity = new Vector2(dir * chaseSpeed, rb.linearVelocity.y);
    }

    private void Patrol()
    {
        float offset = transform.position.x - originX;
        if (offset >=  patrolRadius) patrolDir = -1f;
        if (offset <= -patrolRadius) patrolDir =  1f;

        if (ledgeTurnCooldown <= 0f && IsLedgeAhead())
        {
            patrolDir        *= -1f;
            ledgeTurnCooldown = 0.6f;
        }

        rb.linearVelocity = new Vector2(patrolDir * walkSpeed, rb.linearVelocity.y);
    }

    private bool IsLedgeAhead()
    {
        if (groundLayer == 0) return false;
        var checkPos = new Vector2(
            transform.position.x + patrolDir * ledgeCheckDist,
            transform.position.y - 1.0f);
        return Physics2D.OverlapCircle(checkPos, 0.12f, groundLayer) == null;
    }

    // ── Prise de dégâts ───────────────────────────────────────────────────────

    public void TakeDamage(int dmg)
    {
        if (isDead) return;
        hp -= dmg;
        if (hp <= 0) Die();
        else         StartCoroutine(HitRoutine());
    }

    private IEnumerator HitRoutine()
    {
        isHit = true;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (animator != null) animator.SetTrigger(HashIsHit);
        yield return new WaitForSeconds(0.45f);
        isHit = false;
    }

    private void Die()
    {
        isDead = true;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType       = RigidbodyType2D.Kinematic;
        if (animator != null) animator.SetBool(HashIsDead, true);
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
        CinematicEffect.Shake(0.25f, 0.11f);  // shake — mort d'ennemi
        Destroy(gameObject, 1.8f);
    }

    // ── Animations / orientation ──────────────────────────────────────────────

    private void UpdateAnim()
    {
        if (animator == null) return;
        animator.SetFloat(HashSpeed, Mathf.Abs(rb.linearVelocity.x));
    }

    private void Flip()
    {
        float vx = rb.linearVelocity.x;
        if (Mathf.Abs(vx) < 0.05f) return;
        if (sr != null)
            sr.flipX = vx < 0f;   // flipX=true → gauche, flipX=false → droite
    }

    // ── Gizmos ────────────────────────────────────────────────────────────────

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, agroRange);
        Gizmos.color = new Color(1f, 0f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(new Vector3(
            transform.position.x + patrolDir * ledgeCheckDist,
            transform.position.y - 1.0f,
            transform.position.z), 0.12f);
    }
}
