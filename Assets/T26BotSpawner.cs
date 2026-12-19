// ============================================================================
//  T26BotSpawner.cs - создаёт танки-боты: бой 10 на 10 (ты + 9 союзников против 10 врагов).
//  Повесь на любой пустой объект (например на пустышку в центре арены) и жми Play.
//  Боты стреляют только по чужой команде.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;

public class T26BotSpawner : MonoBehaviour
{
    [Header("Команды")]
    [Tooltip("Сколько танков в каждой команде (в твоей команде ты - один из них)")]
    public int teamSize = 10;
    [Tooltip("Когда бота убили, через время появится новый")]
    public bool respawnBots = true;
    public float respawnDelay = 6f;

    [Header("Где появляются")]
    [Tooltip("Центр арены. Если пусто - сам этот объект")]
    public Transform center;
    [Tooltip("Расстояние от центра арены до каждой базы: своя база с одной стороны, вражеская - с другой")]
    public float baseDistance = 40f;
    [Tooltip("Расстояние между танками на базе (м)")]
    public float baseSpacing = 8f;
    [Tooltip("Дальше этого расстояния от центра боты не уезжают")]
    public float arenaRadius = 75f;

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
    [Tooltip("Оттенок союзников (синеватый)")]
    public Color allyTint = new Color(0.66f, 0.78f, 0.95f);
    [Tooltip("Оттенок врагов (песочно-рыжий)")]
    public Color enemyTint = new Color(0.90f, 0.72f, 0.50f);

    class Bot { public GameObject go; public int team; }
    readonly List<Bot> bots = new List<Bot>();
    readonly float[] nextSpawn = new float[2];
    GUIStyle hudStyle;

    Vector3 axis = Vector3.back;   // от центра арены в сторону своей базы
    GameObject baseMarks;

    void Start()
    {
        Transform c = center != null ? center : transform;
        MakeBaseMarkers(c.position);

        // игрок стартует на своей базе (и возрождается там же)
        Quaternion pr;
        Vector3 pp = SlotPos(0, 7, c.position, out pr);   // середина переднего ряда
        foreach (var h in T26Health.All)
        {
            if (h == null || !h.isPlayer) continue;
            pp.y = h.transform.position.y;
            h.SetSpawnPoint(pp, pr);
            var ctl = h.GetComponent<T26Controller>();
            if (ctl != null) ctl.ResetCamera();
            break;
        }

        for (int i = 0; i < teamSize - 1; i++) Spawn(0);   // один танк в твоей команде - это ты
        for (int i = 0; i < teamSize; i++) Spawn(1);
        nextSpawn[0] = nextSpawn[1] = Time.time + respawnDelay;
    }

    int Count(int team)
    {
        int n = 0;
        for (int i = 0; i < bots.Count; i++) if (bots[i].team == team) n++;
        return n;
    }

    void Update()
    {
        bots.RemoveAll(b => b.go == null);
        if (!respawnBots) return;
        for (int team = 0; team < 2; team++)
        {
            int want = team == 0 ? teamSize - 1 : teamSize;
            if (Count(team) < want && Time.time >= nextSpawn[team])
            {
                Spawn(team);
                nextSpawn[team] = Time.time + respawnDelay;
            }
        }
    }

    // сколько живых танков в команде (для счётчика на экране)
    int Alive(int team)
    {
        int n = 0;
        foreach (var h in T26Health.All)
            if (h != null && !h.IsDead && h.team == team) n++;
        return n;
    }

    // место №i на базе команды: ряды по 5 танков, первый ряд - ближе к центру арены
    Vector3 SlotPos(int team, int i, Vector3 c, out Quaternion rot)
    {
        Vector3 dirToBase = team == 0 ? axis : -axis;
        Vector3 perp = Vector3.Cross(Vector3.up, axis);
        int col = i % 5, row = i / 5;
        Vector3 pos = c + dirToBase * (baseDistance + row * baseSpacing) + perp * ((col - 2) * baseSpacing);
        pos.y = transform.position.y;
        rot = Quaternion.LookRotation(-dirToBase, Vector3.up);   // смотрим на базу противника
        return pos;
    }

    Vector3 PickSpawn(int team, Vector3 c, out Quaternion rot)
    {
        int[] order = new int[10];
        for (int i = 0; i < 10; i++) order[i] = i;
        for (int i = 9; i > 0; i--) { int j = Random.Range(0, i + 1); int tmp = order[i]; order[i] = order[j]; order[j] = tmp; }
        Vector3 pos = c;
        rot = Quaternion.identity;
        for (int k = 0; k < 10; k++)
        {
            pos = SlotPos(team, order[k], c, out rot);
            bool free = true;
            foreach (var h in T26Health.All)
                if (h != null && !h.IsDead && (h.transform.position - pos).sqrMagnitude < 25f) { free = false; break; }
            if (free) return pos;
        }
        return pos;   // все места заняты - ставим на последнее
    }

