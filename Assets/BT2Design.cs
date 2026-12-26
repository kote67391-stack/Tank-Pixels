// ============================================================================
//  BT2Design.cs - вексельный танк БТ-2 (второй играбельный танк) и раскладка зон для обоих танков.
//  T26Tank.variant: 0 = Т-26, 1 = БТ-2. Всё остальное (броня, модули, ремонт, звуки)
//  работает у БТ-2 точно так же, как у Т-26.
//  Координаты в "вокселях" (1 воксель = voxelSize метров), z вперёд, x вправо, y вверх.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;

public static class BT2Design
{
    // ---- геометрия ходовой (замерена по чертежу БТ-2 обр. 1932; 1 воксель = 0.05 м) ----
    public const float WheelX = 19.5f;        // центр колёс по X (правый борт; левый = -18)
    public const float TrackX = 19.5f;      // центр гусеницы по X

    // колёса с заднего на передний: ведущее, 4 больших катка (неравные промежутки), направляющее
    public static readonly float[] CZ = { -49.5f, -31.9f, -14.7f, 8.8f, 30.5f, 48.8f };
    public static readonly float[] CY = { 11.3f, 8.5f, 8.5f, 8.5f, 8.5f, 12f };
    public static readonly float[] CR = { 5.5f, 8f, 8f, 8f, 8f, 5f };            // радиус центральной линии гусеницы
    public const float BigEdge = 7.5f, SmallEdge = 4.8f;

    // башня и пушка
    public static readonly Vector3 TurretPivot = new Vector3(0f, 29f, 9.5f);        // положение башни (в координатах корпуса)
    public static readonly Vector3 GunPivot = new Vector3(0f, 35f, 22f);            // ось ствола (в координатах корпуса)
    public const float MuzzleZ = 20f;                                               // дульный срез от оси ствола

    static int R(double v) { return (int)Math.Round(v, MidpointRounding.AwayFromZero); }

