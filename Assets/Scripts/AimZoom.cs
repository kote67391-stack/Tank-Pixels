using UnityEngine;

public class AimZoom : MonoBehaviour
{
    public Camera cam;
    public GameObject crosshair;
    public float normalFov = 60f;
    public float zoomFov = 25f;
    public float zoomSpeed = 10f;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (crosshair != null) crosshair.SetActive(false);
    }

    void Update()
    {
        bool aiming = Input.GetMouseButton(1);
        float target = aiming ? zoomFov : normalFov;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, target, zoomSpeed * Time.deltaTime);

        if (crosshair != null) crosshair.SetActive(aiming);
    }
}