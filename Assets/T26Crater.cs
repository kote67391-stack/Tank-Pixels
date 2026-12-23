// ============================================================================
//  T26Crater.cs - попадание снаряда в землю: воронка из кубиков и разлетающаяся грязь.
//  Вешать ничего не надо: вызывается из T26Shell.
//  Землю не режем: воронка лежит сверху (тёмная середина + бугристый вал по краю).
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace T26Voxel
{
    public class T26Crater : MonoBehaviour
    {
        const float Cube = 0.1f;          // размер кубика воронки, м
        const float Radius = 0.85f;       // радиус воронки, м
        const float Life = 60f;           // сколько секунд лежит воронка
        const int MaxCraters = 60;
        const int Variants = 4;

        static readonly List<T26Crater> alive = new List<T26Crater>();
        static readonly Mesh[] meshes = new Mesh[Variants];
        static Material[] mats;

        // цвета земли: дно (почти чёрное), внутренний склон, свежая земля, сухие комья
        static readonly Color32[] Dirt =
        {
            new Color32(33, 24, 16, 255), new Color32(58, 42, 27, 255),
            new Color32(94, 69, 43, 255), new Color32(128, 100, 66, 255)
        };

        float t, size;

        // точка попадания в землю и нормаль поверхности
        public static void Make(Vector3 point, Vector3 normal)
        {
            EnsureMats();
            int v = Random.Range(0, Variants);
            if (meshes[v] == null) meshes[v] = BuildMesh();

            var go = new GameObject("T26_Crater");
            go.transform.position = point + normal * 0.01f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[v];
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var c = go.AddComponent<T26Crater>();
            c.size = Random.Range(0.85f, 1.15f);
            go.transform.localScale = Vector3.one * c.size;

            alive.Add(c);
            while (alive.Count > MaxCraters)
            {
                T26Crater old = alive[0];
                alive.RemoveAt(0);
                if (old != null) Destroy(old.gameObject);
            }

            Spray(point, normal);
        }

        // грязь во все стороны: комья, фонтан вверх и облако пыли
        public static void Spray(Vector3 point, Vector3 normal)
        {
            EnsureMats();
            int clods = Mathf.RoundToInt(Random.Range(34, 46) * T26Settings.Dirt);
            for (int i = 0; i < clods; i++)
            {
                Vector2 side = Random.insideUnitCircle;
                bool column = i % 4 == 0;   // часть комьев летит столбом вверх
                Vector3 vel = column
                    ? new Vector3(side.x * 1.2f, Random.Range(5f, 9f), side.y * 1.2f)
                    : new Vector3(side.x * Random.Range(2f, 6f), Random.Range(2f, 5.5f), side.y * Random.Range(2f, 6f));
                float s = Random.Range(0.04f, 0.13f);
                T26Dirt.Make(point + normal * 0.08f, vel, s, point.y, mats[Random.Range(1, mats.Length)]);
            }
            for (int i = 0; i < 9; i++)
            {
                Vector3 off = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.1f, 0.5f), Random.Range(-0.5f, 0.5f));
                Vector3 vel = new Vector3(off.x * 1.5f, Random.Range(0.6f, 2.2f), off.z * 1.5f);
                Color col = Random.value < 0.5f ? new Color(0.42f, 0.33f, 0.23f) : new Color(0.53f, 0.44f, 0.32f);
                T26Fx.Puff(point + off, vel, Random.Range(0.18f, 0.34f), Random.Range(0.7f, 1.4f), col, true);
            }
        }

        static void EnsureMats()
        {
            if (mats != null && mats[0] != null) return;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            mats = new Material[Dirt.Length];
            for (int i = 0; i < Dirt.Length; i++)
            {
                var m = new Material(sh);
                Color c = Dirt[i];
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
                m.hideFlags = HideFlags.HideAndDontSave;
                mats[i] = m;
            }
        }

        // сетка воронки: столбики кубиков разной высоты, у каждого цвета свой подмеш
        static Mesh BuildMesh()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>[Dirt.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();

            int n = Mathf.CeilToInt(Radius * 1.35f / Cube);
            for (int x = -n; x <= n; x++)
                for (int z = -n; z <= n; z++)
                {
                    float d = Mathf.Sqrt(x * x + z * z) * Cube / Radius + Random.Range(-0.1f, 0.1f);
                    float h; int col;
                    if (d < 0.4f) { h = 0.008f; col = 0; }                                   // дно
                    else if (d < 0.65f) { h = 0.025f; col = 1; }                             // склон
                    else if (d < 1f) { h = Random.Range(0.06f, 0.16f); col = Random.value < 0.65f ? 2 : 1; }   // вал
                    else if (d < 1.35f && Random.value < 0.22f) { h = Random.Range(0.015f, 0.05f); col = Random.value < 0.5f ? 2 : 3; }   // крошки
                    else continue;
                    AddColumn(verts, norms, tris[col], x * Cube, z * Cube, Cube, h);
                }

            var mesh = new Mesh { name = "T26_Crater", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        // столбик: верх и четыре боковые грани (низ не виден)
        static void AddColumn(List<Vector3> v, List<Vector3> nm, List<int> t, float cx, float cz, float w, float h)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, z0 = cz - w * 0.5f, z1 = cz + w * 0.5f;
            Quad(v, nm, t, Vector3.up, new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0));
            Quad(v, nm, t, Vector3.right, new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x1, h, z1), new Vector3(x1, 0, z1));
            Quad(v, nm, t, Vector3.left, new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x0, h, z0), new Vector3(x0, 0, z0));
            Quad(v, nm, t, Vector3.forward, new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x0, h, z1), new Vector3(x0, 0, z1));
            Quad(v, nm, t, Vector3.back, new Vector3(x0, 0, z0), new Vector3(x0, h, z0), new Vector3(x1, h, z0), new Vector3(x1, 0, z0));
        }

        static void Quad(List<Vector3> v, List<Vector3> nm, List<int> t, Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) nm.Add(n);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t >= Life) { Destroy(gameObject); return; }
            float remain = Life - t;
            if (remain < 3f) transform.localScale = new Vector3(size, size * Mathf.Clamp01(remain / 3f), size);   // оседает
        }

        void OnDestroy() { alive.Remove(this); }
    }

    // ком грязи: летит по дуге, падает на землю, лежит и тает. Лучи не пускает, поэтому их может быть много.
    public class T26Dirt : MonoBehaviour
    {
        const int Max = 300;
        static readonly List<T26Dirt> alive = new List<T26Dirt>();

        Vector3 vel, spin;
        float size, groundY, life, t;
        bool landed;

        public static void Make(Vector3 pos, Vector3 vel, float size, float groundY, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = "T26_Dirt";
            go.transform.position = pos;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var d = go.AddComponent<T26Dirt>();
            d.vel = vel; d.size = size; d.groundY = groundY;
            d.spin = Random.onUnitSphere * Random.Range(200f, 700f);
            d.life = Random.Range(4f, 8f);

            alive.Add(d);
            while (alive.Count > Max)
            {
                T26Dirt old = alive[0];
                alive.RemoveAt(0);
                if (old != null) Destroy(old.gameObject);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t >= life) { Destroy(gameObject); return; }
            float remain = life - t;
            if (remain < 1f) transform.localScale = Vector3.one * size * Mathf.Clamp01(remain);
            if (landed) return;

            vel += Physics.gravity * dt;
            Vector3 pos = transform.position + vel * dt;
            if (vel.y < 0f && pos.y <= groundY + size * 0.5f)
            {
                pos.y = groundY + size * 0.5f;
                landed = true;
                transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                return;
            }
            transform.position = pos;
            transform.Rotate(spin * dt, Space.Self);
        }

        void OnDestroy() { alive.Remove(this); }
    }
}
