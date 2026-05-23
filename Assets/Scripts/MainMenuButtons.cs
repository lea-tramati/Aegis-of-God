using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attaché au Canvas du Main Menu — câble les boutons en Start() pour garantir
/// que les références sont valides même si les persistent listeners échouent.
/// </summary>
[RequireComponent(typeof(Canvas))]
public class MainMenuButtons : MonoBehaviour
{
    [SerializeField] private Button playButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button musicButton;

    private void Start()
    {
        if (playButton  != null) playButton.onClick.AddListener(OnPlay);
        if (quitButton  != null) quitButton.onClick.AddListener(OnQuit);
        if (musicButton != null) musicButton.onClick.AddListener(OnMusic);
    }

    private void OnPlay()
    {
        var mm = GetComponent<MainMenu>();
        if (mm != null) mm.PlayGame();
    }

    private void OnQuit()
    {
        var mm = GetComponent<MainMenu>();
        if (mm != null) mm.QuitGame();
    }

    private void OnMusic()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.ToggleMusic();
    }
}
