using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Воксельный лёгкий танк (как на фотке, типа Т-26) из кубиков по 10 см.
/// Танк смотрит вперёд по +Z, начало координат (0,0,0) = земля по центру танка.
///
/// Как пользоваться:
///  1) Создай пустой GameObject, повесь этот скрипт, жми Play (или ПКМ по компоненту -> "Build tank").
///  2) turret  - вращай по Y за мышкой.
///  3) muzzle  - отсюда спавни снаряд (muzzle.forward).
///  4) UpdateTracks(leftDist, rightDist) - анимация гусениц по пройденному пути.
/// </summary>
public class VoxelTankT26 : MonoBehaviour
{
    const float V = 0.1f; // 1 воксель = 10 см
    static readonly Vector3 RootPivot = new Vector3(0, 0, 24);
    static readonly Vector3 TurretPivot = new Vector3(0, 17, 22);

    [Tooltip("Можно оставить пустым - материал с палитрой создастся сам.")]
    public Material material;
    public bool buildOnStart = true;

    [HideInInspector] public Transform turret;
    [HideInInspector] public Transform muzzle;

    readonly GameObject[] leftTrack = new GameObject[2];
    readonly GameObject[] rightTrack = new GameObject[2];

    // ---------------------------------------------------------------- палитра
    enum C { Olive, OliveLt, OliveDk, Red, White, Slit, Metal, Track1, Track2, Wheel, Hub, Lamp, Grille }

    static readonly Color32[] Pal =
    {
        new Color32(88, 99, 52, 255),    // Olive
        new Color32(105, 117, 62, 255),  // OliveLt
        new Color32(66, 76, 38, 255),    // OliveDk (заклёпки, тени)
        new Color32(196, 36, 32, 255),   // Red (полоса на башне)
        new Color32(226, 226, 214, 255), // White (смотровые щели)
        new Color32(38, 40, 34, 255),    // Slit
        new Color32(72, 74, 70, 255),    // Metal (поручневая антенна)
        new Color32(76, 86, 44, 255),    // Track1
        new Color32(56, 64, 32, 255),    // Track2
        new Color32(122, 132, 68, 255),  // Wheel
        new Color32(48, 54, 28, 255),    // Hub
        new Color32(205, 220, 235, 255), // Lamp
        new Color32(44, 50, 28, 255),    // Grille
    };

    // ---------------------------------------------------------------- набор вокселей
    class VoxelSet
    {
        public readonly Dictionary<Vector3Int, C> d = new Dictionary<Vector3Int, C>();

        public void Set(int x, int y, int z, C c) { d[new Vector3Int(x, y, z)] = c; }

        // симметрично: sx = 0.. (расстояние от центральной плоскости), x = sx и x = -sx-1
        public void Sym(int sx, int y, int z, C c) { Set(sx, y, z, c); Set(-sx - 1, y, z, c); }

        public void SymNew(int sx, int y, int z, C c) { Add(sx, y, z, c); Add(-sx - 1, y, z, c); }

        void Add(int x, int y, int z, C c)
        {
            var k = new Vector3Int(x, y, z);
            if (!d.ContainsKey(k)) d[k] = c;
        }
    }

    // ---------------------------------------------------------------- общие функции формы
    static int Fender(int z) { return 10 + (3 * z) / 48; } // верх крыла (наклон как на фотке)

    static int Yb(int z) // низ гусеницы по z
    {
        if (z >= 41) return Mathf.CeilToInt((z - 40) * 1.2f);
        if (z <= 4)
        {
            float dz = z + 0.5f - 3.5f;
            float h = dz < 0 ? Mathf.Sqrt(Mathf.Max(0f, 12.25f - dz * dz)) : 3.5f;
            return Mathf.Max(0, Mathf.RoundToInt(5.5f - h));
        }
        if (z <= 6) return 1;
        return 0;
    }

    static bool InTrack(int z, int y) { return z >= 0 && z <= 48 && y >= Yb(z) && y <= Fender(z) - 1; }