    // плоские площадки с флагами: синяя - твоя база, красная - вражеская
    void MakeBaseMarkers(Vector3 c)
    {
        baseMarks = new GameObject("T26_Bases");
        for (int team = 0; team < 2; team++)
        {
            Quaternion r;
            Vector3 mid = SlotPos(team, 7, c, out r);
            mid += (team == 0 ? axis : -axis) * baseSpacing * 0.5f;
            Color col = team == 0 ? new Color(0.25f, 0.45f, 0.95f) : new Color(0.9f, 0.2f, 0.18f);

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = team == 0 ? "AllyBase" : "EnemyBase";
            Destroy(pad.GetComponent<Collider>());
            pad.transform.SetParent(baseMarks.transform, false);
            pad.transform.position = mid + Vector3.up * 0.03f;
            pad.transform.rotation = Quaternion.LookRotation(axis, Vector3.up);
            pad.transform.localScale = new Vector3(baseSpacing * 5.5f, 0.06f, baseSpacing * 2.8f);
            Paint(pad, col * 0.7f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(pole.GetComponent<Collider>());
            pole.transform.SetParent(baseMarks.transform, false);
            Vector3 fp = mid + (team == 0 ? axis : -axis) * baseSpacing * 1.6f;
            pole.transform.position = fp + Vector3.up * 4f;
            pole.transform.localScale = new Vector3(0.25f, 4f, 0.25f);
            Paint(pole, new Color(0.2f, 0.2f, 0.2f));

            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(flag.GetComponent<Collider>());
            flag.transform.SetParent(baseMarks.transform, false);
            flag.transform.position = fp + Vector3.up * 7f + Vector3.Cross(Vector3.up, axis) * 1.3f;
            flag.transform.rotation = Quaternion.LookRotation(axis, Vector3.up);
            flag.transform.localScale = new Vector3(2.6f, 1.6f, 0.08f);
            Paint(flag, col);
        }
    }

    static void Paint(GameObject go, Color col)
    {
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        r.sharedMaterial = m;
    }

    void Spawn(int team)
    {
        Transform c = center != null ? center : transform;
        Quaternion rot;
        Vector3 pos = PickSpawn(team, c.position, out rot);

        var go = new GameObject(team == 0 ? "T26_Ally" : "T26_Enemy");
        go.SetActive(false);   // выключен, пока не настроим компоненты
        go.transform.position = pos;
        go.transform.rotation = rot;

        var tank = go.AddComponent<T26Tank>();
        tank.voxelSize = voxelSize;
        tank.autoDriveFromMovement = true;
        float vr = Random.value;
        tank.variant = vr < bt5Chance ? 2 : (vr < bt5Chance + bt2Chance ? 1 : 0);   // часть ботов едет на БТ-5 и БТ-2

        var hp = go.AddComponent<T26Health>();
        hp.respawnAtStart = false;
        hp.isPlayer = false;
        hp.team = team;
        hp.wreckLifetime = wreckLifetime;
        hp.turretBlowChance = turretBlowChance;

        var bot = go.AddComponent<T26Bot>();
        bot.arenaCenter = c.position;
        bot.arenaRadius = arenaRadius;
        bot.detectRange = Mathf.Max(bot.detectRange, arenaRadius * 1.6f);

        go.SetActive(true);    // здесь танк собирается из кубиков

        // подкрашиваем по команде (все детали танка делят один материал)
        Color tint = team == 0 ? allyTint : enemyTint;
        var rend = go.GetComponentInChildren<MeshRenderer>();
        if (rend != null && rend.sharedMaterial != null)
        {
            Material m = rend.sharedMaterial;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        }

        bots.Add(new Bot { go = go, team = team });
    }

    // счётчик живых танков вверху экрана: СОЮЗНИКИ 10 : 10 ВРАГИ
    void OnGUI()
    {
        if (T26Hangar.Active || Event.current.type != EventType.Repaint) return;
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
        float w = 360f, h = 30f;
        Rect r = new Rect((Screen.width - w) * 0.5f, 8f, w, h);
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        var left = new Rect(r.x, r.y, w * 0.5f - 20f, h);
        var right = new Rect(r.x + w * 0.5f + 20f, r.y, w * 0.5f - 20f, h);
        hudStyle.normal.textColor = new Color(0.55f, 0.8f, 1f);
        hudStyle.alignment = TextAnchor.MiddleLeft;
        GUI.Label(new Rect(left.x + 10f, left.y, left.width, h), "СОЮЗНИКИ  " + Alive(0), hudStyle);
        hudStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
        hudStyle.alignment = TextAnchor.MiddleRight;
        GUI.Label(new Rect(right.x, right.y, right.width - 10f, h), Alive(1) + "  ВРАГИ", hudStyle);
        hudStyle.normal.textColor = Color.white;
        hudStyle.alignment = TextAnchor.MiddleCenter;
        GUI.Label(r, ":", hudStyle);
    }
}
