using UnityEngine;

public class Shell : MonoBehaviour
{
    public float lifetime = 5f;

    void Start()
    {
        Destroy(gameObject, lifetime);
    }

    void OnCollisionEnter(Collision collision)
    {
        Destroy(gameObject); // сюда потом можно добавить взрыв и урон
    }
}