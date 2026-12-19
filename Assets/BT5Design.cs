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

    // колёса с заднего на передний: ведущее (с отверстиями), 4 больших катка, направляющее (замеры по чертежу, 1 воксель = 0.05 м)
    public static readonly float[] CZ = { -46.7f, -32.2f, -14.3f, 9.6f, 31.4f, 48.3f };
    public static readonly float[] CY = { 10.8f, 8.6f, 8.6f, 8.6f, 8.6f, 11.4f };
    public static readonly float[] CR = { 6.5f, 8.1f, 8.1f, 8.1f, 8.1f, 5.4f };   // радиус центральной линии гусеницы
    public const float BigEdge = 7.6f, SprocketEdge = 6.0f, IdlerEdge = 4.9f;

    public static readonly Vector3 TurretPivot = new Vector3(0f, 28f, 7f);
    public static readonly Vector3 GunPivot = new Vector3(0f, 36f, 26f);
    public const float MuzzleZ = 25f;                    // дульный срез от оси ствола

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
        if (z <= 46) return Math.Max(9, 15 - R((z - 22) * 0.26));   // клин рубки сужается к носу
        return 4;
    }
    static int NoseTop(int z)
    {
        if (z <= 22) return DECK;
        if (z <= 32) return DECK - R((z - 22) * 0.5);                // скошенный лоб
        if (z <= 46) return 23 - R((z - 32) * 0.1);
        return 21;
    }
    static int InnerX(int z) { return z <= 22 ? 15 : Math.Max(9, HwS(z)); }

    // ------------------------------------------------------------------ КОРПУС
    public static VoxelModel BuildHull()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // тёмная начинка за колёсами
        for (int z = -50; z < 34; z++) m.Box(-17, 11, z, 17, 22, z + 1, T26Design.TRK);

        // борта-крылья: тёмная стенка (закрывает верх катков) + полка; спереди полка уходит вниз
        int[] rim = { 0, 1, 1, 2, 3 };
        for (int z = -56; z < 56; z++)
        {
            int top = SlabTop(z), bot = SlabBot(z);
            int xi = InnerX(z);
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
        // корма: центр заканчивается раньше бортов
        m.Box(-15, 14, -48, 15, 24, -42, OLV);

        // рубка: бортовая коробка, клин спереди со скошенным лбом, нос
        for (int z = -42; z < 49; z++)
        {
            int hw = HwS(z), yt = NoseTop(z);
            int lo = z <= 22 ? 24 : 12;
            if (yt > lo) m.Box(-hw, lo, z, hw, yt, z + 1, OLV);
            if (z > 22 && z <= 46) { m.Set(-hw, yt - 1, z, OLV_L); m.Set(hw - 1, yt - 1, z, OLV_L); }
        }
        for (int z = -40; z < 22; z += 4) { m.Set(-15, 26, z, OLV_L); m.Set(14, 26, z, OLV_L); }
        m.Box(-15, 26, -42, -14, 27, 22, OLV_D); m.Box(14, 26, -42, 15, 27, 22, OLV_D);
        // люки на скошенном лбу
        for (int z = 24; z < 31; z++)
        {
            int yt = NoseTop(z);
            for (int x = -6; x < 6; x++) m.Set(x, yt - 1, z, OLV_L);
        }
        m.Box(-4, 13, 48, -2, 15, 50, T26Design.RUST); m.Box(2, 13, 48, 4, 15, 50, T26Design.RUST);   // буксирные крюки

        // палуба за башней: низкая платформа с круглым люком, затем жалюзи радиатора
        m.Box(-12, DECK, -21, 12, DECK + 2, -10, OLV);
        m.CylY(0f, -15.5f, 3.4f, DECK + 2, DECK + 3, OLV_D);
        m.Box(-12, DECK, -40, 12, DECK + 2, -26, OLV);
        for (int z = -39; z < -27; z += 2) m.Box(-11, DECK + 1, z, 11, DECK + 2, z + 1, T26Design.GRL);
        // две длинные трубы, торчат назад над кормой
        foreach (int sx in new[] { -6, 6 })
            for (int z = -51; z < -36; z++)
                for (int x = sx - 2; x < sx + 2; x++)
                    for (int y = DECK + 1; y < DECK + 5; y++)
                    {
                        double dx = x + 0.5 - sx, dy = y + 0.5 - (DECK + 3);
                        if (Math.Sqrt(dx * dx + dy * dy) <= 1.3) m.Set(x, y, z, T26Design.STL);
                    }
        // поручни по бортам палубы
        foreach (int sx in new[] { -14, 13 })
        {
            m.Box(sx, DECK + 2, -24, sx + 1, DECK + 3, -6, T26Design.STL);
            foreach (int pz in new[] { -24, -15, -6 }) m.Box(sx, DECK, pz, sx + 1, DECK + 2, pz + 1, T26Design.STL);
        }
        // глушитель низко под кормой между гусеницами
        m.CylX(11.5f, -47f, 0f, 2.8f, -13, 13, T26Design.RUST);

        T26Design.Weather(m, 0);
        return m;
    }

    // ------------------------------------------------------------------ БАШНЯ
    // яйцевидный в плане барабан: большой круг спереди, малый сзади, между ними касательные
    const float TR = 12.7f, RR = 8.2f, TZF = 24.4f, TZR = -10.2f;

    static bool TurIn(int x, int z, float k)
    {
        float R_ = TR - 0.8f * k, zf = TZF - 0.8f * k - R_;
        float rr = RR - 0.6f * k, zr = TZR + rr;
        float cx = x + 0.5f, cz = z + 0.5f;
        for (int i = 0; i < 26; i++)
        {
            float t = i / 25f;
            float c = zr + (zf - zr) * t, r = rr + (R_ - rr) * t;
            if (cx * cx + (cz - c) * (cz - c) <= r * r) return true;
        }
        return false;
    }

    public static VoxelModel BuildTurret()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_D = T26Design.OLV_D;
        m.CylY(0f, 7f, 11.5f, 28, 29, OLV_D);                    // шейка погона
        for (int x = -15; x < 15; x++)
            for (int z = -13; z < 28; z++)
                for (int y = 29; y < 41; y++)
                    if (TurIn(x, z, (y - 29) / 11f)) m.Set(x, y, z, OLV);
        // заклёпки по краю на двух уровнях
        foreach (int ry in new[] { 31, 36 })
        {
            float k = (ry - 29) / 11f;
            for (int x = -15; x < 15; x++)
                for (int z = -13; z < 28; z++)
                    if (m.Has(x, ry, z) && !(TurIn(x + 1, z, k) && TurIn(x - 1, z, k) && TurIn(x, z + 1, k) && TurIn(x, z - 1, k)))
                        if (((x + z) % 3 + 3) % 3 == 0) m.Set(x, ry, z, OLV_D);
        }
        // верхняя точка колонки (для люков на крыше)
        System.Func<int, int, int> topY = (x, z) =>
        {
            for (int y = 48; y > 28; y--) if (m.Has(x, y, z)) return y;
            return -1;
        };
        for (int x = 1; x < 9; x++)
            for (int z = -6; z < 5; z++)
                if (x == 1 || x == 8 || z == -6 || z == 4) { int y = topY(x, z); if (y >= 0) m.Set(x, y, z, OLV_D); }
        m.CylY(0f, 15f, 2.3f, 41, 46, OLV_D);                    // вертикальный патрубок на крыше
        m.CylY(0f, 15f, 1.3f, 46, 47, T26Design.STL);
        m.CylY(-6f, 3f, 2.2f, 41, 42, OLV_D);
        m.CylY(6f, -5f, 2f, 41, 42, OLV_D);

        T26Design.Weather(m, 0);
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

    // маска как на чертеже: широкая цилиндрическая "люлька" (ось вдоль x, скруглена сверху спереди),
    // на ней квадратная плита с круглым бобышкой пушки и коробочка спаренного пулемёта слева-снизу
    public static VoxelModel BuildGun()
    {
        var m = new VoxelModel();
        const int OLV = T26Design.OLV, OLV_L = T26Design.OLV_L, OLV_D = T26Design.OLV_D;

        // люлька 13 x 8.6 вокселей, профиль сбоку - "D": плоская сзади, закругление сверху спереди
        for (int x = -7; x < 7; x++)
            for (int y = 30; y < 38; y++)
                for (int z = 22; z < 28; z++)
                {
                    float fy = y + 0.5f, fz = z + 0.5f;
                    if (fz > 23.5f && fy > 34.2f)
                    {
                        float dz = fz - 23.5f, dy = fy - 34.2f;
                        if (dz * dz + dy * dy > 4.1f * 4.1f) continue;   // скругление
                    }
                    int c = OLV;
                    if (Math.Abs(x + 0.5f) > 6f) c = OLV_D;                 // торцы потемнее
                    else if (y == 37 || (z == 27 && y > 33)) c = OLV_L;     // светлая кромка на скруглении
                    m.Set(x, y, z, c);
                }
        // квадратная плита на лице люльки
        m.Box(-4, 31, 28, 4, 38, 29, OLV_L);
        m.Box(-4, 31, 28, -3, 38, 29, OLV);                            // рамка плиты слева
        m.Box(3, 31, 28, 4, 38, 29, OLV);                              // и справа
        // бобышка пушки
        CylZ(m, 0f, 36f, 2.9f, 28, 30, OLV_D);
        // ствол: толстая рубашка, ступень потоньше, тонкий ствол с дульным срезом
        CylZ(m, 0f, 36f, 2.1f, 30, 35, OLV);
        CylZ(m, 0f, 36f, 2.1f, 34, 35, OLV_D);
        CylZ(m, 0f, 36f, 1.6f, 35, 41, OLV_D);
        CylZ(m, 0f, 36f, 1.0f, 41, 51, OLV_D);
        CylZ(m, 0f, 36f, 1.0f, 50, 51, T26Design.BLK);
        // спаренный пулемёт: коробка слева-снизу и ствол пулемёта
        m.Box(-6, 31, 27, -3, 34, 32, OLV_D);
        m.Box(-5, 32, 32, -4, 33, 36, T26Design.BLK);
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