    // ---- профиль бортов-крыльев (высота полки, низ стенки, внутренний край) ----
    static int SlabTop(int z)
    {
        if (z > 22) return 24 - R((z - 22) * 0.1);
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
    static int InnerX(int z)
    {
        if (z >= 46) return 9;
        if (z >= 29) return R(9.4 + (46.4 - z) * 0.16);
        return R(12.2 + (29 - z) * 0.4);
    }
    static int HwS(int z) { return z <= 22 ? 15 : 15 - R((z - 22) * 0.5); }

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // тёмная начинка за колёсами
        for (int z = -50; z < 34; z++) m.Box(-17, 11, z, 17, 22, z + 1, T26Design.TRK);

        // борта-крылья: тёмная стенка снаружи (закрывает верх катков) + полка сверху
        int[] rim = { 0, 1, 1, 2, 3 };
        for (int z = -56; z < 56; z++)
        {
            int top = SlabTop(z), bot = SlabBot(z);
            int xi = z > 22 ? InnerX(z) : 15;
            if (z < -50) xi = 15;
            int xo = z >= 51 ? 22 - rim[z - 51] : 22;
            m.Box(xi, top - 2, z, xo, top, z + 1, OLV);
            m.Box(-xo, top - 2, z, -xi, top, z + 1, OLV);
            m.Box(20, bot, z, xo, top - 2, z + 1, OLV_D);
            m.Box(-xo, bot, z, -20, top - 2, z + 1, OLV_D);
            if (z >= 54 || z <= -55)
            {
                m.Box(xi, top - 2, z, xo, top - 1, z + 1, OLV_L);
                m.Box(-xo, top - 2, z, -xi, top - 1, z + 1, OLV_L);
            }
        }
        // кромка полки светлее
        for (int z = -50; z < 50; z++)
        {
            int t = SlabTop(z);
            m.Set(21, t - 1, z, OLV_L); m.Set(-22, t - 1, z, OLV_L);
        }
        // пол между передними крыльями
        for (int z = 33; z < 47; z++)
        {
            int xi = InnerX(z);
            m.Box(-xi, 12, z, xi, 14, z + 1, OLV_D);
        }
        // клин носа (в плане V) с заклёпками по кромкам
        for (int z = 33; z < 48; z++)
        {
            int hw = Math.Max(4, R(10.1 - (z - 33) * 0.42));
            int top = 24 - R((z - 33) * 0.55);
            m.Box(-hw, 12, z, hw, top, z + 1, OLV);
            m.Set(-hw, top - 1, z, OLV_L); m.Set(hw - 1, top - 1, z, OLV_L);
        }
        m.Box(-4, 13, 48, -2, 15, 50, T26Design.RUST); m.Box(2, 13, 48, 4, 15, 50, T26Design.RUST);   // буксирные крюки
        m.Box(7, 17, 40, 10, 19, 42, T26Design.LENS); m.Box(-10, 17, 40, -7, 19, 42, T26Design.LENS); // фары

        // корма и скобы
        m.Box(-15, 14, -52, 15, 24, -42, OLV);
        foreach (int x0 in new[] { 9, 6, 2, -3, -9 }) m.Box(x0, 15, -56, x0 + 2, 22, -52, OLV_D);

        // рубка: в плане клин спереди, лоб слегка наклонён, моторная крыша
        for (int y = 24; y < 29; y++)
        {
            int zm = 32 - R((y - 24) * 0.4);
            for (int z = -42; z < zm; z++)
            {
                int hw = HwS(z);
                if (y == 28 && z >= -28 && z <= -3)
                {
                    m.Box(-hw, y, z, -8, y + 1, z + 1, OLV);
                    m.Box(8, y, z, hw, y + 1, z + 1, OLV);
                }
                else m.Box(-hw, y, z, hw, y + 1, z + 1, OLV);
            }
        }
        for (int z = -40; z <= 30; z += 4)
        {
            int hw = HwS(z);
            m.Set(-hw, 26, z, OLV_L); m.Set(hw - 1, 26, z, OLV_L);
        }
        for (int z = -28; z < -3; z++) { m.Set(8, 28, z, OLV_D); m.Set(-9, 28, z, OLV_D); }
        // лобовая плита с люком механика
        m.Box(-7, 28, 27, 6, 29, 31, OLV_L);
        m.Set(-4, 28, 29, T26Design.STL); m.Set(3, 28, 29, T26Design.STL);
        // радиатор: чёрная сетка в рамке, задняя кромка
        m.Box(-12, 28, -42, 12, 29, -29, OLV_D);
        m.Box(-11, 28, -41, 11, 29, -30, T26Design.GRL);
        for (int z = -41; z < -30; z += 2) m.Box(-11, 28, z, 11, 29, z + 1, T26Design.BLK);
        m.Box(0, 28, -41, 1, 29, -30, OLV_D);
        m.Box(-13, 29, -43, 13, 31, -41, OLV);
        // круглый колпак на крыше
        m.CylY(0f, -15.1f, 3.2f, 28, 30, OLV_L);
        m.CylY(0f, -15.1f, 2f, 30, 31, T26Design.STL);
        // поручни
        foreach (int sx in new[] { -14, 13 })
        {
            m.Box(sx, 30, -28, sx + 1, 31, -3, T26Design.STL);
            foreach (int pz in new[] { -28, -16, -4 }) m.Box(sx, 29, pz, sx + 1, 30, pz + 1, T26Design.STL);
        }
        // глушитель поперёк кормы
        m.CylX(22.5f, -46.3f, 0f, 4.2f, -14, 14, T26Design.RUST);
        foreach (int bx in new[] { -10, 0, 10 }) m.Box(bx - 1, 20, -50, bx + 1, 28, -49, OLV_D);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // цилиндр R=11.6 (диаметр как на чертеже), корма вертикальная, лоб со скошенной крышей, верх белый
    const float TR = 11.6f, TCZ = 9.5f;
    static int TurTop(int z) { return z > 13 ? 41 - R((z - 13) * 0.3) : 41; }

    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_D = T26Design.OLV_D;
        for (int x = -13; x < 13; x++)
            for (int z = -4; z < 24; z++)
            {
                float dx = x + 0.5f, dz = z + 0.5f - TCZ;
                if (dx * dx + dz * dz > TR * TR) continue;
                int yt = TurTop(z);
                for (int y = 29; y < yt; y++)
                {
                    bool white = y >= 37 || (z > 14 && y >= 35);
                    m.Set(x, y, z, white ? T26Design.WHT : OLV);
                }
            }
        m.CylY(0f, TCZ, 12.2f, 29, 30, OLV_D);                       // фланец у погона
        // три пояса заклёпок
        foreach (int ry in new[] { 31, 34, 39 })
        {
            float rr = TR - 0.4f;
            for (int i = 0; i < 36; i++)
            {
                float a = i * 2f * (float)Math.PI / 36f;
                int x = (int)Math.Floor(rr * Math.Sin(a)), z = (int)Math.Floor(TCZ + rr * Math.Cos(a));
                if (m.Has(x, ry, z)) m.Set(x, ry, z, OLV_D);
            }
        }
        // верхняя точка колонки (для рисунка люков на крыше)
        System.Func<int, int, int> topY = (x, z) =>
        {
            for (int y = 45; y > 28; y--) if (m.Has(x, y, z)) return y;
            return -1;
        };
        // прямоугольный люк (рамка) и круглый люк слева-спереди
        for (int x = -2; x < 8; x++)
            for (int z = -2; z < 10; z++)
                if (x == -2 || x == 7 || z == -2 || z == 9) { int y = topY(x, z); if (y >= 0) m.Set(x, y, z, OLV_D); }
        for (int x = -12; x < 2; x++)
            for (int z = 8; z < 22; z++)
            {
                double d = Math.Sqrt((x + 0.5 + 6.6) * (x + 0.5 + 6.6) + (z + 0.5 - 15.0) * (z + 0.5 - 15.0));
                if (d >= 2.0 && d <= 2.8) { int y = topY(x, z); if (y >= 0) m.Set(x, y, z, OLV_D); }
            }
        // курсовой пулемёт справа от орудия
        m.Box(7, 32, 17, 10, 35, 19, OLV_D);
        m.Box(8, 33, 19, 9, 34, 27, OLV_D);

        T26Design.Weather(m, 0);
        // красные звёзды на бортах башни
        string[] star = { "00100", "11111", "01110", "01110", "11011" };
        m.Recolor((p, c) =>
        {
            if (p.z < 2 || p.z > 6 || p.y < 36 || p.y > 40) return -1;
            if (Math.Abs(p.x + 0.5f) < 9.4f) return -1;
            return star[40 - p.y][p.z - 2] == '1' ? T26Design.RED : -1;
        });
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА (ось на GunPivot)
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        m.Box(-3, 32, 19, 3, 37, 26, T26Design.OLV_D);                     // маска орудия
        m.Box(-3, 36, 19, 3, 37, 26, T26Design.OLV);
        m.Box(-2, 33, 26, 2, 37, 28, T26Design.OLV);                       // кожух
        m.Box(-1, 34, 28, 1, 36, 41, T26Design.OLV_D);                     // тонкий ствол
        m.Box(-1, 34, 41, 1, 36, 42, T26Design.BLK);                       // дульный срез
        return m;
    }

