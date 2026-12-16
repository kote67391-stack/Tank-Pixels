using UnityEngine;

public class TurretAim : MonoBehaviour
{
    public float sensitivity = 4f;
    public float aimSensitivityMultiplier = 0.5f; // при прицеливании медленнее

    float yaw;

    void Start()
    {
        yaw = transform.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        float mult = Input.GetMouseButton(1) ? aimSensitivityMultiplier : 1f;
        yaw += Input.GetAxis("Mouse X") * sensitivity * mult;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f); // мировой поворот, не зависит от корпуса

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}