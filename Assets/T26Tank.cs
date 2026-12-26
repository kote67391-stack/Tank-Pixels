// ============================================================================
//  T26Tank.cs  -  воксельный Т-26 (образца 1933 г.) для Unity 6
//
//  КАК ЮЗАТЬ:
//   1. Создай пустой GameObject (это будет твой танк), повесь на него этот скрипт.
//   2. Нажми Play. Танк соберётся сам из маленьких кубиков (по 5 см).
//      Чтобы пересобрать прямо в редакторе: ПКМ по компоненту -> Rebuild.
//   3. Нужен кубик 10 см, как у других танков? Поставь voxelSize = 0.1
//      (танк станет в 2 раза больше).
//
//  Р§РўРћ Р’РќРЈРўР Р:
//   - Hull    : корпус, надстройка, крылья, моторный отсек, подвеска
//   - Turret  : башня (поворачивается), красная полоса, поручневая антенна
//   - Gun     : пушка (откатывается при выстреле)
//   - Muzzle  : пустышка на конце ствола (отсюда спавни снаряд)
//   - катки, ведущие/направляющие колёса и гусеницы анимируются сами
//
//  Р§РўРћ РњРћР–РќРћ Р’Р«Р—Р’РђРўР¬ РР— РЎР’РћР•Р“Рћ РљРћР”Рђ:
//   tank.Fire();                              // откат пушки
//   tank.AimTurretAtPoint(point, degPerSec);  // башня за точкой (мышь -> рейкаст)
//   tank.Turret, tank.Muzzle                  // трансформы
//   tank.autoDriveFromMovement = false;       // если хочешь крутить гусеницы вручную:
//   tank.SetTrackSpeeds(leftMps, rightMps);
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace T26Voxel
{

// ===== PURE VOXEL CORE (без UnityEngine) =====================================

public struct Int3 : IEquatable<Int3>
{
    public int x, y, z;
    public Int3(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
    public bool Equals(Int3 o) { return x == o.x && y == o.y && z == o.z; }
    public override bool Equals(object obj) { return obj is Int3 && Equals((Int3)obj); }
    public override int GetHashCode() { unchecked { return (x * 73856093) ^ (y * 19349663) ^ (z * 83492791); } }
}

public class MeshData
{
    public List<float> V = new List<float>();
    public List<float> N = new List<float>();
    public List<byte> C = new List<byte>();
    public List<int> T = new List<int>();
}

public class VoxelModel
{
    public readonly Dictionary<Int3, byte> V = new Dictionary<Int3, byte>();

    public void Set(int x, int y, int z, int c) { V[new Int3(x, y, z)] = (byte)c; }
    public bool Has(int x, int y, int z) { return V.ContainsKey(new Int3(x, y, z)); }

    // [x0,x1) x [y0,y1) x [z0,z1)
    public void Box(int x0, int y0, int z0, int x1, int y1, int z1, int c)
    {
        for (int x = x0; x < x1; x++)
            for (int y = y0; y < y1; y++)
                for (int z = z0; z < z1; z++)
                    Set(x, y, z, c);
    }

    // цилиндр/кольцо вдоль оси X (в плоскости YZ)
    public void CylX(float cy, float cz, float r0, float r1, int x0, int x1, int c)
    {
        int ya = (int)Math.Floor(cy - r1) - 1, yb = (int)Math.Ceiling(cy + r1) + 1;
        int za = (int)Math.Floor(cz - r1) - 1, zb = (int)Math.Ceiling(cz + r1) + 1;
        for (int y = ya; y <= yb; y++)
            for (int z = za; z <= zb; z++)
            {
                float dy = y + 0.5f - cy, dz = z + 0.5f - cz;
                float d = (float)Math.Sqrt(dy * dy + dz * dz);
                if (d < r0 || d > r1) continue;
                for (int x = x0; x < x1; x++) Set(x, y, z, c);
            }
    }

    // вертикальный цилиндр (ось Y)
    public void CylY(float cx, float cz, float r, int y0, int y1, int c)
    {
        int xa = (int)Math.Floor(cx - r) - 1, xb = (int)Math.Ceiling(cx + r) + 1;
        int za = (int)Math.Floor(cz - r) - 1, zb = (int)Math.Ceiling(cz + r) + 1;
        for (int x = xa; x <= xb; x++)
            for (int z = za; z <= zb; z++)
            {
                float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                if (dx * dx + dz * dz > r * r) continue;
                for (int y = y0; y < y1; y++) Set(x, y, z, c);
            }
    }

    // эллиптический цилиндр вдоль оси Z
    public void EllipseZ(float cx, float cy, float rx, float ry, int z0, int z1, int c)
    {
        int xa = (int)Math.Floor(cx - rx) - 1, xb = (int)Math.Ceiling(cx + rx) + 1;
        int ya = (int)Math.Floor(cy - ry) - 1, yb = (int)Math.Ceiling(cy + ry) + 1;
        for (int x = xa; x <= xb; x++)
            for (int y = ya; y <= yb; y++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy > 1f) continue;
                for (int z = z0; z < z1; z++) Set(x, y, z, c);
            }
    }

    public void Sphere(float cx, float cy, float cz, float r, int c)
    {
        int n = (int)Math.Ceiling(r) + 1;
        int ox = (int)Math.Floor(cx), oy = (int)Math.Floor(cy), oz = (int)Math.Floor(cz);
        for (int x = ox - n; x <= ox + n; x++)
            for (int y = oy - n; y <= oy + n; y++)
                for (int z = oz - n; z <= oz + n; z++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, dz = z + 0.5f - cz;
                    if (dx * dx + dy * dy + dz * dz <= r * r) Set(x, y, z, c);
                }
    }

    // линия толщиной thick вокселей (координаты в «единицах», воксель i занимает [i, i+1))
    public void Line(float ax, float ay, float az, float bx, float by, float bz, int thick, int c)
    {
        float dx = bx - ax, dy = by - ay, dz = bz - az;
        float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        int steps = (int)Math.Ceiling(len * 3f) + 1;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float px = ax + dx * t, py = ay + dy * t, pz = az + dz * t;
            int x0 = (int)Math.Floor(px - thick * 0.5f + 0.5f);
            int y0 = (int)Math.Floor(py - thick * 0.5f + 0.5f);
            int z0 = (int)Math.Floor(pz - thick * 0.5f + 0.5f);
            for (int a = 0; a < thick; a++)
                for (int b = 0; b < thick; b++)
                    for (int d = 0; d < thick; d++)
                        Set(x0 + a, y0 + b, z0 + d, c);
        }
    }

    public void Recolor(Func<Int3, int, int> rule)
    {
        var keys = new List<Int3>(V.Keys);
        foreach (var p in keys)
        {
            int n = rule(p, V[p]);
            if (n >= 0) V[p] = (byte)n;
        }
    }

    // нормаль, начало и две оси грани (по часовой стрелке для Unity)
    static readonly int[][] Faces = new int[][]
    {
        new[] {  1, 0, 0,  1, 0, 0,  0, 0, 1,  0, 1, 0 },
        new[] { -1, 0, 0,  0, 0, 0,  0, 1, 0,  0, 0, 1 },
        new[] {  0, 1, 0,  0, 1, 0,  1, 0, 0,  0, 0, 1 },
        new[] {  0,-1, 0,  0, 0, 0,  0, 0, 1,  1, 0, 0 },
        new[] {  0, 0, 1,  0, 0, 1,  0, 1, 0,  1, 0, 0 },
        new[] {  0, 0,-1,  0, 0, 0,  1, 0, 0,  0, 1, 0 },
    };

    // pivot в единицах вокселя; vs = размер вокселя в метрах
    public MeshData ToMeshData(float vs, float pvx, float pvy, float pvz)
    {
        var md = new MeshData();
        foreach (var kv in V)
        {
            Int3 p = kv.Key;
            foreach (var f in Faces)
            {
                if (V.ContainsKey(new Int3(p.x + f[0], p.y + f[1], p.z + f[2]))) continue;
                int b = md.V.Count / 3;
                float ox = p.x + f[3], oy = p.y + f[4], oz = p.z + f[5];
                for (int k = 0; k < 4; k++)
                {
                    float su = (k & 1), sv = (k >> 1) & 1;
                    float vx = ox + f[6] * su + f[9] * sv;
                    float vy = oy + f[7] * su + f[10] * sv;
                    float vz = oz + f[8] * su + f[11] * sv;
                    md.V.Add((vx - pvx) * vs); md.V.Add((vy - pvy) * vs); md.V.Add((vz - pvz) * vs);
                    md.N.Add(f[0]); md.N.Add(f[1]); md.N.Add(f[2]);
                    md.C.Add(kv.Value);
                }
                md.T.Add(b); md.T.Add(b + 2); md.T.Add(b + 1);
                md.T.Add(b + 2); md.T.Add(b + 3); md.T.Add(b + 1);
            }
        }
        return md;
    }
}

