// ============================================================================
//  T26BotSpawner.cs - создаёт танков-ботов.
//  Повесь на любой пустой объект (например на пустышку в центре арены) и жми Play.
//  Боты сами ищут ближайший танк (тебя или друг друга) и стреляют.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;

public class T26BotSpawner : MonoBehaviour
{
    [Header("Боты")]
    public int botCount = 3;
    [Tooltip("Когда бота убили, через время появится новый")]
    public bool respawnBots = true;
    public float respawnDelay = 6f;

    [Header("Где появляются")]
    [Tooltip("Центр арены. Если пусто - сам этот объект")]
    public Transform center;
    public float spawnMinRadius = 25f;
    public float spawnMaxRadius = 45f;
    [Tooltip("Дальше этого расстояния от центра боты не уезжают")]
    public float arenaRadius = 60f;

    [Header("Обломки")]
    [Tooltip("Сколько секунд горит остов уничтоженного бота")]
    public float wreckLifetime = 10f;
    [Tooltip("Шанс, что у бота сорвёт башню (0 = никогда, 1 = всегда)")]
    public float turretBlowChance = 0.4f;

    [Tooltip("Доля ботов на БТ-2 (0 = все на Т-26)")]
    [Range(0f, 1f)] public float bt2Chance = 0.25f;
    [Range(0f, 1f)] public float bt5Chance = 0.25f;

    [Header("Внешний вид")]
    [Tooltip("Размер кубика. Поставь такой же, как у твоего танка")]
    public float voxelSize = 0.05f;
    [Tooltip("Цвета, на которые подкрашиваются боты (чтобы отличать от тебя)")]
    public Color[] tints =
    {
        new Color(0.62f, 0.68f, 0.85f),
        new Color(0.85f, 0.70f, 0.50f),
        new Color(0.72f, 0.72f, 0.72f)
    };

    readonly List<GameObject> bots = new List<GameObject>();
    float nextSpawn;

    void Start()
    {
        for (int i = 0; i < botCount; i++) Spawn();
        nextSpawn = Time.time + respawnDelay;
    }

    void Update()
    {
        bots.RemoveAll(b => b == null);
        if (respawnBots && bots.Count < botCount && Time.time >= nextSpawn)
        {
            Spawn();
            nextSpawn = Time.time + respawnDelay;
        }
    }

    void Spawn()
    {
        Transform c = center != null ? center : transform;
        Vector2 d = Random.insideUnitCircle.normalized;
        if (d.sqrMagnitude < 0.01f) d = Vector2.right;
        float r = Random.Range(spawnMinRadius, spawnMaxRadius);
        Vector3 pos = c.position + new Vector3(d.x, 0f, d.y) * r;
        pos.y = transform.position.y;

        var go = new GameObject("T26_Bot");
        go.SetActive(false);   // выключен, пока не настроим компоненты
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        var tank = go.AddComponent<T26Tank>();
        tank.voxelSize = voxelSize;
        tank.autoDriveFromMovement = true;
        float vr = Random.value;
        tank.variant = vr < bt5Chance ? 2 : (vr < bt5Chance + bt2Chance ? 1 : 0);   // часть ботов едет на БТ-5 и БТ-2

        var hp = go.AddComponent<T26Health>();
        hp.respawnAtStart = false;
        hp.isPlayer = false;
        hp.wreckLifetime = wreckLifetime;
        hp.turretBlowChance = turretBlowChance;

        var bot = go.AddComponent<T26Bot>();
        bot.arenaCenter = c.position;
        bot.arenaRadius = arenaRadius;

        go.SetActive(true);    // здесь танк собирается из кубиков

        // подкрашиваем (все детали танка делят один материал)
        Color tint = (tints != null && tints.Length > 0) ? tints[Random.Range(0, tints.Length)] : Color.white;
        var rend = go.GetComponentInChildren<MeshRenderer>();
        if (rend != null && rend.sharedMaterial != null)
        {
            Material m = rend.sharedMaterial;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        }

        bots.Add(go);
    }
}