    // ------------------------------------------------------------------ КОЛЁСА
    // большой каток: резиновая шина, тонкий обод, 6 тонких спиц (между ними просвет), ступица с колпаком
    public static VoxelModel BuildBigWheel()
    {
        var m = new VoxelModel();
        float Rw = BigEdge;
        m.CylX(0f, 0f, Rw - 1.5f, Rw, -1, 2, T26Design.TRK_L);              // шина
        m.CylX(0f, 0f, Rw - 2.4f, Rw - 1.5f, 0, 2, T26Design.WHL);          // обод
        int ri = (int)Math.Ceiling(Rw) + 1;
        for (int y = -ri; y < ri; y++)
            for (int z = -ri; z < ri; z++)
            {
                float py = y + 0.5f, pz = z + 0.5f;
                float d = (float)Math.Sqrt(py * py + pz * pz);
                if (d < 1.5f || d > Rw - 2.3f) continue;
                for (int sp = 0; sp < 6; sp++)
                {
                    float ang = sp * (float)Math.PI / 3f + 0.2f;
                    float dy = (float)Math.Sin(ang), dz = (float)Math.Cos(ang);
                    if (py * dy + pz * dz > 0f && Math.Abs(py * dz - pz * dy) <= 0.6f) { m.Set(0, y, z, T26Design.WHL); m.Set(1, y, z, T26Design.WHL); }
                }
            }
        m.CylX(0f, 0f, 0f, 2.2f, -1, 3, T26Design.WHL);
        m.CylX(0f, 0f, 0f, 1.4f, 3, 4, T26Design.HUB);
        return m;
    }