// Контур гусеницы: замкнутая ломаная в плоскости (z, y), равномерно по длине
public class TrackPath
{
    public readonly List<float> Z = new List<float>();
    public readonly List<float> Y = new List<float>();
    public float[] Cum;
    public float Total;
    public float TopEndS;        // где кончается верхняя ветка (конец участка p1 -> p2)
    public float FrontGroundS;   // где нижняя ветка заканчивается и гусеница идёт вверх на переднее колесо

    public TrackPath() { InitT26(); }

    public TrackPath(int variant)
    {
        if (variant == 4) InitT50(); else if (variant == 3) InitBT7(); else if (variant == 2) InitBT5(); else if (variant == 1) InitBT2(); else InitT26();
    }

    void InitT50()
    {
        int gi;
        T50Design.BuildPath(Z, Y, out gi);
        Finish(gi);
    }

    void InitBT7()
    {
        int gi;
        BT7Design.BuildPath(Z, Y, out gi);
        Finish(gi);
    }

    void InitBT5()
    {
        int gi;
        BT5Design.BuildPath(Z, Y, out gi);
        Finish(gi);
    }

    void InitBT2()
    {
        int gi;
        BT2Design.BuildPath(Z, Y, out gi);
        Finish(gi);
    }

    void Finish(int groundEndIdx)
    {
        int n = Z.Count;
        Cum = new float[n + 1];
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float dz = Z[j] - Z[i], dy = Y[j] - Y[i];
            Cum[i + 1] = Cum[i] + (float)Math.Sqrt(dz * dz + dy * dy);
        }
        Total = Cum[n];
        TopEndS = Cum[1];
        FrontGroundS = Cum[Mathf.Clamp(groundEndIdx, 0, n)];
    }

    void InitT26()
    {
        float sz = T26Design.SprocketZ, sy = T26Design.SprocketY;
        float iz = T26Design.IdlerZ, iy = T26Design.IdlerY;
        float rr = T26Design.TrackRadius;

        float p1z, p1y, p2z, p2y, alpha;
        T26Design.TopTangent(out p1z, out p1y, out p2z, out p2y, out alpha);

        float twoPi = 2f * (float)Math.PI;
        float rgz = T26Design.RearGroundZ, fgz = T26Design.FrontGroundZ, gy = T26Design.GroundY;

        // где гусеница сходит с заднего колеса на землю (касательная к окружности)
        float dR = (float)Math.Sqrt((rgz - iz) * (rgz - iz) + (gy - iy) * (gy - iy));
        float aEnd = (float)Math.Atan2(gy - iy, rgz - iz) - (float)Math.Acos(rr / dR);
        while (aEnd <= alpha) aEnd += twoPi;

        // где гусеница с земли набегает на переднее колесо (касательная)
        float dF = (float)Math.Sqrt((fgz - sz) * (fgz - sz) + (gy - sy) * (gy - sy));
        float aStart = (float)Math.Atan2(gy - sy, fgz - sz) + (float)Math.Acos(rr / dF);
        while (aStart < alpha) aStart += twoPi;
        while (aStart >= alpha + twoPi) aStart -= twoPi;

        Z.Add(p1z); Y.Add(p1y);
        // верхняя ветка идёт назад
        Z.Add(p2z); Y.Add(p2y);
        // огибаем направляющее колесо сзади
        AddArc(iz, iy, rr, alpha, aEnd);
        // нижняя ветка по земле
        Z.Add(rgz); Y.Add(gy);
        Z.Add(fgz); Y.Add(gy);
        int groundEnd = Z.Count - 1;
        // огибаем ведущее колесо спереди
        AddArc(sz, sy, rr, aStart, twoPi + alpha);

        Finish(groundEnd);
    }

    void AddArc(float cz, float cy, float r, float a0, float a1)
    {
        int steps = (int)Math.Ceiling(Math.Abs(a1 - a0) * r / 0.5f);
        for (int i = 0; i <= steps; i++)
        {
            float a = a0 + (a1 - a0) * i / steps;
            Z.Add(cz + r * (float)Math.Cos(a));
            Y.Add(cy + r * (float)Math.Sin(a));
        }
    }

    public void Sample(float s, out float z, out float y, out float dz, out float dy)
    {
        s = s % Total; if (s < 0) s += Total;
        int lo = 0, hi = Cum.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (Cum[mid] <= s) lo = mid; else hi = mid; }
        int n = Z.Count;
        int i = lo, j = (lo + 1) % n;
        float seg = Cum[lo + 1] - Cum[lo];
        float t = seg > 1e-5f ? (s - Cum[lo]) / seg : 0f;
        z = Z[i] + (Z[j] - Z[i]) * t;
        y = Y[i] + (Y[j] - Y[i]) * t;
        dz = Z[j] - Z[i]; dy = Y[j] - Y[i];
        float l = (float)Math.Sqrt(dz * dz + dy * dy);
        if (l < 1e-5f) { dz = 1; dy = 0; } else { dz /= l; dy /= l; }
    }
}

public static class T26Design
{
    // индексы палитры
    public const int OLV = 0, OLV_L = 1, OLV_D = 2, OLV_X = 3, TRK = 4, TRK_L = 5, WHL = 6, RED = 7,
                     WHT = 8, BLK = 9, STL = 10, LENS = 11, RUST = 12, GRL = 13, HUB = 14, TIRE = 15, SILVER = 16;

