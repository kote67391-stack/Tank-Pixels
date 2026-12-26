// ============================================================================
//  T26BotSpawner.cs - создаёт танки-боты: бой 10 на 10 (ты + 9 союзников против 10 врагов).
//  Повесь на любой пустой объект (например на пустышку в центре арены) и жми Play.
//  Боты стреляют только по чужой команде. Бой идёт, пока не уничтожена одна из команд:
//  уничтожил всех врагов - победа (опыт и кредиты), погибла вся твоя команда - поражение.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;
using UnityEngine.SceneManagement;

public class T26BotSpawner : MonoBehaviour
{
    [Header("Команды")]
    [Tooltip("Сколько танков в каждой команде (в твоей команде ты - один из них)")]
    public int teamSize = 10;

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
    [Tooltip("Шанс, что у бота сорвёт башню (0 = никогда, 1 = всегда)")]
    public float turretBlowChance = 0.4f;

    [Header("Внешний вид")]
    [Tooltip("Размер кубика. Поставь такой же, как у твоего танка")]
    public float voxelSize = 0.05f;

    class Bot { public GameObject go; public int team; }
    readonly List<Bot> bots = new List<Bot>();
    GUIStyle hudStyle;

    Vector3 axis = Vector3.back;   // от центра арены в сторону своей базы
    GameObject baseMarks;

    // --------------------------------------------------------- итог боя
    public static bool MatchOver { get; private set; }
    bool victory;
    int rewardXp, rewardFreeXp, rewardCredits, resultKills;
    bool survived;
    float endAt = -1f;
    bool hangarChecked;
    T26Health playerHp;
    GUIStyle titleStyle, lineStyle, btnStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { MatchOver = false; }

    const int PlayerSlot = 2;   // середина переднего ряда

    void Start()
    {
        MatchOver = false;
    }

    // танки расставляются после кнопки В БОЙ, когда уже выбран режим
    bool setup, range;

    void SetupMatch()
    {
        setup = true;
        range = T26Hangar.Mode == 1;
        Transform c = center != null ? center : transform;
        if (!range) MakeBaseMarkers(c.position);

        // игрок стартует на своей базе (и возрождается там же)
        var ctl = FindFirstObjectByType<T26Controller>();
        if (ctl != null)
        {
            Quaternion pr;
            Vector3 pp = SlotPos(0, PlayerSlot, c.position, out pr);
            pp.y = ctl.transform.position.y;
            ctl.transform.SetPositionAndRotation(pp, pr);
            var ph = ctl.GetComponent<T26Health>();
            if (ph != null) ph.SetSpawnPoint(pp, pr);   // если здоровья ещё нет, оно запомнит уже новое место
            ctl.ResetCamera();
        }

        if (range)
        {
            for (int i = 0; i < targets.Length; i++) SpawnTarget(i);
            return;
        }
        SpawnTeams();
    }

    // --------------------------------------------------------- подбор танков в бой
    // уровень танка = variant: 0 Т-26, 1 БТ-2, 2 БТ-5, 3 БТ-7, 4 Т-50 (ступень II)
    const int TopTank = 4;
    const float OneTankBattle = 0.25f;   // доля боёв, где все на одном танке

    // обе команды получают одинаковый набор танков (вместе с твоим), чтобы бой был честным
    void SpawnTeams()
    {
        int mine = T26Hangar.Selected;
        // основной соперник: сосед по уровню, чаще тот, что ниже (на БТ-7 - это БТ-5, на Т-50 - БТ-7)
        int main = mine == 0 ? 1 : (mine == TopTank ? TopTank - 1 : (Random.value < 0.7f ? mine - 1 : mine + 1));

        var lineup = new List<int>();
        if (Random.value < OneTankBattle)
        {
            int only = Random.value < 0.5f ? main : mine;   // вся катка на одном танке
            for (int i = 0; i < teamSize; i++) lineup.Add(only);
        }
        else
        {
            // в одном бою танки не дальше двух уровней друг от друга (Т-26 с БТ-7 и БТ-2 с Т-50 не встречаются)
            int low = Random.Range(Mathf.Max(0, Mathf.Max(mine, main) - 2), Mathf.Min(Mathf.Min(mine, main), TopTank - 2) + 1);
            for (int i = 0; i < teamSize; i++) lineup.Add(PickTank(mine, main, low));
            if (lineup.Count > 0 && !lineup.Contains(mine)) lineup[Random.Range(0, lineup.Count)] = mine;
        }

        foreach (int v in lineup) Spawn(1, v);

        // одно место в твоей команде занимаешь ты
        if (!lineup.Remove(mine) && lineup.Count > 0) lineup.RemoveAt(0);
        foreach (int v in lineup) Spawn(0, v);
    }