    // ------------------------------------------------------------------ ГУСЕНИЦА
    // Контур вокруг всех колёс (выпуклая оболочка): сверху прямая от переднего колеса к заднему,
    // снизу по большим каткам по земле, спереди и сзади гусеница поднимается к маленьким колёсам.
    public static void BuildPath(List<float> Z, List<float> Y, out int groundEndIdx)
    {
        BuildPathFor(CZ, CY, CR, Z, Y, out groundEndIdx);
    }

    public static void BuildPathFor(float[] CZ, float[] CY, float[] CR, List<float> Z, List<float> Y, out int groundEndIdx)
    {
        int n = CZ.Length;
        float twoPi = 2f * (float)Math.PI;
        Z.Add(CZ[n - 1]); Y.Add(CY[n - 1] + CR[n - 1]);    // p1: верх переднего колеса
        Z.Add(CZ[0]); Y.Add(CY[0] + CR[0]);                // p2: верх заднего колеса

        float[] a = new float[n - 1];
        for (int i = 0; i < n - 1; i++)
        {
            float dz = CZ[i + 1] - CZ[i], dy = CY[i + 1] - CY[i];
            float L = (float)Math.Sqrt(dz * dz + dy * dy);
            a[i] = (float)Math.Atan2(dy, dz) - (float)Math.Acos((CR[i] - CR[i + 1]) / L);
        }

        groundEndIdx = 0;
        float cur = (float)Math.PI * 0.5f;
        for (int i = 0; i < n; i++)
        {
            float a1 = i < n - 1 ? a[i] : (float)Math.PI * 0.5f + twoPi;
            while (a1 < cur - 1e-5f) a1 += twoPi;
            if (i == n - 1) groundEndIdx = Z.Count;
            if (a1 - cur > 1e-4f) AddArc(Z, Y, CZ[i], CY[i], CR[i], cur, a1);
            else { Z.Add(CZ[i] + CR[i] * (float)Math.Cos(a1)); Y.Add(CY[i] + CR[i] * (float)Math.Sin(a1)); }
            cur = a1;
        }
    }

    static void AddArc(List<float> Z, List<float> Y, float cz, float cy, float r, float a0, float a1)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(a1 - a0) * r / 0.5f));
        for (int i = 0; i <= steps; i++)
        {
            float t = a0 + (a1 - a0) * i / steps;
            Z.Add(cz + r * (float)Math.Cos(t));
            Y.Add(cy + r * (float)Math.Sin(t));
        }
    }
}