    public static readonly byte[][] PaletteRGB = new byte[][]
    {
        new byte[] { 88,102, 48},  // 0 основной зелёный
        new byte[] {112,128, 62},  // 1 светлый
        new byte[] { 68, 80, 38},  // 2 тёмный
        new byte[] { 48, 58, 28},  // 3 швы
        new byte[] { 52, 52, 48},  // 4 гусеница
        new byte[] { 84, 82, 72},  // 5 гусеница светлая
        new byte[] {122,130, 58},  // 6 диски колёс
        new byte[] {185, 34, 28},  // 7 красный
        new byte[] {232,232,224},  // 8 белый
        new byte[] { 24, 24, 22},  // 9 чёрный
        new byte[] {150,152,146},  // 10 сталь (поручень)
        new byte[] {170,210,235},  // 11 стекло фары
        new byte[] {128, 66, 44},  // 12 ржавый (буксирный крюк)
        new byte[] { 34, 38, 26},  // 13 решётка мотора
        new byte[] {156,162, 86},  // 14 ступицы
        new byte[] { 46, 48, 40},  // 15 резина катков
        new byte[] {222,228,236},  // 16 серебро (следы рикошетов)
    };

    // ---- геометрия подвески / гусеницы (единицы = воксели) ----
    public const float WheelX = 20f;            // центр колёс по X (правый борт; левый = -20)
    public const float TrackX = 21.5f;          // центр гусеницы по X
    public const float SprocketZ = 39f, SprocketY = 17f;
    public const float IdlerZ = -38.5f, IdlerY = 10.5f;
    public const float SprocketR = 6.8f;        // радиус вокселей (по краю ~7)
    public const float TrackRadius = 7.5f;      // радиус центральной линии гусеницы на колёсах
    public const float GroundY = 0.5f;
    public const float FrontGroundZ = 33f, RearGroundZ = -31f;
    public const float RoadY = 5f;
    public const float RoadR = 3.8f;            // край ~4
    public const float RollerR = 2.8f;          // край ~3
    public static readonly float[] RoadZ = { 30.5f, 22.3f, 14.1f, 5.9f, -2.3f, -10.5f, -18.7f, -26.9f };
    public static readonly float[] RollerZ = { 25.1f, 8.7f, -7.7f, -23.7f };

    public static void TopTangent(out float p1z, out float p1y, out float p2z, out float p2y, out float alpha)
    {
        float vz = IdlerZ - SprocketZ, vy = IdlerY - SprocketY;
        float theta = (float)Math.Atan2(vy, vz);
        float a1 = theta + (float)Math.PI * 0.5f;
        float a2 = theta - (float)Math.PI * 0.5f;
        alpha = Math.Sin(a1) > 0 ? a1 : a2;
        while (alpha < 0) alpha += 2f * (float)Math.PI;
        float nz = (float)Math.Cos(alpha), ny = (float)Math.Sin(alpha);
        p1z = SprocketZ + TrackRadius * nz; p1y = SprocketY + TrackRadius * ny;
        p2z = IdlerZ + TrackRadius * nz; p2y = IdlerY + TrackRadius * ny;
    }

    public static float TopRunY(float z)
    {
        float p1z, p1y, p2z, p2y, a;
        TopTangent(out p1z, out p1y, out p2z, out p2y, out a);
        return p1y + (z - p1z) * (p2y - p1y) / (p2z - p1z);
    }

    public static float RollerY(float z) { return TopRunY(z) - 0.5f - 3f; }

    static int Hash100(int a, int b, int c)
    {
        unchecked
        {
            int h = (a * 73856093) ^ (b * 19349663) ^ (c * 83492791);
            h &= 0x7fffffff;
            return h % 100;
        }
    }

    // лёгкая «потёртость» краски: крупные пятна светлее/темнее
    public static void Weather(VoxelModel m, int dirtBelowY)
    {
        m.Recolor((p, c) =>
        {
            if (c != OLV) return -1;
            int r = Hash100(p.x >> 1, p.y >> 1, p.z >> 1);
            if (p.y < dirtBelowY && r < 35) return OLV_D;
            if (r < 5) return OLV_L;
            if (r >= 95) return OLV_D;
            return -1;
        });
    }

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();

        // нижний корпус (с наклонами спереди и сзади)
        for (int z = -40; z < 35; z++)
        {
            int yMin = 8;
            if (z > 28) yMin = 8 + (int)Math.Round((z - 28) * 1.2);
            if (z < -34) yMin = 8 + (int)Math.Round((-34 - z) * 1.0);
            m.Box(-19, yMin, z, 19, 22, z + 1, OLV);
        }

        // боевое отделение (надстройка под башню)
        m.Box(-16, 22, -13, 16, 31, 16, OLV);

        // моторный отсек: ступенька вниз и скос к корме
        for (int z = -40; z < -13; z++)
        {
            float top = z >= -27 ? 28f - (-13 - z) * 0.17f : 25.4f - (-27.4f - z) * 0.29f;
            int yt = Math.Max(22, (int)Math.Round(top));
            m.Box(-16, 22, z, 16, yt, z + 1, OLV);
        }

        // крылья над гусеницами
        for (int z = -44; z < 46; z++)
        {
            float top = 27.2f - (46 - z) * 0.075f;
            if (z > 40) top -= (z - 40) * 0.6f;
            int yt = (int)Math.Round(top);
            m.Box(19, yt - 1, z, 25, yt, z + 1, OLV);
            m.Box(-25, yt - 1, z, -19, yt, z + 1, OLV);
        }

        // задние брызговики-«плавники»
        for (int z = -44; z < -35; z++)
        {
            float top = 27.2f - (46 - z) * 0.075f;
            int yt = (int)Math.Round(top);
            int h = Math.Max(2, 5 - (int)Math.Round((-36 - z) * 0.35f));
            m.Box(19, yt, z, 21, yt + h, z + 1, OLV);
            m.Box(-21, yt, z, -19, yt + h, z + 1, OLV);
        }

        // буксирный крюк сзади и проушины спереди
        m.Box(-3, 18, -41, 3, 21, -40, OLV_D);
        m.Box(-3, 18, -46, 3, 21, -41, RUST);
        m.Box(-1, 19, -46, 1, 20, -45, BLK);
        m.Box(-13, 12, 35, -11, 14, 37, RUST);
        m.Box(11, 12, 35, 13, 14, 37, RUST);

        // фара (на левом борту, как на фото), пулемётные стволики по бортам надстройки
        m.Sphere(-13.5f, 27.5f, 17.0f, 2.6f, OLV_D);
        m.CylX(29f, 9.5f, 0f, 1.5f, 16, 20, OLV_D);
        m.CylX(29f, 9.5f, 0f, 0.9f, 19, 20, BLK);
        m.CylX(29f, 9.5f, 0f, 1.5f, -20, -16, OLV_D);
        m.CylX(29f, 9.5f, 0f, 0.9f, -20, -19, BLK);

