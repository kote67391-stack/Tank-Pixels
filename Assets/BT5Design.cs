using System;
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;

// БТ-5 (М-17, 1941): построен по чертежу в 4 проекциях и сверен наложением силуэтов (бок, сверху, спереди, сзади).
// Корпус с борта-коробками, V-образный нос с фарами и брусом, яйцевидная башня с люлькой орудия, трубы и барабан на корме.
// 1 воксель = 0.05 м. Оси: z вперёд, x вправо, y вверх.
public static class BT5Design
{
    public const float WheelX = 19.5f;
    public const float TrackX = 19.5f;

    // колёса с заднего на передний: ведущее (с отверстиями), 4 больших катка, направляющее (замеры по чертежу, 1 воксель = 0.05 м)
    public static readonly float[] CZ = { -46.7f, -32.2f, -14.3f, 9.6f, 31.4f, 48.3f };
    public static readonly float[] CY = { 10.8f, 8.6f, 8.6f, 8.6f, 8.6f, 11.4f };
    public static readonly float[] CR = { 6.5f, 8.1f, 8.1f, 8.1f, 8.1f, 5.4f };   // радиус центральной линии гусеницы
    public const float BigEdge = 7.6f, SprocketEdge = 6.0f, IdlerEdge = 4.9f;

    public static readonly Vector3 TurretPivot = new Vector3(0f, 28f, 7f);
    public static readonly Vector3 GunPivot = new Vector3(0f, 35f, 26f);
    public const float MuzzleZ = 25f;                    // дульный срез от оси ствола

    // Все размеры сняты с чертежа БТ-5 (4 вида) и сверены наложением силуэтов: 1 воксель = 0.05 м.
    const int DECK = 28;

    static int R(double v) { return (int)Math.Round(v, MidpointRounding.AwayFromZero); }

    static int SlabTop(int z)
    {
        if (z > 14) return 24 - R((z - 14) * 0.17);       // спереди крыло идёт вниз
        if (z < -50) { int k = -50 - z; return 24 - R(k * k * 0.22); }
        return 24;
    }
    static int SlabBot(int z)
    {
        int t = SlabTop(z);
        if (z > 33) return Math.Min(18, t - 4);
        if (z < -50) return Math.Min(18, t - 3);
        return 18;
    }
    static int HwS(int z)
    {
        if (z <= 22) return 15;
        if (z <= 44) return Math.Max(9, 15 - R((z - 22) * 0.26));   // клин рубки сужается к носу
        return 4;
    }
    static int NoseTop(int z)
    {
        if (z <= 22) return DECK;
        if (z <= 31) return 28;                                      // плоская крышка люка механика
        if (z <= 33) return 28 - R((z - 31) * 3);                    // крутой уступ к лобовому листу
        return 22 - R((z - 34) * 0.12);
    }
    static int WingTop(int z)
    {
        if (z >= -40) return 28;                                     // борта-крылья - сплошные коробки до уровня палубы
        if (z >= -44) return 26;
        return 24;
    }
    static int InnerX(int z) { return z <= 22 ? 15 : Math.Max(9, HwS(z)); }

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // тёмная сердцевина между гусеницами: днище на высоте 6-7
        for (int z = -50; z < 34; z++)
        {
            m.Box(-17, 7, z, 17, 22, z + 1, T26Design.OLV_X);
            m.Box(11, 6, z, 17, 7, z + 1, T26Design.TRK);
            m.Box(-17, 6, z, -11, 7, z + 1, T26Design.TRK);
        }

