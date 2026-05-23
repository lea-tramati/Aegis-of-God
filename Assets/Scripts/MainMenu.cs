using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Callbacks du Main Menu.
/// Attaché à "MenuManager" — le Canvas est construit dans l'éditeur par MenuSceneBuilder.
///
/// Start() coupe l'AudioManager de jeu (DontDestroyOnLoad) s'il est encore actif
/// depuis une partie précédente, pour laisser l'AudioSource locale jouer Kagenohana.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "Tutorial";

    private void Start()
    {
        // Si l'AudioManager de jeu (DontDestroyOnLoad) est encore actif depuis
        // une partie précédente, on le détruit pour que l'AudioSource locale prenne la main.
        if (AudioManager.Instance != null)
            Destroy(AudioManager.Instance.gameObject);

        // CinematicEffect (DontDestroyOnLoad) — on le supprime aussi s'il persiste
        if (CinematicEffect.Instance != null)
            Destroy(CinematicEffect.Instance.gameObject);
    }

    public void PlayGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