        // подвеска: каретки по два катка, балансиры и оси
        float[] pivotZ = { (RoadZ[1] + RoadZ[2]) * 0.5f, (RoadZ[5] + RoadZ[6]) * 0.5f };
        for (int side = -1; side <= 1; side += 2)
        {
            float ax = side * 24f;          // толщина 2 вокселя вокруг этой плоскости
            float xs = side > 0 ? 23f : -26f;
            float xe = side > 0 ? 26f : -23f;
            for (int g = 0; g < 2; g++)
            {
                float pz = pivotZ[g], py = 9.8f;
                for (int pair = 0; pair < 2; pair++)
                {
                    float z1 = RoadZ[g * 4 + pair * 2], z2 = RoadZ[g * 4 + pair * 2 + 1];
                    float zm = (z1 + z2) * 0.5f;
                    m.Line(ax, RoadY + 1f, z1, ax, py, pz, 2, OLV_L);    // рычаги от катков к оси
                    m.Line(ax, RoadY + 1f, z2, ax, py, pz, 2, OLV_L);
                    m.Line(ax, RoadY + 4.5f, zm, ax, py, pz, 2, OLV_L);  // верхняя перемычка
                }
                m.CylX(py, pz, 0f, 2.3f, (int)xs, (int)xe, OLV_L);      // ось-«кастрюля»
                m.CylX(py, pz, 0f, 1.1f, (int)(side > 0 ? 25 : -26), (int)(side > 0 ? 26 : -25), OLV_D);
                m.CylX(py, pz, 0f, 1.2f, side > 0 ? 19 : -23, side > 0 ? 23 : -19, OLV_D); // вал в борт
            }
        }

        // ----- швы, заклёпки, решётки
        m.Recolor((p, c) =>
        {
            if (c != OLV) return -1;
            bool sideR = !m.Has(p.x + 1, p.y, p.z), sideL = !m.Has(p.x - 1, p.y, p.z);
            bool topExposed = !m.Has(p.x, p.y + 1, p.z);

            // нижний корпус, борт
            if (((p.x == 18 && sideR) || (p.x == -19 && sideL)) && p.y < 22)
            {
                int[] seams = { 14, -12, -31 };
                int ds = 99;
                foreach (int s in seams) ds = Math.Min(ds, Math.Abs(p.z - s));
                if (ds == 0 && p.y >= 9) return OLV_X;
                if (ds == 1 && p.y % 3 == 0) return OLV_L;
                if ((p.y == 10 || p.y == 20) && ((p.z % 3) + 3) % 3 == 0) return OLV_L;
                if (p.y <= 9) return OLV_D;
            }
            // надстройка, борт
            if (((p.x == 15 && sideR) || (p.x == -16 && sideL)) && p.y >= 22 && p.z >= -13 && p.z < 16)
            {
                if ((p.y == 23 || p.y == 29) && ((p.z % 3) + 3) % 3 == 0) return OLV_L;
                if ((p.z == 14 || p.z == -12) && p.y % 3 == 0) return OLV_L;
                if (p.z == 1 && p.y > 22) return OLV_X;
            }
            // моторный отсек: решётка на борту и жалюзи сверху
            if (((p.x == 15 && sideR) || (p.x == -16 && sideL)) && p.z >= -26 && p.z <= -14 && p.y >= 22 && p.y < 26)
                return (((p.z + p.y) & 1) == 0) ? GRL : OLV_D;
            if (topExposed && p.x >= -12 && p.x < 12 && p.z >= -25 && p.z <= -15 && p.y >= 25)
                return (((p.z % 3) + 3) % 3 == 0) ? GRL : -1;
            return -1;
        });

        // смотровая щель механика-водителя и стекло фары
        for (int x = 4; x < 10; x++) m.Set(x, 27, 15, BLK);
        m.Recolor((p, c) => (p.x >= -16 && p.x <= -11 && p.y >= 26 && p.y <= 29 && p.z >= 18 && c == OLV_D) ? (p.z >= 19 ? WHT : LENS) : -1);

        Weather(m, 12);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // pivot башни: (0, 31, 2)
    static void PutTurret(VoxelModel m, int x, int y, int z, int col)
    {
        int c = col;
        if (col == WHT && (((z % 8) + 8) % 8) == 0) c = OLV_D;
        m.Set(x, y, z, c);
    }

    static float TurretSurfaceX(float z)
    {
        if (z <= 2f) return 13f;
        float d = z - 2f;
        const float R = 13.4f;
        if (d >= R) return 0f;
        return Math.Min(13f, (float)Math.Sqrt(R * R - d * d));
    }

    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const float R = 13.4f, cz = 2f;
        for (int y = 31; y <= 43; y++)
        {
            bool top = (y == 43);
            float r = top ? R - 1f : R;
            int hw = top ? 12 : 13;
            int col = OLV;
            if (y == 31) col = OLV_X; else if (y == 40) col = WHT; else if (y == 41 || y == 42) col = RED;
            for (int x = -14; x < 14; x++)
                for (int z = -12; z <= 16; z++)
                {
                    float dx = x + 0.5f, dz = z + 0.5f - cz;
                    if (dx * dx + dz * dz <= r * r) PutTurret(m, x, y, z, col);
                }
            if (y >= 36)
                for (int x = -hw; x < hw; x++)
                    for (int z = -23; z <= 1; z++)
                        PutTurret(m, x, y, z, col);
        }

        // маска орудия
        float[] rx = { 6.5f, 6.0f, 5.0f }, ry = { 4.4f, 4.1f, 3.3f };
        for (int i = 0; i < 3; i++) m.EllipseZ(0f, 38f, rx[i], ry[i], 15 + i, 16 + i, OLV_D);

        // командирский перископ (слева) и люк (справа)
        m.CylY(-3.5f, 5.5f, 1.6f, 44, 48, OLV_D);
        m.Box(-4, 48, 5, -3, 50, 6, OLV_D);
        m.Set(-4, 50, 5, BLK);
        m.CylY(3.5f, -8.5f, 4.2f, 44, 45, OLV_L);
        m.Set(3, 45, -9, STL); m.Set(4, 45, -9, STL);

        // поручневая антенна
        m.Box(15, 45, -29, 16, 46, 17, STL);
        m.Box(-16, 45, -29, -15, 46, 17, STL);
        m.Box(-16, 45, 16, 16, 46, 17, STL);
        m.Box(-16, 45, -29, 16, 46, -28, STL);
        float[] zt = { 14f, -5f, -27f }, zb = { 8.8f, -7f, -22.3f };
        for (int i = 0; i < 3; i++)
        {
            float sx = TurretSurfaceX(zb[i]) - 0.5f;
            m.Line(15.5f, 45.5f, zt[i], sx, 37.5f, zb[i], 1, STL);
            m.Line(-15.5f, 45.5f, zt[i], -sx, 37.5f, zb[i], 1, STL);
        }

