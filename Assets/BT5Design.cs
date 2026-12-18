using System;
using System.Collections.Generic;
using UnityEngine;
using T26Voxel;

// БТ-5: корпус родственный БТ-2 (те же борта-крылья, клиновидный нос), но башня - большой цилиндрический "барабан"
// с коробчатой маской и длинной пушкой, сплошные штампованные катки, жалюзи радиатора на корме.
// Размеры сняты с фото музейного БТ-5 (вид сбоку): 1 воксель = 0.05 м. Оси: z вперёд, x вправо, y вверх.
public static class BT5Design
{
    public const float WheelX = 19.5f;
    public const float TrackX = 19.5f;

    // колёса с заднего на передний: ведущее (с отверстиями), 4 больших катка, направляющее
    public static readonly float[] CZ = { -47.6f, -34.1f, -16.7f, 8.5f, 31.8f, 49.1f };
    public static readonly float[] CY = { 11.8f, 8.6f, 8.6f, 8.6f, 8.6f, 12f };
    public static readonly float[] CR = { 6.2f, 8.1f, 8.1f, 8.1f, 8.1f, 5.7f };   // радиус центральной линии гусеницы
    public const float BigEdge = 7.6f, SprocketEdge = 5.7f, IdlerEdge = 5.2f;

    public static readonly Vector3 TurretPivot = new Vector3(0f, 29f, 6.5f);
    public static readonly Vector3 GunPivot = new Vector3(0f, 36f, 22f);
    public const float MuzzleZ = 25f;                    // дульный срез от оси ствола

    const int DECK = 29;

    static int R(double v) { return (int)Math.Round(v, MidpointRounding.AwayFromZero); }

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
    static int DeckTop(int z) { return z <= 21 ? DECK : DECK - R((z - 21) * 0.35); }   // спереди пологий лоб

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // тёмная начинка за колёсами
        for (int z = -50; z < 34; z++) m.Box(-17, 11, z, 17, 22, z + 1, T26Design.TRK);

        // борта-крылья: тёмная стенка (закрывает верх катков) + полка, спереди полка уходит вниз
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
        for (int z = -50; z < 50; z++)
        {
            int t = SlabTop(z);
            m.Set(21, t - 1, z, OLV_L); m.Set(-22, t - 1, z, OLV_L);
        }
        for (int z = 33; z < 47; z++)
        {
            int xi = InnerX(z);
            m.Box(-xi, 12, z, xi, 14, z + 1, OLV_D);
        }
        // клин носа
        for (int z = 30; z < 49; z++)
        {
            int hw = Math.Max(4, R(11.5 - (z - 30) * 0.42));
            int top = 24 - R(Math.Max(0, z - 33) * 0.55);
            m.Box(-hw, 12, z, hw, top, z + 1, OLV);
            if (top > 12) { m.Set(-hw, top - 1, z, OLV_L); m.Set(hw - 1, top - 1, z, OLV_L); }
        }
        m.Box(-4, 13, 48, -2, 15, 50, T26Design.RUST); m.Box(2, 13, 48, 4, 15, 50, T26Design.RUST);   // буксирные крюки

        // корма и скобы
        m.Box(-15, 14, -52, 15, 24, -42, OLV);
        foreach (int x0 in new[] { 9, 6, 2, -3, -9 }) m.Box(x0, 15, -56, x0 + 2, 22, -52, OLV_D);

        // рубка: бортовая коробка до палубы, пологий лоб
        for (int z = -42; z < 36; z++)
        {
            int hw = HwS(z), yt = DeckTop(z);
            if (yt > 24) m.Box(-hw, 24, z, hw, yt, z + 1, OLV);
        }
        for (int z = -40; z <= 27; z += 4)
        {
            int hw = HwS(z);
            m.Set(-hw, 26, z, OLV_L); m.Set(hw - 1, 26, z, OLV_L);
        }
        m.Box(-15, 27, -42, -14, 28, 21, OLV_D); m.Box(14, 27, -42, 15, 28, 21, OLV_D);   // поясок вдоль борта
        // люк механика на лобовой плите
        for (int z = 24; z < 30; z++)
        {
            int yt = DeckTop(z);
            for (int x = -7; x < 7; x++) m.Set(x, yt - 1, z, OLV_L);
        }
        m.Set(-5, DeckTop(26) - 1, 26, T26Design.STL); m.Set(4, DeckTop(26) - 1, 26, T26Design.STL);

