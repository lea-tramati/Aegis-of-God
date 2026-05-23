using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Callbacks de l'écran de fin.
/// Attaché à "EndScreenManager" — le Canvas est entièrement construit
/// dans l'éditeur par EndSceneBuilder (Tools > Build End Screen).
///
/// Awake() supprime l'effet cinématique DontDestroyOnLoad (barres letterbox,
/// vignette) qui persiste depuis les scènes de jeu, et toute particule de neige.
/// </summary>
public class EndScreen : MonoBehaviour
{
    [SerializeField] private string menuSceneName = "Main Menu";
    [SerializeField] private string gameSceneName = "GameScene";

    private void Awake()
    {
        // CinematicEffect est DontDestroyOnLoad : il survive depuis les scènes de jeu.
        // On le détruit ici pour ne pas afficher les barres / vignette sur l'écran de fin.
        if (CinematicEffect.Instance != null)
            Destroy(CinematicEffect.Instance.gameObject);

        // Supprimer les SnowParticles si présents (par sécurité, au cas où la scène
        // a été sauvegardée avec l'objet encore présent)
        foreach (var sp in FindObjectsByType<SnowParticles>(FindObjectsInactive.Include))
            if (sp != null) Destroy(sp.gameObject);
    }

    // ── Callbacks câblés dans l'éditeur via EndSceneBuilder ──────────────

    public void ReplayLevel()  => SceneManager.LoadScene(gameSceneName);
    public void ReturnToMenu() => SceneManager.LoadScene(menuSceneName);

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