        // швы
        m.Recolor((p, c) =>
        {
            if (c != OLV) return -1;
            bool sideR = !m.Has(p.x + 1, p.y, p.z), sideL = !m.Has(p.x - 1, p.y, p.z);
            if ((sideR || sideL) && Math.Abs(p.x) >= 12 && p.z == -3 && p.y >= 36) return OLV_X;
            if ((sideR || sideL) && p.y == 34 && ((p.z % 3) + 3) % 3 == 0) return OLV_L;
            return -1;
        });

        Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА
    // pivot пушки: (0, 38, 18)
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        m.Box(-3, 35, 18, 3, 41, 22, OLV_D);   // раструб у маски
        m.Box(-2, 36, 22, 2, 40, 31, OLV);     // толстая часть
        m.Box(-1, 37, 31, 1, 39, 43, OLV_D);   // ствол 2x2
        m.Box(-2, 36, 43, 2, 40, 44, BLK);     // дульный срез
        m.Box(-6, 36, 18, -5, 37, 22, OLV_X);  // спаренный пулемёт
        m.Box(-7, 35, 18, -4, 38, 19, OLV_D);
        Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ КОЛЁСА
    // ось колеса = X, центр в (0,0,0), ступица торчит в +X
    public static VoxelModel BuildSpokedWheel(float R, int spokes)
    {
        var m = new VoxelModel();
        m.CylX(0f, 0f, R - 1.8f, R, -1, 2, WHL);                 // обод
        int ri = (int)Math.Ceiling(R) + 1;
        for (int y = -ri; y < ri; y++)
            for (int z = -ri; z < ri; z++)
            {
                float py = y + 0.5f, pz = z + 0.5f;
                float d = (float)Math.Sqrt(py * py + pz * pz);
                if (d < 1.5f || d > R - 1f) continue;
                for (int s = 0; s < spokes; s++)
                {
                    float ang = s * 2f * (float)Math.PI / spokes + 0.2f;
                    float dy = (float)Math.Sin(ang), dz = (float)Math.Cos(ang);
                    float along = py * dy + pz * dz;
                    float perp = Math.Abs(py * dz - pz * dy);
                    if (along > 0 && perp <= 0.85f) { m.Set(0, y, z, WHL); m.Set(1, y, z, WHL); }
                }
            }
        m.CylX(0f, 0f, 0f, 2.8f, -1, 2, WHL);                    // ступица
        m.CylX(0f, 0f, 0f, 1.6f, 2, 3, HUB);                     // колпак
        return m;
    }

    public static VoxelModel BuildRoadWheel()
    {
        var m = new VoxelModel();
        m.CylX(0f, 0f, 2.6f, RoadR, -1, 2, TIRE);
        m.CylX(0f, 0f, 0f, 2.6f, 0, 2, WHL);
        m.CylX(0f, 0f, 0f, 1.3f, 2, 3, HUB);
        return m;
    }

    public static VoxelModel BuildRoller()
    {
        var m = new VoxelModel();
        m.CylX(0f, 0f, 1.7f, RollerR, -1, 1, TIRE);
        m.CylX(0f, 0f, 0f, 1.7f, -1, 1, WHL);
        m.CylX(0f, 0f, 0f, 1.0f, 1, 2, HUB);
        return m;
    }

    // звено гусеницы 5 x 1 x 2, центр звена = pivot (2.5, 0.5, 1)
    public static VoxelModel BuildLink()
    {
        var m = new VoxelModel();
        m.Box(0, 0, 0, 5, 1, 1, TRK_L);
        m.Box(0, 0, 1, 5, 1, 2, TRK);
        return m;
    }

    // BT-5: светлая тонкая цепь (как на чертеже), оба ряда светлые
    public static VoxelModel BuildLinkLight()
    {
        var m = new VoxelModel();
        m.Box(0, 0, 0, 5, 1, 2, TRK_L);
        m.Set(2, 0, 0, STL);
        return m;
    }
}

// ===== UNITY PART ===========================================================

public class T26Tank : MonoBehaviour
{
    [Header("Сборка")]
    [Tooltip("Размер одного кубика в метрах. 0.05 = детальный танк реального размера, 0.1 = в 2 раза крупнее")]
    public float voxelSize = 0.05f;
    public bool buildOnAwake = true;
    [Tooltip("Если пусто - материал создастся сам (URP/Lit или Standard)")]
    public Material materialOverride;
    public bool addBoxCollider = false;

    [Header("Анимация")]
    [Tooltip("Гусеницы и катки сами крутятся от движения/поворота объекта")]
    public bool autoDriveFromMovement = true;
    public float recoilDistance = 0.35f;
    public float recoilReturnSpeed = 5f;

    [Tooltip("Какой танк собирать: 0 = Т-26, 1 = БТ-2, 2 = БТ-5, 3 = БТ-7")]
    public int variant = 0;

    [HideInInspector] public bool turretJammed;   // привод башни сломан (ставит T26Health)

    // половина колеи (для расчёта скоростей гусениц при повороте)
    public float TrackHalfWidth { get { return TrackXu * voxelSize; } }
    float TrackXu { get { return variant == 4 ? T50Design.TrackX : variant == 3 ? BT7Design.TrackX : variant == 2 ? BT5Design.TrackX : (variant == 1 ? BT2Design.TrackX : T26Design.TrackX); } }
    float WheelXu { get { return variant == 4 ? T50Design.WheelX : variant == 3 ? BT7Design.WheelX : variant == 2 ? BT5Design.WheelX : (variant == 1 ? BT2Design.WheelX : T26Design.WheelX); } }

    public Transform Turret { get; private set; }
    public Transform Gun { get; private set; }
    public Transform Muzzle { get; private set; }

    class Wheel { public Transform t; public float radius; public Quaternion baseRot; public float angle; public int side; }

    Transform modelRoot;
    readonly List<Wheel> wheels = new List<Wheel>();
    Transform[][] links = new Transform[2][];
    float[] phase = new float[2];
    TrackPath path;
    float linkPitch;
    // --- сбитая гусеница ---
    bool[] trackBrokenTarget = new bool[2];
    float[] brokenAmt = new float[2];
    float sTopEnd = -1f, sFrontGround = -1f;
    float[] chainZ, chainY;
    float[] chainCum;
    readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

    float manualL, manualR, smoothL, smoothR;
    Vector3 lastPos; float lastYaw;
    float recoil; Vector3 gunRest;

    void Awake() { if (buildOnAwake) Build(); }

    void Start() { lastPos = transform.position; lastYaw = transform.eulerAngles.y; }

    public void SetTrackSpeeds(float leftMps, float rightMps) { manualL = leftMps; manualR = rightMps; }

    public void Fire() { recoil = 1f; }

    // сбитая гусеница: side 0 = правая, 1 = левая. В ней появляются дыры (часть звеньев пропадает)
    public void SetTrackBroken(int side, bool broken)
    {
        if (side < 0 || side > 1) return;
        trackBrokenTarget[side] = broken;
    }

    // сломанная пушка опускает ствол
    public void SetGunBroken(bool broken)
    {
        if (Gun != null) Gun.localRotation = broken ? Quaternion.Euler(12f, 0f, 0f) : Quaternion.identity;
    }

    public void AimTurretAtPoint(Vector3 worldPoint, float degPerSec)
    {
        if (Turret == null || turretJammed) return;
        Vector3 dir = worldPoint - Turret.position;
        Vector3 up = transform.up;
        dir = Vector3.ProjectOnPlane(dir, up);
        if (dir.sqrMagnitude < 1e-6f) return;
        Quaternion target = Quaternion.LookRotation(dir, up);
        Turret.rotation = Quaternion.RotateTowards(Turret.rotation, target, degPerSec * Time.deltaTime);
    }