    static int Hash(int x, int y, int z)
    {
        unchecked
        {
            int h = x * 73856093 ^ y * 19349663 ^ z * 83492791;
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return h & 0x7fffffff;
        }
    }

    static C Armor(int x, int y, int z) // оливковая броня с лёгким шумом и "заклёпками"
    {
        int h = Hash(x, y, z) % 16;
        return h == 0 ? C.OliveDk : (h < 4 ? C.OliveLt : C.Olive);
    }

    // ---------------------------------------------------------------- колёса (рисуются на внешней стороне гусеницы)
    static readonly int[] RoadZ = { 41, 36, 32, 27, 23, 18, 14, 9 };
    static readonly int[] RollerZ = { 38, 29, 20, 12 };

    static bool Disk(float pz, float py, float cz, float cy, float r, bool spoked, out C col)
    {
        col = C.Wheel;
        float dz = pz - cz, dy = py - cy, d2 = dz * dz + dy * dy;
        if (d2 > r * r) return false;
        if (d2 <= (spoked ? 1.3f : 0.6f)) { col = C.Hub; return true; }
        if (spoked && d2 < (r - 1f) * (r - 1f))
        {
            float a = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg + 180f;
            col = Mathf.Repeat(a, 72f) < 26f ? C.Wheel : C.OliveDk; // 5 спиц
            return true;
        }
        col = C.Wheel;
        return true;
    }

    static bool WheelColor(int z, int y, out C col)
    {
        float pz = z + 0.5f, py = y + 0.5f;
        if (Disk(pz, py, 44.5f, 8f, 3.5f, true, out col)) return true;   // передний ведущий
        if (Disk(pz, py, 3.5f, 5.5f, 3.5f, true, out col)) return true;  // задний
        foreach (int rz in RoadZ)
            if (Disk(pz, py, rz + 0.5f, 2f, 2.2f, false, out col)) return true;
        foreach (int rz in RollerZ)
            if (Disk(pz, py, rz + 0.5f, Fender(rz) - 2.5f, 1.3f, false, out col)) return true;
        col = C.Wheel;
        return false;
    }

    // ---------------------------------------------------------------- гусеницы (2 фазы для анимации)
    static VoxelSet BuildTracks(int phase)
    {
        var s = new VoxelSet();
        for (int z = 0; z <= 48; z++)
        {
            int top = Fender(z) - 1;
            for (int y = Yb(z); y <= top; y++)
            {
                bool edge = !InTrack(z + 1, y) || !InTrack(z - 1, y) || !InTrack(z, y + 1) || !InTrack(z, y - 1);
                for (int sx = 9; sx <= 11; sx++)
                {
                    C c;
                    if (edge) c = ((z + y + phase) & 1) == 0 ? C.Track1 : C.Track2;
                    else c = Armor(sx, y, z);

                    if (sx == 11 && !edge && WheelColor(z, y, out C wc)) c = wc;
                    s.Sym(sx, y, z, c);
                }
            }
        }
        return s;
    }

