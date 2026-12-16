using UnityEngine;

public class TankShooting : MonoBehaviour
{
    public GameObject shellPrefab;
    public Transform firePoint;
    public float shellSpeed = 30f;
    public float cooldown = 1f;

    float nextFireTime;

    void Update()
    {
        if (Input.GetMouseButton(0) && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + cooldown;
            Fire();
        }
    }

    void Fire()
    {
        var shell = Instantiate(shellPrefab, firePoint.position, firePoint.rotation);
        var rb = shell.GetComponent<Rigidbody>();
        rb.AddForce(firePoint.forward * shellSpeed, ForceMode.VelocityChange);
    }
}