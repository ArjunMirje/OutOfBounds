using UnityEngine;

[DefaultExecutionOrder(100)]
public class PixelSkyParallaxLayer : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField, Range(0f, 1f)] private float movementFactor = 0.2f;
    [SerializeField, Min(0.01f)] private float tileWorldWidth = 16f;

    private float startingCameraX;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera != null)
            startingCameraX = targetCamera.transform.position.x;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
            return;

        Vector3 cameraPosition = targetCamera.transform.position;
        float cameraTravel = cameraPosition.x - startingCameraX;
        float offset = Mathf.Repeat(cameraTravel * (1f - movementFactor), tileWorldWidth);
        transform.position = new Vector3(cameraPosition.x - offset, cameraPosition.y,
            transform.position.z);
    }
}
