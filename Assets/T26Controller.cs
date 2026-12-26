// T26Controller.cs - управление воксельным Т-26.
// Вешается на ТОТ ЖЕ объект, где уже висит T26Tank.
//
//  W/S      - вперёд/назад,  A/D - поворот корпуса
//  Мышь     - плюсик ездит за курсором, башня наводится в эту точку
//  Кружок   - разброс орудия, стоит там, куда сейчас смотрит ствол. Растёт при езде, повороте башни
//             и после выстрела, сужается, когда стоишь спокойно. Чем меньше кружок, тем точнее выстрел
//  ЛКМ      - выстрел,  ПКМ (держать) - приближение
//  Камера сама едет за башней (подвёл прицел к краю экрана - всё поворачивается)
//  Колёсико (зажать и двигать мышь) или Q/E - покрутить камеру вокруг танка на 360°
//  R        - открыть/закрыть режим ремонта (панель модулей слева над HP)
//             в режиме ремонта: клик по иконке модуля ИЛИ клавиши 1-5, потом стоять на месте
//             1 - гусеница, 2 - пушка, 3 - башня, 4 - боеукладка, 5 - двигатель
//             во время ремонта можно вертеть башней и стрелять (кроме кликов по самой панели)
//  Ствол сам поднимается и опускается за прицелом
//  После смерти: 10 секунд наблюдения (ЛКМ/ПКМ - сменить цель: свой остов или боты), отсчёт ВОЗРОЖДЕНИЕ, потом новый танк
//  Enter    - чат справа вверху (5 строк: убийства и твои сообщения), Enter - отправить, Esc - отмена
//  Esc      - закрыть режим ремонта; если он закрыт - отпустить курсор, клик по игре - снова захватить
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(T26Tank))]
public class T26Controller : MonoBehaviour
{
    [Header("Движение")]
    public float turnSpeed = 70f;
    public float acceleration = 8f;

    [Header("Башня и стрельба")]
    [Tooltip("Скорость поворота башни, градусов в секунду (у настоящего Т-26 башня ручная, около 20-25)")]
    public float turretTraverseSpeed = 24f;
    public float shellDamage = 25f;
    [Tooltip("Пробитие снаряда игрока, мм (у ботов по умолчанию 50)")]
    public float shellPenetration = 60f;
    [Tooltip("Можно оставить пустым - тогда снаряд будет светящимся шариком")]
    public GameObject shellPrefab;

    [Header("Камера")]
    public bool controlCamera = true;
    [Tooltip("Камера сама поворачивается вслед за корпусом")]
    public bool cameraFollowsHull = true;
    [Tooltip("Камера едет за башней: подвёл прицел к краю экрана - башня и камера поворачиваются")]
    public bool cameraFollowsTurret = true;
    [Tooltip("Пока башня отклонена от центра камеры меньше этого угла, камера стоит на месте. 0 = камера всегда строго за башней")]
    public float followDeadZone = 10f;
    [Tooltip("Как быстро камера догоняет башню")]
    public float followSpeed = 4f;
    public float mouseSensitivity = 2f;
    [Tooltip("Скорость поворота камеры на Q/E, градусов в секунду")]
    public float keyTurnSpeed = 90f;
    public float cameraDistance = 9f;
    public float cameraHeight = 2.5f;
    public float minPitch = -5f;
    public float maxPitch = 60f;
    public float normalFov = 60f;
    public float zoomFov = 25f;
    [Tooltip("Угол обзора в снайперском прицеле (меньше = сильнее приближение)")]
    public float sniperFov = 18f;

    [Header("Прицел")]
    public bool showCrosshair = true;
    public float crosshairSize = 56f;
    public Color crosshairColor = Color.white;

