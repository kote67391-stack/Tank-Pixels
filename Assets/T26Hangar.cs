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
    public float loadSeconds = 10f;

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
        new TNode { id = "bt2", name = "БТ-2", type = "Лёгкий танк", parent = "t26", cost = 600, col = 1, row = 0.5f,
            desc = "Колёсно-гусеничный скоростной танк с цилиндрической башней и скошенным лбом. Броня тоньше, чем у Т-26: 13 мм вместо 15 мм. Модули и ремонт те же." },
        new TNode { id = "bt5", name = "БТ-5", type = "Лёгкий танк", parent = "bt2", cost = 900, col = 2, row = 0.5f,
            desc = "Развитие БТ-2: большая цилиндрическая башня с длинной пушкой 45 мм и сплошные штампованные катки. Броня до 13 мм, высокая скорость. Модули и ремонт те же." },
        new TNode { id = "bt7", name = "БТ-7", type = "Лёгкий танк", parent = "bt5", cost = 1200, col = 3, row = 0.5f,
            desc = "Вершина серии БТ: коническая башня, пушка 45 мм, скошенный нос. Лоб корпуса 20 мм, прочность 325. Модули и ремонт те же." },
        new TNode { id = "t50", name = "Т-50", type = "Лёгкий танк", parent = "bt7", cost = 1800, col = 3, row = 0.85f,
            desc = "Первый танк II ступени. Наклонная броня 37 мм, пушка 45 мм, шесть малых катков на борт, до 60 км/ч. Прочность 425." },
    };

    // какие танки уже можно взять в бой: id -> вариант модели (0 = Т-26, 1 = БТ-2, 2 = БТ-5, 3 = БТ-7, 4 = Т-50)
    static int PlayableVariant(string id) { return id == "t26" ? 0 : (id == "bt2" ? 1 : (id == "bt5" ? 2 : (id == "bt7" ? 3 : (id == "t50" ? 4 : -1)))); }
    public static int Selected { get { return Mathf.Clamp(PlayerPrefs.GetInt("T26sel", 0), 0, 4); } }

    static TNode FindNode(string id) { foreach (var n in Nodes) if (n.id == id) return n; return null; }
    static bool Researched(string id) { return id == "t26" || PlayerPrefs.GetInt("T26res_" + id, 0) == 1; }
    public static int Xp { get { return PlayerPrefs.GetInt("T26xp", 1500); } set { PlayerPrefs.SetInt("T26xp", value); PlayerPrefs.Save(); } }
    // продажа и выкуп танков (последний оставшийся танк продать нельзя)
    static int BuyPrice(string id) { return id == "t26" ? 2000 : id == "bt2" ? 5000 : (id == "bt5" ? 9000 : (id == "bt7" ? 15000 : (id == "t50" ? 22000 : 0))); }
    static int SellPrice(string id) { return BuyPrice(id) * 3 / 4; }   // возвращается 75% цены
    static bool Owned(string id) { return Researched(id) && PlayerPrefs.GetInt("T26sold_" + id, 0) == 0; }
    string sellAsk;   // какой танк ждёт подтверждения продажи

    // поставить танк в ангар и взять в бой
    void ChooseTank(int variant)
    {
        PlayerPrefs.SetInt("T26sel", variant);
        PlayerPrefs.Save();
        if (tank != null) { tank.SetVariant(variant); SetLayer(tank.gameObject); Paint(tank, Camo); }   // новая модель должна попасть на слой ангара
    }

    // слоты: сначала пять, следующие покупаются за кредиты кнопкой с плюсиком
    const int BaseSlots = 5, SlotPrice = 3000;
    static int SlotsOwned { get { return Mathf.Max(PlayerPrefs.GetInt("T26slots", BaseSlots), BaseSlots); } }
    float slotScroll, slotTarget;   // на сколько пикселей пролистана лента и куда она плавно едет
    bool slotAsk;   // первый клик по плюсику уже был - ждём подтверждения

    // лента слотов с танками на общем фоне: начинается слева вровень с кнопкой настроек; возвращает занятую область
    Rect DrawSlots(Rect fk, float h, Color orange, Event ev)
    {
        var mine = new System.Collections.Generic.List<TNode>();
        foreach (var n in Nodes) if (PlayableVariant(n.id) >= 0 && Owned(n.id)) mine.Add(n);
        mine.Sort((x, y) => PlayableVariant(y.id).CompareTo(PlayableVariant(x.id)));   // слева самый крутой танк
        int SlotCount = SlotsOwned;   // танки занимают слоты слева направо, остальные пустые
        int boxes = SlotCount + 1;   // плюс один - с плюсиком; слотов можно купить сколько угодно
        float gap = 10f, edge = 14f;
        float left = T26Settings.ButtonRect.x;   // левый край ленты - точно по левой границе кнопки настроек
        // фон начинается чуть левее кнопки настроек и заканчивается перед кнопкой исследований (с зазором)
        Rect back = new Rect(left - 8f, fk.y - 11f, fk.x - 17f - (left - 8f), h - (fk.y - 11f));   // вниз - до самого края экрана
        // размер слота постоянный (помещаются пять и плюсик), остальное листается
        float sw = Mathf.Min(h * 0.20f, (back.xMax - left - edge - BaseSlots * gap) / (BaseSlots + 1));
        float content = boxes * sw + (boxes - 1) * gap;
        Rect view = new Rect(left + 3f, fk.y, back.xMax - 8f - left - 3f, fk.height);   // слоты - от левой границы кнопки настроек (3 - рамка слота)
        bool scroll = content > view.width + 1f;
        float aw = h * 0.035f;
        if (scroll) { view.x += aw + 6f; view.width -= 2f * (aw + 6f); }   // место под стрелки
        float maxScroll = Mathf.Max(0f, content - view.width);
        if (ev.type == EventType.ScrollWheel && back.Contains(ev.mousePosition))
        {
            float d = Mathf.Abs(ev.delta.x) > Mathf.Abs(ev.delta.y) ? ev.delta.x : ev.delta.y;
            if (d != 0f) slotTarget += Mathf.Sign(d) * (sw + gap);
            ev.Use();
        }
        slotTarget = Mathf.Clamp(slotTarget, 0f, maxScroll);
        if (ev.type == EventType.Repaint)   // раз в кадр подъезжаем к цели
        {
            slotScroll = Mathf.Lerp(slotScroll, slotTarget, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            if (Mathf.Abs(slotTarget - slotScroll) < 0.5f) slotScroll = slotTarget;
        }
        slotScroll = Mathf.Clamp(slotScroll, 0f, maxScroll);
        if (ev.type == EventType.Repaint) Fill(back, new Color(0f, 0f, 0f, 0.6f));
        if (scroll)
        {
            var ar = new GUIStyle(mid) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.028f) };
            for (int side = -1; side <= 1; side += 2)
            {
                Rect a = new Rect(side < 0 ? left : view.xMax + 6f, fk.y, aw, fk.height);
                bool can = side < 0 ? slotTarget > 0.5f : slotTarget < maxScroll - 0.5f, on = a.Contains(ev.mousePosition);
                if (ev.type == EventType.Repaint)
                {
                    Fill(a, on && can ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
                    Outlined(a, side < 0 ? "◀" : "▶", ar, can ? (on ? orange : Color.white) : new Color(1f, 1f, 1f, 0.2f));
                }
                if (ev.type == EventType.MouseDown && ev.button == 0 && on) { ev.Use(); slotTarget = Mathf.Clamp(slotTarget + side * (sw + gap), 0f, maxScroll); }
            }
        }
        var ns = new GUIStyle(mid) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.032f) };
        var ts = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.014f) };
        // всё, что выехало за края ленты, обрезается; внутри группы координаты местные
        Rect clip = new Rect(view.x - 3f, view.y - 3f, view.width + 6f, view.height + 6f);
        GUI.BeginGroup(clip);
        bool inView = new Rect(0f, 0f, clip.width, clip.height).Contains(ev.mousePosition);
        for (int i = 0; i < SlotCount; i++)
        {
            Rect r = new Rect(3f - slotScroll + i * (sw + gap), 3f, sw, view.height);   // i = 0 - самый левый
            if (i >= mine.Count)
            {
                if (ev.type == EventType.Repaint)
                {
                    Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0f, 0f, 0f, 0.4f));
                    Fill(r, new Color(0.12f, 0.13f, 0.15f, 0.7f));
                    Outlined(new Rect(r.x, r.y + r.height * 0.36f, r.width, r.height * 0.28f), "ПУСТО", ts, new Color(1f, 1f, 1f, 0.3f));
                }
                continue;
            }
            TNode n = mine[i];
            int v = PlayableVariant(n.id);
            bool sel = Selected == v, over = inView && r.Contains(ev.mousePosition);
            if (ev.type == EventType.Repaint)
            {
                Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0f, 0f, 0f, 0.6f));
                Fill(r, sel ? new Color(0.45f, 0.29f, 0.09f, 0.95f) : over ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
                if (sel) Fill(new Rect(r.x, r.yMax - 4f, r.width, 4f), orange);
                Outlined(new Rect(r.x, r.y + r.height * 0.14f, r.width, r.height * 0.45f), n.name, ns, Color.white);
                Outlined(new Rect(r.x, r.y + r.height * 0.62f, r.width, r.height * 0.24f), n.type, ts, sel ? orange : new Color(1f, 1f, 1f, 0.6f));
            }
            if (ev.type == EventType.MouseDown && ev.button == 0 && over) { ev.Use(); if (!sel) ChooseTank(v); }
        }
        Rect plus = new Rect(3f - slotScroll + SlotCount * (sw + gap), 3f, sw, view.height);
        DrawBuySlot(plus, inView && plus.Contains(ev.mousePosition), orange, ts, ev);
        GUI.EndGroup();
        return back;
    }

    void DrawBuySlot(Rect r, bool over, Color orange, GUIStyle ts, Event ev)
    {
        bool can = Credits >= SlotPrice;
        if (!over) slotAsk = false;
        if (ev.type == EventType.Repaint)
        {
            Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0f, 0f, 0f, 0.4f));
            Fill(r, over ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.12f, 0.13f, 0.15f, 0.7f));
            // плюсик по середине
            float len = r.height * 0.36f, th = Mathf.Max(3f, r.height * 0.06f), cx = r.center.x, cy = r.y + r.height * 0.40f;
            Color pc = over ? orange : new Color(1f, 1f, 1f, 0.6f);
            Fill(new Rect(cx - len * 0.5f, cy - th * 0.5f, len, th), pc);
            Fill(new Rect(cx - th * 0.5f, cy - len * 0.5f, th, len), pc);
            string text = !over ? "НОВЫЙ СЛОТ" : !can ? "НУЖНО " + SlotPrice + " КР." : slotAsk ? "ТОЧНО КУПИТЬ?" : "КУПИТЬ: " + SlotPrice + " КР.";
            Outlined(new Rect(r.x, r.y + r.height * 0.66f, r.width, r.height * 0.28f), text, ts, over && !can ? new Color(1f, 0.45f, 0.4f) : Color.white);
        }
        if (ev.type == EventType.MouseDown && ev.button == 0 && over)
        {
            ev.Use();
            if (!can) return;
            if (!slotAsk) { slotAsk = true; return; }
            slotAsk = false;
            PlayerPrefs.SetInt("T26slots", SlotsOwned + 1);
            slotTarget = float.MaxValue;   // докрутить ленту до нового плюсика
            Credits = Credits - SlotPrice;   // сеттер сразу сохраняет и слот, и кредиты
        }
    }

    // характеристики выбранного танка (под кнопкой настроек); числа те же, что в бою
    Rect DrawStats(float h, Color orange, Event ev)
    {
        Rect sb = T26Settings.ButtonRect;
        int v = Selected;
        TNode node = Nodes[0];
        foreach (var n in Nodes) if (PlayableVariant(n.id) == v) node = n;
        var pc = FindFirstObjectByType<T26Controller>(FindObjectsInactive.Include);
        float reload = T26Specs.Reload(v), damage = pc != null ? pc.shellDamage : 25f;
        float pen = pc != null ? pc.shellPenetration : 60f;
        float[] a = T26Health.ArmorFor(v);
        string[,] rows =
        {
            { "Прочность", T26Health.HpFor(v, 100f) + " HP" },
            { "Броня корпуса", a[0] + " / " + a[1] + " / " + a[2] + " мм" },
            { "Броня башни", a[4] + " мм" },
            { "Орудие", v == 1 ? "37 мм Б-3" : "45 мм 20-К" },
            { "Урон", damage.ToString("0") },
            { "Пробитие", pen.ToString("0") + " мм" },
            { "Скорость снаряда", T26Shell.MuzzleSpeed(v).ToString("0") + " м/с" },
            { "Перезарядка", reload.ToString("0.0") + " с" },
            { "Скорость хода", T26Specs.SpeedKmh(v).ToString("0") + " км/ч" },
        };
        int count = rows.GetLength(0);
        float rh = h * 0.031f, head = h * 0.075f;
        bool open = PlayerPrefs.GetInt("T26stats", 1) == 1;   // свёрнута ли табличка - запоминается
        Rect box = new Rect(sb.x, sb.yMax + 12f, h * 0.40f, open ? head + count * rh + 10f : head + 6f);
        // стрелочка в шапке: клик по шапке сворачивает и разворачивает
        Rect top = new Rect(box.x, box.y, box.width, head);
        bool over = top.Contains(ev.mousePosition);
        if (ev.type == EventType.Repaint)
        {
            Fill(box, new Color(0f, 0f, 0f, 0.6f));
            var ns = new GUIStyle(mid) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.032f) };
            var ts = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.016f) };
            var ls = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.018f) };
            var vs = new GUIStyle(mid) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(h * 0.019f) };
            var arr = new GUIStyle(mid) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.026f) };
            Outlined(new Rect(box.xMax - head, box.y, head, head), open ? "▲" : "▼", arr, over ? orange : Color.white);
            Outlined(new Rect(box.x + 12f, box.y + 4f, box.width - 24f, head * 0.55f), node.name, ns, Color.white);
            Outlined(new Rect(box.x + 12f, box.y + head * 0.60f, box.width - 24f, head * 0.34f), node.type, ts, orange);
            for (int i = 0; open && i < count; i++)
            {
                Rect r = new Rect(box.x + 12f, box.y + head + i * rh, box.width - 24f, rh);
                Outlined(r, rows[i, 0], ls, new Color(1f, 1f, 1f, 0.75f));
                Outlined(r, rows[i, 1], vs, Color.white);
            }
        }
        if (ev.type == EventType.MouseDown && ev.button == 0 && over)
        {
            ev.Use();
            PlayerPrefs.SetInt("T26stats", open ? 0 : 1);
            PlayerPrefs.Save();
        }
        return box;
    }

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

    // режим боя: 0 - стандартный бой 10x10, 1 - полигон
    public static int Mode { get { return PlayerPrefs.GetInt("T26mode", 0); } set { PlayerPrefs.SetInt("T26mode", value); PlayerPrefs.Save(); } }
    bool modesOpen;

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
        LoadSlides();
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
            if (!treeOpen && !T26Settings.Open && StartKey()) StartBattle();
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

    void StartBattle() { if (stage == Stage.Menu) { T26Settings.Close(); stage = Stage.FadeOut; stageT = 0f; } }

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

    // ============================================================ картинки боя на экране загрузки
    // Берутся из папки Assets/StreamingAssets/Loading (jpg или png). Свои картинки можно просто положить туда же.
    readonly List<Texture2D> slides = new List<Texture2D>();

    void LoadSlides()
    {
        string dir = System.IO.Path.Combine(Application.streamingAssetsPath, "Loading");
        if (!System.IO.Directory.Exists(dir)) return;
        var files = System.IO.Directory.GetFiles(dir);
        System.Array.Sort(files);
        foreach (var f in files)
        {
            string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png") continue;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            made.Add(tex);
            if (tex.LoadImage(System.IO.File.ReadAllBytes(f))) slides.Add(tex);
        }
    }

    // картинка на весь экран с медленным приближением; следующая плавно проявляется поверх
    void DrawSlides(float w, float h, float t)
    {
        if (slides.Count == 0) return;
        float dur = Mathf.Max(2f, loadSeconds / slides.Count);
        const float Fade = 0.6f;
        int n = Mathf.FloorToInt(t / dur);
        float local = t - n * dur;
        if (n > 0 && local < Fade)
        {
            DrawSlide(slides[(n - 1) % slides.Count], w, h, (dur + local) / (dur + Fade), 1f);
            DrawSlide(slides[n % slides.Count], w, h, local / (dur + Fade), local / Fade);
        }
        else DrawSlide(slides[n % slides.Count], w, h, local / (dur + Fade), 1f);
        GUI.color = Color.white;
    }

    static void DrawSlide(Texture2D tex, float w, float h, float zoom, float alpha)
    {
        float k = 1f + 0.08f * Mathf.Clamp01(zoom);
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        GUI.DrawTexture(new Rect(-w * (k - 1f) * 0.5f, -h * (k - 1f) * 0.5f, w * k, h * k), tex, ScaleMode.ScaleAndCrop, false);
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
        st.hover.textColor = new Color(0f, 0f, 0f, col.a * 0.8f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
        st.normal.textColor = col;
        st.hover.textColor = col;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
        st.hover.textColor = old;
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
            // валюта столбиком слева от кнопки НАЗАД: кредиты, под ними опыт и свободный опыт
            xs.fontSize = Mathf.RoundToInt(h * 0.024f);
            float mx1 = w - w * 0.17f - m * 2f, lh = h * 0.033f;
            string[] money = { "КРЕДИТЫ: " + Credits, "ОПЫТ: " + Xp, "СВОБОДНЫЙ ОПЫТ: " + FreeXp };
            for (int mi = 0; mi < money.Length; mi++)
                Outlined(new Rect(mx1 - h * 0.6f, m * 0.8f + mi * lh, h * 0.6f, lh), money[mi], xs, orange);
        }
        Rect back = new Rect(w - w * 0.17f - m, m, w * 0.17f, h * 0.075f);
        if (Btn(back, "НАЗАД", true, false, orange, mid)) treeOpen = false;

        // поле дерева слева, информация справа
        float ix = w * 0.70f;
        float tx0 = m, tw = ix - m * 2f, ty0 = h * 0.20f, th = h * 0.72f;
        // ступень I - столбиком снизу вверх (внизу Т-26), ступень II правее; col - порядок изучения
        float nw = tw * 0.25f, nh = h * 0.125f;
        float NodeY(int order) { return ty0 + h * 0.03f + (th - nh - h * 0.03f) * (1f - order / 3f); }
        Rect NodeRect(TNode n) { return new Rect(tx0 + tw * n.row - nw * 0.5f, NodeY(n.col), nw, nh); }

        // линии между танками
        if (ev.type == EventType.Repaint)
        {
            foreach (var n in Nodes)
            {
                if (n.parent == null) continue;
                TNode pn = FindNode(n.parent);
                Rect a = NodeRect(pn), b = NodeRect(n);
                Color lc = Researched(n.id) ? orange : (Researched(pn.id) ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0.2f));
                if (n.col == pn.col) Fill(new Rect(a.xMax, a.center.y - 1.5f, b.x - a.xMax, 3f), lc);   // переход на следующую ступень - вбок
                else Fill(new Rect(a.center.x - 1.5f, b.yMax, 3f, a.y - b.yMax), lc);
            }
            Outlined(new Rect(tx0, (NodeY(1) + NodeY(2) + nh) * 0.5f - h * 0.0175f, nw, h * 0.035f), "СТУПЕНЬ I",   // слева, между БТ-2 и БТ-5
                small, new Color(1f, 1f, 1f, 0.55f));
            Rect second = NodeRect(FindNode("t50"));
            Outlined(new Rect(second.x, second.yMax + 4f, nw, h * 0.035f), "СТУПЕНЬ II", small, new Color(1f, 1f, 1f, 0.55f));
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
                string st = done ? (Owned(n.id) ? "ИЗУЧЕН" : "ПРОДАН") : avail ? n.cost + " ОПЫТА" : "ЗАБЛОКИРОВАН";
                Color sc = done ? new Color(0.55f, 0.95f, 0.45f) : avail ? orange : new Color(1f, 1f, 1f, 0.4f);
                Outlined(new Rect(r.x + 10f, r.y + r.height * 0.70f, r.width - 20f, r.height * 0.28f), st, small, sc);
            }
            if (ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition)) { treeSel = n.id; ev.Use(); }
        }

        // информация о выбранном танке
        TNode sn = FindNode(treeSel) ?? Nodes[0];
        float iw = w - ix - m;
        bool sdone = Researched(sn.id);
        bool savail = !sdone && sn.parent != null && Researched(sn.parent);
        // высота таблички по содержимому: без пустого места между описанием и кнопкой
        var ds = new GUIStyle(small) { wordWrap = true, alignment = TextAnchor.UpperLeft };
        string note = PlayableVariant(sn.id) >= 0 ? (!sdone ? "После изучения можно взять в бой" : Owned(sn.id) ? "Есть в ангаре" : "Продан. Можно купить снова.") : (sdone ? "Изучен. В бою этот танк появится позже." : "В бою этот танк появится позже.");
        float descY = h * 0.15f + 18f, descH = ds.CalcHeight(new GUIContent(sn.desc), iw - 40f);
        float noteY = descY + descH + h * 0.018f, noteH = ds.CalcHeight(new GUIContent(note), iw - 40f);
        float btnY = noteY + noteH + h * 0.018f;
        Rect panel = new Rect(ix, ty0 - h * 0.06f, iw, btnY + h * 0.075f + 20f);
        if (ev.type == EventType.Repaint)
        {
            Fill(panel, new Color(0.08f, 0.09f, 0.1f, 0.95f));
            Fill(new Rect(panel.x, panel.y, 4f, panel.height), orange);
            Outlined(new Rect(panel.x + 20f, panel.y + 6f, iw - 30f, h * 0.12f), sn.name, big, Color.white);
            Outlined(new Rect(panel.x + 20f, panel.y + 14f + h * 0.095f, iw - 30f, h * 0.04f), sn.type, mid, orange);
            Outlined(new Rect(panel.x + 20f, panel.y + descY, iw - 40f, descH), sn.desc, ds, new Color(1f, 1f, 1f, 0.85f));
            Outlined(new Rect(panel.x + 20f, panel.y + noteY, iw - 40f, noteH), note, ds, new Color(1f, 1f, 1f, 0.55f));
        }
        Rect rb = new Rect(panel.x + 20f, panel.y + btnY, iw - 40f, h * 0.075f);
        int pv = PlayableVariant(sn.id);
        if (sellAsk != sn.id) sellAsk = null;
        int owned = 0;
        foreach (var n in Nodes) if (PlayableVariant(n.id) >= 0 && Owned(n.id)) owned++;
        if (sdone && pv >= 0 && Owned(sn.id) && owned <= 1)
        {
            Btn(rb, "ПОСЛЕДНИЙ ТАНК", false, false, orange, mid);   // без танка не в чем идти в бой
        }
        else if (sdone && pv >= 0 && Owned(sn.id))
        {
            bool asked = sellAsk == sn.id;
            if (Btn(rb, (asked ? "ТОЧНО ПРОДАТЬ?  +" : "ПРОДАТЬ  +") + SellPrice(sn.id), true, asked, orange, mid))
            {
                if (!asked) sellAsk = sn.id;      // продаём только со второго нажатия
                else
                {
                    sellAsk = null;
                    PlayerPrefs.SetInt("T26sold_" + sn.id, 1);
                    Credits = Credits + SellPrice(sn.id);
                    if (Selected == pv)   // проданный танк стоял в ангаре - ставим первый из оставшихся
                        foreach (var n in Nodes)
                            if (PlayableVariant(n.id) >= 0 && Owned(n.id)) { ChooseTank(PlayableVariant(n.id)); break; }
                }
            }
        }
        else if (sdone && pv >= 0)
        {
            bool can = Credits >= BuyPrice(sn.id);
            if (Btn(rb, can ? "КУПИТЬ  (" + BuyPrice(sn.id) + ")" : "НЕ ХВАТАЕТ КРЕДИТОВ", can, true, orange, mid))
            {
                Credits = Credits - BuyPrice(sn.id);
                PlayerPrefs.SetInt("T26sold_" + sn.id, 0);
                PlayerPrefs.Save();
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

    void DrawModes(float h, Rect mb, Rect mp, float ih, Color orange, Event ev)
    {
        string[] names = { "СТАНДАРТНЫЙ БОЙ 10x10", "ПОЛИГОН" };
        string[] descs = { "Две команды по 10 танков, награда за бой", "Мишени на разных дистанциях, без награды" };
        bool click = ev.type == EventType.MouseDown && ev.button == 0;

        if (ev.type == EventType.Repaint)
        {
            bool over = mb.Contains(ev.mousePosition) || modesOpen;
            Fill(new Rect(mb.x - 3f, mb.y - 3f, mb.width + 6f, mb.height + 6f), new Color(0f, 0f, 0f, 0.6f));
            Fill(mb, over ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
            var ts = new GUIStyle(mid) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.028f) };
            var ss = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.015f) };
            Outlined(new Rect(mb.x, mb.y, mb.width, mb.height * 0.62f), "РЕЖИМЫ", ts, Color.white);
            Outlined(new Rect(mb.x, mb.y + mb.height * 0.58f, mb.width, mb.height * 0.36f), Mode == 1 ? "полигон" : "бой 10x10", ss, orange);
        }

        if (modesOpen)
        {
            if (ev.type == EventType.Repaint) Fill(mp, new Color(0f, 0f, 0f, 0.85f));
            for (int i = 0; i < names.Length; i++)
            {
                Rect r = new Rect(mp.x + 6f, mp.y + 6f + i * (ih + 6f), mp.width - 12f, ih);
                if (ev.type == EventType.Repaint)
                {
                    bool sel = Mode == i;
                    Fill(r, r.Contains(ev.mousePosition) ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.95f));
                    if (sel) Fill(new Rect(r.x, r.y, 4f, r.height), orange);
                    var ns = new GUIStyle(mid) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.024f) };
                    var ds = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.016f), wordWrap = true };
                    Outlined(new Rect(r.x + 16f, r.y + r.height * 0.08f, r.width - 24f, r.height * 0.48f), names[i], ns, sel ? orange : Color.white);
                    Outlined(new Rect(r.x + 16f, r.y + r.height * 0.52f, r.width - 24f, r.height * 0.42f), descs[i], ds, new Color(1f, 1f, 1f, 0.8f));
                }
                if (click && r.Contains(ev.mousePosition)) { Mode = i; modesOpen = false; ev.Use(); }
            }
        }

        if (ev.type == EventType.MouseDown && ev.button == 0)
        {
            if (mb.Contains(ev.mousePosition)) { modesOpen = !modesOpen; ev.Use(); }
            else if (modesOpen && !mp.Contains(ev.mousePosition)) modesOpen = false;
        }
        if (modesOpen && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { modesOpen = false; ev.Use(); }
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
                if (stage == Stage.Loading) DrawSlides(w, h, Time.unscaledTime - t0);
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

                if (T26Settings.Open)   // настройки на весь экран: остальное меню не рисуем
                {
                    hit = new Rect[] { new Rect(0, 0, w, h) };
                    T26Settings.Draw();
                }
                else if (treeOpen)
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
                    Rect fk = new Rect(w - fs - m, h - fs - 11f, fs, fs);   // снизу тот же зазор, что и по бокам фона (8 + рамка 3)
                    // кнопка РЕЖИМЫ слева от В БОЙ и выпадающий список режимов под ней
                    float mw = w * 0.13f;
                    Rect mb = new Rect(go.x - mw - 14f, m, mw, bh2);
                    float pw = w * 0.26f, ih = h * 0.11f;
                    Rect mp = new Rect(mb.xMax - pw, mb.yMax + 10f, pw, ih * 2f + 18f);
                    T26Settings.Draw();   // кнопка НАСТРОЙКИ слева вверху
                    Rect slots = DrawSlots(fk, h, orange, ev);
                    Rect stats = DrawStats(h, orange, ev);
                    hit = new Rect[] { go, fk, mb, modesOpen ? mp : mb, T26Settings.ButtonRect, slots, stats };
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
                    DrawModes(h, mb, mp, ih, orange, ev);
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