using System;
using UnityEngine;

/// <summary>
/// Gestionnaire audio global (singleton).
/// – Musique menu  : mélodie procédurale (fallback) ou clip MenuMusicClip
/// – Musique jeu   : Assets/Audio/FlowersOfCarnage.mp3  (à placer manuellement)
/// – Détection de beat : OnBeat event + CurrentAmplitude pour les plateformes réactives
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    // ── Clips externes (assignés par GameSceneBuilder ou l'Inspector) ─────────
    [Header("Clips audio")]
    [SerializeField] private AudioClip menuMusicClip;
    [SerializeField] private AudioClip gameMusicClip;   // Flowers of Carnage
    [SerializeField] private AudioClip clickSoundClip;

    [Header("Volume")]
    [SerializeField] [Range(0f, 1f)] private float musicVolume = 0.72f;
    [SerializeField] [Range(0f, 1f)] private float sfxVolume   = 1.00f;

    [Header("Détection beat")]
    [SerializeField] private float beatThreshold    = 0.08f;  // seuil amplitude
    [SerializeField] private float beatCooldown     = 0.18f;  // secondes entre deux beats
    [SerializeField] private int   spectrumSize     = 256;

    // ── Événements publics ────────────────────────────────────────────────────
    /// <summary>Déclenché à chaque beat détecté dans la musique en cours.</summary>
    public event Action OnBeat;

    /// <summary>Amplitude RMS instantanée [0..1] — utilisée par BeatReactivePlatform.</summary>
    public float CurrentAmplitude { get; private set; }

    // ── Sources audio ─────────────────────────────────────────────────────────
    private AudioSource musicSrc;
    private AudioSource sfxSrc;

    // ── État ──────────────────────────────────────────────────────────────────
    private bool  musicEnabled;
    private float beatCooldownTimer;
    private float[] spectrum;
    private const string MusicPrefKey = "MusicEnabled";

    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        musicSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc   = gameObject.AddComponent<AudioSource>();
        musicSrc.loop        = true;
        musicSrc.playOnAwake = false;
        musicSrc.volume      = musicVolume;
        sfxSrc.playOnAwake   = false;
        sfxSrc.volume        = sfxVolume;

        spectrum = new float[spectrumSize];

        // Charger "Flowers of Carnage" depuis Assets/Audio si pas câblé
        if (gameMusicClip == null)
            gameMusicClip = Resources.Load<AudioClip>("Audio/FlowersOfCarnage");

        musicEnabled = PlayerPrefs.GetInt(MusicPrefKey, 1) == 1;
    }

    private void Update()
    {
        if (!musicSrc.isPlaying) return;

        // ── Calcul amplitude RMS ──────────────────────────────────────────────
        musicSrc.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
        float sum = 0f;
        for (int i = 0; i < spectrumSize; i++) sum += spectrum[i] * spectrum[i];
        CurrentAmplitude = Mathf.Sqrt(sum / spectrumSize) * 20f;   // scale visible

        // ── Détection beat ────────────────────────────────────────────────────
        beatCooldownTimer -= Time.deltaTime;
        if (beatCooldownTimer <= 0f && CurrentAmplitude > beatThreshold)
        {
            beatCooldownTimer = beatCooldown;
            OnBeat?.Invoke();
        }
    }

    // ── API publique ──────────────────────────────────────────────────────────

    /// <summary>Lance la musique du menu (mélodie procédurale si aucun clip assigné).</summary>
    public void PlayMenuMusic()
    {
        var clip = menuMusicClip != null ? menuMusicClip : GenerateMelody();
        PlayMusic(clip);
    }

    /// <summary>
    /// Lance "Flowers of Carnage".
    /// Si le fichier manque, joue une basse rythmée procédurale (60 BPM)
    /// pour que les BeatReactivePlatforms réagissent quand même.
    /// </summary>
    public void PlayGameMusic()
    {
        if (gameMusicClip != null)
        {
            PlayMusic(gameMusicClip);
        }
        else
        {
            Debug.LogWarning("[AudioManager] Flowers of Carnage introuvable — " +
                             "place FlowersOfCarnage.mp3 dans Assets/Resources/Audio/.\n" +
                             "Musique de jeu procédurale (basse rythmée) lancée à la place.");
            PlayMusic(GenerateRhythmicBass());
        }
    }

    public void PlayClick()
    {
        if (clickSoundClip == null)
            clickSoundClip = GenerateClickSound();
        if (musicEnabled)
            sfxSrc.PlayOneShot(clickSoundClip, sfxVolume);
    }

    public void ToggleMusic()
    {
        musicEnabled = !musicEnabled;
        PlayerPrefs.SetInt(MusicPrefKey, musicEnabled ? 1 : 0);
        PlayerPrefs.Save();
        if (musicEnabled) { if (!musicSrc.isPlaying) musicSrc.Play(); }
        else               musicSrc.Stop();
    }

    public bool MusicEnabled => musicEnabled;

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void PlayMusic(AudioClip clip)
    {
        if (musicSrc.clip == clip && musicSrc.isPlaying) return;
        musicSrc.clip = clip;
        if (musicEnabled) musicSrc.Play();
    }

    // ── Audio procédural (fallback menu) ─────────────────────────────────────

    private static AudioClip GenerateClickSound()
    {
        const int sr = 44100;
        int n = (int)(sr * 0.07f);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            d[i] = Mathf.Sin(2f * Mathf.PI * 900f * t) * (1f - t / 0.07f) * 0.6f;
        }
        var c = AudioClip.Create("Click", n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    /// <summary>
    /// Basse rythmée procédurale — 90 BPM, 8 mesures, beats marqués.
    /// Utilisée comme fallback si Flowers of Carnage n'est pas disponible.
    /// L'amplitude pics sur chaque temps → BeatReactivePlatform réagit.
    /// </summary>
    private static AudioClip GenerateRhythmicBass()
    {
        const int sr      = 44100;
        const float bpm   = 90f;
        const float beat  = 60f / bpm;          // durée d'un temps (~0.667 s)
        const int   bars  = 8;
        const int   beats = bars * 4;           // 4/4 → 32 temps

        int total = (int)(sr * beats * beat);
        var d = new float[total];

        // Fréquences de basse : Am pentatonique grave
        float[] bassNotes  = { 55f, 65.41f, 73.42f, 82.41f, 110f };
        int[]   bassPattern= { 0, 2, 0, 3,   0, 1, 0, 4,
                               0, 2, 1, 3,   0, 1, 2, 0,
                               0, 2, 0, 3,   0, 1, 0, 4,
                               2, 0, 3, 1,   0, 2, 0, 0 };

        for (int b = 0; b < beats; b++)
        {
            float freq = bassNotes[bassPattern[b % bassPattern.Length]];
            int start  = (int)(b * beat * sr);
            int len    = (int)(beat * sr * 0.85f);   // 85 % de la durée = légato court

            for (int i = 0; i < len && start + i < total; i++)
            {
                float t   = (float)i / sr;
                // Attaque rapide (10 ms), release progressive
                float env = (t < 0.01f) ? t / 0.01f
                          : 1f - (float)i / len;
                // Onde carrée tamisée : fondamentale + 3e harmonique (timbre basse)
                float sample = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                              + Mathf.Sin(2f * Mathf.PI * freq * 3f * t) * 0.20f)
                              * env * 0.45f;
                d[start + i] += sample;
            }

            // Kick sur les temps forts (1 et 3 de chaque mesure = b%4 == 0 ou 2)
            if (b % 2 == 0)
            {
                int kickLen = (int)(0.12f * sr);
                for (int i = 0; i < kickLen && start + i < total; i++)
                {
                    float t   = (float)i / sr;
                    float env = 1f - t / 0.12f;
                    // Bruit filtré blanc → son de kick
                    float kick = Mathf.Sin(2f * Mathf.PI * (100f - 80f * (float)i / kickLen) * t)
                               * env * 0.65f;
                    d[start + i] += kick;
                }
            }
        }

        var c = AudioClip.Create("RhythmicBass", total, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    private static AudioClip GenerateMelody()
    {
        const int sr = 44100;
        float[] notes = { 392f, 440f, 493.88f, 587.33f, 659.25f,
                          587.33f, 493.88f, 440f, 392f, 392f,
                          493.88f, 587.33f, 659.25f, 659.25f, 587.33f, 392f };
        float nd = 0.38f;
        int total = (int)(sr * notes.Length * nd);
        var d = new float[total];
        for (int ni = 0; ni < notes.Length; ni++)
        {
            float freq = notes[ni];
            int start  = (int)(ni * nd * sr);
            int len    = (int)(nd * sr);
            for (int i = 0; i < len && start + i < total; i++)
            {
                float t   = (float)i / sr;
                float env = (t < 0.02f) ? t / 0.02f : (t > nd - 0.07f) ? (nd - t) / 0.07f : 1f;
                d[start + i] += (Mathf.Sin(2 * Mathf.PI * freq * t) * 0.50f
                               + Mathf.Sin(2 * Mathf.PI * freq * 2 * t) * 0.25f
                               + Mathf.Sin(2 * Mathf.PI * freq * 3 * t) * 0.12f)
                               * env * 0.28f;
            }
        }
        var c = AudioClip.Create("Melody", total, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }
}
