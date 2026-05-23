using UnityEngine;

/// <summary>
/// Contrôleur de mouvement du joueur — ShadowHuntress.
///
/// CORRECTIONS :
///
/// BUG 5 — Flip pendant le respawn : Die() désactive le script (enabled=false)
///          mais Flip() peut être appelé une dernière fois avec horizontal != 0
///          → le sprite reste retourné après le respawn. Corrigé : Flip() reset
///          l'orientation dans Revive().
///
/// BUG 6 — groundCheck null crash : si le Transform groundCheck n'est pas assigné
///          dans l'Inspector, Physics2D.OverlapCircle() lève une NullReferenceException
///          qui bloque tout le jeu. Supprimé : la détection utilise maintenant
///          OnCollisionStay2D (fiable, sans dépendance à un transform fils).
///
/// BUG 7 — Paramètre Animator "IsFighting" envoyé même quand animator == null
///          dans ReadInput (attackTimer) → évalué avant que Awake() ait init
///          l'animator. Sécurisé.
///
/// BUG 8 — Double déclenchement de l'attaque secondaire : le check attackTimer <= 0f
///          est évalué APRÈS avoir soustrait Time.deltaTime dans la même frame que
///          l'attaque principale → les deux attaques pouvaient se déclencher en même
///          frame. Corrigé avec une lecture unique du timer en début de ReadInput.
///
/// BUG SAUT / CLIGNOTEMENT — Physics2D.OverlapCircle oscillait entre true/false
///          sur les mêmes steps de physique → isGrounded instable → coyoteTimer
///          raté (saut impossible) + l'Animator commutait sol↔air chaque frame
///          (sprite clignotant). Remplacé par OnCollisionStay2D : le moteur
///          physique garantit l'appel tant que le contact existe.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Déplacement")]
    [SerializeField] private float walkSpeed    = 4f;
    [SerializeField] private float runSpeed     = 8f;
    [SerializeField] private float jumpForce    = 14f;
    [SerializeField] private float crouchSpeed  = 2f;

    [Header("Physique")]
    [SerializeField] private float fallMultiplier      = 2.8f;
    [SerializeField] private float lowJumpMultiplier   = 2.2f;
    [SerializeField] private float coyoteTime          = 0.18f;
    [SerializeField] private float jumpBufferTime      = 0.18f;

    [Header("Sol — détection par collision")]
    [Tooltip("Seuil du produit scalaire de la normale de contact pour compter comme 'sol'.\n" +
             "0.65 ≈ 49 °  (pentes douces acceptées, murs rejetés).")]
    [SerializeField] private float groundNormalThreshold = 0.65f;
    [SerializeField] private LayerMask groundLayer;

    // ── Champ conservé pour les Gizmos (positionnement visuel uniquement) ──────
    [Header("Sol — Gizmo")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float     groundRadius = 0.22f;

    [Header("Anti-accrochage")]
    [SerializeField] private float wallCheckDist    = 0.32f;
    [SerializeField] private float ledgeAssistForce = 3.0f;

    [Header("Dash")]
    [SerializeField] private float dashForce           = 16f;
    [SerializeField] private float dashDuration        = 0.18f;
    [SerializeField] private float dashCooldown        = 0.75f;
    [SerializeField] private float specialDashCooldown = 1.5f;

    [Header("Combat")]
    [SerializeField] private float attackCooldown = 0.5f;
    [SerializeField] private float attackRange    = 1.0f;
    [SerializeField] private float attackOffset   = 0.8f;
    [SerializeField] private int   attackDamage   = 1;

    [Header("VFX")]
    [SerializeField] private GameObject specialDashVFXPrefab;

    [Header("Référence")]
    [SerializeField] private Animator animator;

    // ── Rigidbody ────────────────────────────────────────────────────────────
    private Rigidbody2D    rb;
    private SpriteRenderer sr;
    private BoxCollider2D  col;   // mis en cache pour le calcul de demi-largeur

    // ── État mouvement ───────────────────────────────────────────────────────
    private float horizontal;
    private bool  isFacingRight = true;
    private bool  isGrounded;
    private bool  wasGrounded;
    private bool  isCrouching;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool  jumpHeld;
    private bool  justJumped;     // FIX DOUBLE-SAUT : bloque la réactivation du coyoteTimer au FixedUpdate suivant le saut

    // ── Détection sol par collision (BUG SAUT / CLIGNOTEMENT fix) ────────────
    // touchedGroundThisStep est mis à jour par OnCollisionStay2D (s'exécute
    // après le pas de physique) et lu au début du FixedUpdate suivant.
    // C'est UN PAS de décalage, ce qui est parfaitement acceptable et élimine
    // l'oscillation de OverlapCircle.
    private bool touchedGroundThisStep;

    // ── Dash ─────────────────────────────────────────────────────────────────
    private bool  isDashing;
    private float dashTimer;
    private float dashCooldownTimer;
    private float specialDashCooldownTimer;

    // ── Combat ───────────────────────────────────────────────────────────────
    private bool  isFighting;
    private float attackTimer;

    // ── Hashes Animator (noms correspondant au rig ShadowHuntress) ───────────
    private static readonly int HashSpeed       = Animator.StringToHash("Speed");
    private static readonly int HashGrounded    = Animator.StringToHash("IsGrounded");
    private static readonly int HashCrouch      = Animator.StringToHash("IsCrouching");
    private static readonly int HashJump        = Animator.StringToHash("Jump");
    private static readonly int HashVelY        = Animator.StringToHash("VelocityY");
    private static readonly int HashDead        = Animator.StringToHash("IsDead");
    private static readonly int HashFight       = Animator.StringToHash("IsFighting");
    private static readonly int HashAttack      = Animator.StringToHash("Attack");
    private static readonly int HashAttack2     = Animator.StringToHash("Attack2");
    private static readonly int HashDash        = Animator.StringToHash("Dash");
    private static readonly int HashDashAtk     = Animator.StringToHash("DashAttack");
    private static readonly int HashJumpAtk     = Animator.StringToHash("JumpAttack");
    private static readonly int HashSpecialDash = Animator.StringToHash("SpecialDash");
    private static readonly int HashHit         = Animator.StringToHash("IsHit");

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        rb  = GetComponent<Rigidbody2D>();
        sr  = GetComponent<SpriteRenderer>();
        col = GetComponent<BoxCollider2D>();
        if (animator == null) animator = GetComponent<Animator>();

        if (groundLayer == 0)
            groundLayer = LayerMask.GetMask("Ground");

        // FIX AFFICHAGE : interpolation Rigidbody2D → élimine le jitter visuel
        // pendant les déplacements (physique 50 Hz vs rendu 60+ Hz).
        if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void Update()
    {
        if (IsDeadState()) return;
        ReadInput();
        UpdateTimers();
        HandleJump();
        UpdateAnimation();
        Flip();
    }

    private void FixedUpdate()
    {
        if (IsDeadState()) return;
        UpdateGroundedState();
        Move();
        // ResolveWallContact() désactivé : les raycasts déclenchaient un velocity.x=0
        // sur les bords de plateformes → personnage bloqué "quelques secondes" dans
        // les zones vides/transitions. La physique Unity gère naturellement le contact.
        ApplyBetterGravity();
    }

    // ── Détection sol par collision ───────────────────────────────────────────
    // OnCollisionStay2D est appelé chaque pas de physique TANT que le contact
    // existe → aucune oscillation possible.
    // OnCollisionEnter2D couvre le premier contact (landing).

    private void OnCollisionEnter2D(Collision2D col) => EvaluateGroundContact(col);
    private void OnCollisionStay2D(Collision2D col)  => EvaluateGroundContact(col);

    private void EvaluateGroundContact(Collision2D col)
    {
        // Ignorer si la couche de l'objet n'est pas dans groundLayer
        if (((1 << col.gameObject.layer) & (int)groundLayer) == 0) return;

        // Au moins un contact dont la normale pointe suffisamment vers le haut
        for (int i = 0; i < col.contactCount; i++)
            if (col.GetContact(i).normal.y >= groundNormalThreshold)
            {
                touchedGroundThisStep = true;
                return;
            }
    }

    // Appelé au début de chaque FixedUpdate pour consommer le signal de contact.
    private void UpdateGroundedState()
    {
        wasGrounded = isGrounded;
        isGrounded  = touchedGroundThisStep;
        touchedGroundThisStep = false;          // reset pour le prochain step

        if (isGrounded)
            coyoteTimer = coyoteTime;           // sur le sol → recharge le coyote timer
        else if (wasGrounded && !justJumped)
            coyoteTimer = coyoteTime;           // vient de quitter le sol → coyote time
                                                // (!justJumped : si on vient de sauter, on ne recharge PAS le coyote
                                                //  timer, sinon wasGrounded==true la frame d'après le saut et on
                                                //  pourrait re-sauter immédiatement — double-saut non désiré)
        justJumped = false;                     // consommé après un pas physique
    }

    // ── Lecture des entrées ───────────────────────────────────────────────────

    private void ReadInput()
    {
        horizontal  = Input.GetAxisRaw("Horizontal");
        isCrouching = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        isFighting  = Input.GetKey(KeyCode.E);
        jumpHeld    = Input.GetButton("Jump");

        if (Input.GetButtonDown("Jump")) jumpBufferTimer = jumpBufferTime;

        // CORRECTION BUG 8 : on lit le timer AVANT de le décrémenter dans ReadInput,
        // et on sépare clairement les deux branches attaque pour éviter le double-tir.
        attackTimer -= Time.deltaTime;
        bool canAttack = attackTimer <= 0f;

        // Attaque principale (LMB / F)
        if (canAttack && (Input.GetButtonDown("Fire1") || Input.GetKeyDown(KeyCode.F)))
        {
            attackTimer = attackCooldown;
            canAttack   = false;   // CORRECTION : bloque l'attaque secondaire cette frame

            if (isDashing)
                animator?.SetTrigger(HashDashAtk);
            else if (!isGrounded)
                animator?.SetTrigger(HashJumpAtk);
            else
                animator?.SetTrigger(HashAttack);

            AttackEnemiesInRange();
        }

        // Attaque secondaire (RMB / G)
        if (canAttack && (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.G)))
        {
            attackTimer = attackCooldown;
            animator?.SetTrigger(HashAttack2);
            AttackEnemiesInRange();
        }

        // Special Dash (Q)
        if (Input.GetKeyDown(KeyCode.Q) && specialDashCooldownTimer <= 0f && !isDashing)
        {
            isDashing = true;
            dashTimer = dashDuration;
            specialDashCooldownTimer = specialDashCooldown;
            animator?.SetTrigger(HashSpecialDash);
            SpawnSpecialDashVFX();
        }
        // Dash standard (LeftShift)
        else if (Input.GetKeyDown(KeyCode.LeftShift) && dashCooldownTimer <= 0f && !isDashing)
        {
            isDashing = true;
            dashTimer = dashDuration;
            dashCooldownTimer = dashCooldown;
            animator?.SetTrigger(HashDash);
        }
    }

    // ── Timers ────────────────────────────────────────────────────────────────

    private void UpdateTimers()
    {
        coyoteTimer     -= Time.deltaTime;
        jumpBufferTimer -= Time.deltaTime;

        if (dashCooldownTimer        > 0f) dashCooldownTimer        -= Time.deltaTime;
        if (specialDashCooldownTimer > 0f) specialDashCooldownTimer -= Time.deltaTime;

        if (dashTimer > 0f)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f) isDashing = false;
        }
    }

    // ── Déplacement ───────────────────────────────────────────────────────────

    private void Move()
    {
        if (isDashing)
        {
            float dir = isFacingRight ? 1f : -1f;
            rb.linearVelocity = new Vector2(dir * dashForce, rb.linearVelocity.y);
            return;
        }

        if (isCrouching && isGrounded)
        {
            rb.linearVelocity = new Vector2(horizontal * crouchSpeed, rb.linearVelocity.y);
            return;
        }

        bool  running = Input.GetKey(KeyCode.LeftShift) && !isDashing;
        float speed   = running ? runSpeed : walkSpeed;
        rb.linearVelocity = new Vector2(horizontal * speed, rb.linearVelocity.y);
    }

    // ── Saut ─────────────────────────────────────────────────────────────────

    private void HandleJump()
    {
        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpBufferTimer = 0f;
            coyoteTimer     = 0f;
            justJumped      = true;   // FIX DOUBLE-SAUT : empêche UpdateGroundedState de re-remplir coyoteTimer
            animator?.SetTrigger(HashJump);
        }
    }

    // ── Anti-accrochage aux coins de plateformes ──────────────────────────────
    // Les raycasts partent du BORD LATÉRAL du collider (+ une petite marge),
    // pas du centre — sinon le rayon reste à l'intérieur du corps du joueur
    // (demi-largeur ≈ 0.61 u à scale 1.35) et la détection de bord ne s'active
    // jamais.

    private void ResolveWallContact()
    {
        // FIX BLOCAGE : même guard que UpdateAnimation — si wasGrounded est vrai,
        // le joueur était au sol le step précédent → on ne déclenche pas le wall-check,
        // sinon le bord d'une plateforme est faussement détecté comme un mur et
        // velocity.x est mis à 0 pendant plusieurs secondes.
        if (isGrounded || wasGrounded) return;
        float velX = rb.linearVelocity.x;
        if (Mathf.Abs(velX) < 0.05f) return;

        float   dir  = Mathf.Sign(velX);
        Vector2 pos  = transform.position;

        // Demi-largeur réelle en espace monde (tient compte du scale)
        float   halfW  = col != null
                         ? col.size.x * Mathf.Abs(transform.localScale.x) * 0.5f + 0.02f
                         : 0.5f;
        Vector2 origin = pos + Vector2.right * (dir * halfW);

        bool wallShoulder = Physics2D.Raycast(origin + Vector2.up * 0.40f, Vector2.right * dir, wallCheckDist, groundLayer);
        bool wallHip      = Physics2D.Raycast(origin - Vector2.up * 0.05f, Vector2.right * dir, wallCheckDist, groundLayer);

        if (wallShoulder && wallHip)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        else if (wallHip && !wallShoulder && rb.linearVelocity.y > -1f)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x,
                                Mathf.Max(rb.linearVelocity.y, ledgeAssistForce));
    }

    // ── Gravité améliorée ─────────────────────────────────────────────────────

    private void ApplyBetterGravity()
    {
        if (isDashing) return;
        if (rb.linearVelocity.y < 0f)
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
        else if (rb.linearVelocity.y > 0f && !jumpHeld)
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.fixedDeltaTime;
    }

    // ── Animation ─────────────────────────────────────────────────────────────

    private void UpdateAnimation()
    {
        if (animator == null) return;
        float absX = Mathf.Abs(rb.linearVelocity.x);

        // FIX CLIGNOTEMENT : isGrounded est mis à jour à 50 Hz (FixedUpdate) mais
        // UpdateAnimation tourne à 60+ Hz (Update). Un seul step sans contact physique
        // suffit à faire basculer l'Animator sol↔air pour 1-2 frames → sprite clignote.
        // Solution : on accepte wasGrounded (dernière frame physique) comme "sol valide"
        // → le personnage ne bascule en "air" que si DEUX steps consécutifs sans contact.
        bool animGrounded = isGrounded || wasGrounded;

        animator.SetFloat(HashSpeed,   absX);
        animator.SetBool(HashGrounded, animGrounded);
        animator.SetBool(HashCrouch,   isCrouching && animGrounded);
        animator.SetFloat(HashVelY,    rb.linearVelocity.y);
        animator.SetBool(HashFight,    isFighting);
    }

    // ── Flip ─────────────────────────────────────────────────────────────────
    // Utilise transform.localScale.x (négatif = gauche) plutôt que sr.flipX.
    // L'Animator ne peut pas overrider le localScale → flip toujours fiable.

    private void Flip()
    {
        if (isDashing) return;
        if ((isFacingRight && horizontal < 0f) || (!isFacingRight && horizontal > 0f))
        {
            isFacingRight = !isFacingRight;
            var s = transform.localScale;
            transform.localScale = new Vector3(-s.x, s.y, s.z);
        }
    }

    // ── Spawn VFX ─────────────────────────────────────────────────────────────

    private void SpawnSpecialDashVFX()
    {
        CinematicEffect.Shake(0.12f, 0.05f);   // micro-shake — SpecialDash
        if (specialDashVFXPrefab == null) return;
        var go  = Instantiate(specialDashVFXPrefab, transform.position, Quaternion.identity);
        var vfx = go.GetComponent<SpecialDashVFX>();
        vfx?.Play(isFacingRight);
    }

    // ── API publique ──────────────────────────────────────────────────────────

    public bool  IsGrounded => isGrounded;
    public bool  IsDashing  => isDashing;

    public float DashCooldownRatio =>
        dashCooldown > 0f ? Mathf.Clamp01(dashCooldownTimer / dashCooldown) : 0f;
    public float SpecialDashCooldownRatio =>
        specialDashCooldown > 0f ? Mathf.Clamp01(specialDashCooldownTimer / specialDashCooldown) : 0f;

    public void TakeHit()
    {
        if (animator != null) animator.SetTrigger(HashHit);
    }

    public void Die()
    {
        if (animator != null) animator.SetBool(HashDead, true);
        rb.linearVelocity = Vector2.zero;
        enabled = false;
    }

    /// <summary>
    /// Réactive le joueur après un respawn.
    /// CORRECTION BUG 5 : remet le sprite dans le bon sens (flipX=false)
    /// et reset isFacingRight pour éviter un sprite retourné après la mort.
    /// </summary>
    public void Revive()
    {
        if (animator != null) animator.SetBool(HashDead, false);

        // CORRECTION BUG 5 : force l'orientation droite au respawn (scale.x positif)
        isFacingRight = true;
        var s = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(s.x), s.y, s.z);

        isDashing                = false;
        dashTimer                = 0f;
        dashCooldownTimer        = 0f;
        specialDashCooldownTimer = 0f;

        // Reset l'état sol pour éviter un saut fantôme au respawn
        isGrounded            = false;
        touchedGroundThisStep = false;
        coyoteTimer           = 0f;

        enabled = true;

        // Snap la caméra sur la position de respawn pour éviter le glissement visuel
        var cam = Camera.main?.GetComponent<CameraFollow>();
        cam?.SnapToTarget();
    }

    // ── Zone d'attaque ────────────────────────────────────────────────────────

    private void AttackEnemiesInRange()
    {
        float   dir    = isFacingRight ? 1f : -1f;
        Vector2 center = (Vector2)transform.position + new Vector2(dir * attackOffset, 0f);
        foreach (var h in Physics2D.OverlapCircleAll(center, attackRange))
            h.GetComponent<EnemyController>()?.TakeDamage(attackDamage);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private bool IsDeadState() =>
        animator != null && animator.GetBool(HashDead);

    private void OnDrawGizmosSelected()
    {
        // Gizmo du groundCheck (référence visuelle uniquement — non utilisé pour la détection)
        if (groundCheck != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(groundCheck.position, groundRadius);
        }
        float dir = isFacingRight ? 1f : -1f;
        Vector2 center = (Vector2)transform.position + new Vector2(dir * attackOffset, 0f);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(center, attackRange);
    }
}
