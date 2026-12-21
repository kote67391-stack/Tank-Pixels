// ============================================================================
//  T26Hangar.cs  -  загрузка (битва танков) и ангар с кнопкой "В БОЙ!"
//  Кладётся в Assets рядом с остальными скриптами, больше ничего делать не надо:
//  при запуске сцены сам показывает ангар с танком на поворотном круге: полоска загрузки, потом меню
//  (список танков, характеристики, камуфляж, кнопка "В БОЙ"). Игра пока стоит на паузе.
//  Ангар можно крутить мышью (зажать ЛКМ и тянуть). Начать бой: кнопка "В БОЙ" или Enter / Пробел.
// ============================================================================
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using T26Voxel;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class T26Hangar : MonoBehaviour
{
    public static bool Active { get; private set; }
    public static int Camo;   // выбранный камуфляж (запоминается между запусками боя)

    static readonly string[] CamoName = { "Зелёный", "Песочный", "Зимний", "Тёмный" };
    static readonly Color[] CamoBase =
    {
        new Color(88f / 255f, 102f / 255f, 48f / 255f),
        new Color(158f / 255f, 134f / 255f, 84f / 255f),
        new Color(196f / 255f, 202f / 255f, 205f / 255f),
        new Color(64f / 255f, 68f / 255f, 74f / 255f),
    };

    [Tooltip("Сколько секунд идёт 'загрузка'")]
    public float loadSeconds = 7f;

    const int HangarLayer = 31;
    static readonly Vector3 C = new Vector3(0f, 400f, 0f);   // ангар построен высоко в небе, чтобы не мешать игре

    enum Stage { Loading, Menu, FadeOut, FadeIn }
    Stage stage = Stage.Loading;

    GameObject root;
    Camera cam;
    RenderTexture rt;
    T26Tank tank;
    readonly List<Object> made = new List<Object>();
    float t0, stageT, prevScale = 1f;
    GUIStyle big, mid, small;
    float dragAng, autoAng, lastDrag = -10f;
    bool treeOpen;
    string treeSel = "t26";

    // дерево исследований
    class TNode { public string id, name, type, desc, parent; public int cost, col; public float row; }
    static readonly TNode[] Nodes =
    {
        new TNode { id = "t26", name = "Т-26", type = "Лёгкий танк", parent = null, cost = 0, col = 0, row = 0.5f,
            desc = "Основа всего дерева. Надёжный лёгкий танк с пушкой 45 мм. Можно взять в бой с самого начала." },
        new TNode { id = "bt2", name = "БТ-2", type = "Быстрый лёгкий танк", parent = "t26", cost = 600, col = 1, row = 0.5f,
            desc = "Колёсно-гусеничный скоростной танк с цилиндрической башней и скошенным лбом. Броня тоньше, чем у Т-26: 13 мм вместо 15 мм. Модули и ремонт те же." },
        new TNode { id = "bt5", name = "БТ-5", type = "Быстрый лёгкий танк", parent = "bt2", cost = 900, col = 2, row = 0.5f,
            desc = "Развитие БТ-2: большая цилиндрическая башня с длинной пушкой 45 мм и сплошные штампованные катки. Броня до 13 мм, высокая скорость. Модули и ремонт те же." },
    };

    // какие танки уже можно взять в бой: id -> вариант модели (0 = Т-26, 1 = БТ-2, 2 = БТ-5)
    static int PlayableVariant(string id) { return id == "t26" ? 0 : (id == "bt2" ? 1 : (id == "bt5" ? 2 : -1)); }
    public static int Selected { get { return Mathf.Clamp(PlayerPrefs.GetInt("T26sel", 0), 0, 2); } }

    static TNode FindNode(string id) { foreach (var n in Nodes) if (n.id == id) return n; return null; }
    static bool Researched(string id) { return id == "t26" || PlayerPrefs.GetInt("T26res_" + id, 0) == 1; }
    public static int Xp { get { return PlayerPrefs.GetInt("T26xp", 1500); } set { PlayerPrefs.SetInt("T26xp", value); PlayerPrefs.Save(); } }
    public static int Credits { get { return PlayerPrefs.GetInt("T26cr", 0); } set { PlayerPrefs.SetInt("T26cr", value); PlayerPrefs.Save(); } }
    // свободный опыт: копится в боях, тратится на исследования наравне с обычным опытом
    public static int FreeXp { get { return PlayerPrefs.GetInt("T26fxp", 0); } set { PlayerPrefs.SetInt("T26fxp", value); PlayerPrefs.Save(); } }
    static int TotalXp { get { return Xp + FreeXp; } }
    // платим сначала обычным опытом, остальное - свободным
    static void SpendXp(int cost)
    {
        int fromXp = Mathf.Min(Xp, cost);
        Xp = Xp - fromXp;
        FreeXp = FreeXp - (cost - fromXp);
    }
    // награда за бой
    public static void AddReward(int xp, int freeXp, int credits) { Xp = Xp + xp; FreeXp = FreeXp + freeXp; Credits = Credits + credits; }

    bool dragging;
    T26Controller pc;
    Rect[] hit = new Rect[0];
    Texture2D white;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindFirstObjectByType<T26Hangar>() != null) return;
        new GameObject("T26_Hangar").AddComponent<T26Hangar>();
    }

    // ------------------------------------------------------------ жизнь
    void Awake()
    {
        Active = true;
        prevScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        t0 = Time.unscaledTime;
        white = Texture2D.whiteTexture;
        pc = FindFirstObjectByType<T26Controller>();
        BuildHangar();
        Paint(tank, Camo);
        BuildBattle();
    }

    void OnDestroy()
    {
        Cleanup();
        if (Active) Release();
    }

    void Release()
    {
        Active = false;
        Time.timeScale = prevScale;
        AudioListener.pause = false;
    }

    void Cleanup()
    {
        RestoreFog();
        if (cam != null) cam.targetTexture = null;
        if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
        if (root != null) Destroy(root);
        for (int i = 0; i < made.Count; i++) if (made[i] != null) Destroy(made[i]);
        made.Clear();
    }

    void Update()
    {
        float ut = Time.unscaledTime;
        if (root != null)
        {
            float t = ut - t0;
            if (stage == Stage.Loading && battleRoot != null)
            {
                UpdateBattle(Time.unscaledDeltaTime, t);
            }
            else
            {
                if (battleRoot != null) EndBattle();
                // камера медленно облетает танк
                if (Time.unscaledTime - lastDrag > 3f) autoAng += Time.unscaledDeltaTime * 6f;
                float ang = 35f + autoAng + dragAng;
                float rad = 9.5f + Mathf.Sin(t * 0.3f) * 0.6f;
                float hgt = 2.6f + Mathf.Sin(t * 0.45f) * 0.35f;
                Vector3 target = C + new Vector3(0f, 1.5f, 0f);
                Vector3 p = target + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * rad, hgt - 1.5f, Mathf.Cos(ang * Mathf.Deg2Rad) * rad);
                cam.transform.position = p;
                cam.transform.LookAt(target);
                // башня чуть поводит туда-сюда
                if (tank != null && tank.Turret != null)
                    tank.Turret.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.35f) * 22f, 0f);
            }
            EnsureRT();
        }

        stageT += Time.unscaledDeltaTime;
        if (stage == Stage.Loading || stage == Stage.Menu)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (stage == Stage.Loading)
        {
            if (ut - t0 >= loadSeconds) { stage = Stage.Menu; stageT = 0f; }
        }
        else if (stage == Stage.Menu)
        {
            if (!treeOpen && StartKey()) StartBattle();
        }
        else if (stage == Stage.FadeOut)
        {
            if (stageT >= 0.45f)
            {
                if (pc != null)
                {
                    var pt = pc.GetComponent<T26Tank>();
                    if (pt != null && pt.variant != Selected)
                    {
                        pt.SetVariant(Selected);
                        var ph = pc.GetComponent<T26Health>();
                        if (ph != null) ph.RebuildForVariant();
                    }
                    Paint(pt, Camo);
                }
                Cleanup();
                Release();
                stage = Stage.FadeIn; stageT = 0f;
            }
        }
        else if (stage == Stage.FadeIn)
        {
            if (stageT >= 0.7f) Destroy(gameObject);
        }
    }

    void StartBattle() { if (stage == Stage.Menu) { stage = Stage.FadeOut; stageT = 0f; } }

    static bool StartKey()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    static bool AnyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; var m = Mouse.current;
        if (k != null && k.anyKey.wasPressedThisFrame) return true;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
        return false;