        // борта-крылья
        int[] rim = { 0, 1, 1, 2, 3 };
        for (int z = -56; z < 56; z++)
        {
            int top = SlabTop(z), bot = SlabBot(z), xi = InnerX(z);
            bool box = z >= -50 && z < 22;
            if (box) top = WingTop(z);
            int xo = 22;
            if (z >= 51) xo = 22 - rim[z - 51];
            if (z < -50) xi = 11;
            if (z > 44) xi = Math.Max(xi, 10 + (int)((z - 45) * 0.45));
            for (int sg = 1; sg >= -1; sg -= 2)
            {
                int a = sg > 0 ? xi : -xo, b = sg > 0 ? xo : -xi;
                m.Box(a, top - 2, z, b, top, z + 1, OLV);
                if (box)
                {
                    // борт-крыло: светлая стенка выше полки, полка-фендер, тёмная подрезанная часть под ней
                    m.Box(a, 22, z, b, top - 2, z + 1, OLV);
                    // нижняя часть борта вдвинута внутрь корпуса (x до 17), гусеницу не задевает
                    if (sg > 0) m.Box(a, bot, z, 17, 22, z + 1, T26Design.OLV_X);
                    else m.Box(-17, bot, z, b, 22, z + 1, T26Design.OLV_X);
                }
                else
                {
                    int a2 = sg > 0 ? 14 : -17, b2 = sg > 0 ? 17 : -14;   // внутри корпуса, не задевает гусеницу
                    m.Box(a2, bot, z, b2, top - 2, z + 1, T26Design.OLV_X);
                }
            }
            if (z >= 54 || z <= -55)
            {
                m.Box(xi, top - 2, z, xo, top - 1, z + 1, OLV_L);
                m.Box(-xo, top - 2, z, -xi, top - 1, z + 1, OLV_L);
            }
        }
        // корма: центр заканчивается раньше бортов; задний лист закрывает сердцевину
        m.Box(-15, 14, -48, 15, 24, -42, OLV);
        m.Box(-17, 8, -50, 17, 22, -49, OLV);
        m.Box(-15, 22, -50, 15, 24, -48, OLV);
        foreach (int sx in new[] { -6, 6 }) CylZ(m, sx, 26f, 1.4f, -43, -42, OLV_D);   // два круглых люка на задней стенке рубки
        foreach (float sx in new[] { -17.5f, 17.5f }) m.CylY(sx, -49.5f, 1.8f, 24, 28, OLV_D);   // кормовые стойки (габариты)
        m.Box(-18, 24, -51, -16, 26, -49, T26Design.RED);              // красный габаритный фонарь

        // рубка: бортовая коробка, клин спереди со скошенным лбом, нос
        for (int z = -42; z < 47; z++)
        {
            int hw = HwS(z), yt = NoseTop(z);
            if (z <= 22) m.Box(-hw, 24, z, hw, yt, z + 1, OLV);
            else
            {
                for (int y = 7; y < yt; y++)                           // сечение носа - буква V (как на виде спереди)
                {
                    int h = Math.Max(3, R(hw - (yt - 1 - y) * 0.6));
                    m.Box(-h, y, z, h, y + 1, z + 1, OLV);
                }
                if (z <= 46) { m.Set(-hw, yt - 1, z, OLV_L); m.Set(hw - 1, yt - 1, z, OLV_L); }
            }
        }
        for (int z = -40; z < 22; z += 4) { m.Set(-15, 26, z, OLV_L); m.Set(14, 26, z, OLV_L); }
        m.Box(-15, 26, -42, -14, 27, 22, OLV_D); m.Box(14, 26, -42, 15, 27, 22, OLV_D);
        // люки на лбу
        for (int z = 24; z < 31; z++)
        {
            int yt = NoseTop(z);
            for (int x = -6; x < 6; x++) m.Set(x, yt - 1, z, OLV_L);
        }
        for (int z = 32; z <= 33; z++)                                 // смотровой люк механика на уступе
            for (int x = -5; x < 5; x++) m.Set(x, NoseTop(z) - 1, z, OLV_D);
        m.Box(-2, NoseTop(33) - 1, 33, 2, NoseTop(33), 34, T26Design.BLK);   // смотровая щель
        foreach (float fx in new[] { -9.3f, 9.3f })                    // фары
        {
            CylZ(m, fx, 20f, 1.6f, 42, 45, T26Design.LENS);
            CylZ(m, fx, 20f, 2.1f, 41, 42, T26Design.STL);
        }
        m.CylX(11.5f, 45.5f, 0f, 1.4f, -16, 12, OLV_D);                // передний буксирный брус
        m.Box(-4, 13, 46, -2, 15, 48, T26Design.RUST); m.Box(2, 13, 46, 4, 15, 48, T26Design.RUST);   // буксирные крюки