    // ---------------------------------------------------------------- корпус
    static VoxelSet BuildHull()
    {
        var s = new VoxelSet();

        // палуба + крылья (на одном уровне, с наклоном)
        for (int z = 1; z <= 47; z++)
        {
            int f = Fender(z);
            for (int sx = 0; sx <= 11; sx++) s.Sym(sx, f, z, Armor(sx, f, z));
        }

        // нижний корпус
        for (int z = 3; z <= 46; z++)
        {
            int f = Fender(z);
            int bottom = z >= 43 ? 3 + (z - 42) : 3;
            for (int sx = 0; sx <= 8; sx++)
                for (int y = bottom; y < f; y++)
                    s.Sym(sx, y, z, y == 3 ? C.OliveDk : Armor(sx, y, z));
        }

        // боевая рубка под башней
        for (int z = 18; z <= 32; z++)
            for (int sx = 0; sx <= 8; sx++)
                for (int y = Fender(z) + 1; y <= 16; y++)
                {
                    if (y == 16 && z == 32) continue; // скос спереди
                    s.Sym(sx, y, z, Armor(sx, y, z));
                }

        // моторное отделение сзади (наклонная крыша + решётки по бокам)
        for (int z = 9; z <= 17; z++)
        {
            int top = Mathf.RoundToInt(12 + (z - 9) * 3f / 8f);
            for (int sx = 0; sx <= 6; sx++)
                for (int y = Fender(z) + 1; y <= top; y++)
                {
                    C c = Armor(sx, y, z);
                    if (sx == 6 && ((z + y) & 1) == 0) c = C.Grille;
                    s.Sym(sx, y, z, c);
                }
        }

        // задний брызговик
        for (int z = 2; z <= 3; z++)
            for (int sx = 0; sx <= 9; sx++)
                for (int y = 11; y <= 13; y++)
                    s.Sym(sx, y, z, Armor(sx, y, z));

        // фара слева
        foreach (int x in new[] { -8, -7 })
            foreach (int y in new[] { 14, 15 })
                s.Set(x, y, 33, C.Lamp);

        // люк механика-водителя на носу
        for (int x = -7; x <= -4; x++)
            for (int z = 36; z <= 38; z++)
                s.Set(x, Fender(z) + 1, z, C.OliveDk);

        return s;
    }

    // ---------------------------------------------------------------- башня
    static bool TurretPlan(int sx, int z)
    {
        if (sx < 0 || sx > 6 || z < 12 || z > 31) return false;
        int e = Mathf.Min(31 - z, z - 12);
        return !(e < sx - 3); // срезанные углы
    }

    static VoxelSet BuildTurret()
    {
        var s = new VoxelSet();

        for (int sx = 0; sx <= 6; sx++)
            for (int z = 12; z <= 31; z++)
            {
                if (!TurretPlan(sx, z)) continue;
                bool outer = !TurretPlan(sx + 1, z) || !TurretPlan(sx, z + 1) || !TurretPlan(sx, z - 1);
                for (int y = 17; y <= 22; y++)
                {
                    C c = Armor(sx, y, z);
                    if (outer)
                    {
                        if (y == 21) c = C.Red;                                  // красная полоса
                        else if (y == 20) c = (z % 3 == 0) ? C.Slit : C.White;   // белая полоса со щелями
                    }
                    s.Sym(sx, y, z, c);
                }
            }

        // командирская башенка
        for (int sx = 0; sx <= 1; sx++)
            for (int z = 25; z <= 28; z++)
                for (int y = 23; y <= 25; y++)
                    s.Sym(sx, y, z, y == 25 ? C.OliveDk : Armor(sx, y, z));

        // маска орудия
        for (int sx = 0; sx <= 2; sx++)
            for (int z = 32; z <= 34; z++)
                for (int y = 17; y <= 22; y++)
                {
                    if (sx == 2 && (y == 17 || y == 22)) continue;
                    s.Sym(sx, y, z, C.OliveLt);
                }

        // утолщение у основания ствола
        for (int sx = 0; sx <= 1; sx++)
            for (int z = 35; z <= 39; z++)
                for (int y = 18; y <= 21; y++)
                    s.Sym(sx, y, z, Armor(sx, y, z));

        // ствол
        for (int z = 40; z <= 47; z++)
            for (int y = 19; y <= 20; y++)
                s.Sym(0, y, z, C.Olive);

        // поручневая антенна вокруг башни
        for (int z = 9; z <= 33; z++) s.Sym(8, 24, z, C.Metal);
        for (int sx = 0; sx <= 8; sx++) { s.Sym(sx, 24, 33, C.Metal); s.Sym(sx, 24, 9, C.Metal); }
        foreach (int z in new[] { 30, 21, 12 })
        {
            s.SymNew(8, 24, z, C.Metal);
            s.SymNew(7, 23, z, C.Metal);
            s.SymNew(7, 22, z, C.Metal);
        }

        return s;
    }

