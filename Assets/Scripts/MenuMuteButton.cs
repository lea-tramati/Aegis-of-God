using UnityEngine;
using TMPro;

/// <summary>
/// Bouton mute / unmute de la musique du Main Menu.
/// Attaché sur MenuManager (même GO que MainMenu + AudioSource).
/// Le texte du bouton se met à jour automatiquement.
/// </summary>
public class MenuMuteButton : MonoBehaviour
{
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private TextMeshProUGUI buttonLabel;

    private bool _muted = false;

    private void Start()
    {
        // Récupère l'AudioSource locale si pas assignée
        if (musicSource == null)
            musicSource = GetComponent<AudioSource>();

        RefreshLabel();
    }

    /// <summary>Appelé par le bouton ON/OFF dans le canvas.</summary>
    public void Toggle()
    {
        _muted = !_muted;

        if (musicSource != null)
            musicSource.mute = _muted;

        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (buttonLabel == null) return;
        buttonLabel.text = _muted ? "♪  OFF" : "♪  ON";
    }
}