    // ------------------------------------------------------------ сборка
    [ContextMenu("Rebuild")]
    public void Rebuild() { meshCache.Clear(); Build(); }

    // сменить танк (0 = Т-26, 1 = БТ-2) и пересобрать модель
    public void SetVariant(int v)
    {
        if (variant == v && modelRoot != null) return;
        variant = v;
        // старую модель сразу отцепляем: Destroy срабатывает только в конце кадра,
        // и без этого покраска камуфляжа попала бы на неё, а не на новую
        if (Application.isPlaying && modelRoot != null) { modelRoot.gameObject.SetActive(false); modelRoot.SetParent(null, false); }
        Build();
    }

    public void Build()
    {
        Clear();
        float vs = voxelSize;

        var rootGo = new GameObject("T26_Model");
        rootGo.transform.SetParent(transform, false);
        modelRoot = rootGo.transform;

        Texture2D tex = MakePaletteTexture();
        Material mat = MakeMaterial(tex);
        created.Add(tex); created.Add(mat);

        bool bt = variant >= 1;
        bool b5 = variant == 2;
        bool b7 = variant == 3;
        bool t50 = variant == 4;
        Vector3 turretAbs = t50 ? T50Design.TurretPivot : b7 ? BT7Design.TurretPivot : b5 ? BT5Design.TurretPivot : (bt ? BT2Design.TurretPivot : new Vector3(0, 31, 2));
        Vector3 gunAbs = t50 ? T50Design.GunPivot : b7 ? BT7Design.GunPivot : b5 ? BT5Design.GunPivot : (bt ? BT2Design.GunPivot : new Vector3(0, 38, 18));
        float muzzleZ = t50 ? T50Design.MuzzleZ : b7 ? BT7Design.MuzzleZ : b5 ? BT5Design.MuzzleZ : (bt ? BT2Design.MuzzleZ : 26.5f);

        // корпус
        Func<VoxelModel> hull = t50 ? (Func<VoxelModel>)T50Design.BuildHull : b7 ? (Func<VoxelModel>)BT7Design.BuildHull : b5 ? (Func<VoxelModel>)BT5Design.BuildHull : (bt ? (Func<VoxelModel>)BT2Design.BuildHull : T26Design.BuildHull);
        MakePart("Hull", modelRoot, () => T26Parts.WithoutStowage(hull(), variant), Vector3.zero, Vector3.zero, mat);
        // ящики на крыльях - отдельные детали (при взрыве отрываются)
        foreach (int[] box in T26Parts.Stowage(variant))
        {
            int[] bx = box;
            var mid = new Vector3((bx[0] + bx[3]) * 0.5f, (bx[1] + bx[4]) * 0.5f, (bx[2] + bx[5]) * 0.5f);
            MakePart("Stowage", modelRoot, () => T26Parts.OnlyBox(hull(), bx), mid, mid, mat);
        }

        // башня и пушка
        Transform turret = MakePart("Turret", modelRoot, t50 ? (Func<VoxelModel>)T50Design.BuildTurret : b7 ? (Func<VoxelModel>)BT7Design.BuildTurret : b5 ? (Func<VoxelModel>)BT5Design.BuildTurret : (bt ? (Func<VoxelModel>)BT2Design.BuildTurret : T26Design.BuildTurret), turretAbs, turretAbs, mat);
        Transform gun = MakePart("Gun", turret, t50 ? (Func<VoxelModel>)T50Design.BuildGun : b7 ? (Func<VoxelModel>)BT7Design.BuildGun : b5 ? (Func<VoxelModel>)BT5Design.BuildGun : (bt ? (Func<VoxelModel>)BT2Design.BuildGun : T26Design.BuildGun), gunAbs, gunAbs - turretAbs, mat);
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(gun, false);
        muzzle.localPosition = new Vector3(0, 0, muzzleZ * vs);
        Turret = turret; Gun = gun; Muzzle = muzzle;
        gunRest = gun.localPosition;

        // колёса (у каждого танка свои меши; названия в кэше разные, чтобы не перепутать)
        Mesh sprocketMesh = null, idlerMesh = null, roadMesh = null, rollerMesh = null;
        Mesh btSmall1 = null, btSmall2 = null, btBig = null;
        float[] wCZ = null, wCY = null;
        float edgeS1 = 0f, edgeS2 = 0f, edgeBig = 0f;
        if (t50)
        {
            btSmall1 = CachedMesh("T50Sprocket", T50Design.BuildSprocket, Vector3.zero);
            btSmall2 = CachedMesh("T50Idler", T50Design.BuildIdler, Vector3.zero);
            btBig = CachedMesh("T50RoadWheel", T50Design.BuildRoadDisc, Vector3.zero);
            rollerMesh = CachedMesh("T50Roller", T50Design.BuildRoller, Vector3.zero);
            wCZ = T50Design.CZ; wCY = T50Design.CY;
            edgeS1 = T50Design.SprocketEdge; edgeS2 = T50Design.IdlerEdge; edgeBig = T50Design.BigEdge;
        }
        else if (b7)
        {
            btSmall1 = CachedMesh("B7Sprocket", BT7Design.BuildSprocket, Vector3.zero);
            btSmall2 = CachedMesh("B7Idler", BT7Design.BuildIdler, Vector3.zero);
            btBig = CachedMesh("B7RoadWheel", BT7Design.BuildRoadDisc, Vector3.zero);
            wCZ = BT7Design.CZ; wCY = BT7Design.CY;
            edgeS1 = BT7Design.SprocketEdge; edgeS2 = BT7Design.IdlerEdge; edgeBig = BT7Design.BigEdge;
        }
        else if (b5)
        {
            btSmall1 = CachedMesh("B5Sprocket", BT5Design.BuildSprocket, Vector3.zero);
            btSmall2 = CachedMesh("B5Idler", () => T26Design.BuildSpokedWheel(BT5Design.IdlerEdge, 6), Vector3.zero);
            btBig = CachedMesh("B5RoadWheel", BT5Design.BuildRoadDisc, Vector3.zero);
            wCZ = BT5Design.CZ; wCY = BT5Design.CY;
            edgeS1 = BT5Design.SprocketEdge; edgeS2 = BT5Design.IdlerEdge; edgeBig = BT5Design.BigEdge;
        }
        else if (bt)
        {
            btSmall1 = CachedMesh("BtSprocket", () => T26Design.BuildSpokedWheel(BT2Design.SmallEdge, 6), Vector3.zero);
            btSmall2 = CachedMesh("BtIdler", () => T26Design.BuildSpokedWheel(BT2Design.SmallEdge, 5), Vector3.zero);
            btBig = CachedMesh("BtRoadWheel", BT2Design.BuildBigWheel, Vector3.zero);
            wCZ = BT2Design.CZ; wCY = BT2Design.CY;
            edgeS1 = edgeS2 = BT2Design.SmallEdge; edgeBig = BT2Design.BigEdge;
        }
        else
        {
            sprocketMesh = CachedMesh("Sprocket", () => T26Design.BuildSpokedWheel(T26Design.SprocketR, 6), Vector3.zero);
            idlerMesh = CachedMesh("Idler", () => T26Design.BuildSpokedWheel(T26Design.SprocketR, 5), Vector3.zero);
            roadMesh = CachedMesh("RoadWheel", T26Design.BuildRoadWheel, Vector3.zero);
            rollerMesh = CachedMesh("Roller", T26Design.BuildRoller, Vector3.zero);
        }

        wheels.Clear();
        for (int side = 0; side < 2; side++)
        {
            float sg = side == 0 ? 1f : -1f;   // 0 = правый борт (+X), 1 = левый (-X)
            var holder = new GameObject(side == 0 ? "Right_Wheels" : "Left_Wheels").transform;
            holder.SetParent(modelRoot, false);
            if (bt)
            {
                int last = wCZ.Length - 1;
                AddWheel(holder, btSmall1, mat, side, sg, wCZ[0], wCY[0], edgeS1);              // ведущее (сзади)
                AddWheel(holder, btSmall2, mat, side, sg, wCZ[last], wCY[last], edgeS2);        // направляющее (спереди)
                for (int i = 1; i < last; i++)
                    AddWheel(holder, btBig, mat, side, sg, wCZ[i], wCY[i], edgeBig);
                if (t50)
                    for (int i = 0; i < T50Design.RollerZ.Length; i++)
                        AddWheel(holder, rollerMesh, mat, side, sg, T50Design.RollerZ[i], T50Design.RollerY[i], T50Design.RollerEdge);
            }
            else
            {
                AddWheel(holder, sprocketMesh, mat, side, sg, T26Design.SprocketZ, T26Design.SprocketY, 7f);
                AddWheel(holder, idlerMesh, mat, side, sg, T26Design.IdlerZ, T26Design.IdlerY, 7f);
                for (int i = 0; i < T26Design.RoadZ.Length; i++)
                    AddWheel(holder, roadMesh, mat, side, sg, T26Design.RoadZ[i], T26Design.RoadY, 4f);
                for (int i = 0; i < T26Design.RollerZ.Length; i++)
                    AddWheel(holder, rollerMesh, mat, side, sg, T26Design.RollerZ[i], T26Design.RollerY(T26Design.RollerZ[i]), 3f);
            }
        }

        // гусеницы
        path = new TrackPath(variant);
        sTopEnd = -1f;
        int n = Mathf.RoundToInt(path.Total / 2f);
        linkPitch = path.Total / n;
        Mesh linkMesh = CachedMesh("TrackLink", variant >= 2 ? (System.Func<VoxelModel>)T26Design.BuildLinkLight : T26Design.BuildLink, new Vector3(2.5f, 0.5f, 1f));
        for (int side = 0; side < 2; side++)
        {
            var holder = new GameObject(side == 0 ? "Right_Track" : "Left_Track").transform;
            holder.SetParent(modelRoot, false);
            links[side] = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("L");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (t50) go.transform.localScale = new Vector3(1.4f, 1f, 1f);   // гусеница Т-50 шире: 7 вокселей
                links[side][i] = go.transform;
            }
            phase[side] = 0f;
        }
        UpdateLinks(0); UpdateLinks(1);

