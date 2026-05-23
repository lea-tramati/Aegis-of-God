using UnityEngine;

public class PlayerRespawn : MonoBehaviour
{
    [SerializeField] private float deathY = -10f;
    private Vector3 spawnPoint;
    private Rigidbody2D rb;

    private void Start()
    {
        spawnPoint = transform.position;
        rb = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (transform.position.y < deathY)
            Respawn();
    }

    private void Respawn()
    {
        transform.position = spawnPoint;
        rb.linearVelocity = Vector2.zero;
    }
}
