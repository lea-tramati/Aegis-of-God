using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Collectible : MonoBehaviour
{
    [SerializeField] private float bobSpeed     = 2f;
    [SerializeField] private float bobAmplitude = 0.15f;

    private Vector3 origin;

    private void Start()  => origin = transform.position;

    private void Update()
    {
        transform.position = origin + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        HUDManager.Instance?.AddCollectible();
        Destroy(gameObject);
    }
}