#else
        return Input.anyKeyDown;
#endif
    }

    // перекраска танка: правим палитру (у каждого танка своя копия текстуры)
    public static void Paint(T26Tank t, int idx)
    {
        if (t == null) return;
        idx = Mathf.Clamp(idx, 0, CamoBase.Length - 1);
        Texture2D tex = null;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            Material m = r.sharedMaterial;
            if (m == null) continue;
            tex = m.mainTexture as Texture2D;
            if (tex == null && m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap") as Texture2D;
            if (tex != null) break;
        }
        if (tex == null || tex.width < 4) return;
        Color b = CamoBase[idx];
        tex.SetPixel(0, 0, b);
        tex.SetPixel(1, 0, new Color(Mathf.Min(b.r * 1.27f, 1f), Mathf.Min(b.g * 1.27f, 1f), Mathf.Min(b.b * 1.27f, 1f)));
        tex.SetPixel(2, 0, b * 0.77f);
        tex.SetPixel(3, 0, b * 0.55f);
        tex.Apply(false, false);
    }

    // ============================================================ битва танков на экране загрузки
    static readonly Vector3 Bo = new Vector3(300f, 400f, 0f);   // арена далеко в стороне от ангара
    GameObject battleRoot;
    readonly List<BTank> bt = new List<BTank>();
    readonly List<Fx> fx = new List<Fx>();
    Material glowOrange, glowYellow, glowGray;
    float smokeT;
    Vector3 wreckPos;
    bool fogSaved; bool oldFog; Color oldFogColor; FogMode oldFogMode; float oldFogStart, oldFogEnd;
    static MaterialPropertyBlock mpb;
    static readonly FieldInfo fPhase = typeof(T26Tank).GetField("phase", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly MethodInfo mLinks = typeof(T26Tank).GetMethod("UpdateLinks", BindingFlags.NonPublic | BindingFlags.Instance);

    class BTank
    {
        public T26Tank t; public int team; public Vector3 home; public float ph, turretYaw, nextShot, recoil;
        public Vector3 pos; public float yaw; public Vector3 gunRest;
    }

    class Fx
    {
        public GameObject go; public Renderer r; public Vector3 vel; public float life, max, size; public int kind; public Color col;
    }

    static void SetCol(Renderer r, Color c)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_Color", c);
        r.SetPropertyBlock(mpb);
    }

    Fx MakeFx(PrimitiveType type, Vector3 pos, Vector3 scale, Material m, float life, int kind, Color col, Vector3 vel)
    {
        var go = GameObject.CreatePrimitive(type);
        var cd = go.GetComponent<Collider>(); if (cd != null) Destroy(cd);
        go.transform.SetParent(battleRoot.transform, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.layer = HangarLayer;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        SetCol(r, col);
        var f = new Fx { go = go, r = r, vel = vel, life = life, max = life, size = scale.x, kind = kind, col = col };
        fx.Add(f);
        return f;
    }

    void BuildBattle()
    {
        battleRoot = new GameObject("T26_BattleRoot");
        battleRoot.transform.SetParent(root.transform, false);
        glowOrange = Glow(new Color(1f, 0.55f, 0.1f));
        glowYellow = Glow(new Color(1f, 0.9f, 0.4f));
        glowGray = Glow(new Color(0.3f, 0.3f, 0.3f));

        Material ground = Mat(new Color(0.34f, 0.28f, 0.19f), 0.05f);
        Material grass = Mat(new Color(0.26f, 0.36f, 0.16f), 0.05f);
        Material trunk = Mat(new Color(0.3f, 0.2f, 0.1f), 0.05f);
        Material leaf = Mat(new Color(0.18f, 0.34f, 0.14f), 0.05f);
        Material rock = Mat(new Color(0.42f, 0.42f, 0.4f), 0.1f);
        Material brick = Mat(new Color(0.55f, 0.45f, 0.35f), 0.05f);

        BoxB(new Vector3(0f, -0.1f, 0f), new Vector3(400f, 0.2f, 400f), ground);
        var rnd = new System.Random(7);
        for (int i = 0; i < 40; i++)
        {
            float x = (float)(rnd.NextDouble() * 120 - 60), z = (float)(rnd.NextDouble() * 120 - 60);
            if (Mathf.Abs(x) < 26f && Mathf.Abs(z) < 20f && rnd.NextDouble() < 0.7) continue;
            BoxB(new Vector3(x, 0.01f, z), new Vector3(4f + (float)rnd.NextDouble() * 8f, 0.02f, 4f + (float)rnd.NextDouble() * 8f), grass, false);
        }
        for (int i = 0; i < 38; i++)   // деревья
        {
            float x = (float)(rnd.NextDouble() * 140 - 70), z = (float)(rnd.NextDouble() * 140 - 70);
            if (Mathf.Abs(x) < 28f && Mathf.Abs(z) < 22f) continue;
            float hh = 2.2f + (float)rnd.NextDouble() * 1.8f;
            BoxB(new Vector3(x, hh * 0.5f, z), new Vector3(0.45f, hh, 0.45f), trunk);
            BoxB(new Vector3(x, hh + 0.7f, z), new Vector3(2.4f, 1.8f, 2.4f), leaf);
            BoxB(new Vector3(x, hh + 2.0f, z), new Vector3(1.5f, 1.2f, 1.5f), leaf);
        }
        for (int i = 0; i < 26; i++)   // камни
        {
            float x = (float)(rnd.NextDouble() * 110 - 55), z = (float)(rnd.NextDouble() * 110 - 55);
            if (Mathf.Abs(x) < 24f && Mathf.Abs(z) < 18f) continue;
            float sz = 0.6f + (float)rnd.NextDouble() * 1.4f;
            BoxB(new Vector3(x, sz * 0.4f, z), new Vector3(sz * 1.3f, sz * 0.8f, sz), rock).transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 90f, 0f);
        }
        // развалины
        BoxB(new Vector3(-6f, 1.2f, 24f), new Vector3(7f, 2.4f, 0.6f), brick);
        BoxB(new Vector3(-9f, 2.0f, 24f), new Vector3(1.2f, 4f, 0.6f), brick);
        BoxB(new Vector3(8f, 1.0f, 26f), new Vector3(5f, 2f, 0.6f), brick);
        BoxB(new Vector3(11f, 1.6f, 24f), new Vector3(0.6f, 3.2f, 4f), brick);

        // команды: 0 и 1 (танки все одного цвета)
        Vector3[] homes = { new Vector3(-17f, 0f, -7f), new Vector3(-19f, 0f, 8f), new Vector3(17f, 0f, 6f), new Vector3(19f, 0f, -8f) };
        int[] teams = { 0, 0, 1, 1 };
        for (int i = 0; i < 4; i++)
        {
            var g = new GameObject("BTank" + i);
            g.transform.SetParent(battleRoot.transform, false);
            g.transform.position = Bo + homes[i];
            var tk = g.AddComponent<T26Tank>();
            tk.SetVariant(i == 1 ? 1 : (i == 2 ? 2 : 0));   // в битве на экране загрузки участвуют Т-26, БТ-2 и БТ-5
            Paint(tk, Camo);
            var b = new BTank { t = tk, team = teams[i], home = homes[i], ph = i * 1.7f, nextShot = 1.2f + i * 0.9f };
            b.gunRest = tk.Gun != null ? tk.Gun.localPosition : Vector3.zero;
            b.turretYaw = teams[i] == 0 ? 90f : -90f;
            bt.Add(b);
        }
        // подбитый танк с дымом
        var wg = new GameObject("BWreck");
        wg.transform.SetParent(battleRoot.transform, false);
        wreckPos = Bo + new Vector3(4f, 0f, -17f);
        wg.transform.position = wreckPos;
        wg.transform.rotation = Quaternion.Euler(0f, 140f, 0f);
        var wt = wg.AddComponent<T26Tank>();
        Paint(wt, 3);
        if (wt.Turret != null) wt.Turret.localRotation = Quaternion.Euler(0f, 35f, 0f);

        SetLayer(battleRoot);

        // дымка вместо резкого края карты
        var fogOld = RenderSettings.fog;
        oldFog = fogOld; oldFogColor = RenderSettings.fogColor; oldFogMode = RenderSettings.fogMode;
        oldFogStart = RenderSettings.fogStartDistance; oldFogEnd = RenderSettings.fogEndDistance; fogSaved = true;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.52f, 0.42f);
        RenderSettings.fogStartDistance = 35f; RenderSettings.fogEndDistance = 105f;
        cam.backgroundColor = new Color(0.62f, 0.52f, 0.42f);
        cam.farClipPlane = 130f;
        cam.fieldOfView = 50f;
    }

    GameObject BoxB(Vector3 pos, Vector3 scale, Material m, bool shadows = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cd = go.GetComponent<Collider>(); if (cd != null) Destroy(cd);
        go.transform.SetParent(battleRoot.transform, false);
        go.transform.position = Bo + pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!shadows) go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    void RollTracks(T26Tank t, float units)
    {
        if (fPhase == null || mLinks == null) return;
        try
        {
            var ph = (float[])fPhase.GetValue(t);
            ph[0] += units; ph[1] += units;
            mLinks.Invoke(t, new object[] { 0 });
            mLinks.Invoke(t, new object[] { 1 });
        }
        catch { }
    }

    void UpdateBattle(float dt, float t)
    {
        // камера кружит над ареной
        float ang = 20f + t * 7f;
        float rad = 31f + Mathf.Sin(t * 0.2f) * 3f;
        float hgt = 4.5f + Mathf.Sin(t * 0.33f) * 1.5f;
        Vector3 target = Bo + new Vector3(0f, 1.6f, 0f);
        cam.transform.position = target + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * rad, hgt, Mathf.Cos(ang * Mathf.Deg2Rad) * rad);
        cam.transform.LookAt(target);

        float w = 0.32f;
        for (int i = 0; i < bt.Count; i++)
        {
            BTank b = bt[i];
            if (b.t == null) continue;
            // едет по вытянутой петле, повёрнут по ходу движения
            float a = w * t + b.ph;
            Vector3 off = new Vector3(Mathf.Sin(a) * 5f, 0f, Mathf.Cos(a * 0.7f) * 6f);
            Vector3 vel = new Vector3(Mathf.Cos(a) * 5f * w, 0f, -Mathf.Sin(a * 0.7f) * 0.7f * 6f * w);
            Vector3 pos = Bo + b.home + off;
            float yaw = vel.sqrMagnitude > 1e-4f ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg : b.yaw;
            b.yaw = yaw; b.pos = pos;
            b.t.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            RollTracks(b.t, vel.magnitude * dt / b.t.voxelSize);

            // башня следит за ближайшим врагом
            BTank en = null; float best = 1e9f;
            for (int j = 0; j < bt.Count; j++)
                if (bt[j].team != b.team && bt[j].t != null) { float d = (bt[j].pos - pos).sqrMagnitude; if (d < best) { best = d; en = bt[j]; } }
            if (en != null && b.t.Turret != null)
            {
                Vector3 dv = en.pos - pos;
                float want = Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg;
                b.turretYaw = Mathf.MoveTowardsAngle(b.turretYaw, want, 45f * dt);
                b.t.Turret.rotation = Quaternion.Euler(0f, b.turretYaw, 0f);

                if (t >= b.nextShot && Mathf.Abs(Mathf.DeltaAngle(b.turretYaw, want)) < 5f)
                {
                    b.nextShot = t + Random.Range(2.4f, 4.6f);
                    BattleFire(b, en);
                }
            }
            // откат пушки
            b.recoil = Mathf.MoveTowards(b.recoil, 0f, dt * 3.5f);
            if (b.t.Gun != null) b.t.Gun.localPosition = b.gunRest - Vector3.forward * (b.recoil * 0.3f);
        }

        // дым над подбитым танком
        smokeT -= dt;
        if (smokeT <= 0f)
        {
            smokeT = 0.3f;
            Vector3 sp = wreckPos + new Vector3(Random.Range(-0.5f, 0.5f), 1.9f, Random.Range(-0.5f, 0.5f));
            var f = MakeFx(PrimitiveType.Cube, sp, Vector3.one * 0.5f, glowGray, 3.2f, 4, new Color(0.28f, 0.28f, 0.28f), new Vector3(Random.Range(-0.2f, 0.2f), 1.3f, Random.Range(-0.2f, 0.2f)));
            if (Random.value < 0.45f)
                MakeFx(PrimitiveType.Cube, sp, Vector3.one * 0.3f, glowOrange, 0.6f, 5, new Color(1f, 0.5f, 0.1f), new Vector3(0f, 0.7f, 0f));
        }

        UpdateFx(dt);
    }

    void BattleFire(BTank b, BTank en)
    {
        Transform mz = b.t.Muzzle != null ? b.t.Muzzle : b.t.transform;
        Vector3 from = mz.position;
        Vector3 aim = en.pos + Vector3.up * 1.4f;
        if (Random.value < 0.5f)   // промах - снаряд уходит рядом
            aim += new Vector3(Random.Range(-4f, 4f), Random.Range(-1.2f, 0.4f), Random.Range(-4f, 4f));
        Vector3 dir = (aim - from).normalized;
        float dist = Vector3.Distance(from, aim);
        float speed = 55f;
        b.recoil = 1f;
        // вспышка и дым у дула
        MakeFx(PrimitiveType.Sphere, from + dir * 0.4f, Vector3.one * 0.9f, glowYellow, 0.18f, 1, new Color(1f, 0.85f, 0.4f), Vector3.zero);
        for (int i = 0; i < 3; i++)
            MakeFx(PrimitiveType.Cube, from + dir * 0.6f, Vector3.one * 0.3f, glowGray, 1.2f, 4, new Color(0.5f, 0.5f, 0.5f), dir * Random.Range(1f, 3f) + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.1f, 0.8f), Random.Range(-0.4f, 0.4f)));
        // снаряд
        var sh = MakeFx(PrimitiveType.Cube, from + dir * 0.8f, new Vector3(0.1f, 0.1f, 0.5f), glowYellow, dist / speed, 0, new Color(1f, 0.9f, 0.4f), dir * speed);
        sh.go.transform.rotation = Quaternion.LookRotation(dir);
    }

    void Explode(Vector3 p)
    {
        MakeFx(PrimitiveType.Sphere, p, Vector3.one * 0.5f, glowOrange, 0.55f, 2, new Color(1f, 0.7f, 0.2f), Vector3.zero);
        MakeFx(PrimitiveType.Sphere, p, Vector3.one * 0.3f, glowYellow, 0.2f, 1, new Color(1f, 0.95f, 0.6f), Vector3.zero);
        Material dirt = glowGray;
        for (int i = 0; i < 9; i++)
        {
            float sz = Random.Range(0.1f, 0.25f);
            Color c = Random.value < 0.5f ? new Color(0.35f, 0.28f, 0.18f) : new Color(0.25f, 0.25f, 0.25f);
            var v = new Vector3(Random.Range(-4f, 4f), Random.Range(4f, 9f), Random.Range(-4f, 4f));
            MakeFx(PrimitiveType.Cube, p, Vector3.one * sz, dirt, Random.Range(0.9f, 1.4f), 3, c, v);
        }
        for (int i = 0; i < 3; i++)
            MakeFx(PrimitiveType.Cube, p, Vector3.one * 0.4f, glowGray, 2.2f, 4, new Color(0.3f, 0.3f, 0.3f), new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1f, 2f), Random.Range(-0.5f, 0.5f)));
    }

    void UpdateFx(float dt)
    {
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            Fx f = fx[i];
            if (f.go == null) { fx.RemoveAt(i); continue; }
            f.life -= dt;
            float k = 1f - Mathf.Clamp01(f.life / f.max);
            Transform tr = f.go.transform;
            switch (f.kind)
            {
                case 0:   // снаряд
                    tr.position += f.vel * dt;
                    if (f.life <= 0f) Explode(tr.position);
                    break;
                case 1:   // вспышка
                    tr.localScale = Vector3.one * (f.size * (1f + k) * (1f - k * k));
                    break;
                case 2:   // взрыв: жёлтый -> оранжевый -> тёмный
                    {
                        float sc = f.size + k * 3.2f;
                        tr.localScale = Vector3.one * (sc * (1f - Mathf.Pow(k, 3f)));
                        Color c = k < 0.5f ? Color.Lerp(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.4f, 0.05f), k * 2f)
                                           : Color.Lerp(new Color(1f, 0.4f, 0.05f), new Color(0.12f, 0.1f, 0.1f), (k - 0.5f) * 2f);
                        SetCol(f.r, c);
                        break;
                    }
                case 3:   // осколки
                    f.vel.y -= 14f * dt;
                    tr.position += f.vel * dt;
                    if (tr.position.y < Bo.y + 0.06f) { var pp = tr.position; pp.y = Bo.y + 0.06f; tr.position = pp; f.vel = Vector3.zero; }
                    tr.Rotate(240f * dt, 180f * dt, 0f);
                    if (k > 0.8f) tr.localScale = Vector3.one * (f.size * (1f - (k - 0.8f) * 5f));
                    break;
                case 4:   // дым
                    tr.position += f.vel * dt;
                    tr.localScale = Vector3.one * (f.size + k * 1.1f) * (1f - Mathf.Pow(k, 4f));
                    SetCol(f.r, Color.Lerp(f.col, new Color(0.12f, 0.12f, 0.12f), k));
                    break;
                case 5:   // искры огня
                    tr.position += f.vel * dt;
                    tr.localScale = Vector3.one * (f.size * (1f - k));
                    break;
            }
            if (f.life <= 0f)
            {
                Destroy(f.go);
                fx.RemoveAt(i);
            }
        }
    }

    void EndBattle()
    {
        if (battleRoot != null) Destroy(battleRoot);
        battleRoot = null;
        bt.Clear(); fx.Clear();
        RestoreFog();
        cam.backgroundColor = new Color(0.04f, 0.04f, 0.05f);
        cam.farClipPlane = 80f;
        cam.fieldOfView = 40f;
    }

    void RestoreFog()
    {
        if (!fogSaved) return;
        RenderSettings.fog = oldFog; RenderSettings.fogColor = oldFogColor; RenderSettings.fogMode = oldFogMode;
        RenderSettings.fogStartDistance = oldFogStart; RenderSettings.fogEndDistance = oldFogEnd;
        fogSaved = false;
    }

    void EnsureRT()
    {
        int w = Mathf.Max(Screen.width, 16), h = Mathf.Max(Screen.height, 16);
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
        rt = new RenderTexture(w, h, 24);
        rt.name = "T26_HangarRT";
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
    }

    // ------------------------------------------------------------ постройка ангара
    Material Mat(Color c, float smooth = 0.25f, float metal = 0f)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        made.Add(m);
        return m;
    }

    Material Glow(Color c)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        made.Add(m);
        return m;
    }

    GameObject Prim(PrimitiveType type, Vector3 pos, Vector3 scale, Material m, bool shadows = true)
    {
        var go = GameObject.CreatePrimitive(type);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(root.transform, false);
        go.transform.position = C + pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    GameObject Box(Vector3 pos, Vector3 scale, Material m, bool shadows = true) { return Prim(PrimitiveType.Cube, pos, scale, m, shadows); }
    GameObject Cyl(Vector3 pos, float radius, float height, Material m) { return Prim(PrimitiveType.Cylinder, pos, new Vector3(radius * 2f, height * 0.5f, radius * 2f), m); }

    void SetLayer(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HangarLayer;
    }

    void BuildHangar()
    {
        root = new GameObject("T26_HangarRoot");

        Material concrete = Mat(new Color(0.33f, 0.33f, 0.35f), 0.35f);
        Material yellow = Mat(new Color(0.9f, 0.7f, 0.1f), 0.2f);
        Material wall = Mat(new Color(0.46f, 0.5f, 0.52f), 0.15f);
        Material wallDark = Mat(new Color(0.3f, 0.33f, 0.35f), 0.15f);
        Material steel = Mat(new Color(0.22f, 0.23f, 0.26f), 0.5f, 0.6f);
        Material roofM = Mat(new Color(0.16f, 0.17f, 0.18f), 0.1f);
        Material wood = Mat(new Color(0.45f, 0.31f, 0.17f), 0.1f);
        Material red = Mat(new Color(0.65f, 0.12f, 0.1f), 0.3f);
        Material blue = Mat(new Color(0.12f, 0.25f, 0.5f), 0.3f);
        Material brass = Mat(new Color(0.72f, 0.55f, 0.2f), 0.6f, 0.8f);
        Material doorM = Mat(new Color(0.25f, 0.3f, 0.28f), 0.2f, 0.3f);
        Material lamp = Glow(new Color(1f, 0.95f, 0.8f));

        // пол, круг безопасности, поворотный круг
        Box(new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 40f), concrete);
        Cyl(new Vector3(0f, 0.011f, 0f), 5.4f, 0.02f, yellow);
        Cyl(new Vector3(0f, 0.012f, 0f), 5.2f, 0.025f, concrete);
        Cyl(new Vector3(0f, 0.125f, 0f), 3.9f, 0.25f, steel);
        Cyl(new Vector3(0f, 0.26f, 0f), 3.7f, 0.02f, Mat(new Color(0.12f, 0.12f, 0.14f), 0.3f, 0.3f));
        for (int i = -3; i <= 3; i++)   // жёлтая разметка вдоль ангара
            Box(new Vector3(i * 0.0f + (i < 0 ? -1f : 1f) * 8.5f, 0.012f, i * 4.5f), new Vector3(0.15f, 0.02f, 2.2f), yellow, false);

        // стены и потолок
        Box(new Vector3(0f, 5f, 19.5f), new Vector3(30f, 10f, 1f), wall);
        Box(new Vector3(0f, 5f, -19.5f), new Vector3(30f, 10f, 1f), wall);
        Box(new Vector3(-15f, 5f, 0f), new Vector3(1f, 10f, 40f), wall);
        Box(new Vector3(15f, 5f, 0f), new Vector3(1f, 10f, 40f), wall);
        Box(new Vector3(0f, 10.25f, 0f), new Vector3(30f, 0.5f, 40f), roofM, false);
        for (int i = -6; i <= 6; i++)   // рёбра гофры на боковых стенах
        {
            Box(new Vector3(-14.4f, 4.5f, i * 3f), new Vector3(0.3f, 9f, 0.35f), wallDark);
            Box(new Vector3(14.4f, 4.5f, i * 3f), new Vector3(0.3f, 9f, 0.35f), wallDark);
        }
        Box(new Vector3(0f, 1.2f, 18.9f), new Vector3(29f, 2.4f, 0.2f), wallDark);   // нижний пояс стены
        for (int z = -15; z <= 15; z += 5)   // фермы
        {
            Box(new Vector3(0f, 9.6f, z), new Vector3(30f, 0.5f, 0.4f), steel, false);
            Box(new Vector3(0f, 8.9f, z), new Vector3(30f, 0.15f, 0.2f), steel, false);
        }
        Box(new Vector3(-6f, 9.2f, 0f), new Vector3(0.4f, 0.8f, 40f), steel, false);
        Box(new Vector3(6f, 9.2f, 0f), new Vector3(0.4f, 0.8f, 40f), steel, false);

        // большие ворота на дальней стене
        Box(new Vector3(0f, 3.5f, 18.85f), new Vector3(10f, 7f, 0.2f), doorM);
        Box(new Vector3(-5.2f, 3.6f, 18.8f), new Vector3(0.4f, 7.2f, 0.3f), yellow);
        Box(new Vector3(5.2f, 3.6f, 18.8f), new Vector3(0.4f, 7.2f, 0.3f), yellow);
        Box(new Vector3(0f, 7.2f, 18.8f), new Vector3(10.8f, 0.4f, 0.3f), yellow);
        for (int i = -4; i <= 4; i++) Box(new Vector3(i * 1.1f, 3.5f, 18.7f), new Vector3(0.08f, 6.8f, 0.1f), steel, false);

        // лампы и свет
        for (int ix = -1; ix <= 1; ix += 2)
            for (int iz = -1; iz <= 1; iz++)
            {
                Vector3 lp = new Vector3(ix * 6f, 8.4f, iz * 10f);
                Box(lp, new Vector3(0.12f, 0.9f, 0.12f), steel, false).transform.position += new Vector3(0f, 0.6f, 0f);
                Box(lp, new Vector3(2.6f, 0.15f, 0.7f), lamp, false);
                var lg = new GameObject("Lamp");
                lg.transform.SetParent(root.transform, false);
                lg.transform.position = C + lp + Vector3.down * 0.6f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.93f, 0.78f);
                l.range = 20f;
                l.intensity = 7f;
                l.shadows = LightShadows.None;
            }
        // тёплая подсветка на танк
        {
            var lg = new GameObject("Key");
            lg.transform.SetParent(root.transform, false);
            lg.transform.position = C + new Vector3(-5f, 5.5f, -5f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.55f); l.range = 16f; l.intensity = 9f; l.shadows = LightShadows.None;
            var lg2 = new GameObject("Rim");
            lg2.transform.SetParent(root.transform, false);
            lg2.transform.position = C + new Vector3(6f, 4f, 7f);
            var l2 = lg2.AddComponent<Light>();
            l2.type = LightType.Point; l2.color = new Color(0.6f, 0.75f, 1f); l2.range = 16f; l2.intensity = 6f; l2.shadows = LightShadows.None;
        }

        // реквизит: ящики, бочки, снаряды, верстак, шкаф с инструментом
        Box(new Vector3(-11.5f, 0.75f, 15f), new Vector3(1.5f, 1.5f, 1.5f), wood);
        Box(new Vector3(-9.8f, 0.6f, 15.3f), new Vector3(1.2f, 1.2f, 1.2f), wood).transform.rotation = Quaternion.Euler(0, 20f, 0);
        Box(new Vector3(-11.3f, 2.1f, 15f), new Vector3(1.2f, 1.2f, 1.2f), wood).transform.rotation = Quaternion.Euler(0, 15f, 0);
        Box(new Vector3(11.5f, 0.75f, 15.5f), new Vector3(1.8f, 1.5f, 1.4f), wood);
        Cyl(new Vector3(12.3f, 0.55f, 12.8f), 0.4f, 1.1f, red);
        Cyl(new Vector3(11.4f, 0.55f, 12.5f), 0.4f, 1.1f, blue);
        Cyl(new Vector3(12.4f, 0.55f, 11.8f), 0.4f, 1.1f, red);
        for (int i = 0; i < 6; i++)
        {
            Cyl(new Vector3(12.2f + (i % 3) * 0.3f, 0.3f, 4f + (i / 3) * 0.3f), 0.1f, 0.6f, brass);
        }
        Box(new Vector3(-12.6f, 0.5f, -12f), new Vector3(2.2f, 1f, 4f), steel);
        Box(new Vector3(-12.6f, 1.05f, -12f), new Vector3(2.3f, 0.1f, 4.1f), wood);
        Box(new Vector3(-14.2f, 3f, -12f), new Vector3(0.6f, 0.1f, 4f), steel);
        Box(new Vector3(12.8f, 1f, -9f), new Vector3(1.4f, 2f, 0.9f), red);
        Box(new Vector3(12.8f, 1.5f, -9.5f), new Vector3(1.2f, 0.05f, 0.05f), steel, false);
        // колёса-катки на стеллаже
        for (int i = 0; i < 4; i++)
        {
            var w = Cyl(new Vector3(-12.9f, 0.4f + i * 0.2f, 6.5f), 0.7f, 0.18f, steel);
            w.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }

        // танк на круге
        var tg = new GameObject("HangarTank");
        tg.transform.SetParent(root.transform, false);
        tg.transform.position = C + new Vector3(0f, 0.27f, 0f);
        tank = tg.AddComponent<T26Tank>();
        tank.SetVariant(Selected);
        SetLayer(root);

        // камера (рисует в текстуру, текстура выводится поверх всего экрана)
        var cg = new GameObject("HangarCam");
        cg.transform.SetParent(root.transform, false);
        cam = cg.AddComponent<Camera>();
        cam.cullingMask = 1 << HangarLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.04f, 0.05f);
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 80f;
        cam.depth = -50f;
        cg.layer = HangarLayer;
        EnsureRT();
    }

    // ------------------------------------------------------------ интерфейс
    static void Outlined(Rect r, string text, GUIStyle st, Color col)
    {
        Color old = st.normal.textColor;
        st.normal.textColor = new Color(0f, 0f, 0f, col.a * 0.8f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
        st.normal.textColor = col;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
    }

    void MakeStyles(float h)
    {
        int fb = Mathf.RoundToInt(h * 0.085f);
        int fm = Mathf.RoundToInt(h * 0.032f);
        int fs = Mathf.RoundToInt(h * 0.022f);
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = false };
            mid = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = false };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = false };
        }
        big.fontSize = fb; mid.fontSize = fm; small.fontSize = fs;
    }

    void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = Color.white;
    }

    // кнопка: рисуется и сама обрабатывает клик
    bool Btn(Rect r, string text, bool enabled, bool selected, Color accent, GUIStyle st)
    {
        Event e = Event.current;
        bool over = enabled && r.Contains(e.mousePosition);
        if (e.type == EventType.Repaint)
        {
            Color bg = !enabled ? new Color(0.12f, 0.12f, 0.13f, 0.75f)
                     : selected ? new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.92f)
                     : over ? new Color(0.28f, 0.29f, 0.31f, 0.92f) : new Color(0.14f, 0.15f, 0.17f, 0.85f);
            Fill(r, bg);
            Color edge = selected ? accent : (over ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0.15f));
            float bt = 2f;
            Fill(new Rect(r.x, r.y, r.width, bt), edge);
            Fill(new Rect(r.x, r.yMax - bt, r.width, bt), edge);
            Fill(new Rect(r.x, r.y, bt, r.height), edge);
            Fill(new Rect(r.xMax - bt, r.y, bt, r.height), edge);
            Color tc = enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            var cs = new GUIStyle(st) { alignment = TextAnchor.MiddleCenter };
            Outlined(r, text, cs, tc);
        }
        if (enabled && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { e.Use(); return true; }
        return false;
    }

    // значок развилки: ствол внизу и две ветки вверх
    void DrawFork(Rect r, Color c)
    {
        float cx = r.center.x, u = Mathf.Min(r.width, r.height);
        float th = Mathf.Max(3f, u * 0.07f);
        float top = r.y + u * 0.16f, mid = r.y + u * 0.50f, bot = r.y + u * 0.86f;
        float dx = u * 0.22f, sq = u * 0.14f;
        Fill(new Rect(cx - th * 0.5f, mid, th, bot - mid), c);                 // ствол
        Fill(new Rect(cx - dx - th * 0.5f, mid - th * 0.5f, dx * 2f + th, th), c);   // перекладина
        Fill(new Rect(cx - dx - th * 0.5f, top, th, mid - top), c);            // левая ветка
        Fill(new Rect(cx + dx - th * 0.5f, top, th, mid - top), c);            // правая ветка
        Fill(new Rect(cx - dx - sq * 0.5f, top - sq * 0.5f, sq, sq), c);
        Fill(new Rect(cx + dx - sq * 0.5f, top - sq * 0.5f, sq, sq), c);
        Fill(new Rect(cx - sq * 0.5f, bot - sq * 0.2f, sq, sq), c);
    }

    void DrawTree(float w, float h, float m, Color orange, Event ev)
    {
        if (ev.type == EventType.Repaint) Fill(new Rect(0, 0, w, h), new Color(0.03f, 0.04f, 0.05f, 0.93f));

        // шапка и кнопка назад
        if (ev.type == EventType.Repaint)
        {
            Outlined(new Rect(m, m * 0.4f, w, h * 0.12f), "ИССЛЕДОВАНИЯ", big, Color.white);
            Fill(new Rect(m, m * 0.4f + h * 0.115f, h * 0.30f, 3f), orange);
            var xs = new GUIStyle(mid) { alignment = TextAnchor.UpperRight };
            Outlined(new Rect(w * 0.5f, m * 0.7f, w * 0.5f - m - w * 0.17f - m, h * 0.05f), "ОПЫТ: " + Xp + "     СВОБОДНЫЙ ОПЫТ: " + FreeXp + "     КРЕДИТЫ: " + Credits, xs, orange);
        }
        Rect back = new Rect(w - w * 0.17f - m, m, w * 0.17f, h * 0.075f);
        if (Btn(back, "НАЗАД", true, false, orange, mid)) treeOpen = false;

        // поле дерева слева, информация справа
        float ix = w * 0.70f;
        float tx0 = m, tw = ix - m * 2f, ty0 = h * 0.20f, th = h * 0.72f;
        // дерево растёт снизу вверх: внизу Т-26, выше развилка, ещё выше следующая ступень
        float nw = tw * 0.25f, nh = h * 0.125f;
        float TierY(int tier) { return ty0 + h * 0.03f + (th - nh - h * 0.03f) * (1f - tier / 2f); }
        Rect NodeRect(TNode n) { return new Rect(tx0 + tw * n.row - nw * 0.5f, TierY(n.col), nw, nh); }

        // линии развилки
        if (ev.type == EventType.Repaint)
        {
            foreach (var n in Nodes)
            {
                if (n.parent == null) continue;
                TNode pn = FindNode(n.parent);
                Rect a = NodeRect(pn), b = NodeRect(n);
                Color lc = Researched(n.id) ? orange : (Researched(pn.id) ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0.2f));
                float x1 = a.center.x, y1 = a.y, x2 = b.center.x, y2 = b.yMax, ym = (y1 + y2) * 0.5f;
                float lt = 3f;
                Fill(new Rect(x1 - lt * 0.5f, ym, lt, y1 - ym), lc);                                  // вверх от родителя
                Fill(new Rect(Mathf.Min(x1, x2) - lt * 0.5f, ym - lt * 0.5f, Mathf.Abs(x2 - x1) + lt, lt), lc);   // развилка
                Fill(new Rect(x2 - lt * 0.5f, y2, lt, ym - y2), lc);                                  // вверх к ребёнку
            }
            // подписи ступеней
            string[] tiers = { "СТУПЕНЬ I", "СТУПЕНЬ II", "СТУПЕНЬ III" };
            for (int i = 0; i < 3; i++)
                Outlined(new Rect(tx0, TierY(i) - h * 0.035f, nw, h * 0.035f), tiers[i], small, new Color(1f, 1f, 1f, 0.55f));
        }

        // танки
        foreach (var n in Nodes)
        {
            Rect r = NodeRect(n);
            bool done = Researched(n.id);
            bool avail = !done && n.parent != null && Researched(n.parent);
            bool sel = n.id == treeSel;
            if (ev.type == EventType.Repaint)
            {
                bool over = r.Contains(ev.mousePosition);
                Color bg = done ? new Color(0.14f, 0.24f, 0.12f, 0.95f) : avail ? new Color(0.2f, 0.2f, 0.22f, 0.95f) : new Color(0.1f, 0.1f, 0.11f, 0.95f);
                if (over) bg += new Color(0.08f, 0.08f, 0.08f, 0f);
                Fill(r, bg);
                Color edge = sel ? orange : (done ? new Color(0.45f, 0.85f, 0.35f) : new Color(1f, 1f, 1f, avail ? 0.4f : 0.15f));
                float bt2 = sel ? 3f : 2f;
                Fill(new Rect(r.x, r.y, r.width, bt2), edge); Fill(new Rect(r.x, r.yMax - bt2, r.width, bt2), edge);
                Fill(new Rect(r.x, r.y, bt2, r.height), edge); Fill(new Rect(r.xMax - bt2, r.y, bt2, r.height), edge);
                float al = (done || avail) ? 1f : 0.45f;
                Outlined(new Rect(r.x + 10f, r.y + 4f, r.width - 20f, r.height * 0.42f), n.name, mid, new Color(1f, 1f, 1f, al));
                Outlined(new Rect(r.x + 10f, r.y + r.height * 0.44f, r.width - 20f, r.height * 0.28f), n.type, small, new Color(1f, 1f, 1f, 0.7f * al));
                string st = done ? "ИЗУЧЕН" : avail ? n.cost + " ОПЫТА" : "ЗАБЛОКИРОВАН";
                Color sc = done ? new Color(0.55f, 0.95f, 0.45f) : avail ? orange : new Color(1f, 1f, 1f, 0.4f);
                Outlined(new Rect(r.x + 10f, r.y + r.height * 0.70f, r.width - 20f, r.height * 0.28f), st, small, sc);
            }
            if (ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition)) { treeSel = n.id; ev.Use(); }
        }

        // информация о выбранном танке
        TNode sn = FindNode(treeSel) ?? Nodes[0];
        float iw = w - ix - m;
        Rect panel = new Rect(ix, ty0 - h * 0.06f, iw, th + h * 0.08f);
        bool sdone = Researched(sn.id);
        bool savail = !sdone && sn.parent != null && Researched(sn.parent);
        if (ev.type == EventType.Repaint)
        {
            Fill(panel, new Color(0.08f, 0.09f, 0.1f, 0.95f));
            Fill(new Rect(panel.x, panel.y, 4f, panel.height), orange);
            Outlined(new Rect(panel.x + 20f, panel.y + 6f, iw - 30f, h * 0.12f), sn.name, big, Color.white);
            Outlined(new Rect(panel.x + 20f, panel.y + 14f + h * 0.095f, iw - 30f, h * 0.04f), sn.type, mid, orange);
            var ds = new GUIStyle(small) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            Outlined(new Rect(panel.x + 20f, panel.y + h * 0.22f, iw - 40f, h * 0.30f), sn.desc, ds, new Color(1f, 1f, 1f, 0.85f));
            string note = PlayableVariant(sn.id) >= 0 ? (sdone ? "Доступен в бою" : "После изучения можно взять в бой") : (sdone ? "Изучен. В бою этот танк появится позже." : "В бою этот танк появится позже.");
            Outlined(new Rect(panel.x + 20f, panel.yMax - h * 0.215f, iw - 40f, h * 0.05f), note, ds, new Color(1f, 1f, 1f, 0.55f));
        }
        Rect rb = new Rect(panel.x + 20f, panel.yMax - h * 0.13f, iw - 40f, h * 0.085f);
        int pv = PlayableVariant(sn.id);
        if (sdone && pv >= 0)
        {
            bool chosen = Selected == pv;
            if (Btn(rb, chosen ? "ВЫБРАН" : "ВЫБРАТЬ ТАНК", !chosen, chosen, orange, mid))
            {
                PlayerPrefs.SetInt("T26sel", pv);
                PlayerPrefs.Save();
                if (tank != null) { tank.SetVariant(pv); SetLayer(tank.gameObject); Paint(tank, Camo); }   // новая модель должна попасть на слой ангара
            }
        }
        else if (sdone)
        {
            Btn(rb, "ИЗУЧЕН", false, false, orange, mid);
        }
        else if (savail)
        {
            bool can = TotalXp >= sn.cost;
            if (Btn(rb, can ? "ИЗУЧИТЬ  (" + sn.cost + ")" : "НЕ ХВАТАЕТ ОПЫТА", can, true, orange, mid))
            {
                SpendXp(sn.cost);
                PlayerPrefs.SetInt("T26res_" + sn.id, 1);
                PlayerPrefs.Save();
            }
        }
        else
        {
            Btn(rb, "СНАЧАЛА ИЗУЧИ " + (sn.parent != null ? FindNode(sn.parent).name : ""), false, false, orange, small);
        }
    }

    void OnGUI()
    {
        GUI.depth = -1000;
        float w = Screen.width, h = Screen.height;
        Event ev = Event.current;
        MakeStyles(h);
        Color orange = new Color(1f, 0.62f, 0.15f);
        bool menu = stage == Stage.Menu;

        // вращение ангара мышью (за пределами кнопок)
        if (menu)
        {
            bool onUi = false;
            for (int i = 0; i < hit.Length; i++) if (hit[i].Contains(ev.mousePosition)) { onUi = true; break; }
            if (ev.type == EventType.MouseDown && ev.button == 0 && !onUi) dragging = true;
            if (ev.type == EventType.MouseUp) dragging = false;
            if (ev.type == EventType.MouseDrag && dragging) { dragAng -= ev.delta.x * 0.35f; lastDrag = Time.unscaledTime; }
        }

        if (stage != Stage.FadeIn && rt != null)
        {
            if (ev.type == EventType.Repaint)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0, 0, w, h), rt, ScaleMode.StretchToFill, false);
                for (int i = 0; i < 8; i++)
                {
                    float k = i / 8f;
                    Fill(new Rect(0, h * 0.22f * k, w, h * 0.22f / 8f + 1f), new Color(0f, 0f, 0f, 0.6f * (1f - k)));
                    Fill(new Rect(0, h - h * 0.26f * (k + 0.125f), w, h * 0.26f / 8f + 1f), new Color(0f, 0f, 0f, 0.65f * (1f - k) * 0.9f));
                }
            }

            float t = Time.unscaledTime - t0;
            float m = h * 0.035f;

            if (stage == Stage.Loading)
            {
                if (ev.type == EventType.Repaint)
                {
                    Outlined(new Rect(m, m * 0.6f, w, h * 0.12f), "TANK PIXELS", big, Color.white);
                    Fill(new Rect(m, m * 0.6f + h * 0.115f, h * 0.30f, 3f), orange);
                    Outlined(new Rect(m, m * 0.6f + h * 0.125f, w, h * 0.05f), "ВОКСЕЛЬНЫЕ ТАНКОВЫЕ БОИ", mid, orange);
                    float p = Mathf.Clamp01(t / loadSeconds);
                    float bw = w * 0.42f, bh = Mathf.Max(8f, h * 0.012f);
                    float bx = w * 0.5f - bw * 0.5f, by = h - h * 0.085f;
                    string[] steps = { "Загрузка карты...", "Заправляем бак...", "Заряжаем снаряды...", "Красим броню...", "Проверяем гусеницы..." };
                    string msg = steps[Mathf.Min(steps.Length - 1, (int)(p * steps.Length))];
                    var st = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
                    Outlined(new Rect(bx, by - h * 0.045f, bw, h * 0.035f), msg, st, new Color(1f, 1f, 1f, 0.9f));
                    Fill(new Rect(bx - 2f, by - 2f, bw + 4f, bh + 4f), new Color(0f, 0f, 0f, 0.7f));
                    Fill(new Rect(bx, by, bw * p, bh), orange);
                }
            }
            else
            {
                if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape && treeOpen) { treeOpen = false; ev.Use(); }

                if (treeOpen)
                {
                    hit = new Rect[] { new Rect(0, 0, w, h) };
                    DrawTree(w, h, m, orange, ev);
                }
                else
                {
                    // меню пустое: кнопка В БОЙ в правом верхнем углу и кнопка исследований внизу справа
                    float bw2 = w * 0.17f, bh2 = h * 0.075f;
                    Rect go = new Rect(w - bw2 - m, m, bw2, bh2);
                    float fs = h * 0.13f;
                    Rect fk = new Rect(w - fs - m, h - fs - m, fs, fs);
                    hit = new Rect[] { go, fk };
                    if (ev.type == EventType.Repaint)
                    {
                        bool over = go.Contains(ev.mousePosition);
                        Fill(new Rect(go.x - 3f, go.y - 3f, go.width + 6f, go.height + 6f), new Color(0f, 0f, 0f, 0.6f));
                        Fill(go, over ? new Color(1f, 0.72f, 0.25f) : orange);
                        var gs = new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.04f) };
                        Outlined(go, "В БОЙ!", gs, new Color(0.1f, 0.06f, 0f));
                        // вся валюта - панелью прямо под кнопкой В БОЙ
                        float rh = h * 0.036f;
                        Rect panel = new Rect(go.x, go.yMax + 10f, go.width, rh * 3f + 14f);
                        Fill(panel, new Color(0f, 0f, 0f, 0.6f));
                        Fill(new Rect(panel.x, panel.y, 3f, panel.height), orange);
                        var rl = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.02f) };
                        var rv = new GUIStyle(mid) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(h * 0.024f) };
                        string[] names = { "ОПЫТ", "СВОБОДНЫЙ ОПЫТ", "КРЕДИТЫ" };
                        string[] vals = { Xp.ToString(), FreeXp.ToString(), Credits.ToString() };
                        for (int ri = 0; ri < 3; ri++)
                        {
                            float ry = panel.y + 7f + ri * rh;
                            Outlined(new Rect(panel.x + 12f, ry, panel.width * 0.6f, rh), names[ri], rl, Color.white);
                            Outlined(new Rect(panel.x + panel.width * 0.4f, ry, panel.width * 0.6f - 12f, rh), vals[ri], rv, orange);
                        }

                        bool fo = fk.Contains(ev.mousePosition);
                        Fill(new Rect(fk.x - 3f, fk.y - 3f, fk.width + 6f, fk.height + 6f), new Color(0f, 0f, 0f, 0.6f));
                        Fill(fk, fo ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
                        DrawFork(new Rect(fk.x, fk.y, fk.width, fk.height * 0.72f), fo ? orange : Color.white);
                        var ls = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.016f) };
                        Outlined(new Rect(fk.x, fk.y + fk.height * 0.70f, fk.width, fk.height * 0.28f), "ИССЛЕДОВАНИЯ", ls, Color.white);
                    }
                    if (ev.type == EventType.MouseDown && ev.button == 0 && go.Contains(ev.mousePosition)) { ev.Use(); StartBattle(); }
                    if (ev.type == EventType.MouseDown && ev.button == 0 && fk.Contains(ev.mousePosition)) { ev.Use(); treeOpen = true; }
                }
            }
        }

        // затемнение при переходе
        if (ev.type == EventType.Repaint)
        {
            float a;
            if (stage == Stage.FadeOut) a = Mathf.Clamp01(stageT / 0.45f);
            else if (stage == Stage.FadeIn) a = 1f - Mathf.Clamp01(stageT / 0.7f);
            else if (stage == Stage.Menu) a = 1f - Mathf.Clamp01(stageT / 0.5f);
            else a = 1f - Mathf.Clamp01((Time.unscaledTime - t0) / 0.8f);
            if (a > 0.001f) Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, a));
        }
    }
}