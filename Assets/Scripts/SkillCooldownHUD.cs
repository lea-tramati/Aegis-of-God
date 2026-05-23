using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barre de compétences — affiche deux slots (Dash / SpecialDash)
/// avec leur icône, leur cadre pixel-art et un overlay de cooldown.
///
/// Chaque slot = Frame (9-slice) + Icône + Overlay (Image Filled, radial360 ou vertical).
/// Le ratio cooldown est lu directement depuis PlayerMovement.
/// </summary>
public class SkillCooldownHUD : MonoBehaviour
{
    [Header("Référence joueur")]
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Slot Dash (LeftShift)")]
    [SerializeField] private Image dashIconImage;
    [SerializeField] private Image dashCooldownOverlay;

    [Header("Slot Special Dash (Q)")]
    [SerializeField] private Image specialDashIconImage;
    [SerializeField] private Image specialDashCooldownOverlay;

    [Header("Couleur de l'overlay")]
    [SerializeField] private Color cooldownColor = new Color(0f, 0f, 0f, 0.72f);

    // ─────────────────────────────────────────────────────────────────────────

    private void Start()
    {
        // Chercher PlayerMovement automatiquement si non câblé
        if (playerMovement == null)
            playerMovement = FindAnyObjectByType<PlayerMovement>();

        if (dashCooldownOverlay    != null) dashCooldownOverlay.color    = cooldownColor;
        if (specialDashCooldownOverlay != null) specialDashCooldownOverlay.color = cooldownColor;
    }

    private void Update()
    {
        if (playerMovement == null) return;

        // Dash standard : ratio 0 = disponible, 1 = en cours de recharge
        UpdateSlot(dashCooldownOverlay,        playerMovement.DashCooldownRatio);
        UpdateSlot(specialDashCooldownOverlay, playerMovement.SpecialDashCooldownRatio);
    }

    private static void UpdateSlot(Image overlay, float cooldownRatio)
    {
        if (overlay == null) return;
        // fillAmount = 1 → overlay plein (en recharge) | 0 → overlay vide (disponible)
        overlay.fillAmount = cooldownRatio;
    }
}