    [Header("Разброс орудия (градусы от центра кружка)")]
    [Tooltip("Разброс полностью сведённого орудия")]
    public float minSpread = 0.4f;
    public float maxSpread = 5f;
    [Tooltip("Прибавка на полном ходу")]
    public float moveSpread = 3f;
    [Tooltip("Прибавка при вращении башни на полной скорости")]
    public float turretSpread = 1.5f;
    [Tooltip("Прибавка сразу после выстрела")]
    public float shotSpread = 2.5f;
    [Tooltip("Как быстро сводится прицел (больше = быстрее)")]
    public float aimSpeed = 1.4f;

    float spread = 3f, lastTurretYaw;
    Vector2 markPos;       // где на экране кружок разброса (координаты GUI)
    float markRadius;      // его радиус в пикселях

    T26Tank tank;
    Camera cam;
    Texture2D crosshairTex;

    float trackL, trackR;
    T26Health hp;
    T26GunElevation elev;
    float nextShot;
    float shake;   // тряска камеры после выстрела (1 сразу после него)
    bool zoomHeld;
    // снайперский прицел (ПКМ или Shift)
    bool scoped;
    Vector2 lookSm;
    float scopeFade;
    bool scopeOn;          // прицел включён (переключается нажатием)
    bool inScopeToggle;
    float scopePitch;
    float prevCamPitch;
    float scopeDist;
    readonly List<Renderer> hiddenRends = new List<Renderer>();
    Texture2D scopeMask;
    bool captured;
    float camYaw;
    float camPitch = 15f;
    float lastHullYaw;

    // наблюдатель после смерти
    readonly List<Transform> specList = new List<Transform>();
    readonly List<string> specNames = new List<string>();
    Transform specTarget;
    string specLabel = "";
    Vector3 specPos;
    bool wasSpectating;
    GUIStyle specStyle;

    // ввод за этот кадр
    float inV, inH, inCamKeys;
    public static int EscUsedFrame = -1;   // кадр, в котором Esc уже потрачен (закрыл ремонт)
    bool inFire, inZoom, inOrbit, inEsc, inClick, inClickR, inRepairDown;
    readonly bool[] inNum = new bool[6];
    Vector2 inMouse, inLook;

    void Start()
    {
        tank = GetComponent<T26Tank>();
        elev = GetComponent<T26GunElevation>();
        if (elev == null) elev = gameObject.AddComponent<T26GunElevation>();
        cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();   // на случай, если у камеры нет тега MainCamera
        camYaw = transform.eulerAngles.y;
        lastHullYaw = camYaw;
        crosshairTex = MakeCrosshair(64);
        SetCaptured(true);

        // здоровье игрока (полоска HP и панель модулей внизу экрана, возрождение после смерти)
        hp = GetComponent<T26Health>();
        if (hp == null) hp = gameObject.AddComponent<T26Health>();
        hp.isPlayer = true;
        hp.respawnAtStart = true;

        T26Chat.Init();   // чат справа вверху (Enter - написать)
    }

    // после переноса танка на базу: камера смотрит туда же, куда и корпус
    public void ResetCamera()
    {
        camYaw = transform.eulerAngles.y;
        lastHullYaw = camYaw;
        camPitch = 15f;
    }

    void OnDisable()
    {
        SetHover(null);
        T26Settings.Close();
        if (pausedBySettings) { pausedBySettings = false; Time.timeScale = 1f; }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDestroy()
    {
        if (crosshairTex != null) Destroy(crosshairTex);
        if (scopeMask != null) Destroy(scopeMask);
    }

    void SetCaptured(bool on)
    {
        captured = on;
        Cursor.lockState = on ? CursorLockMode.Confined : CursorLockMode.None;
        Cursor.visible = !on;   // системный курсор прячем, вместо него рисуется наш прицел
    }

    // ------------------------------------------------------------ прицел
    // маленький плюсик в точке наведения (белый, с мягкой тёмной обводкой); кружок разброса рисует DrawSpreadRing
    static Texture2D MakeCrosshair(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = (size - 1) * 0.5f;
        float arm = size * 0.10f;        // половина длины палочки плюсика
        float th = size * 0.022f;        // половина толщины плюсика
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float shape = Mathf.Min(BoxSdf(dx, dy, arm, th), BoxSdf(dx, dy, th, arm));
                float fill = Mathf.Clamp01(0.5f - shape);
                float outline = Mathf.Clamp01(0.5f - (shape - 1.5f));
                float a = Mathf.Max(fill, outline * 0.6f);
                float g = fill;   // 1 = белый, 0 = тёмная обводка
                px[y * size + x] = new Color(g, g, g, a);
            }
        tex.SetPixels(px);
        tex.Apply(false, true);
        tex.name = "T26_Crosshair";
        return tex;
    }