        // палуба за башней: низкая платформа с круглым люком, затем жалюзи радиатора
        m.Box(-12, DECK, -21, 12, DECK + 2, -10, OLV);
        m.CylY(0f, -15.5f, 3.4f, DECK + 2, DECK + 3, OLV_D);
        m.Box(-12, DECK, -40, 12, DECK + 2, -26, OLV);
        for (int z = -39; z < -27; z += 2) m.Box(-11, DECK + 1, z, 11, DECK + 2, z + 1, T26Design.GRL);
        // две длинные трубы, торчат назад над кормой
        foreach (int sx in new[] { -6, 6 })
            for (int z = -51; z < -36; z++)
                for (int x = sx - 2; x < sx + 2; x++)
                    for (int y = DECK; y < DECK + 4; y++)
                    {
                        double dx = x + 0.5 - sx, dy = y + 0.5 - (DECK + 1.5);
                        if (Math.Sqrt(dx * dx + dy * dy) <= 1.6) m.Set(x, y, z, T26Design.STL);
                    }
        // ящики для ЗИП на крыльях за башней
        foreach (int[] bx in new[] { new[] { 16, 22 }, new[] { -22, -16 } })
        {
            m.Box(bx[0], 28, -34, bx[1], 30, -12, OLV);
            m.Box(bx[0], 29, -34, bx[1], 30, -12, OLV_L);
            for (int z = -34; z < -12; z += 5) m.Box(bx[0], 28, z, bx[1], 30, z + 1, OLV_D);
        }
        // поручни
        foreach (int sx in new[] { -15, 14 })
        {
            m.Box(sx, DECK + 2, -24, sx + 2, DECK + 4, -6, T26Design.STL);
            foreach (int pz in new[] { -24, -15, -6 }) m.Box(sx, DECK, pz, sx + 2, DECK + 2, pz + 1, T26Design.STL);
        }
        // барабан (глушитель) под кормой, не выходит за задний лист
        m.CylX(10.5f, -47.5f, 0f, 3.4f, -13, 13, OLV_D);
        m.CylX(10.5f, -47.5f, 0f, 4.6f, -15, -13, OLV);                // торцевые фланцы барабана
        m.CylX(10.5f, -47.5f, 0f, 4.6f, 13, 15, OLV);
        foreach (int sx in new[] { -9, 8 }) m.Box(sx, 14, -50, sx + 2, 17, -48, OLV_D);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // яйцевидный в плане барабан: большой круг спереди, малый сзади, между ними касательные
    const float TR = 13.3f, RR = 8.4f, TZF = 24.4f, TZR = -10.2f;

    static bool TurIn(int x, int z, float k)
    {
        float R_ = TR - 0.15f * k, zf = TZF - 0.8f * k - R_;
        float rr = RR - 0.2f * k, zr = TZR + rr;
        float cx = x + 0.5f, cz = z + 0.5f;
        for (int i = 0; i < 26; i++)
        {
            float t = i / 25f;
            float c = zr + (zf - zr) * t, r = rr + (R_ - rr) * t;
            if (cx * cx + (cz - c) * (cz - c) <= r * r) return true;
        }
        return false;
    }

    // самый внешний занятый x в строке (y,z) со стороны sg; int.MinValue если пусто
    static int WallX(VoxelModel m, int y, int z, int sg)
    {
        if (sg > 0) { for (int x = 16; x >= -16; x--) if (m.Has(x, y, z)) return x; }
        else { for (int x = -17; x <= 16; x++) if (m.Has(x, y, z)) return x; }
        return int.MinValue;
    }
    static int ColorAt(VoxelModel m, int x, int y, int z)
    {
        byte c;
        return m.V.TryGetValue(new Int3(x, y, z), out c) ? c : -1;
    }

    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;
        const int TOP = 41, BUS = 32, ZS = 7;      // крыша y=41, низ кормовой ниши y=32, стык цилиндра и ниши z=7