        if (addBoxCollider)
        {
            var bc = gameObject.GetComponent<BoxCollider>();
            if (bc == null) bc = gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 15.5f, 0) * vs;
            bc.size = new Vector3(48, 31, 92) * vs;
        }

        lastPos = transform.position; lastYaw = transform.eulerAngles.y;
    }

    void Clear()
    {
        wheels.Clear();
        links = new Transform[2][];
        if (modelRoot != null)
        {
            if (Application.isPlaying) Destroy(modelRoot.gameObject); else DestroyImmediate(modelRoot.gameObject);
            modelRoot = null;
        }
        foreach (var o in created)
        {
            if (o == null) continue;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
        created.Clear();
    }

    void OnDestroy() { Clear(); }

    Transform MakePart(string name, Transform parent, Func<VoxelModel> build, Vector3 pivotUnits, Vector3 localPosUnits, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosUnits * voxelSize;
        go.AddComponent<MeshFilter>().sharedMesh = CachedMesh(name, build, pivotUnits);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    void AddWheel(Transform holder, Mesh mesh, Material mat, int side, float sg, float z, float y, float edgeUnits)
    {
        var go = new GameObject("Wheel");
        go.transform.SetParent(holder, false);
        go.transform.localPosition = new Vector3(sg * WheelXu, y, z) * voxelSize;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var w = new Wheel();
        w.t = go.transform;
        w.radius = edgeUnits * voxelSize;
        w.side = side;
        w.baseRot = side == 0 ? Quaternion.identity : Quaternion.Euler(0, 180f, 0);
        w.t.localRotation = w.baseRot;
        wheels.Add(w);
    }

    // Меши одинаковые у всех танков, поэтому строим их один раз и переиспользуем (боты появляются мгновенно)
    static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

    Mesh CachedMesh(string name, Func<VoxelModel> build, Vector3 pivotUnits)
    {
        string key = variant + name + "|" + voxelSize.ToString("R") + "|" + pivotUnits.x + "," + pivotUnits.y + "," + pivotUnits.z;
        Mesh m;
        if (meshCache.TryGetValue(key, out m) && m != null) return m;
        m = MeshFromModel(build(), pivotUnits, name);
        meshCache[key] = m;
        return m;
    }

    Mesh MeshFromModel(VoxelModel model, Vector3 pivotUnits, string name)
    {
        MeshData md = model.ToMeshData(voxelSize, pivotUnits.x, pivotUnits.y, pivotUnits.z);
        int vc = md.V.Count / 3;
        var verts = new Vector3[vc];
        var norms = new Vector3[vc];
        var uvs = new Vector2[vc];
        float pw = T26Design.PaletteRGB.Length;
        for (int i = 0; i < vc; i++)
        {
            verts[i] = new Vector3(md.V[i * 3], md.V[i * 3 + 1], md.V[i * 3 + 2]);
            norms[i] = new Vector3(md.N[i * 3], md.N[i * 3 + 1], md.N[i * 3 + 2]);
            uvs[i] = new Vector2((md.C[i] + 0.5f) / pw, 0.5f);
        }
        var mesh = new Mesh();
        mesh.name = "T26_" + name;
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.uv = uvs;
        mesh.SetTriangles(md.T, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    Texture2D MakePaletteTexture()
    {
        var pal = T26Design.PaletteRGB;
        var tex = new Texture2D(pal.Length, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var cols = new Color32[pal.Length];
        for (int i = 0; i < pal.Length; i++) cols[i] = new Color32(pal[i][0], pal[i][1], pal[i][2], 255);
        tex.SetPixels32(cols);
        tex.Apply(false, false);
        tex.name = "T26_Palette";
        return tex;
    }

    Material MakeMaterial(Texture2D tex)
    {
        Material mat;
        if (materialOverride != null) mat = new Material(materialOverride);
        else
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            mat = new Material(sh);
        }
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        mat.name = "T26_Material";
        return mat;
    }

    // ------------------------------------------------------------ анимация
    void Update()
    {
        if (modelRoot == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float tl, tr;
        if (autoDriveFromMovement)
        {
            Vector3 d = transform.position - lastPos;
            float fwd = Vector3.Dot(d, transform.forward) / dt;
            float yaw = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y) * Mathf.Deg2Rad / dt;
            float half = TrackHalfWidth;
            tl = fwd + yaw * half;
            tr = fwd - yaw * half;
            lastPos = transform.position; lastYaw = transform.eulerAngles.y;
        }
        else { tl = manualL; tr = manualR; }

        float k = 1f - Mathf.Exp(-15f * dt);
        smoothL = Mathf.Lerp(smoothL, tl, k);
        smoothR = Mathf.Lerp(smoothR, tr, k);

        foreach (var w in wheels)
        {
            float sp = w.side == 0 ? smoothR : smoothL;      // side 0 = правый борт
            w.angle = Mathf.Repeat(w.angle + sp / w.radius * Mathf.Rad2Deg * dt, 360f);
            w.t.localRotation = Quaternion.AngleAxis(w.angle, Vector3.right) * w.baseRot;
        }

        for (int sd = 0; sd < 2; sd++)
            brokenAmt[sd] = Mathf.MoveTowards(brokenAmt[sd], trackBrokenTarget[sd] ? 1f : 0f, dt * 1.8f);
        if (!trackBrokenTarget[0]) phase[0] += smoothR * dt / voxelSize;
        if (!trackBrokenTarget[1]) phase[1] += smoothL * dt / voxelSize;
        UpdateLinks(0); UpdateLinks(1);

        if (recoil > 0f)
        {
            recoil = Mathf.MoveTowards(recoil, 0f, recoilReturnSpeed * dt);
            Gun.localPosition = gunRest - Vector3.forward * (recoil * recoilDistance);
        }
    }

    void InitBrokenChain()
    {
        sTopEnd = path.TopEndS;
        sFrontGround = path.FrontGroundS;
        float p2z = path.Z[1], p2y = path.Y[1];
        if (variant == 4)
        {
            // Т-50: верхняя ветка падает на шесть малых катков
            chainZ = new float[] { p2z, p2z + 8f, -28f, 34f, 43f, 50f, 57f, 160f };
            chainY = new float[] { p2y, 13f, 10.6f, 10.6f, 10f, 5f, 0.9f, 0.9f };
        }
        else if (variant == 3)
        {
            // БТ-7: провисшая ветка на катках, перед танком валяются звенья
            chainZ = new float[] { p2z, p2z + 8f, -34f, 32f, 42f, 49f, 56f, 160f };
            chainY = new float[] { p2y, 17f, 16.6f, 16.6f, 15f, 7f, 0.9f, 0.9f };
        }
        else if (variant == 2)
        {
            // БТ-5: то же, что у БТ-2, но катки чуть другие
            chainZ = new float[] { p2z, p2z + 8f, -32f, 31f, 41f, 48f, 55f, 160f };
            chainY = new float[] { p2y, 17f, 16.8f, 16.8f, 14.5f, 7f, 0.9f, 0.9f };
        }
        else if (variant == 1)
        {
            // БТ-2: провисшая верхняя ветка лежит на больших катках, перед танком валяются звенья
            chainZ = new float[] { p2z, p2z + 8f, -32f, 31f, 40f, 47f, 54f, 160f };
            chainY = new float[] { p2y, 16.6f, 17f, 17f, 14.5f, 7f, 0.9f, 0.9f };
        }
        else
        {
            chainZ = new float[] { p2z, p2z + 9f, -24f, 30f, 35f, 39f, 42f, 140f };
            chainY = new float[] { p2y, 11.5f, 9.9f, 9.8f, 9.0f, 4.5f, 0.9f, 0.9f };
        }
        chainCum = new float[chainZ.Length];
        for (int k = 1; k < chainZ.Length; k++)
        {
            float dz = chainZ[k] - chainZ[k - 1], dy = chainY[k] - chainY[k - 1];
            chainCum[k] = chainCum[k - 1] + Mathf.Sqrt(dz * dz + dy * dy);
        }
    }

    // положение звена в сбитой гусенице: d = расстояние от заднего (направляющего) колеса по цепочке
    void ChainSample(float d, out float z, out float y, out float tz, out float ty)
    {
        int n = chainZ.Length;
        int k = 0;
        while (k < n - 2 && chainCum[k + 1] < d) k++;
        float seg = chainCum[k + 1] - chainCum[k];
        float t = seg > 1e-4f ? Mathf.Clamp01((d - chainCum[k]) / seg) : 0f;
        z = Mathf.Lerp(chainZ[k], chainZ[k + 1], t);
        y = Mathf.Lerp(chainY[k], chainY[k + 1], t);
        float dz = chainZ[k + 1] - chainZ[k], dy = chainY[k + 1] - chainY[k];
        float l = Mathf.Sqrt(dz * dz + dy * dy);
        if (l < 1e-4f) { dz = 1f; dy = 0f; } else { dz /= l; dy /= l; }
        tz = -dz; ty = -dy;   // направление "по ходу гусеницы" (сверху назад), как в TrackPath
    }

    void UpdateLinks(int side)
    {
        if (links[side] == null || path == null) return;
        if (sTopEnd < 0f) InitBrokenChain();
        float sg = side == 0 ? 1f : -1f;
        float vs = voxelSize;
        float amt = brokenAmt[side];
        float e = amt * amt * (3f - 2f * amt);
        for (int i = 0; i < links[side].Length; i++)
        {
            float s = i * linkPitch - phase[side];
            s = s % path.Total; if (s < 0f) s += path.Total;
            float z, y, dz, dy;
            path.Sample(s, out z, out y, out dz, out dy);
            Transform t = links[side][i];
            Vector3 pos = new Vector3(sg * TrackXu, y, z);
            Quaternion rot = Quaternion.LookRotation(new Vector3(0, dy, dz), new Vector3(0, -dz, dy));

            if (e > 0.001f)
            {
                float d = -1f;
                if (s <= sTopEnd) d = sTopEnd - s;
                else if (s >= sFrontGround) d = sTopEnd + (path.Total - s);
                if (d >= 0f)
                {
                    float bz, by, tz, ty;
                    ChainSample(d, out bz, out by, out tz, out ty);
                    float h1 = ((i * 7919) % 100) / 100f - 0.5f;
                    float h2 = ((i * 104729) % 100) / 100f - 0.5f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(62f, 78f, d));   // дальше - валяются как попало
                    float bx = sg * TrackXu + h2 * 3.2f * k;
                    by += h1 * 0.5f * (1f - k) + Mathf.Abs(h2) * 0.6f * k;
                    Quaternion br = Quaternion.LookRotation(new Vector3(0, ty, tz), new Vector3(0, -tz, ty));
                    br = Quaternion.AngleAxis(h1 * 55f * k, Vector3.up) * br * Quaternion.AngleAxis(h2 * 35f * k, Vector3.forward);
                    pos = Vector3.Lerp(pos, new Vector3(bx, by, bz), e);
                    rot = Quaternion.Slerp(rot, br, e);
                }
            }
            t.localPosition = pos * vs;
            t.localRotation = rot;
        }
    }
}
}