using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// SceneBootstrap — garantit que toutes les dépendances nécessaires existent
/// quand on lance Play directement depuis une scène de jeu (GameScene, Level2…)
/// sans passer par le Main Menu.
///
/// Ajoute ce composant sur n'importe quel GameObject dans la scène (ex: GameManager).
/// Il crée les singletons manquants (AudioManager, GameManager, CinematicEffect,
/// DramaticZoom, EventSystem) et câble CameraFollow → Player.
///
/// Sans cela, si AudioManager est DDOL depuis le Main Menu et que tu lances
/// directement GameScene, il n'existe pas → NullReferenceException.
/// </summary>
public class SceneBootstrap : MonoBehaviour
{
    private void Awake()
    {
        // Singletons créés avant tout autre Start()
        EnsureAudioManager();
        EnsureGameManager();
        EnsureCinematicEffect();
        EnsureDramaticZoom();
        EnsureEventSystem();
    }

    private IEnumerator Start()
    {
        // Attendre une frame que tous les Awake() soient passés
        yield return null;

        WireCameraToPlayer();
        StartGameMusic();
    }

    // ── Création des singletons ────────────────────────────────────────────────

    private static void EnsureAudioManager()
    {
        if (AudioManager.Instance != null) return;
        var go = new GameObject("AudioManager [Bootstrap]");
        go.AddComponent<AudioManager>();
        // AudioManager.Awake() s'exécute immédiatement après AddComponent → Instance est set
    }

    private static void EnsureGameManager()
    {
        if (GameManager.Instance != null) return;
        var go = new GameObject("GameManager [Bootstrap]");
        go.AddComponent<GameManager>();
    }

    private static void EnsureCinematicEffect()
    {
        if (CinematicEffect.Instance != null) return;
        var go = new GameObject("CinematicEffect [Bootstrap]");
        go.AddComponent<CinematicEffect>();
    }

    private static void EnsureDramaticZoom()
    {
        if (DramaticZoom.Instance != null) return;
        var go = new GameObject("DramaticZoom [Bootstrap]");
        go.AddComponent<DramaticZoom>();
    }

    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem [Bootstrap]");
        go.AddComponent<EventSystem>();
        go.AddComponent<StandaloneInputModule>();
    }

    // ── Câblage caméra ─────────────────────────────────────────────────────────

    private static void WireCameraToPlayer()
    {
        var cf = Camera.main?.GetComponent<CameraFollow>();
        if (cf == null) return;

        // CameraFollow.target est privé — on vérifie via LateUpdate si la caméra
        // cherche déjà le joueur (le script a son propre fallback FindWithTag).
        // On ne forcera le câblage que si le joueur n'est pas trouvé automatiquement
        // (la logique est dans CameraFollow.LateUpdate → pas d'action nécessaire ici).
        // La caméra trouvera le joueur via FindWithTag("Player") à la prochaine frame.
    }

    // ── Musique ────────────────────────────────────────────────────────────────

    private static void StartGameMusic()
    {
        if (AudioManager.Instance == null) return;

        // Éviter de relancer la musique si elle tourne déjà
        if (AudioManager.Instance.MusicEnabled)
            AudioManager.Instance.PlayGameMusic();
    }
}
