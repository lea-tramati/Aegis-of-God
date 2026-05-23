using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// HUDManager — Singleton d'interface en jeu.
///
/// Gère :
///   • Barre de vie (Image.Type.Filled, fillMethod Horizontal)
///   • Score de pièces (Bronze=1pt, Silver=5pt, Gold=10pt)
///
/// Le score s'affiche sous la forme "🪙 0" par défaut.
/// La méthode AddCollectible() est conservée en alias (Bronze = 1 pt).
/// </summary>
public class HUDManager : MonoBehaviour
{
    [Header("Barre de vie")]
    [SerializeField] private Image healthFill;        // Image.Type.Filled, fillMethod Horizontal

    [Header("Score")]
    [SerializeField] private TextMeshProUGUI scoreText;

    [Header("Format du score")]
    [Tooltip("Préfixe affiché devant le score — ex: '🪙 ' ou '⭐ ' ou 'Score : '")]
    [SerializeField] private string scorePrefix = "🪙 ";

    // ─────────────────────────────────────────────────────────────────────────

    private int score;

    public static HUDManager Instance { get; private set; }

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake() => Instance = this;

    private void Start()
    {
        // S'abonne à PlayerHealth pour recevoir les changements de vie
        var ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null)
            ph.OnHealthChanged += SetHealth;

        // Initialise l'affichage
        RefreshScore();
    }

    // ── Vie ───────────────────────────────────────────────────────────────────

    public void SetHealth(int current, int max)
    {
        if (healthFill != null)
            healthFill.fillAmount = max > 0 ? (float)current / max : 0f;
    }

    // ── Score ─────────────────────────────────────────────────────────────────

    /// <summary>Ajoute <paramref name="points"/> au score et rafraîchit l'affichage.</summary>
    public void AddScore(int points)
    {
        score += points;
        RefreshScore();
    }

    /// <summary>Alias rétrocompatible — équivaut à AddScore(1) (bronze).</summary>
    public void AddCollectible() => AddScore(1);

    /// <summary>Retourne le score courant.</summary>
    public int Score => score;

    // ── Affichage ─────────────────────────────────────────────────────────────

    private void RefreshScore()
    {
        if (scoreText != null)
            scoreText.text = scorePrefix + score.ToString();
    }
}