    static float BoxSdf(float x, float y, float hx, float hy)
    {
        float ax = Mathf.Abs(x) - hx, ay = Mathf.Abs(y) - hy;
        float outside = Mathf.Sqrt(Mathf.Max(ax, 0f) * Mathf.Max(ax, 0f) + Mathf.Max(ay, 0f) * Mathf.Max(ay, 0f));
        float inside = Mathf.Min(Mathf.Max(ax, ay), 0f);
        return outside + inside;
    }

    // враг под прицелом: красный контур вокруг танка
    T26Health hoverEnemy;
    Color CurCrosshairColor { get { return crosshairColor * (scoped ? T26Settings.SniperColor : T26Settings.ArcadeColor); } }   // цвет выбирается в настройках, при наведении не меняется
    bool pausedBySettings;

    void SetHover(T26Health h)
    {
        if (h != null && h.IsDead) h = null;
        if (hoverEnemy != null && hoverEnemy.IsDead) { hoverEnemy.SetHighlight(false); hoverEnemy = null; }
        if (h == hoverEnemy) return;
        if (hoverEnemy != null) hoverEnemy.SetHighlight(false);
        hoverEnemy = h;
        if (hoverEnemy != null) hoverEnemy.SetHighlight(true);
    }

    void OnGUI()
    {
        if (T26Hangar.Active || T26BotSpawner.MatchOver) return;
        // курсор отпущен (Esc) - доступны настройки (окно на весь экран поверх всего)
        if (!captured) { GUI.depth = -200; T26Settings.Draw(); if (T26Settings.Open) return; }
        if (hp != null && hp.Spectating) { DrawSpectatorLabel(); return; }
        if (scoped) { DrawScope(); return; }
        scopeFade = 0f;
        if (!showCrosshair || !captured || crosshairTex == null) return;
        if (hp != null && hp.repairMode && hp.PanelHit(inMouse) >= 0) return;   // над панелью вместо прицела обычный курсор
        if (Event.current.type != EventType.Repaint) return;
        float s = crosshairSize * T26Settings.ArcadeSize;
        GUI.color = CurCrosshairColor;
        GUI.DrawTexture(new Rect(inMouse.x - s * 0.5f, Screen.height - inMouse.y - s * 0.5f, s, s), crosshairTex);
        DrawSpreadRing(1f);
    }

