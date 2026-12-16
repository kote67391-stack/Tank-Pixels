using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class TankController : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float turnSpeed = 90f;

    public float CurrentSpeed { get; private set; }  // для анимации гусениц
    public float TurnInput { get; private set; }

    Rigidbody rb;
    float moveInput;

    Vector3 Velocity
    {
#if UNITY_6000_0_OR_NEWER
        get { return rb.linearVelocity; }
        set { rb.linearVelocity = value; }
#else
        get { return rb.velocity; }
        set { rb.velocity = value; }
#endif
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    void Update()
    {
        moveInput = Input.GetAxisRaw("Vertical");
        TurnInput = Input.GetAxisRaw("Horizontal");
    }

    void FixedUpdate()
    {
        Vector3 v = transform.forward * moveInput * moveSpeed;
        v.y = Velocity.y; // гравитацию не трогаем
        Velocity = v;

        rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, TurnInput * turnSpeed * Time.fixedDeltaTime, 0f));

        CurrentSpeed = Vector3.Dot(Velocity, transform.forward);
    }
}