        // шея под нишей (круг вокруг оси башни) - тёмная, в тени
        for (int x = -12; x < 12; x++)
            for (int z = -5; z < 28; z++)
                if ((x + .5f) * (x + .5f) + (z + .5f - 7f) * (z + .5f - 7f) <= 10.5f * 10.5f)
                    for (int y = 28; y < BUS; y++) m.Set(x, y, z, OLV_D);
        // два яруса: цилиндрическая передняя часть от палубы, кормовая ниша с нависанием
        for (int x = -15; x < 15; x++)
            for (int z = -13; z < 28; z++)
                for (int y = 28; y < TOP; y++)
                {
                    float k = Math.Max(0, y - 29) / 11f;
                    if (!TurIn(x, z, k)) continue;
                    if (y < BUS && z < ZS) continue;   // под нишей - только шея
                    m.Set(x, y, z, OLV);
                }
        // крыша: светлая плита, по краю фаска
        for (int x = -15; x < 15; x++)
            for (int z = -13; z < 28; z++)
                if (m.Has(x, TOP - 1, z)) m.Set(x, TOP - 1, z, TurIn(x, z, 1.6f) ? OLV_L : OLV);
        // вертикальные стыки листов на бортах (тёмная линия + светлая кромка рядом)
        int[,] seams = { { 7, 8 }, { -6, -7 }, { -10, 9999 } };
        for (int i = 0; i < 3; i++)
        {
            int zs = seams[i, 0], zl = seams[i, 1];
            for (int y = 28; y < TOP - 1; y++)
                for (int sg = 1; sg >= -1; sg -= 2)
                {
                    int x = WallX(m, y, zs, sg);
                    if (x != int.MinValue && ColorAt(m, x, y, zs) == OLV) m.Set(x, y, zs, OLV_D);
                    if (zl != 9999)
                    {
                        x = WallX(m, y, zl, sg);
                        if (x != int.MinValue && ColorAt(m, x, y, zl) == OLV) m.Set(x, y, zl, OLV_L);
                    }
                }
        }
        // выступающие прямоугольные накладки (лючки) на бортах
        int[,] lugs = { { 16, 18, 33, 37 }, { 1, 3, 33, 37 } };
        for (int i = 0; i < 2; i++)
            for (int sg = 1; sg >= -1; sg -= 2)
                for (int z = lugs[i, 0]; z < lugs[i, 1]; z++)
                    for (int y = lugs[i, 2]; y < lugs[i, 3]; y++)
                    {
                        int x = WallX(m, y, z, sg);
                        if (x == int.MinValue) continue;
                        m.Set(sg > 0 ? x + 1 : x - 1, y, z, y > lugs[i, 2] ? OLV_L : OLV_D);
                    }
        // заклёпки вдоль стыков и по поясу
        int[][] rivets = { new[] { 9, 34, 38 }, new[] { -4, 34, 38 }, new[] { 20, 32, 38 }, new[] { 12, 31 }, new[] { -8, 36 } };
        for (int sg = 1; sg >= -1; sg -= 2)
            foreach (var rv in rivets)
                for (int j = 1; j < rv.Length; j++)
                {
                    int x = WallX(m, rv[j], rv[0], sg);
                    if (x != int.MinValue && ColorAt(m, x, rv[j], rv[0]) == OLV) m.Set(x, rv[j], rv[0], OLV_L);
                }
        // фланец маски на лбу: выступающая рамка с заклёпками
        for (int x = -8; x < 8; x++)
            for (int y = 29; y < 41; y++)
            {
                if (!(x == -8 || x == 7 || y == 29 || y == 40)) continue;
                for (int z = 27; z > 10; z--)
                    if (m.Has(x, y, z)) { m.Set(x, y, z + 1, ((x + y) % 3 + 3) % 3 == 0 ? OLV_L : OLV); break; }
            }
        // верхняя точка колонки (для люков на крыше)
        System.Func<int, int, int> topY = (x, z) =>
        {
            for (int y = 48; y > 27; y--) if (m.Has(x, y, z)) return y;
            return -1;
        };
        // две плиты крыши со швами (z 2..10) и болтовые накладки
        for (int z = 2; z < 11; z++)
            for (int x = -9; x < 10; x++)
                if (x == 0 || z == 2 || z == 10)
                    if (topY(x, z) == TOP - 1) m.Set(x, TOP - 1, z, OLV_D);
        foreach (int bx in new[] { 7, 2, -2, -7 })
            for (int dx = 0; dx < 2; dx++)
                for (int dz = 0; dz < 2; dz++)
                    if (topY(bx + dx, 11 + dz) == TOP - 1) m.Set(bx + dx, TOP - 1, 11 + dz, (dx + dz) % 2 == 0 ? OLV_D : OLV_L);
        m.CylY(0f, 15f, 2.6f, TOP, TOP + 2, OLV_D); m.CylY(0f, 15f, 1.6f, TOP + 2, TOP + 3, OLV_L);      // купол командирского люка
        m.CylY(-6f, 15.5f, 1.6f, TOP, TOP + 5, OLV_D); m.CylY(-6f, 15.5f, 1.3f, TOP + 5, TOP + 6, T26Design.STL);   // вытяжная труба
        for (int x = -9; x < 9; x++)                                                                      // низкое кольцо люка (правый борт)
            for (int z = 11; z < 20; z++)
            {
                float d = (float)Math.Sqrt((x + .5f - 5.5f) * (x + .5f - 5.5f) + (z + .5f - 15f) * (z + .5f - 15f));
                if (d >= 1.3f && d <= 2.4f) m.Set(x, TOP, z, OLV_D);
            }
        m.CylY(-3f, -3f, 1.9f, TOP, TOP + 2, OLV_D); m.CylY(-3f, -3f, 1.0f, TOP + 2, TOP + 3, OLV_L);     // задний люк-грибок
        m.CylY(-4f, 0f, 1.2f, TOP, TOP + 3, OLV_D);                                                     // колпачок рядом
        // краска башни ровная, как на чертеже (без крапа)
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА (ось на GunPivot)
    // цилиндр вдоль оси z с центром (cx,cy): радиус r, от z0 до z1 (не включая z1)
    static void CylZ(VoxelModel m, float cx, float cy, float r, int z0, int z1, int c)
    {
        int ri = (int)Math.Ceiling(r) + 1;
        for (int x = (int)Math.Floor(cx) - ri; x < (int)Math.Floor(cx) + ri; x++)
            for (int y = (int)Math.Floor(cy) - ri; y < (int)Math.Floor(cy) + ri; y++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy <= r * r)
                    for (int z = z0; z < z1; z++) m.Set(x, y, z, c);
            }
    }

    // маска как на чертеже: горизонтальный полуцилиндр с тёмными щёками, плоская лицевая плита
    // с болтами, обойма ствола, щель прицела, окошко, ступенчатый ствол и короб пулемёта слева-снизу
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D, BLK = T26Design.BLK;
        const float AX = 35f;

        for (int x = -7; x < 7; x++)
            for (int y = 30; y < 40; y++)
                for (int z = 20; z < 28; z++)
                {
                    float fy = y + 0.5f - 35f, fz = z + 0.5f - 23f;
                    if (fz > 0f && (fz / 5f) * (fz / 5f) + (fy / 4.8f) * (fy / 4.8f) > 1f) continue;
                    int c = OLV;
                    if (x == -7 || x == 6) c = OLV_D;
                    else if (x == -6 || x == 5) c = OLV_L;
                    m.Set(x, y, z, c);
                }
        m.Box(-4, 32, 27, 4, 39, 29, OLV);                         // плоская лицевая плита
        for (int x = -4; x < 4; x++) { m.Set(x, 38, 28, OLV_L); m.Set(x, 32, 28, OLV_D); }
        for (int y = 32; y < 39; y++) { m.Set(-4, y, 28, OLV_L); m.Set(3, y, 28, OLV_D); }
        m.Set(-4, 32, 29, OLV_L); m.Set(3, 32, 29, OLV_L);          // болты
        m.Set(-4, 38, 29, OLV_L); m.Set(3, 38, 29, OLV_L);
        m.Box(2, 33, 28, 3, 37, 29, BLK);                          // щель прицела
        m.Box(-3, 37, 28, -2, 38, 29, BLK);                        // окошко сверху
        CylZ(m, 0f, AX, 2.5f, 29, 30, OLV_D);                      // обойма ствола
        CylZ(m, 0f, AX, 2.0f, 29, 35, OLV);                        // толстая рубашка
        CylZ(m, 0f, AX, 2.0f, 34, 36, OLV_D);
        CylZ(m, 0f, 35.5f, 1.6f, 36, 41, OLV_D);                   // ступень
        CylZ(m, 0f, AX, 1.0f, 41, 51, OLV_D);                      // тонкий ствол
        CylZ(m, 0f, AX, 1.0f, 50, 51, BLK);
        m.Box(-4, 31, 27, -2, 33, 31, OLV_D); m.Set(-4, 31, 30, BLK);  // короб спаренного пулемёта
        return m;
    }

    // ------------------------------------------------------------------ КОЛЁСА
    // каток: резиновая шина, сплошной штампованный диск, кольцо и ступица с болтами
    public static VoxelModel BuildRoadDisc()
    {
        var m = new VoxelModel();
        float Rw = BigEdge;
        m.CylX(0f, 0f, Rw - 1.5f, Rw, -1, 2, T26Design.TRK);
        m.CylX(0f, 0f, 0f, Rw - 1.5f, 0, 2, T26Design.WHL);
        m.CylX(0f, 0f, 3.2f, 3.9f, 2, 3, T26Design.OLV_D);
        m.CylX(0f, 0f, 0f, 2.6f, 2, 3, T26Design.WHL);
        m.CylX(0f, 0f, 0f, 1.5f, 3, 4, T26Design.HUB);
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            m.Set(2, (int)Math.Floor(5.0 * Math.Sin(a)), (int)Math.Floor(5.0 * Math.Cos(a)), T26Design.HUB);
        }
        return m;
    }

    // ведущее колесо: диск с пятью круглыми отверстиями
    public static VoxelModel BuildSprocket()
    {
        var m = new VoxelModel();
        float Rw = SprocketEdge;
        m.CylX(0f, 0f, Rw - 1.2f, Rw, -1, 2, T26Design.TRK_L);
        int ri = (int)Math.Ceiling(Rw) + 1;
        for (int y = -ri; y < ri; y++)
            for (int z = -ri; z < ri; z++)
            {
                float py = y + 0.5f, pz = z + 0.5f;
                float d = (float)Math.Sqrt(py * py + pz * pz);
                if (d > Rw - 1.2f) continue;
                bool hole = false;
                for (int i = 0; i < 5; i++)
                {
                    double a = i * 2 * Math.PI / 5 + 0.3;
                    double hy = py - 3.4 * Math.Sin(a), hz = pz - 3.4 * Math.Cos(a);
                    if (Math.Sqrt(hy * hy + hz * hz) < 1.2) hole = true;
                }
                if (hole) continue;
                m.Set(0, y, z, T26Design.WHL); m.Set(1, y, z, T26Design.WHL);
            }
        m.CylX(0f, 0f, 0f, 2f, -1, 3, T26Design.WHL);
        m.CylX(0f, 0f, 0f, 1.2f, 3, 4, T26Design.HUB);
        return m;
    }

    public static void BuildPath(List<float> Z, List<float> Y, out int groundEndIdx)
    {
        BT2Design.BuildPathFor(CZ, CY, CR, Z, Y, out groundEndIdx);
    }
}
