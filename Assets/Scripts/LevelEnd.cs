using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Charge la scène suivante quand le joueur touche ce trigger.
///
/// Progression automatique (buildIndex + 1) :
///   Tutorial (1) → GameScene (2) → Level2 (3) → Level3 (4)
///   → Level4 (5) → Level5 (6) → EndScreen (7)
///
/// Si nextSceneOverride est renseigné dans l'Inspector, il prend la priorité
/// (utile pour tester une scène spécifique ou créer un raccourci non-linéaire).
/// </summary>
public class LevelEnd : MonoBehaviour
{
    [Tooltip("Optionnel : forcer une scène spécifique par nom.\n" +
             "Laisser vide = progression automatique (scène suivante dans le Build Settings).")]
    [SerializeField] private string nextSceneOverride = "";

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        LoadNext();
    }

    private void LoadNext()
    {
        // Override explicite dans l'Inspector
        if (!string.IsNullOrWhiteSpace(nextSceneOverride))
        {
            SceneManager.LoadScene(nextSceneOverride);
            return;
        }

        // Progression automatique : scène suivante dans le Build Settings
        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

        if (nextIndex < SceneManager.sceneCountInBuildSettings)
            SceneManager.LoadScene(nextIndex);
        else
            SceneManager.LoadScene(0); // sécurité : retour au menu si on déborde
    }
}
