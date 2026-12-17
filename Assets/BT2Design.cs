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
    // ---- геометрия ходовой ----
    public const float WheelX = 18f;        // центр колёс по X (правый борт; левый = -18)
    public const float TrackX = 19.5f;      // центр гусеницы по X

    // катки (с заднего на передний): ведущее колесо (сзади), 4 больших катка, направляющее (спереди)
    public static readonly float[] CZ = { -47f, -32.4f, -14.8f, 8.8f, 30.7f, 47f };
    public static readonly float[] CY = { 10.5f, 8f, 8f, 8f, 8f, 10.5f };
    public static readonly float[] CR = { 5.5f, 7.5f, 7.5f, 7.5f, 7.5f, 5.5f };   // радиус центральной линии гусеницы
    public const float BigEdge = 7f, SmallEdge = 5f;

    // башня и пушка
    public static readonly Vector3 TurretPivot = new Vector3(0f, 28f, 9f);          // положение башни (в координатах корпуса)
    public static readonly Vector3 GunPivot = new Vector3(0f, 34f, 20f);            // ось ствола (в координатах корпуса)
    public const float MuzzleZ = 20.5f;                                             // дульный срез от оси ствола

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // нижний корпус: скошенный нос и корма
        for (int z = -55; z <= 55; z++)
        {
            int top = 21, bot = 9;
            if (z > 30) top = 21 - (int)Math.Round((z - 30) * 0.22);
            if (z > 38) bot = 9 + (int)Math.Round((z - 38) * 0.30);
            if (z < -48) { top = 21 - (int)Math.Round((-48 - z) * 0.7); bot = 9 + (int)Math.Round((-48 - z) * 0.9); }
            if (top <= bot) top = bot + 1;
            m.Box(-16, bot, z, 16, top, z + 1, OLV);
        }
        // тёмные борта под крыльями
        for (int z = -50; z <= 36; z++)
        {
            m.Box(-16, 9, z, -14, 20, z + 1, OLV_D);
            m.Box(14, 9, z, 16, 20, z + 1, OLV_D);
        }

        // крылья над гусеницами
        for (int z = -52; z <= 52; z++)
        {
            int top = 22;
            if (z > 30) top = 22 - (int)Math.Round((z - 30) * 0.22);
            if (z < -48) top = 22 - (int)Math.Round((-48 - z) * 0.7);
            int bot = top - 2;
            if (z > 30 || z < -48) bot = top - 1;
            m.Box(16, bot, z, 22, top, z + 1, OLV);
            m.Box(-22, bot, z, -16, top, z + 1, OLV);
        }
        // кромка крыла светлее
        m.Box(21, 21, -50, 22, 22, 30, OLV_L);
        m.Box(-22, 21, -50, -21, 22, 30, OLV_L);

        // боевое отделение: бортовая коробка со скошенным лбом и кормой
        m.Box(-14, 21, -41, 14, 27, 21, OLV);
        for (int z = 21; z <= 29; z++)
        {
            int top = 27 - (int)Math.Round((z - 21) * 5.0 / 9.0);
            if (top > 21) m.Box(-14, 21, z, 14, top, z + 1, OLV);
        }
        for (int z = -46; z < -41; z++)
        {
            int top = 27 - (int)Math.Round((-41 - z) * 1.0);
            if (top > 21) m.Box(-14, 21, z, 14, top, z + 1, OLV);
        }
        // швы / ребро по борту надстройки
        m.Box(-14, 24, -41, -13, 25, 21, OLV_D);
        m.Box(13, 24, -41, 14, 25, 21, OLV_D);

        // моторная решётка и воздухозаборник сзади
        m.Box(-9, 27, -41, 9, 30, -29, OLV_D);
        m.Box(-8, 30, -40, 8, 31, -30, T26Design.GRL);
        // люк / вентиляционный патрубок на крыше
        m.CylY(0f, -16f, 3.5f, 27, 30, OLV_L);
        m.CylY(0f, -16f, 2.2f, 30, 31, T26Design.STL);
        // погон башни
        m.CylY(0f, 9f, 12.5f, 27, 28, OLV_D);
        // поручень на крыше
        m.Box(-12, 28, -28, -11, 29, -2, T26Design.STL);
        m.Box(11, 28, -28, 12, 29, -2, T26Design.STL);
        m.Box(-12, 28, -28, 12, 29, -27, T26Design.STL);
        m.Box(-12, 28, -3, 12, 29, -2, T26Design.STL);

        // фара и буксирные крюки спереди, глушитель сзади
        m.Box(9, 18, 44, 12, 20, 46, T26Design.LENS);
        m.Box(-12, 18, 44, -9, 20, 46, T26Design.LENS);
        m.Box(-8, 13, 56, -5, 16, 58, T26Design.RUST);
        m.Box(5, 13, 56, 8, 16, 58, T26Design.RUST);
        m.Box(-7, 18, -58, -2, 24, -54, T26Design.BLK);
        m.Box(2, 18, -58, 7, 24, -54, T26Design.BLK);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ (цилиндрическая, как на фотке)
    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;
        m.CylY(0f, 9f, 11.5f, 28, 34, OLV);
        m.CylY(0f, 9f, 10.8f, 34, 39, OLV);
        m.CylY(0f, 9f, 10f, 39, 40, OLV_L);
        // пояс-заклёпки в основании башни
        m.CylY(0f, 9f, 11.9f, 28, 29, OLV_D);
        // броневая коробка орудия (мантия)
        m.Box(-5, 30, 19, 5, 37, 23, OLV_D);
        m.Box(-5, 36, 19, 5, 37, 22, OLV);
        // люк
        m.CylY(-3f, 6f, 2.6f, 40, 41, T26Design.STL);
        // смотровые щели
        m.Box(-6, 34, 20, -4, 35, 21, T26Design.BLK);
        m.Box(4, 34, 20, 6, 35, 21, T26Design.BLK);
        // белый номер на борту (цифра "5")
        m.Box(10, 33, 8, 11, 34, 11, T26Design.WHT);
        m.Box(10, 34, 8, 11, 35, 9, T26Design.WHT);
        m.Box(10, 35, 8, 11, 36, 11, T26Design.WHT);
        m.Box(10, 36, 10, 11, 37, 11, T26Design.WHT);
        m.Box(10, 37, 8, 11, 38, 11, T26Design.WHT);
        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        m.Box(-3, 32, 20, 3, 36, 23, T26Design.OLV);                       // обойма в мантии
        m.Box(-1, 33, 23, 1, 35, 38, T26Design.OLV_D);                     // ствол
        m.Box(-1, 33, 38, 1, 35, 40, T26Design.BLK);                       // дульный срез
        m.Box(-2, 32, 30, 2, 36, 31, T26Design.OLV_D);                     // утолщение ствола
        return m;
    }

    // ------------------------------------------------------------------ КОЛЁСА
    public static VoxelModel BuildBigWheel()
    {
        var m = new VoxelModel();
        m.CylX(0f, 0f, BigEdge - 1.7f, BigEdge, -1, 2, T26Design.TIRE);   // резина
        m.CylX(0f, 0f, 0f, BigEdge - 1.7f, 0, 2, T26Design.WHL);           // диск
        m.CylX(0f, 0f, 0f, 2.4f, 2, 3, T26Design.HUB);                     // ступица
        // болты на диске
        for (int i = 0; i < 6; i++)
        {
            float a = i * (float)Math.PI / 3f;
            int py = (int)Math.Floor(Math.Sin(a) * 3.8), pz = (int)Math.Floor(Math.Cos(a) * 3.8);
            m.Set(2, py, pz, T26Design.HUB);
        }
        return m;
    }

    // ------------------------------------------------------------------ ГУСЕНИЦА
    // Контур вокруг всех катков (выпуклая оболочка): сверху прямая от переднего колеса к заднему,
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
                Z(-1, 0, 0f, 15f, 0f, 32f, 12f, 104f),          // нижний корпус
                Z(-1, 0, 0f, 24.5f, -10f, 28f, 6f, 62f),        // надстройка
                Z(4, 0, 0f, 21f, -41f, 30f, 14f, 26f),          // двигатель сзади
                Z(3, 0, -11.5f, 24.5f, -8f, 5f, 6f, 44f),       // боеукладка: борта надстройки
                Z(3, 0, 11.5f, 24.5f, -8f, 5f, 6f, 44f),
                Z(0, 0, -19.5f, 8.5f, 0f, 5f, 17f, 108f),       // гусеницы
                Z(0, 0, 19.5f, 8.5f, 0f, 5f, 17f, 108f),
                Z(2, 1, 0f, 6.5f, 1f, 24f, 13f, 28f),           // башня
                Z(1, 2, 0f, 0f, 9f, 4f, 4f, 18f),               // пушка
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
        if (variant == 1) { center = new Vector3(0f, 23f, 0f); size = new Vector3(46f, 46f, 112f); }
        else { center = new Vector3(0f, 23f, 0f); size = new Vector3(48f, 46f, 90f); }
    }

    // твёрдый остов обломка (в нём снаряды застревают, его можно таранить)
    public static void Solids(int variant, out Vector3[] centers, out Vector3[] sizes)
    {
        if (variant == 1)
        {
            centers = new[] { new Vector3(0f, 15f, 0f), new Vector3(0f, 24.5f, -10f), new Vector3(0f, 21f, -41f), new Vector3(-19.5f, 8.5f, 0f), new Vector3(19.5f, 8.5f, 0f) };
            sizes = new[] { new Vector3(32f, 12f, 104f), new Vector3(28f, 6f, 62f), new Vector3(30f, 14f, 26f), new Vector3(5f, 17f, 108f), new Vector3(5f, 17f, 108f) };
            return;
        }
        centers = new[] { new Vector3(0f, 15f, 11f), new Vector3(0f, 26.5f, 1.5f), new Vector3(0f, 18f, -26.5f), new Vector3(-22f, 12.5f, 0f), new Vector3(22f, 12.5f, 0f) };
        sizes = new[] { new Vector3(38f, 14f, 48f), new Vector3(24f, 9f, 29f), new Vector3(38f, 20f, 27f), new Vector3(6f, 25f, 92f), new Vector3(6f, 25f, 92f) };
    }

    // коробка башни (в её локальных координатах)
    public static void TurretBox(int variant, out Vector3 center, out Vector3 size)
    {
        if (variant == 1) { center = new Vector3(0f, 6.5f, 1f); size = new Vector3(24f, 13f, 28f); }
        else { center = new Vector3(0f, 6.5f, -5f); size = new Vector3(28f, 13f, 40f); }
    }
}