    // в основном основной соперник, потом такой же танк, как у тебя, остальные редко
    static int PickTank(int mine, int main, int low)
    {
        var w = new float[TopTank + 1];
        float total = 0f;
        for (int v = 0; v <= TopTank; v++)
        {
            w[v] = v < low || v > low + 2 ? 0f : (v == main ? 60f : (v == mine ? 30f : 8f));
            total += w[v];
        }
        float roll = Random.value * total;
        for (int v = 0; v <= TopTank; v++)
        {
            roll -= w[v];
            if (roll <= 0f && w[v] > 0f) return v;
        }
        return main;
    }

    // --------------------------------------------------------- полигон
    class Target { public float dist, side, yaw; public int variant; public GameObject go; public float respawnAt = -1f; }
    readonly Target[] targets =
    {
        new Target { dist = 15f, side = -6f, yaw = 180f, variant = 0 },
        new Target { dist = 25f, side = 7f, yaw = 90f, variant = 1 },
        new Target { dist = 35f, side = -11f, yaw = 135f, variant = 2 },
        new Target { dist = 50f, side = 3f, yaw = 180f, variant = 0 },
        new Target { dist = 65f, side = 14f, yaw = 90f, variant = 2 },
        new Target { dist = 75f, side = -8f, yaw = 180f, variant = 1 },
        new Target { dist = 45f, side = -16f, yaw = 120f, variant = 3 },
        new Target { dist = 55f, side = 20f, yaw = 135f, variant = 4 },
    };
    const float TargetRespawn = 9f;

    // мишень: танк без мозгов - не ездит и не стреляет
    void SpawnTarget(int i)
    {
        Target t = targets[i];
        Transform c = center != null ? center : transform;
        Quaternion baseRot;
        Vector3 from = SlotPos(0, PlayerSlot, c.position, out baseRot);
        Vector3 pos = from - axis * t.dist + Vector3.Cross(Vector3.up, axis) * t.side;

        var go = new GameObject("T26_Target");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = baseRot * Quaternion.Euler(0f, t.yaw, 0f);
        var tank = go.AddComponent<T26Tank>();
        tank.voxelSize = voxelSize;
        tank.variant = t.variant;
        var hp = go.AddComponent<T26Health>();
        hp.respawnAtStart = false;
        hp.isPlayer = false;
        hp.team = 1;
        hp.wreckLifetime = TargetRespawn - 1f;   // остов убирается до появления новой мишени
        go.SetActive(true);
        t.go = go;
        t.respawnAt = -1f;
    }

    void UpdateRange()
    {
        for (int i = 0; i < targets.Length; i++)
        {
            Target t = targets[i];
            if (t.go != null) continue;
            if (t.respawnAt < 0f) t.respawnAt = Time.time + TargetRespawn;
            else if (Time.time >= t.respawnAt) SpawnTarget(i);
        }
    }

    // LateUpdate: танк уже успел обработать Esc (например, закрыть ремонт)
    void LateUpdate()
    {
        if (!setup || !range || T26Hangar.Active) return;
        if (ExitKey()) BackToHangar();
    }

