using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    private bool activated;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (activated || !other.CompareTag("Player")) return;
        activated = true;
        other.GetComponent<PlayerHealth>()?.SetSpawnPoint(transform.position);
        // Visual feedback — tint the checkpoint sprite
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = new Color(0.9f, 0.1f, 0.1f);   // rouge vif (activé)
    }
}
