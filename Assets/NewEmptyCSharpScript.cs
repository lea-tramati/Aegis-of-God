using UnityEngine;

public class BackgroundController : MonoBehaviour
{
    private float startPosition;
    public GameObject cameraObject;
    public float parallaxEffect;

    void Start()
    {
        startPosition = transform.position.x;
    }

    void Update()
    {
        float distance = cameraObject.transform.position.x * parallaxEffect;
        transform.position = new Vector3(startPosition + distance, transform.position.y, transform.position.z);
    }
}