// ============================================================================
//  Раскладка зон попадания и твёрдых коробок: отдельно для каждого танка
// ============================================================================
public static class T26Layout
{
    // owner: 0 = корпус (корень танка), 1 = башня, 2 = пушка. mod: индексы модулей T26Health
    // (-1 корпус, 0 гусеницы, 1 пушка, 2 башня, 3 боеукладка, 4 двигатель)
    public struct ZoneDef { public int mod, owner; public Vector3 center, size; }

    static ZoneDef Z(int mod, int owner, float cx, float cy, float cz, float sx, float sy, float sz)
    {
        return new ZoneDef { mod = mod, owner = owner, center = new Vector3(cx, cy, cz), size = new Vector3(sx, sy, sz) };
    }

    public static ZoneDef[] Zones(int variant)
    {
        if (variant == 4)   // Т-50: шире и ниже БТ
            return new[]
            {
                Z(-1, 0, 0f, 15f, 0f, 35f, 12f, 96f),           // нижний корпус
                Z(-1, 0, -21.5f, 20.5f, 0f, 9f, 4f, 100f),      // крылья
                Z(-1, 0, 21.5f, 20.5f, 0f, 9f, 4f, 100f),
                Z(-1, 0, 0f, 25f, 3f, 34f, 8f, 72f),            // боевое отделение и лоб
                Z(4, 0, 0f, 25f, -33f, 32f, 9f, 24f),           // двигатель сзади
                Z(3, 0, -12.5f, 25f, -4f, 8f, 7f, 34f),         // боеукладка: борта надстройки
                Z(3, 0, 12.5f, 25f, -4f, 8f, 7f, 34f),
                Z(0, 0, -22.5f, 9.5f, 0.5f, 7f, 19f, 96f),      // гусеницы
                Z(0, 0, 22.5f, 9.5f, 0.5f, 7f, 19f, 96f),
                Z(2, 1, 0f, 8f, 2f, 34f, 16f, 37f),             // башня (локально от погона)
                Z(1, 2, 0f, 0f, 14f, 16f, 9f, 28f),             // пушка (локально от оси)
            };
        if (variant >= 1)
            return new[]
            {
                Z(-1, 0, 0f, 16.5f, 0f, 30f, 11f, 104f),        // нижний корпус
                Z(-1, 0, -18.5f, 21f, -2f, 7f, 6f, 102f),       // борта-крылья
                Z(-1, 0, 18.5f, 21f, -2f, 7f, 6f, 102f),
                Z(-1, 0, 0f, 26.5f, 2f, 30f, 5f, 60f),          // боевое отделение
                Z(4, 0, 0f, 26f, -39f, 30f, 8f, 22f),           // двигатель сзади
                Z(3, 0, -11.5f, 26.5f, -8f, 7f, 5f, 36f),       // боеукладка: борта надстройки
                Z(3, 0, 11.5f, 26.5f, -8f, 7f, 5f, 36f),
                Z(0, 0, -19.5f, 9f, 0.3f, 5f, 18f, 108f),       // гусеницы
                Z(0, 0, 19.5f, 9f, 0.3f, 5f, 18f, 108f),
                variant == 3 ? Z(2, 1, 0f, 7f, -3.5f, 31f, 14f, 38f) :
                variant == 2 ? Z(2, 1, 0f, 6.5f, 1.9f, 27f, 13f, 38.5f) : Z(2, 1, 0f, 6.2f, 2f, 24f, 12.5f, 27.5f),   // башня (локально от погона)
                variant == 3 ? Z(1, 2, 0f, 0f, 13f, 18f, 10f, 34f) :
                variant == 2 ? Z(1, 2, 0f, 0f, 10.5f, 14f, 9f, 29f) : Z(1, 2, 0f, 0f, 10f, 6f, 6f, 22f),                // пушка (локально от оси)
            };
        return new[]
        {
            Z(-1, 0, 0f, 15f, 11f, 38f, 14f, 48f),
            Z(-1, 0, 0f, 26.5f, 1.5f, 24f, 9f, 29f),
            Z(4, 0, 0f, 18f, -26.5f, 38f, 20f, 27f),
            Z(3, 0, -15.5f, 26.5f, 1.5f, 7f, 9f, 29f),
            Z(3, 0, 15.5f, 26.5f, 1.5f, 7f, 9f, 29f),
            Z(0, 0, -22f, 12.5f, 0f, 6f, 25f, 92f),
            Z(0, 0, 22f, 12.5f, 0f, 6f, 25f, 92f),
            Z(2, 1, 0f, 6.5f, -5f, 28f, 13f, 40f),
            Z(1, 2, 0f, 0f, 13f, 8f, 8f, 26f),
        };
    }

