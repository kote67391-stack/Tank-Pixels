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
    // ---- геометрия ходовой (по чертежу БТ-2 обр. 1932) ----
    public const float WheelX = 18f;        // центр колёс по X (правый борт; левый = -18)
    public const float TrackX = 19.5f;      // центр гусеницы по X

    // колёса с заднего на передний: маленькое ведущее, 4 больших катка (с неравными промежутками), маленькое направляющее
    public static readonly float[] CZ = { -48f, -30.7f, -14f, 10.3f, 31.1f, 48.5f };
    public static readonly float[] CY = { 12f, 8.8f, 8.8f, 8.8f, 8.8f, 12f };
    public static readonly float[] CR = { 5.2f, 8.3f, 8.3f, 8.3f, 8.3f, 5.2f };   // радиус центральной линии гусеницы
    public const float BigEdge = 7.8f, SmallEdge = 4.7f;

    // башня и пушка
    public static readonly Vector3 TurretPivot = new Vector3(0f, 25f, 6f);          // положение башни (в координатах корпуса)
    public static readonly Vector3 GunPivot = new Vector3(0f, 34f, 20f);            // ось ствола (в координатах корпуса)
    public const float MuzzleZ = 22f;                                               // дульный срез от оси ствола

    static int R(double v) { return (int)Math.Round(v, MidpointRounding.AwayFromZero); }

    // профиль нижнего корпуса: клиновидный нос (в плане V) и скошенная корма
    static int HalfW(int z) { return z > 34 ? Math.Max(4, 16 - R((z - 34) * 0.55)) : 16; }
    static int HullBot(int z)
    {
        if (z < -48) return 9 + R((-48 - z) * 0.9);
        if (z > 38) return 9 + R((z - 38) * 0.2);
        return 9;
    }
    static int HullTop(int z)
    {
        if (z < -48) return Math.Max(19 - R((-48 - z) * 0.7), HullBot(z) + 1);
        if (z > 36) return Math.Max(19 - R((z - 36) * 0.15), HullBot(z) + 1);
        return 19;
    }

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // нижний корпус: клиновидный нос, скошенная корма
        for (int z = -55; z <= 55; z++)
        {
            int hw = HalfW(z);
            m.Box(-hw, HullBot(z), z, hw, HullTop(z), z + 1, OLV);
        }
        // тёмные борта под крыльями
        for (int z = -50; z <= 33; z++)
        {
            m.Box(-16, 9, z, -14, 18, z + 1, OLV_D);
            m.Box(14, 9, z, 16, 18, z + 1, OLV_D);
        }
        // заклёпки по кромкам клина носа
        for (int z = 38; z <= 54; z += 2)
        {
            int hw = HalfW(z), top = HullTop(z);
            m.Set(-hw, top - 1, z, OLV_L);
            m.Set(hw - 1, top - 1, z, OLV_L);
        }

        // длинные плоские крылья; спереди широко разнесены и загнуты вверх
        for (int z = -52; z <= 58; z++)
        {
            int y0 = 19, y1 = 20, xo = 22;
            if (z > 46) { int lift = (z - 46) / 3; y0 += lift; y1 += lift; xo = 22 - R((z - 46) * 0.4); }
            if (z < -48) { y1 = 20 - R((-48 - z) * 0.5); y0 = y1 - 1; }
            m.Box(16, y0, z, xo, y1, z + 1, OLV);
            m.Box(-xo, y0, z, -16, y1, z + 1, OLV);
        }
        // кромка крыла светлее
        m.Box(21, 19, -50, 22, 20, 46, OLV_L);
        m.Box(-22, 19, -50, -21, 20, 46, OLV_L);

        // боевое отделение: бортовая коробка со скошенным лбом
        m.Box(-14, 19, -44, 14, 25, 14, OLV);
        for (int z = 14; z <= 24; z++)
        {
            int top = 25 - R((z - 14) * 0.5);
            if (top > 19) m.Box(-14, 19, z, 14, top, z + 1, OLV);
        }
        // моторное отделение чуть выше, корма скошена
        m.Box(-14, 25, -44, 14, 28, -28, OLV);
        for (int k = 1; k <= 4; k++)
        {
            int top = 28 - 2 * k;
            if (top > 19) m.Box(-14, 19, -44 - k, 14, top, -43 - k, OLV);
        }
        // швы и заклёпки по борту надстройки
        m.Box(-14, 22, -44, -13, 23, 14, OLV_D);
        m.Box(13, 22, -44, 14, 23, 14, OLV_D);
        for (int z = -42; z <= 12; z += 3)
        {
            m.Set(-14, 24, z, OLV_L); m.Set(13, 24, z, OLV_L);
            m.Set(-14, 20, z, OLV_L); m.Set(13, 20, z, OLV_L);
        }

        // люк механика на лобовом листе
        m.Box(-6, 19, 27, 6, 20, 35, OLV_L);
        m.CylY(0f, 31f, 2.5f, 20, 21, OLV_D);
        m.Box(-1, 20, 34, 1, 21, 35, T26Design.BLK);

        // радиатор: чёрная сетка с рамкой на моторной крыше
        m.Box(-13, 28, -40, 13, 29, -28, OLV_D);
        m.Box(-12, 28, -39, 12, 29, -29, T26Design.GRL);
        for (int z = -38; z <= -30; z += 2) m.Box(-12, 28, z, 12, 29, z + 1, T26Design.BLK);
        // большой круглый колпак на крыше
        m.CylY(0f, -15f, 3.5f, 25, 27, OLV_L);
        m.CylY(0f, -15f, 2.2f, 27, 28, T26Design.STL);
        // откидные люки на надстройке
        m.Box(3, 25, -26, 13, 26, -3, OLV_L);
        m.Box(-12, 25, -12, -5, 26, -5, OLV_L);
        m.CylY(-8.5f, -8.5f, 1.8f, 26, 27, T26Design.STL);
        // погон башни
        m.CylY(0f, 6f, 13f, 24, 25, OLV_D);
        // поручни на крыше
        m.Box(-13, 26, -27, -12, 27, -3, T26Design.STL);
        m.Box(12, 26, -27, 13, 27, -3, T26Design.STL);
        foreach (int pz in new[] { -27, -4 })
        {
            m.Box(-13, 25, pz, -12, 26, pz + 1, T26Design.STL);
            m.Box(12, 25, pz, 13, 26, pz + 1, T26Design.STL);
        }

        // фары по углам носа, буксирные крюки
        m.Box(7, 17, 43, 10, 19, 45, T26Design.LENS);
        m.Box(-10, 17, 43, -7, 19, 45, T26Design.LENS);
        m.Box(-5, 12, 55, -3, 14, 57, T26Design.RUST);
        m.Box(3, 12, 55, 5, 14, 57, T26Design.RUST);

        // глушитель - толстая труба поперёк кормы на скобах
        m.CylX(17f, -54f, 0f, 3.2f, -13, 13, T26Design.RUST);
        foreach (int bx in new[] { -10, 0, 10 })
            m.Box(bx - 1, 13, -58, bx + 1, 21, -56, OLV_D);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // низкая клёпаная башня: корма вертикальная, лоб скошен; сверху белая окраска
    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;
        for (int y = 25; y < 39; y++)
        {
            float s = y <= 30 ? 0f : (y - 30) * 0.3f;
            m.CylY(0f, 6f - s, 12f - s, y, y + 1, y >= 36 ? T26Design.WHT : OLV);
        }
        m.CylY(0f, 6f, 12.6f, 25, 26, OLV_D);                       // фланец у погона
        // два пояса заклёпок
        foreach (int ry in new[] { 27, 33 })
        {
            float s = ry <= 30 ? 0f : (ry - 30) * 0.3f;
            float rr = 12f - s - 0.6f, cz = 6f - s;
            for (int i = 0; i < 24; i++)
            {
                float a = i * 2f * (float)Math.PI / 24f;
                m.Set((int)Math.Floor(rr * Math.Sin(a)), ry, (int)Math.Floor(cz + rr * Math.Cos(a)), OLV_L);
            }
        }
        // люки на крыше: прямоугольный и круглый
        m.Box(1, 39, -3, 8, 40, 5, OLV);
        m.Box(1, 40, -3, 8, 41, -2, OLV_D);
        m.CylY(-5f, -1f, 2.3f, 39, 40, T26Design.STL);
        // курсовой пулемёт справа от орудия
        m.Box(7, 31, 11, 10, 35, 15, OLV_D);
        m.Box(8, 33, 15, 9, 34, 22, OLV_D);
        // смотровая щель
        m.Box(-9, 33, 10, -7, 34, 12, T26Design.BLK);

        T26Design.Weather(m, 0);
        // красная звезда на бортах башни
        string[] star = { "00100", "11111", "01110", "01110", "11011" };
        m.Recolor((p, c) =>
        {
            if (c != OLV) return -1;
            if (p.z < 3 || p.z > 7 || p.y < 30 || p.y > 34) return -1;
            if (Math.Abs(p.x + 0.5f) < 9.6f) return -1;
            return star[34 - p.y][p.z - 3] == '1' ? T26Design.RED : -1;
        });
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        m.Box(-4, 31, 14, 4, 37, 23, T26Design.OLV_D);                     // маска орудия
        m.Box(-4, 36, 14, 4, 37, 23, T26Design.OLV);
        m.Box(-2, 32, 23, 2, 36, 28, T26Design.OLV);                       // кожух
        m.Box(-1, 33, 28, 1, 35, 40, T26Design.OLV_D);                     // тонкий ствол
        m.Box(-1, 33, 40, 1, 35, 42, T26Design.BLK);                       // дульный срез
        return m;
    }

    // ------------------------------------------------------------------ КОЛЁСА
    // большой каток: тёмная резиновая шина, 8 спиц, ступица
    public static VoxelModel BuildBigWheel()
    {
        var m = new VoxelModel();
        float Rw = BigEdge;
        m.CylX(0f, 0f, Rw - 2.2f, Rw, -1, 2, T26Design.TIRE);              // шина
        m.CylX(0f, 0f, Rw - 3.2f, Rw - 2.2f, 0, 2, T26Design.WHL);         // обод
        int ri = (int)Math.Ceiling(Rw) + 1;
        for (int y = -ri; y < ri; y++)
            for (int z = -ri; z < ri; z++)
            {
                float py = y + 0.5f, pz = z + 0.5f;
                float d = (float)Math.Sqrt(py * py + pz * pz);
                if (d < 1.5f || d > Rw - 3f) continue;
                for (int sp = 0; sp < 8; sp++)
                {
                    float ang = sp * (float)Math.PI / 4f + 0.2f;
                    float dy = (float)Math.Sin(ang), dz = (float)Math.Cos(ang);
                    float along = py * dy + pz * dz;
                    float perp = Math.Abs(py * dz - pz * dy);
                    if (along > 0f && perp <= 0.9f) { m.Set(0, y, z, T26Design.WHL); m.Set(1, y, z, T26Design.WHL); }
                }
            }
        m.CylX(0f, 0f, 0f, 2.6f, -1, 2, T26Design.WHL);                    // ступица
        m.CylX(0f, 0f, 0f, 1.6f, 2, 3, T26Design.HUB);                     // колпак
        return m;
    }

    // ------------------------------------------------------------------ ГУСЕНИЦА
    // Контур вокруг всех колёс (выпуклая оболочка): сверху прямая от переднего колеса к заднему,
    // снизу по большим каткам по земле, спереди и сзади гусеница поднимается к маленьким колёсам.
    public static void BuildPath(List<float> Z, List<float> Y, out int groundEndIdx)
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
        if (variant == 1)
            return new[]
            {
                Z(-1, 0, 0f, 14f, 2f, 32f, 10f, 112f),          // нижний корпус
                Z(-1, 0, 0f, 22f, -7f, 28f, 6f, 42f),           // боевое отделение
                Z(4, 0, 0f, 23.5f, -38f, 28f, 9f, 20f),         // двигатель сзади
                Z(3, 0, -11.5f, 22f, -8f, 5f, 6f, 36f),         // боеукладка: борта надстройки
                Z(3, 0, 11.5f, 22f, -8f, 5f, 6f, 36f),
                Z(0, 0, -19.5f, 9f, 0.3f, 5f, 18f, 108f),       // гусеницы
                Z(0, 0, 19.5f, 9f, 0.3f, 5f, 18f, 108f),
                Z(2, 1, 0f, 7f, 2f, 24f, 14f, 28f),             // башня
                Z(1, 2, 0f, 0f, 11f, 5f, 5f, 22f),              // пушка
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
        if (variant == 1) { center = new Vector3(0f, 21f, 1f); size = new Vector3(46f, 42f, 118f); }
        else { center = new Vector3(0f, 23f, 0f); size = new Vector3(48f, 46f, 90f); }
    }

    // твёрдый остов обломка (в нём снаряды застревают, его можно таранить)
    public static void Solids(int variant, out Vector3[] centers, out Vector3[] sizes)
    {
        if (variant == 1)
        {
            centers = new[] { new Vector3(0f, 14f, 2f), new Vector3(0f, 22f, -7f), new Vector3(0f, 23.5f, -38f), new Vector3(-19.5f, 9f, 0.3f), new Vector3(19.5f, 9f, 0.3f) };
            sizes = new[] { new Vector3(32f, 10f, 112f), new Vector3(28f, 6f, 42f), new Vector3(28f, 9f, 20f), new Vector3(5f, 18f, 108f), new Vector3(5f, 18f, 108f) };
            return;
        }
        centers = new[] { new Vector3(0f, 15f, 11f), new Vector3(0f, 26.5f, 1.5f), new Vector3(0f, 18f, -26.5f), new Vector3(-22f, 12.5f, 0f), new Vector3(22f, 12.5f, 0f) };
        sizes = new[] { new Vector3(38f, 14f, 48f), new Vector3(24f, 9f, 29f), new Vector3(38f, 20f, 27f), new Vector3(6f, 25f, 92f), new Vector3(6f, 25f, 92f) };
    }

    // коробка башни (в её локальных координатах)
    public static void TurretBox(int variant, out Vector3 center, out Vector3 size)
    {
        if (variant == 1) { center = new Vector3(0f, 7f, 2f); size = new Vector3(24f, 14f, 28f); }
        else { center = new Vector3(0f, 6.5f, -5f); size = new Vector3(28f, 13f, 40f); }
    }
}