        // палуба за башней приподнята; моторная секция ещё выше, на ней жалюзи радиатора
        m.Box(-10, DECK, -40, 10, DECK + 2, -6, OLV);
        m.Box(-10, DECK + 1, -40, -9, DECK + 2, -6, OLV_D); m.Box(9, DECK + 1, -40, 10, DECK + 2, -6, OLV_D);
        m.Box(-12, DECK + 2, -41, 12, DECK + 3, -23, OLV);
        m.Box(-11, DECK + 3, -41, 11, DECK + 4, -24, OLV_D);
        for (int z = -40; z < -24; z += 2) m.Box(-10, DECK + 3, z, 10, DECK + 4, z + 1, T26Design.GRL);
        // две задние лампы: короткие цилиндры, торчат назад над жалюзи
        foreach (int sx in new[] { -6, 6 })
        {
            for (int z = -44; z < -36; z++)
                for (int x = sx - 2; x < sx + 2; x++)
                    for (int y = DECK + 2; y < DECK + 6; y++)
                    {
                        double dx = x + 0.5 - sx, dy = y + 0.5 - (DECK + 4);
                        if (Math.Sqrt(dx * dx + dy * dy) <= 1.8) m.Set(x, y, z, OLV_D);
                    }
            for (int x = sx - 1; x < sx + 1; x++)
                for (int y = DECK + 3; y < DECK + 5; y++) m.Set(x, y, -45, T26Design.LENS);
        }
        // поручни по бортам палубы
        foreach (int sx in new[] { -14, 13 })
        {
            m.Box(sx, DECK + 1, -24, sx + 1, DECK + 2, -6, T26Design.STL);
            foreach (int pz in new[] { -24, -15, -6 }) m.Box(sx, DECK, pz, sx + 1, DECK + 1, pz + 1, T26Design.STL);
        }
        // глушитель поперёк кормы между гусеницами, с фланцами по краям
        m.CylX(15f, -54.5f, 0f, 3.3f, -13, 13, T26Design.RUST);
        m.CylX(15f, -54.5f, 0f, 4.5f, -14, -13, OLV_D);
        m.CylX(15f, -54.5f, 0f, 4.5f, 13, 14, OLV_D);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // цилиндрический барабан-эллипс (длиннее, чем шире), корма и перед почти вертикальны, к крыше чуть сужается
    const float TAX = 12.5f, TAZ = 14.5f, TCZ = 6.5f;

    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;
        m.CylY(0f, TCZ, 11.5f, 29, 31, OLV_D);                  // шейка погона
        for (int x = -15; x < 15; x++)
            for (int z = -12; z < 24; z++)
                for (int y = 31; y < 42; y++)
                {
                    float k = (y - 31) / 10f;
                    float ax = TAX - 1.4f * k, az = TAZ - 1.6f * k;
                    float dx = (x + 0.5f) / ax, dz = (z + 0.5f - TCZ) / az;
                    if (dx * dx + dz * dz <= 1f) m.Set(x, y, z, OLV);
                }
        // заклёпочные пояса
        foreach (int ry in new[] { 33, 38 })
        {
            float k = (ry - 31) / 10f;
            for (int i = 0; i < 48; i++)
            {
                float a = i * 2f * (float)Math.PI / 48f;
                int x = (int)Math.Floor((TAX - 1.4f * k - 0.5f) * Math.Sin(a));
                int z = (int)Math.Floor(TCZ + (TAZ - 1.6f * k - 0.5f) * Math.Cos(a));
                if (m.Has(x, ry, z)) m.Set(x, ry, z, OLV_D);
            }
        }
        // вертикальные швы листов
        foreach (float a in new[] { 0.6f, 2.5f, 3.8f, 5.7f })
            for (int y = 31; y < 41; y++)
            {
                float k = (y - 31) / 10f;
                int x = (int)Math.Floor((TAX - 1.4f * k - 0.5f) * Math.Sin(a));
                int z = (int)Math.Floor(TCZ + (TAZ - 1.6f * k - 0.5f) * Math.Cos(a));
                if (m.Has(x, y, z)) m.Set(x, y, z, OLV_L);
            }
        // смотровые щели по бортам
        for (int z = 10; z < 14; z++)
            for (int xs = 10; xs <= 12; xs++)
            {
                if (m.Has(xs, 37, z)) m.Set(xs, 37, z, T26Design.BLK);
                if (m.Has(-xs - 1, 37, z)) m.Set(-xs - 1, 37, z, T26Design.BLK);
            }
        // люк (рамка) на крыше, вентилятор и колпак
        System.Func<int, int, int> topY = (x, z) =>
        {
            for (int y = 48; y > 28; y--) if (m.Has(x, y, z)) return y;
            return -1;
        };
        for (int x = -3; x < 6; x++)
            for (int z = 2; z < 10; z++)
                if (x == -3 || x == 5 || z == 2 || z == 9) { int y = topY(x, z); if (y >= 0) m.Set(x, y, z, OLV_D); }
        m.CylY(-5f, -1f, 1.4f, 42, 44, OLV_D);
        m.Box(2, 42, 13, 5, 43, 15, OLV_D);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ ПУШКА (ось на GunPivot)
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        m.Box(-6, 31, 19, 6, 40, 26, T26Design.OLV);                  // коробчатая маска
        m.Box(-6, 39, 19, 6, 40, 26, T26Design.OLV_L);
        m.Box(-6, 31, 25, 6, 40, 26, T26Design.OLV_D);
        m.Box(-2, 34, 26, 2, 38, 32, T26Design.OLV_D);                // люлька
        m.Box(-1, 35, 32, 1, 37, 46, T26Design.OLV_D);                // длинный ствол
        m.Box(-1, 35, 46, 1, 37, 47, T26Design.BLK);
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