    // общая коробка вокруг танка (столкновения с другими танками и обломками)
    public static void Body(int variant, out Vector3 center, out Vector3 size)
    {
        if (variant == 4) { center = new Vector3(0f, 22.5f, 0f); size = new Vector3(52f, 45f, 106f); return; }
        if (variant >= 1) { center = new Vector3(0f, 21.5f, 0f); size = new Vector3(46f, 43f, 114f); }
        else { center = new Vector3(0f, 23f, 0f); size = new Vector3(48f, 46f, 90f); }
    }

    // твёрдый остов обломка (в нём снаряды застревают, его можно таранить)
    public static void Solids(int variant, out Vector3[] centers, out Vector3[] sizes)
    {
        if (variant == 4)
        {
            centers = new[] { new Vector3(0f, 16f, 0f), new Vector3(0f, 25.5f, -4f), new Vector3(0f, 25f, -33f), new Vector3(-22.5f, 9.5f, 0.5f), new Vector3(22.5f, 9.5f, 0.5f) };
            sizes = new[] { new Vector3(50f, 11f, 100f), new Vector3(34f, 7f, 50f), new Vector3(32f, 9f, 22f), new Vector3(7f, 19f, 96f), new Vector3(7f, 19f, 96f) };
            return;
        }
        if (variant >= 1)
        {
            centers = new[] { new Vector3(0f, 17.5f, 0f), new Vector3(0f, 26.5f, -4f), new Vector3(0f, 26f, -39f), new Vector3(-19.5f, 9f, 0.3f), new Vector3(19.5f, 9f, 0.3f) };
            sizes = new[] { new Vector3(44f, 13f, 108f), new Vector3(30f, 5f, 64f), new Vector3(30f, 8f, 22f), new Vector3(5f, 18f, 108f), new Vector3(5f, 18f, 108f) };
            return;
        }
        centers = new[] { new Vector3(0f, 15f, 11f), new Vector3(0f, 26.5f, 1.5f), new Vector3(0f, 18f, -26.5f), new Vector3(-22f, 12.5f, 0f), new Vector3(22f, 12.5f, 0f) };
        sizes = new[] { new Vector3(38f, 14f, 48f), new Vector3(24f, 9f, 29f), new Vector3(38f, 20f, 27f), new Vector3(6f, 25f, 92f), new Vector3(6f, 25f, 92f) };
    }

    // коробка башни (в её локальных координатах)
    public static void TurretBox(int variant, out Vector3 center, out Vector3 size)
    {
        if (variant == 4) { center = new Vector3(0f, 8f, 2f); size = new Vector3(34f, 16f, 37f); }
        else if (variant == 3) { center = new Vector3(0f, 7f, -3.5f); size = new Vector3(31f, 14f, 38f); }
        else if (variant == 2) { center = new Vector3(0f, 6.5f, 1.9f); size = new Vector3(27f, 13f, 38.5f); }
        else if (variant == 1) { center = new Vector3(0f, 6.2f, 2f); size = new Vector3(24f, 12.5f, 27.5f); }
        else { center = new Vector3(0f, 6.5f, -5f); size = new Vector3(28f, 13f, 40f); }
    }
}
