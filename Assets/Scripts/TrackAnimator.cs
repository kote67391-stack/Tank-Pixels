using UnityEngine;

public class TrackAnimator : MonoBehaviour
{
    public TankController tank;
    public bool leftSide;          // галочка для левой гусеницы
    public bool reverse;           // если звенья ползут не туда, включи
    public float turnFactor = 1.6f;
    public Transform[] wheels;     // катки этой стороны
    public float wheelRadius = 0.3f;
    public float voxelSize = 0.1f; // размер одного кубика

    Renderer r;
    float distance;

    void Start()
    {
        r = GetComponent<Renderer>();
    }

    void Update()
    {
        // при повороте одна гусеница едет вперёд, другая назад
        float side = leftSide ? 1f : -1f;
        float speed = tank.CurrentSpeed + side * tank.TurnInput * turnFactor;
        float moved = speed * Time.deltaTime;

        // звенья: сдвигаем цвета по кругу на один кубик за каждые 10 см пути
        distance += moved;
        int step = Mathf.FloorToInt(distance / voxelSize) * (reverse ? -1 : 1);
        int s = ((step % 4) + 4) % 4;
        r.material.mainTextureOffset = new Vector2(s / 4f, 0f);

        // катки
        float angle = moved / wheelRadius * Mathf.Rad2Deg;
        foreach (var w in wheels)
            if (w != null) w.Rotate(angle, 0f, 0f, Space.Self);
    }
}