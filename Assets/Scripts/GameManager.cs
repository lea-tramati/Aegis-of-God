using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Scènes")]
    [SerializeField] private string mainMenuScene = "Main Menu";
    [SerializeField] private string endScene      = "EndScreen";

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Nettoyer les Animators cassés à chaque chargement de scène
        // (le Start() du GameManager ne re-tourne pas après DontDestroyOnLoad)
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
                               UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        CleanBrokenAnimators();
    }

    private void Start()
    {
        // ── Nettoyage des Animators cassés (Layer_ prefabs sans controller) ─────
        // Doit tourner avant le premier Update() — les Animators sans controller
        // loguent une erreur chaque frame → 2520 messages/s → freeze Editor.
        CleanBrokenAnimators();

        // Démarre la musique de jeu (Flowers of Carnage) dès que la scène est prête
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayGameMusic();
    }

    /// <summary>
    /// Désactive et supprime tous les Animator sans runtimeAnimatorController.
    /// Couvre les couches parallax Layer_ qui héritent d'Animators invalides des prefabs.
    /// </summary>
    private static void CleanBrokenAnimators()
    {
        int removed = 0;
        foreach (var anim in FindObjectsByType<Animator>(FindObjectsInactive.Include))
        {
            if (anim == null) continue;
            if (anim.runtimeAnimatorController == null)
            {
                anim.enabled = false;   // immédiat — empêche le log avant la fin du frame
                Destroy(anim);
                removed++;
            }
        }
        if (removed > 0)
            Debug.Log($"[GameManager] {removed} Animator(s) sans controller supprimé(s).");
    }

    public void LoadMainMenu()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayMenuMusic();
        SceneManager.LoadScene(mainMenuScene);
    }

    public void LoadEnd()      => SceneManager.LoadScene(endScene);
    public void RestartLevel()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayGameMusic();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
