// ============================================================================
//  T26Parts.cs - что отлетает от танка при взрыве: часть колёс, звенья гусениц,
//  листы и заклёпки; у БТ-5 и БТ-7 ещё ящики с крыльев и выхлопная труба (только то, что
//  реально есть на модели). Корпус, башня и пушка не отрываются.
//  Вешать ничего не надо: вызывается из T26Health, когда появляется остов.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace T26Voxel
{
    public static class T26Parts
    {
        static Material olive, dark, steel, rust;

        // ящики на крыльях: {x0,y0,z0, x1,y1,z1} в вокселях (верхние границы не входят).
        // T26Tank вырезает их из корпуса в отдельные детали "Stowage", чтобы при взрыве они отрывались.
        public static int[][] Stowage(int variant)
        {
            var list = new List<int[]>();
            int[] zs; int y0, y1;
            if (variant == 4)   // Т-50: один ящик с инструментом на правом крыле (двумя половинами)
            {
                list.Add(new[] { 21, 24, -38, 26, 28, -31 });
                list.Add(new[] { 21, 24, -31, 26, 28, -24 });
                return list.ToArray();
            }
            if (variant == 3) { zs = new[] { -31, -19, -5, 5, 20 }; y0 = 24; y1 = 31; }      // БТ-7: по 4 ящика на борт
            else if (variant == 2) { zs = new[] { -34, -24, -12 }; y0 = 28; y1 = 30; }        // БТ-5: по 2 ящика на борт
            else return list.ToArray();
            for (int i = 0; i + 1 < zs.Length; i++)
            {
                list.Add(new[] { 16, y0, zs[i], 22, y1, zs[i + 1] });
                list.Add(new[] { -22, y0, zs[i], -16, y1, zs[i + 1] });
            }
            return list.ToArray();
        }

        static bool Inside(int[] b, Int3 p)
        {
            return p.x >= b[0] && p.x < b[3] && p.y >= b[1] && p.y < b[4] && p.z >= b[2] && p.z < b[5];
        }

        // корпус без ящиков
        public static VoxelModel WithoutStowage(VoxelModel hull, int variant)
        {
            var boxes = Stowage(variant);
            var m = new VoxelModel();
            foreach (var kv in hull.V)
            {
                bool cut = false;
                foreach (var b in boxes) if (Inside(b, kv.Key)) { cut = true; break; }
                if (!cut) m.Set(kv.Key.x, kv.Key.y, kv.Key.z, kv.Value);
            }
            return m;
        }

        // один ящик, взятый из корпуса
        public static VoxelModel OnlyBox(VoxelModel hull, int[] box)
        {
            var m = new VoxelModel();
            foreach (var kv in hull.V)
                if (Inside(box, kv.Key)) m.Set(kv.Key.x, kv.Key.y, kv.Key.z, kv.Value);
            return m;
        }

        // model - копия танка на остове; life - сколько лежать обломкам (0 = навсегда)
        public static void Scatter(Transform wreck, Transform model, float voxel, bool ammoBlow, float life, int variant)
        {
            if (!T26Settings.Chunks) return;
            EnsureMats();
            float k = voxel / 0.05f;
            float groundY = wreck.position.y;
            Vector3 center = wreck.position + Vector3.up * 1.1f * k;

            // колёса: несколько штук, но не все
            var wheels = new List<Transform>();
            foreach (string name in new[] { "Right_Wheels", "Left_Wheels" })
            {
                Transform holder = model.Find(name);
                if (holder != null) foreach (Transform w in holder) wheels.Add(w);
            }
            int count = Mathf.Min(wheels.Count / 2, ammoBlow ? Random.Range(3, 6) : Random.Range(1, 4));
            for (int i = 0; i < count; i++)
            {
                int n = Random.Range(0, wheels.Count);
                Transform w = wheels[n];
                wheels.RemoveAt(n);
                var mf = w.GetComponent<MeshFilter>();
                float halfWidth = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.x : 0.1f * k;
                w.SetParent(wreck, true);
                Vector3 vel = Away(wreck, center, w.position, Random.Range(2f, 4.5f), Random.Range(2.5f, 5.5f));
                T26LoosePart.Launch(w.gameObject, vel, groundY, halfWidth, true, life);
            }

            // пара кусков гусеницы
            foreach (string name in new[] { "Right_Track", "Left_Track" })
            {
                Transform holder = model.Find(name);
                if (holder == null || holder.childCount < 10 || Random.value < 0.35f) continue;
                int from = Random.Range(0, holder.childCount - 6), len = Random.Range(2, 6);
                var links = new List<Transform>();
                for (int i = from; i < from + len; i++) links.Add(holder.GetChild(i));
                foreach (var l in links)
                {
                    l.SetParent(wreck, true);
                    Vector3 vel = Away(wreck, center, l.position, Random.Range(1f, 3.5f), Random.Range(2f, 4.5f));
                    T26LoosePart.Launch(l.gameObject, vel, groundY, 0.03f * k, false, life);
                }
            }

            // ящики с крыльев (настоящие детали модели, есть у БТ-5 и БТ-7): несколько штук, но не все
            var boxes = new List<Transform>();
            foreach (Transform c in model) if (c.name == "Stowage") boxes.Add(c);
            int boxCount = Mathf.Min(boxes.Count - 1, ammoBlow ? Random.Range(3, 7) : Random.Range(2, 5));
            for (int i = 0; i < boxCount; i++)
            {
                int n = Random.Range(0, boxes.Count);
                Transform b = boxes[n];
                boxes.RemoveAt(n);
                var mf = b.GetComponent<MeshFilter>();
                float halfHeight = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.y : 0.1f * k;
                b.SetParent(wreck, true);
                Vector3 vel = Away(wreck, center, b.position, Random.Range(2f, 4.5f), Random.Range(3f, 6f));
                T26LoosePart.Launch(b.gameObject, vel, groundY, halfHeight, false, life);
            }
            int plates = Random.Range(2, 5);
            for (int i = 0; i < plates; i++)
                Throw(Block("Plate", PrimitiveType.Cube, Random.value < 0.6f ? olive : rust,
                            new Vector3(Random.Range(0.2f, 0.45f), 0.04f, Random.Range(0.15f, 0.35f)) * k), wreck, center, k, groundY, 0.02f * k, life);
            if (variant == 2 || variant == 3) Throw(   // выхлопные трубы есть у БТ-5 и БТ-7
                Block("Pipe", PrimitiveType.Cube, rust, new Vector3(0.08f, 0.08f, Random.Range(0.45f, 0.7f)) * k), wreck, center, k, groundY, 0.04f * k, life);

            // заклёпки и болты - мелочь, долго не лежит
            int rivets = ammoBlow ? 34 : 20;
            for (int i = 0; i < rivets; i++)
            {
                float s = Random.Range(0.035f, 0.07f) * k;
                GameObject go = Block("Rivet", PrimitiveType.Cube, Random.value < 0.5f ? steel : dark, Vector3.one * s);
                go.transform.position = center + Random.insideUnitSphere * 0.8f * k;
                var d = go.AddComponent<T26Debris>();
                d.size = s;
                d.life = Random.Range(6f, 12f);
                d.vel = new Vector3(Random.Range(-5f, 5f), Random.Range(3f, 8f), Random.Range(-5f, 5f));
                d.spin = Random.onUnitSphere * Random.Range(300f, 800f);
                T26Debris.Register(d);
            }
        }

        // скорость "от танка в сторону и вверх"
        static Vector3 Away(Transform wreck, Vector3 center, Vector3 from, float side, float up)
        {
            float sx = Vector3.Dot(from - center, wreck.right) >= 0f ? 1f : -1f;
            return wreck.right * sx * side + wreck.forward * Random.Range(-1.8f, 1.8f) + Vector3.up * up;
        }

        static void Throw(GameObject go, Transform wreck, Vector3 center, float k, float groundY, float half, float life)
        {
            float sx = Random.value < 0.5f ? 1f : -1f;
            go.transform.position = center + wreck.right * sx * Random.Range(0.6f, 1.1f) * k
                                  + wreck.forward * Random.Range(-1.8f, 1.2f) * k + Vector3.up * Random.Range(0f, 0.4f) * k;
            go.transform.rotation = wreck.rotation;
            go.transform.SetParent(wreck, true);
            Vector3 vel = Away(wreck, center, go.transform.position, Random.Range(2f, 5f), Random.Range(3f, 6.5f));
            T26LoosePart.Launch(go, vel, groundY, half, false, life);
        }

        static GameObject Block(string name, PrimitiveType type, Material mat, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "T26_" + name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void EnsureMats()
        {
            if (olive != null) return;
            olive = Mat(new Color32(52, 58, 30, 255));
            dark = Mat(new Color32(28, 28, 25, 255));
            steel = Mat(new Color32(105, 108, 102, 255));
            rust = Mat(new Color32(78, 52, 34, 255));
        }

        static Material Mat(Color c)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            m.hideFlags = HideFlags.HideAndDontSave;
            return m;
        }
    }

    // оторванная деталь: летит кувыркаясь, отскакивает и ложится на землю плашмя
    public class T26LoosePart : MonoBehaviour
    {
        Vector3 vel, spin;
        float groundY, half, life, t;
        bool wheel, landed;

        // half - половина толщины лежащей детали; wheel - колесо ложится на бок
        public static void Launch(GameObject go, Vector3 vel, float groundY, float half, bool wheel, float life)
        {
            var p = go.AddComponent<T26LoosePart>();
            p.vel = vel;
            p.groundY = groundY;
            p.half = half;
            p.wheel = wheel;
            p.life = life;
            p.spin = Random.onUnitSphere * Random.Range(150f, 500f);
        }

        static readonly RaycastHit[] buf = new RaycastHit[8];

        // высота земли под деталью (танки и остовы не считаются)
        static float Ground(Vector3 p, float fallback)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.4f, Vector3.down, buf, 3.5f);
            float best = float.MaxValue, y = fallback;
            for (int i = 0; i < n; i++)
            {
                Collider c = buf[i].collider;
                if (c == null || c.isTrigger || buf[i].distance >= best) continue;
                if (c.GetComponentInParent<T26Health>() != null || c.GetComponentInParent<T26Wreck>() != null) continue;
                best = buf[i].distance;
                y = buf[i].point.y;
            }
            return y;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (life > 0f && t >= life) { Destroy(gameObject); return; }
            if (landed) return;

            vel += Physics.gravity * dt;
            Vector3 pos = transform.position + vel * dt;
            if (vel.y < 0f) groundY = Ground(pos, groundY);   // земля может быть неровной
            if (vel.y < 0f && pos.y <= groundY + half)
            {
                pos.y = groundY + half;
                if (vel.y < -2f)
                {
                    vel = new Vector3(vel.x * 0.55f, -vel.y * 0.3f, vel.z * 0.55f);   // подпрыгнула
                    spin *= 0.5f;
                }
                else
                {
                    landed = true;
                    float yaw = Random.Range(0f, 360f);
                    transform.SetPositionAndRotation(pos, wheel ? Quaternion.Euler(0f, yaw, 90f) : Quaternion.Euler(0f, yaw, 0f));
                    return;
                }
            }
            transform.position = pos;
            transform.Rotate(spin * dt, Space.Self);
        }
    }
}