    // ---------------------------------------------------------------- запекание в меш
    static readonly Vector3Int[] Dirs =
    {
        new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
        new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
        new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
    };

    static Mesh Bake(VoxelSet s, Vector3 pivot, Func<Vector3Int, bool> filter)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        foreach (var kv in s.d)
        {
            Vector3Int p = kv.Key;
            if (filter != null && !filter(p)) continue;
            float u = ((int)kv.Value + 0.5f) / Pal.Length;

            for (int f = 0; f < 6; f++)
            {
                Vector3Int n = Dirs[f];
                if (s.d.ContainsKey(p + n)) continue; // скрытая грань

                int ax = f / 2, ju = (ax + 1) % 3, kv2 = (ax + 2) % 3;
                Vector3 o = p;
                if (n[ax] > 0) o[ax] += 1f;
                Vector3 du = Vector3.zero; du[ju] = 1f;
                Vector3 dv = Vector3.zero; dv[kv2] = 1f;

                Vector3 v0 = o, v1 = o + du, v2 = o + du + dv, v3 = o + dv;
                Vector3 nf = new Vector3(n.x, n.y, n.z);
                bool flip = Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), nf) < 0f;

                int b = verts.Count;
                verts.Add((v0 - pivot) * V); verts.Add((v1 - pivot) * V);
                verts.Add((v2 - pivot) * V); verts.Add((v3 - pivot) * V);
                for (int i = 0; i < 4; i++) { norms.Add(nf); uvs.Add(new Vector2(u, 0.5f)); }

                if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
            }
        }

        var m = new Mesh { name = "VoxelPart", indexFormat = IndexFormat.UInt32 };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- материал
    static Texture2D MakePalette()
    {
        var t = new Texture2D(Pal.Length, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "TankPalette"
        };
        t.SetPixels32(Pal);
        t.Apply(false, false);
        return t;
    }

    static Material MakeMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh) { name = "TankPaletteMat" };
        m.mainTexture = MakePalette();
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    // ---------------------------------------------------------------- сборка
    void Start() { if (buildOnStart) Build(); }

    [ContextMenu("Build tank")]
    public void Build()
    {
        for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);

        if (material == null) material = MakeMaterial();
        else material.mainTexture = MakePalette();

        MakePart("Hull", transform, Vector3.zero, Bake(BuildHull(), RootPivot, null));

        for (int ph = 0; ph < 2; ph++)
        {
            VoxelSet tr = BuildTracks(ph);
            leftTrack[ph] = MakePart("TrackL_" + ph, transform, Vector3.zero, Bake(tr, RootPivot, p => p.x < 0));
            rightTrack[ph] = MakePart("TrackR_" + ph, transform, Vector3.zero, Bake(tr, RootPivot, p => p.x >= 0));
        }
        UpdateTracks(0f, 0f);

        GameObject t = MakePart("Turret", transform, (TurretPivot - RootPivot) * V, Bake(BuildTurret(), TurretPivot, null));
        turret = t.transform;

        var mz = new GameObject("Muzzle");
        mz.transform.SetParent(turret, false);
        mz.transform.localPosition = (new Vector3(0, 20, 48) - TurretPivot) * V; // конец ствола
        muzzle = mz.transform;
    }

    GameObject MakePart(string partName, Transform parent, Vector3 localPos, Mesh mesh)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    static void Kill(GameObject go)
    {
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    /// <summary>Анимация гусениц: передавай пройденный путь каждой стороны в метрах (назад = минус).</summary>
    public void UpdateTracks(float leftDistance, float rightDistance)
    {
        SetPhase(leftTrack, leftDistance);
        SetPhase(rightTrack, rightDistance);
    }

    static void SetPhase(GameObject[] pair, float dist)
    {
        if (pair[0] == null || pair[1] == null) return;
        int i = Mathf.FloorToInt(dist / V) & 1;
        pair[i].SetActive(true);
        pair[1 - i].SetActive(false);
    }
}