    // ------------------------------------------------------------ разброс орудия
    void UpdateSpread(float dt)
    {
        if (dt <= 0f) return;
        float yaw = tank.Turret.eulerAngles.y;
        float turret = Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(lastTurretYaw, yaw)) / dt / Mathf.Max(1f, turretTraverseSpeed));
        lastTurretYaw = yaw;
        float move = Mathf.Clamp01((Mathf.Abs(trackL) + Mathf.Abs(trackR)) * 0.5f / T26Specs.Speed(tank.variant));
        float target = Mathf.Min(maxSpread, minSpread + moveSpread * move + turretSpread * turret);
        float speed = target > spread ? 6f : aimSpeed;   // расходится быстро, сводится плавно
        spread = Mathf.Lerp(spread, target, 1f - Mathf.Exp(-speed * dt));
    }

    // кружок ставим туда, куда смотрит ствол; радиус - настоящий разброс на этой дальности
    void UpdateGunMarker()
    {
        Transform mz = tank.Muzzle;
        if (cam == null || mz == null) return;
        RaycastHit hit;
        Vector3 point = RayHitNotMine(new Ray(mz.position, mz.forward), out hit) ? hit.point : mz.position + mz.forward * 100f;
        Vector3 c = cam.WorldToScreenPoint(point);
        if (c.z <= 0f) { markRadius = 0f; return; }
        float worldR = Vector3.Distance(mz.position, point) * Mathf.Tan(spread * Mathf.Deg2Rad);
        Vector3 e = cam.WorldToScreenPoint(point + cam.transform.right * worldR);
        markPos = new Vector2(c.x, Screen.height - c.y);
        markRadius = Mathf.Clamp(Mathf.Abs(e.x - c.x), 9f, Screen.height * 0.4f);
    }

    void DrawSpreadRing(float alpha)
    {
        if (markRadius <= 0f) return;
        const int N = 48;
        float len = 2f * Mathf.PI * markRadius / N + 1f;
        Color c = CurCrosshairColor;
        Matrix4x4 old = GUI.matrix;
        for (int pass = 0; pass < 2; pass++)   // сначала тёмная обводка, потом белая линия
        {
            float th = pass == 0 ? 4f : 2f;
            GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.55f * alpha) : new Color(c.r, c.g, c.b, alpha);
            for (int i = 0; i < N; i++)
            {
                GUI.matrix = old;
                GUIUtility.RotateAroundPivot(i * 360f / N, markPos);
                GUI.DrawTexture(new Rect(markPos.x - len * 0.5f, markPos.y - markRadius - th * 0.5f, len, th), Texture2D.whiteTexture);
            }
        }
        GUI.matrix = old;
        GUI.color = Color.white;
    }

    // ------------------------------------------------------------ ввод
    void ReadInput()
    {
        inV = 0f; inH = 0f; inCamKeys = 0f;
        inFire = inZoom = inOrbit = inEsc = inClick = inClickR = inRepairDown = false;
        inScopeToggle = false;
        for (int i = 0; i < inNum.Length; i++) inNum[i] = false;
        inLook = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var m = Mouse.current;
        if (k != null)
        {
            inV = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
            inH = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            inCamKeys = (k.eKey.isPressed ? 1f : 0f) - (k.qKey.isPressed ? 1f : 0f);
            inEsc = k.escapeKey.wasPressedThisFrame;
            if (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame) inScopeToggle = true;
            inRepairDown = k.rKey.wasPressedThisFrame;
            inNum[0] = k.digit1Key.wasPressedThisFrame;
            inNum[1] = k.digit2Key.wasPressedThisFrame;
            inNum[2] = k.digit3Key.wasPressedThisFrame;
            inNum[3] = k.digit4Key.wasPressedThisFrame;
            inNum[4] = k.digit5Key.wasPressedThisFrame;
            inNum[5] = k.digit6Key.wasPressedThisFrame;
        }
        if (m != null)
        {
            inFire = m.leftButton.isPressed;
            inZoom = m.rightButton.isPressed;
            inScopeToggle |= m.rightButton.wasPressedThisFrame;
            inClick = m.leftButton.wasPressedThisFrame;
            inClickR = m.rightButton.wasPressedThisFrame;
            inOrbit = m.middleButton.isPressed;
            inLook = m.delta.ReadValue() * 0.1f;
            inMouse = m.position.ReadValue();
        }
#else
        inV = Input.GetAxisRaw("Vertical");
        inH = Input.GetAxisRaw("Horizontal");
        inCamKeys = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        inEsc = Input.GetKeyDown(KeyCode.Escape);
        inRepairDown = Input.GetKeyDown(KeyCode.R);
        for (int i = 0; i < inNum.Length; i++) inNum[i] = Input.GetKeyDown(KeyCode.Alpha1 + i);
        inFire = Input.GetMouseButton(0);
        inZoom = Input.GetMouseButton(1);
        inScopeToggle = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
        inClick = Input.GetMouseButtonDown(0);
        inClickR = Input.GetMouseButtonDown(1);
        inOrbit = Input.GetMouseButton(2);
        inLook = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        inMouse = Input.mousePosition;
#endif

        // пока пишешь в чат, управление танком выключено
        if (T26Chat.Typing || T26Hangar.Active || T26Settings.Open)
        {
            inV = inH = inCamKeys = 0f;
            inFire = inZoom = inOrbit = inEsc = inClick = inClickR = inRepairDown = false;
            inScopeToggle = false;
            for (int i = 0; i < inNum.Length; i++) inNum[i] = false;
            inLook = Vector2.zero;
        }
    }

    // ------------------------------------------------------------ логика
    void Update()
    {
        if (tank == null || tank.Turret == null) return;
        if (T26Hangar.Active) return;   // пока открыт ангар, игра стоит
        if (T26BotSpawner.MatchOver)    // бой закончен: показан экран результатов, мышь свободна
        {
            SetHover(null);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // открыты настройки в бою - игра на паузе
        if (T26Settings.Open && captured) T26Settings.Close();
        if (T26Settings.Open != pausedBySettings)
        {
            pausedBySettings = T26Settings.Open;
            Time.timeScale = pausedBySettings ? 0f : 1f;
        }

        ReadInput();
        float dt = Time.deltaTime;
        if (inScopeToggle) scopeOn = !scopeOn;
        if (!captured || hp.Spectating) scopeOn = false;
        UpdateScope(scopeOn);
        zoomHeld = scoped;

        // мёртв: наблюдаем за остовом и ботами, пока не возродимся
        if (hp.Spectating) { SpectatorUpdate(dt); return; }
        if (wasSpectating)
        {
            wasSpectating = false;
            camYaw = transform.eulerAngles.y;
            lastHullYaw = camYaw;
            camPitch = 15f;
            trackL = trackR = 0f;
            nextShot = Time.time + 1f;
            spread = minSpread + 2f;
        }

        // режим ремонта: R открывает/закрывает, Esc закрывает
        if (inRepairDown)
        {
            hp.repairMode = !hp.repairMode;
            if (!hp.repairMode) hp.CancelRepair();
        }
        if (inEsc && hp.repairMode)
        {
            hp.repairMode = false;
            hp.CancelRepair();
            inEsc = false;
            EscUsedFrame = Time.frameCount;
        }

        // курсор: Esc отпускает, клик возвращает
        bool justCaptured = false;
        if (inEsc && captured) SetCaptured(false);
        else if (inClick && !captured && !T26Settings.Contains(new Vector2(inMouse.x, Screen.height - inMouse.y))) { SetCaptured(true); justCaptured = true; }

        // выбор модуля для ремонта: клик по иконке или клавиши 1-5
        if (hp.repairMode && captured && !justCaptured)
        {
            for (int i = 0; i < inNum.Length; i++)
                if (inNum[i]) hp.SelectRepair(i);
            if (inClick)
            {
                int idx = hp.PanelHit(inMouse);
                if (idx >= 0) hp.SelectRepair(idx);
            }
        }

        // в режиме ремонта обычный курсор виден только над панелью модулей, в остальном экране работает прицел
        bool overPanel = !scoped && hp.repairMode && hp.PanelHit(inMouse) >= 0;
        Cursor.visible = (!captured || overPanel) && !scoped;

        // камера: следует за корпусом + ручной поворот на 360°
        float hullYaw = transform.eulerAngles.y;
        if (cameraFollowsHull && !scoped) camYaw += Mathf.DeltaAngle(lastHullYaw, hullYaw);
        lastHullYaw = hullYaw;
        float sens = mouseSensitivity * (scoped ? 0.3f * T26Settings.SniperSens : T26Settings.CamSens);
        float invert = T26Settings.InvertY ? -1f : 1f;
        if (scoped)
        {
            lookSm = Vector2.Lerp(lookSm, inLook, 1f - Mathf.Exp(-12f * dt));   // мягкое, не резкое наведение
            camYaw += lookSm.x * sens;
            scopePitch = Mathf.Clamp(scopePitch - lookSm.y * sens * invert, -elev.maxElevation, elev.maxDepression);
        }
        else if (captured && inOrbit)
        {
            camYaw += inLook.x * sens;
            camPitch = Mathf.Clamp(camPitch - inLook.y * sens * invert, minPitch, maxPitch);
        }
        camYaw += inCamKeys * keyTurnSpeed * dt;

        // камера едет за башней
        if (cameraFollowsTurret && !scoped)
        {
            float diff = Mathf.DeltaAngle(camYaw, tank.Turret.eulerAngles.y);
            float excess = Mathf.Abs(diff) - followDeadZone;
            if (excess > 0f) camYaw += Mathf.Sign(diff) * excess * (1f - Mathf.Exp(-followSpeed * dt));
        }

        // корпус
        float half = tank.TrackHalfWidth;
        float turnMps = inH * turnSpeed * Mathf.Deg2Rad * half;
        float moveSpeed = T26Specs.Speed(tank.variant);   // как у настоящего танка
        T26Drive.Step(transform, ref trackL, ref trackR, inV * moveSpeed + turnMps, inV * moveSpeed - turnMps, acceleration, half, dt, hp);

        // ремонт выбранного модуля идёт, только пока танк стоит на месте
        if (hp.repairTarget >= 0)
            hp.RepairTick(dt, Mathf.Abs(trackL) + Mathf.Abs(trackR) < 0.6f);

        // башня наводится в точку под курсором (пока курсор над панелью модулей, башня стоит)
        T26Health seen = null;
        if (cam != null && captured && !overPanel)
        {
            Ray ray;
            if (scoped)
            {
                Vector3 sp; Quaternion sr;
                ScopeCamPose(out sp, out sr);
                ray = new Ray(sp, sr * Vector3.forward);
            }
            else ray = cam.ScreenPointToRay(inMouse);
            Vector3 point;
            RaycastHit hit;
            if (RayHitNotMine(ray, out hit))
            {
                point = hit.point;
                scopeDist = hit.distance;
                var th = hit.collider.GetComponentInParent<T26Health>();
                if (th != null && th != hp && !th.IsDead && th.team != hp.team) seen = th;
            }
            else
            {
                scopeDist = 0f;
                Plane plane = new Plane(Vector3.up, tank.Turret.position);
                float dist;
                point = plane.Raycast(ray, out dist) ? ray.GetPoint(dist) : ray.GetPoint(300f);
            }
            tank.AimTurretAtPoint(point, turretTraverseSpeed * hp.TurretMul);
            elev.AimAtPoint(point);
        }
        SetHover(T26Settings.Outline ? seen : null);

        UpdateSpread(dt);

        // выстрел (клик по панели модулей не стреляет, а выбирает модуль)
        if (captured && !justCaptured && !overPanel && inFire && Time.time >= nextShot && !hp.gunBroken)
        {
            nextShot = Time.time + T26Specs.Reload(tank.variant) * hp.ReloadMul;
            Shoot();
        }
    }

    // ------------------------------------------------------------ наблюдатель
    // ЛКМ - следующая цель, ПКМ - предыдущая. Камеру можно крутить средней кнопкой мыши или Q/E.
    void SpectatorUpdate(float dt)
    {
        wasSpectating = true;
        SetHover(null);
        zoomHeld = false;
        if (scoped) UpdateScope(false);

        bool justCaptured = false;
        if (inEsc && captured) SetCaptured(false);
        else if (inClick && !captured && !T26Settings.Contains(new Vector2(inMouse.x, Screen.height - inMouse.y))) { SetCaptured(true); justCaptured = true; }
        Cursor.visible = !captured;

        // цели: сначала свой остов, потом живые боты
        specList.Clear(); specNames.Clear();
        if (hp.LastWreck != null) { specList.Add(hp.LastWreck); specNames.Add("СВОЙ ТАНК"); }
        int n = 0;
        foreach (var h in T26Health.All)
        {
            if (h == null || h == hp || h.IsDead) continue;
            n++;
            specList.Add(h.transform);
            specNames.Add("БОТ " + n);
        }

        int idx = specTarget != null ? specList.IndexOf(specTarget) : -1;
        if (idx < 0) idx = 0;
        if (specList.Count > 0 && captured && !justCaptured)
        {
            if (inClick) idx = (idx + 1) % specList.Count;
            if (inClickR) idx = (idx - 1 + specList.Count) % specList.Count;
        }
        specTarget = specList.Count > 0 ? specList[idx] : null;
        specLabel = specList.Count > 0 ? specNames[idx] : "";
        specPos = specTarget != null ? specTarget.position : transform.position;

        // камера: вручную или сама ползёт за корпусом цели
        if (captured && inOrbit)
        {
            camYaw += inLook.x * mouseSensitivity;
            camPitch = Mathf.Clamp(camPitch - inLook.y * mouseSensitivity, minPitch, maxPitch);
        }
        camYaw += inCamKeys * keyTurnSpeed * dt;
        if (specTarget != null && !inOrbit && Mathf.Abs(inCamKeys) < 0.01f)
            camYaw = Mathf.LerpAngle(camYaw, specTarget.eulerAngles.y, 1f - Mathf.Exp(-1.5f * dt));
    }

    void DrawSpectatorLabel()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (specStyle == null)
        {
            specStyle = new GUIStyle(GUI.skin.label);
            specStyle.fontSize = 20;
            specStyle.fontStyle = FontStyle.Bold;
            specStyle.alignment = TextAnchor.MiddleCenter;
        }
        string t = string.IsNullOrEmpty(specLabel) ? "НЕТ ЦЕЛЕЙ" : "НАБЛЮДЕНИЕ: " + specLabel + "   (ЛКМ / ПКМ - сменить цель)";
        Rect r = new Rect(Screen.width * 0.5f - 400f, Screen.height - 70f, 800f, 36f);
        specStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        specStyle.hover.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), t, specStyle);
        specStyle.normal.textColor = Color.white;
        specStyle.hover.textColor = Color.white;
        GUI.Label(r, t, specStyle);
    }

    // ------------------------------------------------------------ снайперский прицел
    void ScopeCamPose(out Vector3 pos, out Quaternion rot)
    {
        float scale = tank.voxelSize / 0.05f;
        rot = Quaternion.Euler(scopePitch, camYaw, 0f);
        pos = tank.Turret.position + Vector3.up * 0.55f * scale;
    }

    // луч, который пропускает собственный танк и триггеры
    bool RayHitNotMine(Ray ray, out RaycastHit best)
    {
        best = new RaycastHit();
        RaycastHit[] hits = Physics.RaycastAll(ray, 800f);
        float bd = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.isTrigger || c.transform.IsChildOf(transform)) continue;
            if (hits[i].distance < bd) { bd = hits[i].distance; best = hits[i]; found = true; }
        }
        return found;
    }

    void SetModelHidden(bool hide)
    {
        if (hide)
        {
            hiddenRends.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (!r.forceRenderingOff) { r.forceRenderingOff = true; hiddenRends.Add(r); }
        }
        else
        {
            for (int i = 0; i < hiddenRends.Count; i++) if (hiddenRends[i] != null) hiddenRends[i].forceRenderingOff = false;
            hiddenRends.Clear();
        }
    }

    void UpdateScope(bool want)
    {
        if (want == scoped) return;
        scoped = want;
        if (scoped)
        {
            prevCamPitch = camPitch;
            camYaw = tank.Turret.eulerAngles.y;   // прицел сразу смотрит туда же, куда башня
            scopePitch = 0f;
            SetModelHidden(true);
            Cursor.lockState = CursorLockMode.Locked;
        }
        else
        {
            camPitch = prevCamPitch;
            SetModelHidden(false);
            Cursor.lockState = captured ? CursorLockMode.Confined : CursorLockMode.None;
        }
    }

    void DrawScope()
    {
        if (Event.current.type != EventType.Repaint) return;
        scopeFade = Mathf.MoveTowards(scopeFade, 1f, Time.unscaledDeltaTime * 3f);
        float w = Screen.width, h = Screen.height;
        float cx = w * 0.5f, cy = h * 0.5f;
        Texture2D white = Texture2D.whiteTexture;
        float side = Mathf.Min(w, h);

        // тот же прицел, что и обычно: кружок с крестиком
        if (crosshairTex != null)
        {
            float cs = crosshairSize * 1.2f * T26Settings.SniperSize;
            Color cc = CurCrosshairColor;
            GUI.color = new Color(cc.r, cc.g, cc.b, scopeFade);
            GUI.DrawTexture(new Rect(cx - cs * 0.5f, cy - cs * 0.5f, cs, cs), crosshairTex);
        }
        DrawSpreadRing(scopeFade);

        // дистанция
        var st = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        string txt = scopeDist > 0.5f ? "ДИСТАНЦИЯ: " + Mathf.RoundToInt(scopeDist) + " м" : "ДИСТАНЦИЯ: --";
        Rect rr = new Rect(w - 300f, h - 60f, 260f, 26f);
        st.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        st.hover.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rr.x + 1f, rr.y + 1f, rr.width, rr.height), txt, st);
        st.normal.textColor = new Color(1f, 1f, 1f, 0.95f);
        st.hover.textColor = new Color(1f, 1f, 1f, 0.95f);
        GUI.Label(rr, txt, st);
        GUI.color = Color.white;
    }

    void Shoot()
    {
        T26Shell shell = T26Shell.Fire(tank, gameObject, shellDamage, 0f, shellPrefab, shellPenetration);
        // снаряд летит в случайную точку внутри кружка разброса
        Vector2 off = Random.insideUnitCircle * spread;
        Vector3 dir = Quaternion.LookRotation(shell.velocity) * (Quaternion.Euler(-off.y, off.x, 0f) * Vector3.forward);
        shell.velocity = dir * shell.velocity.magnitude;
        shell.transform.rotation = Quaternion.LookRotation(dir);
        spread = Mathf.Min(maxSpread, spread + shotSpread);
        shake = 1f;
    }

    void LateUpdate()
    {
        if (!controlCamera || cam == null || tank == null) return;
        float scale = tank.voxelSize / 0.05f;   // если кубики 10 см - камера дальше
        Vector3 basePos = (hp != null && hp.Spectating) ? specPos : transform.position;   // мёртв - камера у цели наблюдения
        Vector3 pivot = basePos + Vector3.up * cameraHeight * scale;
        Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0f);
        cam.transform.position = pivot + rot * new Vector3(0f, 0f, -cameraDistance * scale);
        cam.transform.rotation = rot;
        if (scoped && hp != null && !hp.Spectating)
        {
            Vector3 sp; Quaternion sr;
            ScopeCamPose(out sp, out sr);
            cam.transform.position = sp;
            cam.transform.rotation = sr;
        }
        if (shake > 0f)
        {
            cam.transform.position += Random.insideUnitSphere * 0.12f * scale * shake * T26Settings.Shake;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 4f);
        }
        float fov = scoped ? T26Settings.SniperFov : normalFov;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-(scoped ? 4f : 7f) * Time.deltaTime));
        if (tank.Turret != null && (hp == null || !hp.Spectating)) UpdateGunMarker();
    }
}