    static bool ExitKey()
    {
        // сначала Esc закрывает чат, настройки или ремонт, и только потом выводит с полигона
        if (T26Chat.Typing || T26Settings.Open || T26Controller.EscUsedFrame == Time.frameCount) return false;
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    void DrawRangeHud()
    {
        float w = 420f, h = 30f;
        Rect r = new Rect((Screen.width - w) * 0.5f, 8f, w, h);
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        hudStyle.alignment = TextAnchor.MiddleCenter;
        hudStyle.normal.textColor = Color.white;
        hudStyle.hover.textColor = Color.white;
        GUI.Label(r, "ПОЛИГОН    Esc - в ангар", hudStyle);
    }

    void Update()
    {
        bots.RemoveAll(b => b.go == null);

        // после перезагрузки сцены ангара нет (он создаётся только при первом запуске) - создаём
        if (!hangarChecked)
        {
            hangarChecked = true;
            if (FindFirstObjectByType<T26Hangar>() == null) new GameObject("T26_Hangar").AddComponent<T26Hangar>();
            return;
        }
        if (T26Hangar.Active || MatchOver) return;
        if (!setup) { SetupMatch(); return; }
        if (range) { UpdateRange(); return; }

        if (playerHp == null)
        {
            var ctl = FindFirstObjectByType<T26Controller>();
            if (ctl != null) playerHp = ctl.GetComponent<T26Health>();
        }
        if (playerHp != null) playerHp.noRespawn = true;   // в бою не возрождаемся

        bool enemiesGone = Alive(1) == 0;
        bool alliesGone = Alive(0) == 0;
        if (enemiesGone || alliesGone)
        {
            if (endAt < 0f) endAt = Time.time + 2.5f;      // даём досмотреть последний взрыв
            else if (Time.time >= endAt) FinishMatch(enemiesGone);
        }
        else endAt = -1f;
    }

    void FinishMatch(bool won)
    {
        MatchOver = true;
        victory = won;
        resultKills = playerHp != null ? playerHp.kills : 0;
        survived = playerHp != null && !playerHp.IsDead && !playerHp.Spectating;
        rewardXp = 80 + resultKills * 70 + (won ? 250 : 0) + (won && survived ? 100 : 0);
        rewardCredits = 500 + resultKills * 600 + (won ? 3000 : 0);
        rewardFreeXp = Mathf.Max(1, rewardXp / 4);   // свободный опыт: четверть заработанного, копится про запас
        T26Hangar.AddReward(rewardXp, rewardFreeXp, rewardCredits);
    }

    void BackToHangar()
    {
        MatchOver = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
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
        var order = new List<int>();
        for (int i = 0; i < 10; i++) if (!(team == 0 && i == PlayerSlot)) order.Add(i);   // место игрока не занимаем
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int tmp = order[i]; order[i] = order[j]; order[j] = tmp; }
        Vector3 pos = c;
        rot = Quaternion.identity;
        for (int k = 0; k < order.Count; k++)
        {
            pos = SlotPos(team, order[k], c, out rot);
            bool free = true;
            foreach (var h in T26Health.All)
                if (h != null && !h.IsDead && (h.transform.position - pos).sqrMagnitude < 25f) { free = false; break; }
            if (free) return pos;
        }
        return pos;
    }

