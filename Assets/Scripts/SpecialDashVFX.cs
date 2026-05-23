using System.Collections;
using UnityEngine;

/// <summary>
/// Joue la spritesheet Holy VFX 02 (16 frames, 48×48 px) au déclenchement
/// et se détruit automatiquement à la fin de l'animation.
/// Placé sur un GameObject enfant du joueur, ou instancié dynamiquement.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpecialDashVFX : MonoBehaviour
{
    [Header("Frames de l'animation")]
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float    fps            = 16f;
    [SerializeField] private bool     flipWithPlayer = true;

    private SpriteRenderer sr;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    /// <summary>Déclenche l'animation VFX et détruit le GO à la fin.</summary>
    public void Play(bool facingRight)
    {
        if (flipWithPlayer)
        {
            Vector3 s = transform.localScale;
            s.x = facingRight ? Mathf.Abs(s.x) : -Mathf.Abs(s.x);
            transform.localScale = s;
        }
        StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        if (frames == null || frames.Length == 0)
        {
            Destroy(gameObject);
            yield break;
        }

        float delay = 1f / Mathf.Max(fps, 1f);
        foreach (var frame in frames)
        {
            if (sr != null) sr.sprite = frame;
            yield return new WaitForSeconds(delay);
        }
        Destroy(gameObject);
    }
}