    // плоские площадки с флагами: синяя - твоя база, красная - вражеская
    void MakeBaseMarkers(Vector3 c)
    {
        baseMarks = new GameObject("T26_Bases");
        for (int team = 0; team < 2; team++)
        {
            Quaternion r;
            Vector3 mid = SlotPos(team, PlayerSlot, c, out r);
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

    void Spawn(int team, int variant)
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
        tank.variant = variant;

        var hp = go.AddComponent<T26Health>();
        hp.respawnAtStart = false;
        hp.isPlayer = false;
        hp.team = team;
        hp.wreckLifetime = 0f;   // остовы остаются на поле до конца боя
        hp.turretBlowChance = turretBlowChance;

        var bot = go.AddComponent<T26Bot>();
        bot.arenaCenter = c.position;
        bot.arenaRadius = arenaRadius;
        bot.detectRange = Mathf.Max(bot.detectRange, arenaRadius * 1.6f);

        go.SetActive(true);    // здесь танк собирается из кубиков

        bots.Add(new Bot { go = go, team = team });
    }

    // счётчик живых танков вверху экрана и экран результатов боя
    void OnGUI()
    {
        if (T26Hangar.Active || !setup) return;
        GUI.depth = -50;
        if (MatchOver) { DrawResult(); return; }
        if (Event.current.type != EventType.Repaint) return;
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
        if (range) { DrawRangeHud(); return; }
        float w = 360f, h = 30f;
        Rect r = new Rect((Screen.width - w) * 0.5f, 8f, w, h);
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        hudStyle.normal.textColor = new Color(0.55f, 0.8f, 1f);
        hudStyle.hover.textColor = new Color(0.55f, 0.8f, 1f);
        hudStyle.alignment = TextAnchor.MiddleLeft;
        GUI.Label(new Rect(r.x + 10f, r.y, w * 0.5f - 20f, h), "СОЮЗНИКИ  " + Alive(0), hudStyle);
        hudStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
        hudStyle.hover.textColor = new Color(1f, 0.45f, 0.4f);
        hudStyle.alignment = TextAnchor.MiddleRight;
        GUI.Label(new Rect(r.x + w * 0.5f + 20f, r.y, w * 0.5f - 30f, h), Alive(1) + "  ВРАГИ", hudStyle);
        hudStyle.normal.textColor = Color.white;
        hudStyle.hover.textColor = Color.white;
        hudStyle.alignment = TextAnchor.MiddleCenter;
        GUI.Label(r, ":", hudStyle);
    }

    void Shadowed(Rect r, string text, GUIStyle st, Color col)
    {
        Color old = st.normal.textColor;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        st.hover.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
        st.normal.textColor = col;
        st.hover.textColor = col;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
        st.hover.textColor = old;
    }

    void DrawResult()
    {
        Event ev = Event.current;
        float w = Screen.width, h = Screen.height;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            lineStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
        titleStyle.fontSize = Mathf.RoundToInt(h * 0.11f);
        lineStyle.fontSize = Mathf.RoundToInt(h * 0.035f);
        btnStyle.fontSize = Mathf.RoundToInt(h * 0.04f);

        Rect btn = new Rect(w * 0.5f - w * 0.12f, h * 0.80f, w * 0.24f, h * 0.085f);
        if (ev.type == EventType.Repaint)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            Color accent = victory ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.35f, 0.3f);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(w * 0.3f, h * 0.30f, w * 0.4f, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Shadowed(new Rect(0, h * 0.14f, w, h * 0.15f), victory ? "ПОБЕДА!" : "ПОРАЖЕНИЕ", titleStyle, accent);
            Color white = new Color(1f, 1f, 1f, 0.95f);
            Color gold = new Color(1f, 0.8f, 0.25f);
            float y = h * 0.34f, dy = h * 0.06f;
            Shadowed(new Rect(0, y, w, dy), "Уничтожено врагов: " + resultKills, lineStyle, white);
            Shadowed(new Rect(0, y + dy, w, dy), survived ? "Твой танк уцелел" : "Твой танк уничтожен", lineStyle, white);
            Shadowed(new Rect(0, y + dy * 2.4f, w, dy), "ОПЫТ: +" + rewardXp, lineStyle, gold);
            Shadowed(new Rect(0, y + dy * 3.4f, w, dy), "СВОБОДНЫЙ ОПЫТ: +" + rewardFreeXp, lineStyle, gold);
            Shadowed(new Rect(0, y + dy * 4.4f, w, dy), "КРЕДИТЫ: +" + rewardCredits, lineStyle, gold);

            bool over = btn.Contains(ev.mousePosition);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(btn.x - 3f, btn.y - 3f, btn.width + 6f, btn.height + 6f), Texture2D.whiteTexture);
            GUI.color = over ? new Color(1f, 0.72f, 0.25f) : new Color(0.95f, 0.6f, 0.12f);
            GUI.DrawTexture(btn, Texture2D.whiteTexture);
            GUI.color = Color.white;
            Shadowed(btn, "В АНГАР", btnStyle, new Color(0.1f, 0.06f, 0f));
        }
        if (ev.type == EventType.MouseDown && ev.button == 0 && btn.Contains(ev.mousePosition)) { ev.Use(); BackToHangar(); }
        if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter || ev.keyCode == KeyCode.Space)) { ev.Use(); BackToHangar(); }
    }
}
