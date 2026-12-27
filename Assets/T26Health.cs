// ============================================================================
//  T26Health.cs - бой для воксельных Т-26: здоровье, снаряды, взрывы и ИИ ботов.
//  В Inspector ничего вешать не надо: всё подключается само
//  (игроку - через T26Controller, ботам - через T26BotSpawner).
//
//  Внутри этого файла:
//   T26Health - здоровье, полоса HP, панель модулей, смерть/возрождение, счёт убийств
//   T26Shell  - снаряд, который летит и наносит урон
//   T26Bot    - мозги бота: ищет ближайший танк (игрок ИЛИ другой бот), едет, наводит башню, стреляет
//   T26Fx     - простые вспышки взрывов, огонь и дым
//   T26Wreck  - горящие обломки после уничтожения танка (иногда с оторванной башней)
//   T26Drive  - езда на двух гусеницах
//
//  Модули: гусеница (одна, страдает пострадавшая сторона), пушка, привод башни, боеукладка, двигатель.
//  У каждого три состояния: исправен -> повреждён (жёлтый) -> сломан (красный).
//  Боеукладка: повреждена (жёлтый), а второе попадание = взрыв.
//  Броня: каждая сторона (лоб/борт/корма/крыша) имеет толщину в мм; снаряд пробивает, если его пробитие
//  не меньше брони, делённой на косинус угла попадания. Слишком острый угол - рикошет. Без пробития урона нет.
//  Ремонт: R открывает режим ремонта, потом клик по иконке модуля или клавиши 1-5.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace T26Voxel
{
    // ------------------------------------------------------------------ эффекты
    public static class T26Fx
    {
        static Shader unlit;
        static Camera cam;
        static readonly Dictionary<int, Material> matCache = new Dictionary<int, Material>();

        // общие материалы без освещения (кэшируются по цвету)
        public static Material Mat(Color c)
        {
            int key = (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
            Material m;
            if (matCache.TryGetValue(key, out m) && m != null) return m;
            if (unlit == null)
            {
                unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit == null) unlit = Shader.Find("Unlit/Color");
                if (unlit == null) unlit = Shader.Find("Sprites/Default");
            }
            m = new Material(unlit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            matCache[key] = m;
            return m;
        }

        public static Material ShellMaterial() { return Mat(new Color(1f, 0.78f, 0.2f)); }

        public static Camera Cam()
        {
            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
            }
            return cam;
        }

        // вспышка взрыва (шар, который быстро раздувается и сдувается)
        public static void Boom(Vector3 pos, float size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.name = "T26_Boom";
            go.transform.position = pos;
            go.transform.localScale = Vector3.zero;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<T26FxPulse>().size = size;
        }

        // ---- осколки брони: маленькие кубики цветов танка отлетают, падают и лежат на земле, потом тают
        static readonly Material[] chunkMats = new Material[16];

        static Material ChunkMat(int pal)
        {
            if (chunkMats[pal] != null) return chunkMats[pal];
            byte[] rgb = T26Design.PaletteRGB[pal];
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh);
            Color c = new Color32(rgb[0], rgb[1], rgb[2], 255);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.2f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.2f);
            m.hideFlags = HideFlags.HideAndDontSave;
            chunkMats[pal] = m;
            return m;
        }

        // pos - точка попадания, normal - наружу от брони, reflectDir - куда ушёл бы снаряд; heavy - крупнее и больше (пробитие)
        public static void Chunks(Vector3 pos, Vector3 normal, Vector3 reflectDir, int count, bool heavy)
        {
            if (!T26Settings.Chunks) return;
            for (int i = 0; i < count; i++)
            {
                float r = Random.value;
                int pal;
                if (r < 0.30f) pal = T26Design.OLV;
                else if (r < 0.50f) pal = T26Design.OLV_D;
                else if (r < 0.62f) pal = T26Design.OLV_L;
                else if (r < 0.77f) pal = T26Design.STL;
                else if (r < 0.85f) pal = T26Design.TRK_L;
                else pal = heavy && Random.value < 0.5f ? T26Design.BLK : T26Design.RUST;

                float size = Random.Range(0.025f, heavy ? 0.075f : 0.055f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);   // коллайдера нет: осколки не мешают снарядам и прицелу
                go.name = "T26_Chunk";
                go.transform.position = pos + normal * 0.05f + Random.insideUnitSphere * 0.04f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = Vector3.one * size;
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = ChunkMat(pal);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var d = go.AddComponent<T26Debris>();
                d.size = size;
                d.vel = normal * Random.Range(1.5f, heavy ? 5f : 3.5f) + reflectDir * Random.Range(1f, 4.5f)
                      + Vector3.up * Random.Range(1.2f, 3.5f) + Random.insideUnitSphere * 1.2f;
                d.spin = Random.onUnitSphere * Random.Range(200f, 700f);
                d.life = Random.Range(9f, 14f);
                T26Debris.Register(d);
            }
        }

        // искры от рикошета или непробития: летят по отражённому направлению
        public static void Sparks(Vector3 pos, Vector3 reflectDir, int count = 7)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 v = reflectDir * Random.Range(3f, 9f) + Random.insideUnitSphere * 2.5f;
                Color c = Random.value < 0.5f ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.6f, 0.15f);
                Puff(pos, v, Random.Range(0.05f, 0.1f), Random.Range(0.25f, 0.5f), c, false);
            }
        }

        // кубик огня или дыма (в стиле вокселей)
        public static void Puff(Vector3 pos, Vector3 vel, float size, float life, Color color, bool grow)
        {
            if (Random.value > T26Settings.Smoke) return;   // "Дым и искры" в настройках
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.name = "T26_Puff";
            go.transform.position = pos;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = go.AddComponent<T26Puff>();
            p.vel = vel; p.life = life; p.size = size; p.grow = grow;
        }
    }

    // ------------------------------------------------------------------ объёмные следы попаданий
    // Следы строятся из таких же кубиков, как сам танк: сетка и размер те же, цвета из палитры танка, освещение то же.
    // Точка попадания уточняется по настоящим вокселям модели (а не по грубой коробке зоны), поэтому след всегда на видимой броне.
    //   пробитие   - пробоина: тёмное отверстие, кромка загнута наружу рваными лепестками
    //   не пробил  - выпуклая лепёшка из ступенчатых колец светлого металла с тёмной трещиной
    //   рикошет    - такая же, но меньше и вытянута вдоль полёта, дальше по ходу тонкая царапина
    public static class T26Dents
    {
        static readonly VoxelModel[] hullMs = new VoxelModel[5], turretMs = new VoxelModel[5], gunMs = new VoxelModel[5];
        static readonly Vector3 PivotHull = Vector3.zero, PivotTurret = new Vector3(0f, 31f, 2f), PivotGun = new Vector3(0f, 7f, 16f);

        struct P { public float h, w, jx, jy; public int pal; }

        static P Cell(int pal, float h, float w) { return new P { pal = pal, h = h, w = w }; }

        // идём по вокселям вдоль луча, пока не упрёмся в первый твёрдый; normal - грань, в которую попали
        static bool March(VoxelModel m, Vector3 o, Vector3 d, float maxLen, out Vector3Int cell, out Vector3Int normal)
        {
            cell = Vector3Int.zero; normal = Vector3Int.zero;
            int x = Mathf.FloorToInt(o.x), y = Mathf.FloorToInt(o.y), z = Mathf.FloorToInt(o.z);
            if (m.Has(x, y, z))
            {
                float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
                if (ax >= ay && ax >= az) normal = new Vector3Int(d.x > 0f ? -1 : 1, 0, 0);
                else if (ay >= az) normal = new Vector3Int(0, d.y > 0f ? -1 : 1, 0);
                else normal = new Vector3Int(0, 0, d.z > 0f ? -1 : 1);
                cell = new Vector3Int(x, y, z);
                return true;
            }
            const float INF = 1e30f;
            int sx = d.x > 0f ? 1 : -1, sy = d.y > 0f ? 1 : -1, sz = d.z > 0f ? 1 : -1;
            bool ux = Mathf.Abs(d.x) > 1e-6f, uy = Mathf.Abs(d.y) > 1e-6f, uz = Mathf.Abs(d.z) > 1e-6f;
            float tdx = ux ? 1f / Mathf.Abs(d.x) : INF, tdy = uy ? 1f / Mathf.Abs(d.y) : INF, tdz = uz ? 1f / Mathf.Abs(d.z) : INF;
            float tmx = ux ? (d.x > 0f ? (x + 1 - o.x) : (o.x - x)) * tdx : INF;
            float tmy = uy ? (d.y > 0f ? (y + 1 - o.y) : (o.y - y)) * tdy : INF;
            float tmz = uz ? (d.z > 0f ? (z + 1 - o.z) : (o.z - z)) * tdz : INF;
            float t = 0f;
            while (t < maxLen)
            {
                Vector3Int step;
                if (tmx <= tmy && tmx <= tmz) { x += sx; t = tmx; tmx += tdx; step = new Vector3Int(-sx, 0, 0); }
                else if (tmy <= tmz) { y += sy; t = tmy; tmy += tdy; step = new Vector3Int(0, -sy, 0); }
                else { z += sz; t = tmz; tmz += tdz; step = new Vector3Int(0, 0, -sz); }
                if (m.Has(x, y, z)) { cell = new Vector3Int(x, y, z); normal = step; return true; }
            }
            return false;
        }

        // ближайший открытый воксель брони у клетки q (с учётом ступенек на поверхности)
        static bool FindSurf(VoxelModel m, Vector3Int q, Vector3Int n, out Vector3Int s)
        {
            for (int k = 0; k < 3; k++)
            {
                int dz = k == 0 ? 0 : (k == 1 ? 1 : -1);
                Vector3Int c = q + n * dz;
                if (m.Has(c.x, c.y, c.z) && !m.Has(c.x + n.x, c.y + n.y, c.z + n.z)) { s = c; return true; }
            }
            s = q;
            return false;
        }

        static readonly Vector3[] FN = { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
        static readonly Vector3[] FU = { new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0) };
        static readonly Vector3[] FV = { new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(1, 0, 0) };

        static void AddBox(List<Vector3> V, List<Vector3> N, List<Vector2> UV, List<int> T, Vector3 center, Vector3 size, Vector2 uv)
        {
            Vector3 hs = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 fc = center + Vector3.Scale(FN[f], hs);
                Vector3 hu = Vector3.Scale(FU[f], hs), hv = Vector3.Scale(FV[f], hs);
                int b = V.Count;
                V.Add(fc - hu - hv); V.Add(fc + hu - hv); V.Add(fc + hu + hv); V.Add(fc - hu + hv);
                for (int k = 0; k < 4; k++) { N.Add(FN[f]); UV.Add(uv); }
                T.Add(b); T.Add(b + 2); T.Add(b + 1);
                T.Add(b); T.Add(b + 3); T.Add(b + 2);
            }
        }

        // part: корпус (kind 0, это T26_Model), башня (1) или ствол (2). hitWorld/dirWorld - место и направление снаряда.
        public static GameObject Make(T26HitResult kind, int partKind, Transform part, Vector3 hitWorld, Vector3 dirWorld, Material mat, float vs, int variant = 0)
        {
            VoxelModel m; Vector3 pivot;
            int vi = Mathf.Clamp(variant, 0, 4);
            if (partKind == 1)
            {
                if (turretMs[vi] == null) turretMs[vi] = vi == 4 ? T50Design.BuildTurret() : vi == 3 ? BT7Design.BuildTurret() : vi == 2 ? BT5Design.BuildTurret() : (vi == 1 ? BT2Design.BuildTurret() : T26Design.BuildTurret());
                m = turretMs[vi]; pivot = vi == 4 ? T50Design.TurretPivot : vi == 3 ? BT7Design.TurretPivot : vi == 2 ? BT5Design.TurretPivot : (vi == 1 ? BT2Design.TurretPivot : PivotTurret);
            }
            else if (partKind == 2)
            {
                if (gunMs[vi] == null) gunMs[vi] = vi == 4 ? T50Design.BuildGun() : vi == 3 ? BT7Design.BuildGun() : vi == 2 ? BT5Design.BuildGun() : (vi == 1 ? BT2Design.BuildGun() : T26Design.BuildGun());
                m = gunMs[vi]; pivot = vi == 4 ? T50Design.GunPivot : vi == 3 ? BT7Design.GunPivot : vi == 2 ? BT5Design.GunPivot : (vi == 1 ? BT2Design.GunPivot : PivotGun);
            }
            else
            {
                if (hullMs[vi] == null) hullMs[vi] = vi == 4 ? T50Design.BuildHull() : vi == 3 ? BT7Design.BuildHull() : vi == 2 ? BT5Design.BuildHull() : (vi == 1 ? BT2Design.BuildHull() : T26Design.BuildHull());
                m = hullMs[vi]; pivot = PivotHull;
            }

            Vector3 d = part.InverseTransformDirection(dirWorld).normalized;
            Vector3 o = part.InverseTransformPoint(hitWorld) / vs + pivot;

            Vector3Int c, n;
            if (!March(m, o - d * 14f, d, 40f, out c, out n)) return null;

            // оси на поверхности: a - вбок, b - вверх (где возможно)
            Vector3Int t1, t2;
            if (n.x != 0) { t1 = new Vector3Int(0, 0, 1); t2 = new Vector3Int(0, 1, 0); }
            else if (n.y != 0) { t1 = new Vector3Int(1, 0, 0); t2 = new Vector3Int(0, 0, 1); }
            else { t1 = new Vector3Int(1, 0, 0); t2 = new Vector3Int(0, 1, 0); }

            var pat = new Dictionary<Vector2Int, P>();

            // направление полёта снаряда вдоль поверхности (для рикошета)
            Vector3 nf0 = new Vector3(n.x, n.y, n.z);
            Vector3 td = d - nf0 * Vector3.Dot(d, nf0);
            float da = Vector3.Dot(td, new Vector3(t1.x, t1.y, t1.z)), db = Vector3.Dot(td, new Vector3(t2.x, t2.y, t2.z));
            float mag = Mathf.Sqrt(da * da + db * db);
            if (mag < 0.1f) { da = 0f; db = 1f; } else { da /= mag; db /= mag; }

            if (kind == T26HitResult.Penetrated)
            {
                // пробоина: тёмное сквозное отверстие, кромка загнута наружу рваными лепестками металла
                for (int a = -3; a <= 3; a++)
                    for (int b = -3; b <= 3; b++)
                    {
                        float r = Mathf.Sqrt(a * a + b * b);
                        float rnd = Random.value;
                        P p;
                        if (r <= 1.01f) p = Cell(T26Design.BLK, 0.08f, 1f);                       // отверстие
                        else if (r <= 1.6f)                                                       // загнутая кромка
                            p = Cell(rnd < 0.4f ? T26Design.STL : (rnd < 0.7f ? T26Design.OLV_X : T26Design.BLK), Random.Range(1.0f, 1.5f), Random.Range(0.7f, 1f));
                        else if (r <= 2.3f)                                                       // лепестки
                        {
                            if (rnd < 0.25f) continue;
                            p = Cell(rnd < 0.5f ? T26Design.TRK_L : (rnd < 0.8f ? T26Design.STL : T26Design.OLV_X), Random.Range(0.6f, 1.0f), Random.Range(0.6f, 0.95f));
                        }
                        else if (r <= 3.2f)                                                       // отлетевшие клочки
                        {
                            if (rnd < 0.55f) continue;
                            p = Cell(rnd < 0.7f ? T26Design.STL : T26Design.TRK, Random.Range(0.25f, 0.5f), Random.Range(0.5f, 0.8f));
                            p.jx = Random.Range(-0.2f, 0.2f); p.jy = Random.Range(-0.2f, 0.2f);
                        }
                        else continue;
                        pat[new Vector2Int(a, b)] = p;
                    }
            }
            else if (kind == T26HitResult.NoPen)
            {
                // не пробил: выпуклая лепёшка из ступенчатых колец серебристого металла и тёмная трещина
                for (int a = -3; a <= 3; a++)
                    for (int b = -3; b <= 3; b++)
                    {
                        float r = Mathf.Sqrt(a * a + b * b);
                        float rnd = Random.value;
                        if (r <= 1.01f) pat[new Vector2Int(a, b)] = Cell(T26Design.SILVER, 0.9f, 1f);
                        else if (r <= 2.1f) pat[new Vector2Int(a, b)] = Cell(rnd < 0.6f ? T26Design.SILVER : T26Design.STL, 0.6f, 1f);
                        else if (r <= 3.1f && rnd >= 0.2f) pat[new Vector2Int(a, b)] = Cell(rnd < 0.55f ? T26Design.STL : T26Design.SILVER, 0.3f, 1f);
                    }
                pat[new Vector2Int(-1, 1)] = Cell(T26Design.BLK, 0.7f, 0.5f);    // трещина от верха-слева
                pat[new Vector2Int(-2, 1)] = Cell(T26Design.BLK, 0.55f, 0.5f);
                pat[new Vector2Int(-2, 2)] = Cell(T26Design.BLK, 0.4f, 0.5f);
            }
            else
            {
                // рикошет: небольшая ступенчатая лепёшка, вытянутая вдоль полёта, и царапина дальше по ходу снаряда
                for (int a = -5; a <= 5; a++)
                    for (int b = -5; b <= 5; b++)
                    {
                        float u = a * da + b * db, w = -a * db + b * da;
                        float e = Mathf.Sqrt((u / 2.3f) * (u / 2.3f) + (w / 1.4f) * (w / 1.4f));
                        float rnd = Random.value;
                        if (e <= 0.45f) pat[new Vector2Int(a, b)] = Cell(T26Design.SILVER, 0.75f, 1f);
                        else if (e <= 0.8f) pat[new Vector2Int(a, b)] = Cell(rnd < 0.6f ? T26Design.SILVER : T26Design.STL, 0.45f, 1f);
                        else if (e <= 1.05f) { if (rnd >= 0.2f) pat[new Vector2Int(a, b)] = Cell(T26Design.STL, 0.22f, 1f); }
                        else if (u >= 2.6f && u <= 5.4f && Mathf.Abs(w) <= 0.6f) pat[new Vector2Int(a, b)] = Cell(T26Design.SILVER, 0.12f, 0.8f);   // царапина по ходу
                    }
                pat[new Vector2Int(Mathf.RoundToInt(-da * 2f), Mathf.RoundToInt(-db * 2f))] = Cell(T26Design.BLK, 0.2f, 1f);   // выбоина в начале
            }

            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            float pw = T26Design.PaletteRGB.Length;
            foreach (var kv in pat)
            {
                P p = kv.Value;
                Vector3Int q = c + t1 * kv.Key.x + t2 * kv.Key.y;
                Vector3Int sc;
                if (!FindSurf(m, q, n, out sc)) continue;
                Vector3 nf = new Vector3(n.x, n.y, n.z);
                Vector3 center = new Vector3(sc.x + 0.5f, sc.y + 0.5f, sc.z + 0.5f) + nf * (0.5f + p.h * 0.5f)
                               + new Vector3(t1.x, t1.y, t1.z) * p.jx + new Vector3(t2.x, t2.y, t2.z) * p.jy;
                Vector3 size = new Vector3(n.x != 0 ? p.h : p.w, n.y != 0 ? p.h : p.w, n.z != 0 ? p.h : p.w);
                AddBox(V, N, UV, T, (center - pivot) * vs, size * vs, new Vector2((p.pal + 0.5f) / pw, 0.5f));
            }
            if (V.Count == 0) return null;

            var mesh = new Mesh();
            mesh.name = "T26_Dent";
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("T26_Dent");
            go.transform.SetParent(part, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r2 = go.AddComponent<MeshRenderer>();
            r2.sharedMaterial = mat;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var dc = go.AddComponent<T26Decal>();
            dc.mesh = mesh;
            dc.localCenter = (new Vector3(c.x + 0.5f, c.y + 0.5f, c.z + 0.5f) - pivot) * vs;
            return go;
        }
    }

    // Осколок: летит по дуге, подпрыгивает и ложится на землю, в конце жизни тает.
    // Движется вручную (проверка земли лучом вниз), коллайдера нет, поэтому снарядам, прицелу и ботам не мешает.
    public class T26Debris : MonoBehaviour
    {
        public Vector3 vel, spin;
        public float size = 0.04f, life = 10f;
        float t;
        bool landed;

        static readonly RaycastHit[] buf = new RaycastHit[8];
        static readonly List<T26Debris> alive = new List<T26Debris>();
        const int Max = 140;   // больше осколков одновременно не держим

        public static void Register(T26Debris d)
        {
            alive.Add(d);
            while (alive.Count > Max)
            {
                T26Debris o = alive[0];
                alive.RemoveAt(0);
                if (o != null) Destroy(o.gameObject);
            }
        }

        void OnDestroy() { alive.Remove(this); }

        // высота земли под точкой (танки не считаются: осколок упадёт рядом, а не на крышу)
        static bool GroundBelow(Vector3 p, out float y)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.4f, Vector3.down, buf, 3.5f);
            float best = float.MaxValue;
            y = 0f;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                Collider c = buf[i].collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<T26Health>() != null) continue;
                if (buf[i].distance < best) { best = buf[i].distance; y = buf[i].point.y; found = true; }
            }
            return found;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t >= life) { Destroy(gameObject); return; }
            float remain = life - t;
            if (remain < 1f) transform.localScale = Vector3.one * size * Mathf.Clamp01(remain);   // в конце тает
            if (landed) return;

            vel += Physics.gravity * dt;
            Vector3 pos = transform.position + vel * dt;
            float gy;
            if (GroundBelow(pos, out gy) && pos.y - size * 0.5f <= gy)
            {
                pos.y = gy + size * 0.5f;
                if (vel.y < -1.2f)
                {
                    vel = new Vector3(vel.x * 0.55f, -vel.y * 0.3f, vel.z * 0.55f);   // подпрыгнул
                    spin *= 0.5f;
                }
                else
                {
                    landed = true;   // лёг на землю плашмя
                    transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                    return;
                }
            }
            transform.position = pos;
            transform.Rotate(spin * dt, Space.Self);
        }
    }

    // метка: этот объект - след попадания на броне (владеет своей сеткой и убирает её при удалении)
    public class T26Decal : MonoBehaviour
    {
        [HideInInspector] public Mesh mesh;
        [HideInInspector] public Vector3 localCenter;   // центр следа в системе своей части танка (м), чтобы находить соседние следы
        void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }

    public class T26FxPulse : MonoBehaviour
    {
        public float size = 1f;
        public float life = 0.45f;
        float t;

        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            if (k >= 1f) { Destroy(gameObject); return; }
            float s = k < 0.35f ? k / 0.35f : 1f - (k - 0.35f) / 0.65f;
            transform.localScale = Vector3.one * size * Mathf.Max(0.05f, s);
        }
    }

    public class T26Puff : MonoBehaviour
    {
        public Vector3 vel;
        public float life = 1f;
        public float size = 0.3f;
        public bool grow;     // дым растёт, огонь тает
        float t;

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = t / life;
            if (k >= 1f) { Destroy(gameObject); return; }
            transform.position += vel * dt;
            float s;
            if (grow)
            {
                s = size * (0.4f + 1.2f * k);
                if (k > 0.75f) s *= (1f - k) / 0.25f;
            }
            else s = size * (1f - k);
            transform.localScale = Vector3.one * Mathf.Max(0.01f, s);
        }
    }

    // ------------------------------------------------------------------ обломки танка
    // Горящий остов: живёт life секунд, горит и дымит, в конце уходит под землю
    public class T26Wreck : MonoBehaviour
    {
        public float life = 10f;        // 0 или меньше = остов остаётся навсегда (только перестаёт гореть)
        public float burnTime = 20f;    // сколько секунд горит остов, который остаётся навсегда
        public float voxel = 0.05f;
        public Material mat;        // личные копии материала и текстуры (оригинал танка уже исчезнет)
        public Texture tex;
        public GameObject turret;   // оторванная башня (если есть)
        public Rigidbody turretBody;

        float t, emitFire, emitSmoke;
        Light fireLight;
        AudioSource fireSnd;

        void Start()
        {
            var lg = new GameObject("FireLight");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, 1.8f, 0f) * (voxel / 0.05f);
            fireLight = lg.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.55f, 0.2f);
            fireLight.range = 9f * (voxel / 0.05f);
            fireLight.intensity = 2.5f;

            // треск огня
            fireSnd = gameObject.AddComponent<AudioSource>();
            fireSnd.clip = T26Audio.FireClip;
            fireSnd.loop = true;
            fireSnd.spatialBlend = 1f;
            fireSnd.rolloffMode = AudioRolloffMode.Logarithmic;
            fireSnd.minDistance = 4f;
            fireSnd.maxDistance = 50f;
            fireSnd.dopplerLevel = 0f;
            fireSnd.volume = 0.35f * T26Audio.Master * T26Settings.BoomVolume;
            fireSnd.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            bool permanent = life <= 0f;
            float remain = permanent ? float.MaxValue : life - t;
            if (!permanent && remain <= 0f) { Destroy(gameObject); return; }
            float fireRemain = permanent ? burnTime - t : remain;   // сколько ещё горим
            float k = voxel / 0.05f;

            // в последнюю секунду остов уходит под землю
            const float sinkTime = 1.2f;
            if (!permanent && remain < sinkTime)
            {
                Vector3 down = Vector3.down * (2f * k / sinkTime) * dt;
                transform.position += down;
                if (turret != null)
                {
                    if (turretBody != null) turretBody.isKinematic = true;
                    turret.transform.position += down;
                }
            }

            // пламя и дым
            if (fireRemain > 1.5f)
            {
                emitFire -= dt;
                while (emitFire <= 0f)
                {
                    emitFire += 0.07f;
                    Vector3 p = transform.TransformPoint(new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(1.1f, 1.7f), Random.Range(-1.5f, 1.0f)) * k);
                    if (turret != null && Random.value < 0.3f) p = turret.transform.position + Vector3.up * 0.4f * k;
                    float c = Random.value;
                    Color col = c < 0.4f ? new Color(1f, 0.45f, 0.05f) : (c < 0.75f ? new Color(1f, 0.8f, 0.15f) : new Color(0.85f, 0.2f, 0.05f));
                    T26Fx.Puff(p, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.2f, 2.2f), Random.Range(-0.3f, 0.3f)) * k,
                               Random.Range(0.25f, 0.5f) * k, Random.Range(0.5f, 0.9f), col, false);
                }
                emitSmoke -= dt;
                while (emitSmoke <= 0f)
                {
                    emitSmoke += 0.16f;
                    Vector3 p = transform.TransformPoint(new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.5f, 2.0f), Random.Range(-1.2f, 0.8f)) * k);
                    float g = Random.Range(0.08f, 0.2f);
                    T26Fx.Puff(p, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.5f, 2.5f), Random.Range(-0.4f, 0.4f)) * k,
                               Random.Range(0.5f, 0.9f) * k, Random.Range(1.8f, 2.6f), new Color(g, g, g), true);
                }
            }

            // мерцание света от огня
            if (fireLight != null)
                fireLight.intensity = (2.2f + Mathf.Sin(t * 23f) * 0.5f + Mathf.Sin(t * 41f) * 0.3f) * Mathf.Clamp01(fireRemain);
            if (fireSnd != null)
                fireSnd.volume = 0.35f * T26Audio.Master * T26Settings.BoomVolume * Mathf.Clamp01(fireRemain);
            // остов догорел и остаётся стоять: гасим свет и звук
            if (permanent && fireRemain <= 0f && fireLight != null)
            {
                Destroy(fireLight.gameObject); fireLight = null;
                Destroy(fireSnd); fireSnd = null;
            }
        }

        void OnDestroy()
        {
            if (turret != null) Destroy(turret);
            if (mat != null) Destroy(mat);
            if (tex != null) Destroy(tex);
        }
    }

    // ------------------------------------------------------------------ вид снаряда
    // Бронебойный снаряд из вокселей (мелкие кубики 2 см), нос вперёд по оси Z:
    // остроконечная головка, две тонкие медные канавки, широкий медный ведущий поясок у основания и взрыватель сзади.
    // Цвета из палитры танка, материал свой (не зависит от танка, который мог уже погибнуть).
    public static class T26ShellModel
    {
        const float VS = 0.02f;     // размер кубика, м
        const int L = 22;           // длина в кубиках (около 44 см)
        const int W = 8;            // ширина сетки по X и Y
        static Mesh mesh;
        static Material mat;

        public static Mesh Mesh { get { if (mesh == null) Build(); return mesh; } }

        public static Material Mat
        {
            get
            {
                if (mat == null)
                {
                    var pal = T26Design.PaletteRGB;
                    var tex = new Texture2D(pal.Length, 1, TextureFormat.RGBA32, false);
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    var cols = new Color32[pal.Length];
                    for (int i = 0; i < pal.Length; i++) cols[i] = new Color32(pal[i][0], pal[i][1], pal[i][2], 255);
                    tex.SetPixels32(cols);
                    tex.Apply(false, false);
                    tex.hideFlags = HideFlags.HideAndDontSave;

                    Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                    if (sh == null) sh = Shader.Find("Standard");
                    mat = new Material(sh);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.3f);
                    mat.hideFlags = HideFlags.HideAndDontSave;
                }
                return mat;
            }
        }

        // радиус в кубиках на k-м слое (k = 0 хвост, k = L-1 остриё)
        static float Radius(int k)
        {
            if (k <= 2) return 1.45f;                  // взрыватель сзади
            if (k <= 13) return 3.6f;                  // цилиндрический корпус
            float t = (k - 13f) / 8.5f;                // оживальная головка
            return 3.6f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
        }

        static bool Solid(int x, int y, int k)
        {
            if (x < 0 || y < 0 || k < 0 || x >= W || y >= W || k >= L) return false;
            float cx = x - W * 0.5f + 0.5f, cy = y - W * 0.5f + 0.5f, r = Radius(k);
            return cx * cx + cy * cy <= r * r;
        }

        static int Pal(int x, int y, int k)
        {
            if (k == 0) return T26Design.BLK;
            if (k <= 2) return T26Design.STL;                         // взрыватель, светлая сталь
            if (k <= 5) return T26Design.RUST;                        // широкий медный поясок
            if (k == 10 || k == 12) return T26Design.RUST;            // две тонкие канавки
            int h = (x * 73856093) ^ (y * 19349663) ^ (k * 83492791);
            float r = (h & 0xFFFF) / 65535f;
            if (k >= 20) return r < 0.5f ? T26Design.BLK : T26Design.TRK;   // тёмное остриё
            if (r < 0.16f) return T26Design.STL;                      // потёртости, светлые пятна
            if (r < 0.40f) return T26Design.TRK;
            return T26Design.TRK_L;
        }

        static readonly Vector3[] FN = { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
        static readonly Vector3[] FU = { new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0) };
        static readonly Vector3[] FV = { new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(1, 0, 0) };

        static void Build()
        {
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            float pw = T26Design.PaletteRGB.Length;
            Vector3 hs = Vector3.one * (VS * 0.5f);
            for (int k = 0; k < L; k++)
                for (int y = 0; y < W; y++)
                    for (int x = 0; x < W; x++)
                    {
                        if (!Solid(x, y, k)) continue;
                        Vector3 c = new Vector3(x - W * 0.5f + 0.5f, y - W * 0.5f + 0.5f, k + 0.5f - L * 0.5f) * VS;
                        Vector2 uv = new Vector2((Pal(x, y, k) + 0.5f) / pw, 0.5f);
                        for (int f = 0; f < 6; f++)
                        {
                            Vector3 nrm = FN[f];
                            if (Solid(x + (int)nrm.x, y + (int)nrm.y, k + (int)nrm.z)) continue;   // грань внутри - не нужна
                            Vector3 fc = c + nrm * (VS * 0.5f);
                            Vector3 hu = FU[f] * (VS * 0.5f), hv = FV[f] * (VS * 0.5f);
                            int b = V.Count;
                            V.Add(fc - hu - hv); V.Add(fc + hu - hv); V.Add(fc + hu + hv); V.Add(fc - hu + hv);
                            for (int q = 0; q < 4; q++) { N.Add(nrm); UV.Add(uv); }
                            T.Add(b); T.Add(b + 2); T.Add(b + 1);
                            T.Add(b); T.Add(b + 3); T.Add(b + 2);
                        }
                    }
            mesh = new Mesh();
            mesh.name = "T26_ShellMesh";
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    // ------------------------------------------------------------------ снаряд
    public class T26Shell : MonoBehaviour
    {
        public Vector3 velocity;
        public float damage = 25f;
        public float gravity = 0f;
        public float life = 6f;
        public GameObject owner;
        [Tooltip("Пробитие брони, мм. Пробивает, если оно не меньше приведённой толщины брони")]
        public float penetration = 50f;

        // выстрел из дула танка: откат пушки + снаряд
        // начальная скорость бронебойного снаряда, м/с:
        // Т-26 обр. 1933 (45-мм 20-К) 760, БТ-2 (37-мм Б-3) 700, БТ-5 и БТ-7 (45-мм 20-К) 760
        public static float MuzzleSpeed(int variant) { return variant == 1 ? 700f : 760f; }

        public static T26Shell Fire(T26Tank tank, GameObject owner, float damage, float spreadDeg, GameObject prefab, float penetration = 50f)
        {
            if (owner != null) { var susp = owner.GetComponent<T26Suspension>(); if (susp != null) susp.Kick(); }
            tank.Fire();
            Transform mz = tank.Muzzle;
            T26Audio.Shot(mz.position);
            Vector3 dir = mz.forward;
            if (spreadDeg > 0f)
            {
                dir = Quaternion.AngleAxis(Random.Range(-spreadDeg, spreadDeg), Vector3.up) * dir;
                dir = Quaternion.AngleAxis(Random.Range(-spreadDeg, spreadDeg) * 0.3f, mz.right) * dir;
            }
            Vector3 pos = mz.position + dir * 0.3f;

            GameObject s;
            if (prefab != null)
            {
                s = Instantiate(prefab, pos, Quaternion.LookRotation(dir));
            }
            else
            {
                // воксельный снаряд: остриё вперёд по направлению полёта
                s = new GameObject("T26_Shell");
                s.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                s.AddComponent<MeshFilter>().sharedMesh = T26ShellModel.Mesh;
                var r = s.AddComponent<MeshRenderer>();
                r.sharedMaterial = T26ShellModel.Mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            s.name = "T26_Shell";
            var sh = s.AddComponent<T26Shell>();
            sh.owner = owner;
            sh.damage = damage;
            sh.penetration = penetration;
            sh.velocity = dir * MuzzleSpeed(tank.variant);
            return sh;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }

            velocity += Vector3.down * gravity * dt;
            Vector3 step = velocity * dt;
            float len = step.magnitude;
            if (len < 1e-5f) return;

            RaycastHit[] hits = Physics.RaycastAll(transform.position, step / len, len);
            float bestD = float.MaxValue;
            RaycastHit best = new RaycastHit();
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (owner != null && c.transform.IsChildOf(owner.transform)) continue;
                if (hits[i].distance < bestD) { bestD = hits[i].distance; best = hits[i]; found = true; }
            }
            if (found) { Impact(best); return; }

            transform.position += step;
            transform.rotation = Quaternion.LookRotation(velocity);
        }

        void Impact(RaycastHit hit)
        {
            T26Health h = hit.collider.GetComponentInParent<T26Health>();
            if (h != null)
            {
                T26HitZone zone = hit.collider.GetComponent<T26HitZone>();
                Vector3 dir = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : transform.forward;
                T26HitResult res = h.TakeShell(damage, penetration, dir, owner, hit, zone != null ? zone.module : -1);
                Vector3 refl = Vector3.Reflect(dir, hit.normal);
                if (res == T26HitResult.Penetrated)
                {
                    T26Fx.Boom(hit.point, 1.3f, new Color(1f, 0.55f, 0.1f));
                    T26Fx.Sparks(hit.point, refl, 12);
                    T26Fx.Chunks(hit.point, hit.normal, refl, Random.Range(8, 13), true);
                    T26Audio.Clang(hit.point);
                }
                else
                {
                    // не пробил или рикошет: искры, осколки и звон, урона нет
                    T26Fx.Sparks(hit.point, refl, 8);
                    T26Fx.Boom(hit.point, 0.4f, new Color(1f, 0.85f, 0.4f));
                    T26Fx.Chunks(hit.point, hit.normal, refl, res == T26HitResult.Ricochet ? Random.Range(3, 6) : Random.Range(4, 8), false);
                    T26Audio.Ricochet(hit.point);
                }
            }
            else
            {
                // земля (смотрит вверх, не обломки): воронка и грязь; стена или остов: только вспышка
                if (hit.normal.y > 0.7f && hit.collider.attachedRigidbody == null && hit.collider.GetComponentInParent<T26Wreck>() == null)
                {
                    if (T26Settings.Craters) T26Crater.Make(hit.point, hit.normal);
                    else T26Crater.Spray(hit.point, hit.normal);
                    T26Fx.Boom(hit.point + hit.normal * 0.15f, 0.6f, new Color(1f, 0.65f, 0.2f));
                }
                else T26Fx.Boom(hit.point, 0.8f, new Color(0.7f, 0.65f, 0.55f));
                T26Audio.Impact(hit.point);
            }
            Destroy(gameObject);
        }
    }

    // ------------------------------------------------------------------ езда на гусеницах
    // ------------------------------------------------------------------ столкновения танков и обломков
    // Невидимая коробка-триггер вокруг корпуса (снаряды её игнорируют, они бьют по зонам попадания).
    // Танки не заезжают друг в друга и в обломки; обломки можно таранить - их сдвигает.
    public class T26Body : MonoBehaviour
    {
        public static readonly List<T26Body> All = new List<T26Body>();
        public static readonly List<Rigidbody> Turrets = new List<Rigidbody>();   // оторванные башни
        public Transform root;      // кого двигаем при столкновении
        public bool wreck;
        public BoxCollider col;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static T26Body Make(Transform root, bool isWreck, float vs, int variant = 0)
        {
            Vector3 bcen, bsz;
            T26Layout.Body(variant, out bcen, out bsz);
            var go = new GameObject("T26_Body");
            go.transform.SetParent(root, false);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = bcen * vs;
            bc.size = bsz * vs;   // высота с башней
            var b = go.AddComponent<T26Body>();
            b.root = root; b.wreck = isWreck; b.col = bc;
            return b;
        }

        // выталкивает танк t из других танков и обломков; true - толкает обломок
        public static bool Resolve(Transform t)
        {
            T26Body me = null;
            for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].root == t && !All[i].wreck) { me = All[i]; break; }
            if (me == null) return false;
            bool rammed = false;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < All.Count; i++)
            {
                T26Body o = All[i];
                if (o == null || o == me || o.root == null || o.root == t) continue;
                if (o.wreck && o.root.position.y < -0.05f) continue;
                Vector3 dir; float dist;
                if (!Physics.ComputePenetration(me.col, me.col.transform.position, me.col.transform.rotation,
                                                o.col, o.col.transform.position, o.col.transform.rotation, out dir, out dist)) continue;
                Vector3 push = dir * dist; push.y = 0f;
                if (push.sqrMagnitude < 1e-8f) continue;
                if (o.wreck) { o.root.position -= push; rammed = true; }
                else { t.position += push * 0.5f; o.root.position -= push * 0.5f; }
            }
            // оторванные башни тоже толкаются
            for (int i = Turrets.Count - 1; i >= 0; i--)
            {
                Rigidbody rb = Turrets[i];
                if (rb == null) { Turrets.RemoveAt(i); continue; }
                if (rb.isKinematic) continue;
                var tc = rb.GetComponent<BoxCollider>();
                if (tc == null) continue;
                Vector3 dir; float dist;
                if (!Physics.ComputePenetration(me.col, me.col.transform.position, me.col.transform.rotation,
                                                tc, tc.transform.position, tc.transform.rotation, out dir, out dist)) continue;
                Vector3 push = dir * dist; push.y = 0f;
                if (push.sqrMagnitude < 1e-8f) continue;
                rb.position -= push;
                rb.AddForce(-push.normalized * 2.5f, ForceMode.VelocityChange);
                rammed = true;
            }
            return rammed;
        }
    }

    // ------------------------------------------------------------------ подвеска
    // Корпус пружинит: приседает при разгоне, клюёт носом при торможении, кренится в поворотах,
    // слегка трясётся на ходу и качается от выстрела. Наклоняется только модель (логика и зоны не трогаются).
    public class T26Suspension : MonoBehaviour
    {
        public float stiffness = 9f;       // жёсткость пружины
        public float damping = 0.3f;       // 0..1, меньше - дольше качается
        public float pitchPerAccel = 0.45f;  // градусов на м/с^2
        public float rollPerLateral = 0.55f; // градусов на м/с^2
        public float maxPitch = 3f, maxRoll = 3f;
        public float shotKick = 1.6f;      // толчок от выстрела, градусов

        Transform model;
        List<Transform> gear;
        Quaternion baseRot = Quaternion.identity;
        Vector3 lastPos; float lastYaw, lastFwd, accSm, latSm;
        float pitch, pitchV, roll, rollV, shake, phase;
        bool init;

        // вызывается при выстреле игрока и ботов
        public void Kick() { pitchV -= shotKick * 12f; rollV += Random.Range(-1f, 1f) * shotKick * 3f; }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || dt > 0.1f) { lastPos = transform.position; return; }
            if (model == null)
            {
                model = transform.Find("T26_Model");
                if (model == null) return;
                baseRot = model.localRotation;
                gear = null;
                init = false;
            }
            if (!init) { lastPos = transform.position; lastYaw = transform.eulerAngles.y; lastFwd = 0f; init = true; return; }

            Vector3 d = transform.position - lastPos;
            float fwd = Vector3.Dot(d, transform.forward) / dt;
            float yawRate = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y) * Mathf.Deg2Rad / dt;
            float acc = (fwd - lastFwd) / dt;
            lastPos = transform.position; lastYaw = transform.eulerAngles.y; lastFwd = fwd;

            float k = 1f - Mathf.Exp(-12f * dt);
            accSm = Mathf.Lerp(accSm, Mathf.Clamp(acc, -12f, 12f), k);
            latSm = Mathf.Lerp(latSm, Mathf.Clamp(yawRate * fwd, -10f, 10f), k);

            // тряска на ходу
            phase += Mathf.Abs(fwd) * dt * 3f;
            shake = Mathf.Min(Mathf.Abs(fwd) / 4f, 1f) * 0.12f;

            float tp = Mathf.Clamp(-accSm * pitchPerAccel, -maxPitch, maxPitch) + Mathf.Sin(phase * 2.3f) * shake;
            float tr = Mathf.Clamp(latSm * rollPerLateral, -maxRoll, maxRoll) + Mathf.Sin(phase * 1.7f + 1f) * shake * 0.8f;

            float w = stiffness, z = damping * 2f * w;
            pitchV += (-w * w * (pitch - tp) - z * pitchV) * dt; pitch += pitchV * dt;
            rollV += (-w * w * (roll - tr) - z * rollV) * dt; roll += rollV * dt;
            pitch = Mathf.Clamp(pitch, -5f, 5f); roll = Mathf.Clamp(roll, -5f, 5f);

            Quaternion tilt = Quaternion.Euler(pitch, 0f, roll);
            model.localRotation = baseRot * tilt;

            // катки, ведущее/направляющее колёса и гусеницы не кренятся вместе с корпусом: они стоят на земле,
            // а корпус качается на них (поэтому колёса не уходят под землю)
            if (gear == null)
            {
                gear = new List<Transform>();
                foreach (string nm in new[] { "Right_Wheels", "Left_Wheels", "Right_Track", "Left_Track" })
                {
                    Transform g = model.Find(nm);
                    if (g != null) gear.Add(g);
                }
            }
            Quaternion inv = Quaternion.Inverse(tilt);
            for (int i = 0; i < gear.Count; i++) if (gear[i] != null) gear[i].localRotation = inv;
        }
    }

    // ------------------------------------------------------------------ характеристики танков, близкие к настоящим
    // Порядок: 0 = Т-26 обр. 1933, 1 = БТ-2, 2 = БТ-5, 3 = БТ-7, 4 = Т-50
    public static class T26Specs
    {
        // максимальная скорость на гусеницах по шоссе, км/ч
        public static float SpeedKmh(int variant) { return variant == 4 ? 60f : variant == 0 ? 31f : 52f; }
        public static float Speed(int variant) { return SpeedKmh(variant) / 3.6f; }   // м/с
        // перезарядка, с: 45-мм 20-К до 12 выстр./мин, 37-мм Б-3 у БТ-2 около 10 выстр./мин
        public static float Reload(int variant) { return variant == 4 ? 4.5f : variant == 1 ? 6f : 5f; }
    }

    public static class T26Drive
    {
        // wantL/wantR - желаемая скорость левой/правой гусеницы (м/с).
        // Повреждённая гусеница или двигатель - танк медленнее, сломанные - танк не может ни ехать, ни поворачивать.
        public static void Step(Transform t, ref float trackL, ref float trackR, float wantL, float wantR,
                                float accel, float half, float dt, T26Health hp)
        {
            if (hp != null)
            {
                wantL *= hp.TrackMul(0) * hp.EngineMul;
                wantR *= hp.TrackMul(1) * hp.EngineMul;
            }
            // разгон и поворот считаем отдельно: если тянуть каждую гусеницу саму по себе, то на разгоне
            // или упёршись в обломок обе прибавляют одинаково и танк не поворачивает
            float fwd = Mathf.MoveTowards((trackL + trackR) * 0.5f, (wantL + wantR) * 0.5f, accel * dt);
            float turn = Mathf.MoveTowards((trackL - trackR) * 0.5f, (wantL - wantR) * 0.5f, accel * dt);
            trackL = fwd + turn;
            trackR = fwd - turn;
            float yaw = turn / half * Mathf.Rad2Deg;
            t.Rotate(0f, yaw * dt, 0f);
            t.position += t.forward * fwd * dt;
            if (T26Body.Resolve(t))
            {
                // таранишь обломок - он тяжёлый, танк замедляется
                float drag = Mathf.Clamp01(1f - 3f * dt);
                trackL = fwd * drag + turn; trackR = fwd * drag - turn;   // тормозит только ход, поворот остаётся
            }
        }
    }

    // ------------------------------------------------------------------ подъём и опускание ствола
    // Ствол сам наклоняется на точку прицеливания (вверх до maxElevation, вниз до maxDepression).
    // Сломанная пушка опускается и перестаёт наводиться. Вешается на танк сам (контроллером или ботом).
    public class T26GunElevation : MonoBehaviour
    {
        [Tooltip("Насколько ствол поднимается вверх, градусов")]
        public float maxElevation = 25f;
        [Tooltip("Насколько ствол опускается вниз, градусов")]
        public float maxDepression = 8f;
        [Tooltip("Скорость наклона ствола, градусов в секунду")]
        public float speed = 30f;

        T26Tank tank;
        T26Health hp;
        float pitch;         // текущий угол, + это вверх
        float targetPitch;
        float droop;         // насколько опущен ствол из-за поломки

        // ствол уже смотрит куда надо (нужно ботам, чтобы не стрелять, пока ствол не навёлся)
        public bool OnTarget { get { return Mathf.Abs(pitch - targetPitch) < 2.5f; } }

        void Start()
        {
            tank = GetComponent<T26Tank>();
            hp = GetComponent<T26Health>();
        }

        public void AimAtPoint(Vector3 worldPoint)
        {
            if (tank == null || tank.Gun == null || tank.Gun.parent == null) return;
            Transform gun = tank.Gun;
            Vector3 d = gun.parent.InverseTransformDirection(worldPoint - gun.position);
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat < 0.01f && Mathf.Abs(d.y) < 0.01f) return;
            targetPitch = Mathf.Clamp(Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg, -maxDepression, maxElevation);
        }

        void LateUpdate()
        {
            if (tank == null || tank.Gun == null) return;
            if (hp == null) hp = GetComponent<T26Health>();
            bool broken = hp != null && hp.gunBroken;
            bool damaged = hp != null && hp.GetMod(T26Health.ModGun) == T26ModState.Damaged;
            float spd = speed * (damaged ? 0.3f : 1f);   // повреждённая пушка поднимается и опускается заметно медленнее
            pitch = Mathf.MoveTowards(pitch, broken ? 0f : targetPitch, spd * Time.deltaTime);
            droop = Mathf.MoveTowards(droop, broken ? 12f : 0f, 40f * Time.deltaTime);
            tank.Gun.localRotation = Quaternion.Euler(-pitch + droop, 0f, 0f);
        }
    }

    // ------------------------------------------------------------------ зона попадания
    // Невидимый коллайдер на части танка. Снаряд попал в зону - задет именно этот модуль.
    // module: 0 левая гусеница, 1 правая гусеница, 2 пушка, 3 башня, 4 боеукладка, -1 просто корпус
    public class T26HitZone : MonoBehaviour
    {
        public int module = -1;
    }

    // ------------------------------------------------------------------ состояние модуля
    // что стало со снарядом: пробил броню, не пробил, срикошетил (слишком острый угол) или игнор (танк мёртв/неуязвим)
    public enum T26HitResult { Penetrated, NoPen, Ricochet, Ignored }

    public enum T26ModState { Ok, Damaged, Broken }

    // ------------------------------------------------------------------ здоровье
    public class T26Health : MonoBehaviour
    {
        public static readonly List<T26Health> All = new List<T26Health>();

        // номера модулей (они же клавиши 1-5 при ремонте: номер = индекс + 1)
        // гусеница одна: страдает та сторона, в которую попали
        public const int ModTrack = 0, ModGun = 1, ModTurret = 2, ModAmmo = 3, ModEngine = 4, ModCount = 5;

        public float maxHealth = 100f;
        public float health;
        public int kills;
        [Tooltip("Это танк игрока (рисуется большая полоса HP и панель модулей внизу слева)")]
        public bool isPlayer;
        [Tooltip("Команда: 0 - команда игрока, 1 - противники. Боты стреляют только по чужой команде")]
        public int team;
        [Tooltip("Не возрождаться после смерти (в бою игрок наблюдает до конца боя)")]
        public bool noRespawn;
        [Tooltip("Возрождаться на месте старта (для игрока). Боты после смерти исчезают")]
        public bool respawnAtStart;
        public float invulnerableAfterRespawn = 2f;
        [Tooltip("Сколько секунд игрок наблюдает после смерти, прежде чем возродиться")]
        public float respawnDelay = 10f;
        public bool showBar = true;

        [Header("Обломки")]
        [Tooltip("Оставлять горящий остов после уничтожения")]
        public bool leaveWreck = true;
        [Tooltip("Сколько секунд остов горит, потом исчезает")]
        public float wreckLifetime = 0f;   // 0 = остов остаётся навсегда (потухший)
        // устарело: башня отлетает только при взрыве боеукладки; поле оставлено, чтобы T26BotSpawner компилировался
        [HideInInspector] public float turretBlowChance;

        [Header("Модули")]
        [Tooltip("Сколько секунд нужно стоять на месте, чтобы починить модуль")]
        public float repairTime = 3f;
        [Tooltip("Сколько попаданий В САМ МОДУЛЬ нужно, чтобы он стал повреждённым (жёлтым). К боеукладке не относится: у неё свои шансы")]
        public int hitsToDamage = 2;
        [Tooltip("Сколько попаданий в модуль нужно, чтобы он сломался (красный). К боеукладке не относится: у неё свои шансы")]
        public int hitsToBreak = 3;

        [Header("Броня")]
        // Толщина брони в мм и наклон листов в градусах от вертикали (справочные данные). Порядок толщин:
        // лоб, борт, корма, крыша корпуса, лоб башни, крыша башни.
        //   Т-26 обр. 1933: корпус 15/15/15, крыша 10, башня 15, крыша башни 10, листы считаем вертикальными
        //   БТ-2 и БТ-5:    корпус 13/13/10, крыша 10, башня 13, крыша башни 10, вертикальные
        //   БТ-7:           корпус 20/15/13 (лоб 18, корма 10), крыша 10, башня 15/15/13, крыша башни 10
        //   Т-50:           корпус 37/37/37 (лоб 50, борт 40, корма 10), крыша 15, башня 37 (борт 20, корма 15)
        static readonly float[] ArmorT26 = { 15f, 15f, 15f, 10f, 15f, 10f };
        static readonly float[] ArmorBT2 = { 13f, 13f, 10f, 10f, 13f, 10f };
        static readonly float[] ArmorBT7 = { 20f, 15f, 13f, 10f, 15f, 10f };
        static readonly float[] ArmorT50 = { 37f, 37f, 37f, 15f, 37f, 15f };
        // наклоны: лоб, борт, корма корпуса; лоб, борт, корма башни
        static readonly float[] SlopeNone = { 0f, 0f, 0f, 0f, 0f, 0f };
        static readonly float[] SlopeBT7 = { 18f, 0f, 10f, 0f, 0f, 0f };
        static readonly float[] SlopeT50 = { 50f, 40f, 10f, 0f, 20f, 15f };
        // броня танка для ангара: {лоб, борт, корма, крыша, башня, крыша башни}, мм
        public static float[] ArmorFor(int variant) { return variant == 4 ? ArmorT50 : variant == 3 ? ArmorBT7 : variant >= 1 ? ArmorBT2 : ArmorT26; }

        const float TrackPlate = 6f;   // траки - тонкий металл, не броня
        [Tooltip("Если снаряд попал под углом к нормали больше этого (градусов) - рикошет")]
        public float ricochetAngle = 70f;

        // следы попаданий на броне (старые стираются, когда их больше MaxDecals)
        readonly List<GameObject> decals = new List<GameObject>();
        const int MaxDecals = 36;
        Material tankMat;   // материал самого танка (палитра): следы рисуются им же

        [Tooltip("Шанс, что боеукладка взорвётся уже от одного пробития (0.025 = 2.5%)")]
        [Range(0f, 1f)] public float ammoInstantBoomChance = 0.025f;
        [Tooltip("Шанс, что целая боеукладка получит повреждение от пробития (0.3 = 30%)")]
        [Range(0f, 1f)] public float ammoDamageChance = 0.30f;
        [Tooltip("То же, но если боеукладка уже повреждена (жёлтая): 0.3333 = 33.33%")]
        [Range(0f, 1f)] public float ammoDamagedBoomChance = 0.3333f;

        // сколько раз попали в каждый модуль с последней починки
        readonly int[] hits = new int[ModCount];

        // состояние пяти модулей
        readonly T26ModState[] mods = new T26ModState[ModCount];
        int trackSide = -1;   // какая гусеница пострадала: -1 нет, 0 левая, 1 правая

        // режим ремонта (открывается клавишей R) и выбранный для ремонта модуль (-1 = ничего)
        [HideInInspector] public bool repairMode;
        [HideInInspector] public int repairTarget = -1;

        public bool IsDead { get; private set; }

        // имя для чата: у игрока "Игрок", у ботов "Бот 1", "Бот 2" ... по порядку появления
        static int botCounter;
        string nameCache;
        public string DisplayName { get { if (isPlayer) return "Игрок"; if (nameCache == null) nameCache = (team == 0 ? "Союзник " : "Враг ") + (++botCounter); return nameCache; } }

        // красный контур вокруг танка, на который игрок навёл прицел.
        // Рисуется "вывернутой оболочкой": копия каждой детали, раздутая по сглаженным нормалям и видимая только изнутри.
        static Material outlineMat, maskMat;
        static readonly Dictionary<Mesh, Mesh> smoothCache = new Dictionary<Mesh, Mesh>();
        readonly List<GameObject> hlObjs = new List<GameObject>();
        bool hlOn;

        static Vector3Int WeldKey(Vector3 p)
        {
            return new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
        }

        // копия меши, у которой нормали усреднены по совпадающим вершинам (чтобы контур не рвался на рёбрах кубиков)
        static Mesh SmoothCopy(Mesh src)
        {
            Mesh c;
            if (smoothCache.TryGetValue(src, out c))
            {
                if (c != null && c.vertexCount == src.vertexCount) return c;
                if (c != null) Destroy(c);
            }
            c = Instantiate(src);
            c.name = src.name + "_outline";
            var vv = c.vertices;
            if (c.normals == null || c.normals.Length != vv.Length) c.RecalculateNormals();
            var nn = c.normals;
            var sum = new Dictionary<Vector3Int, Vector3>(vv.Length);
            for (int i = 0; i < vv.Length; i++)
            {
                Vector3Int k = WeldKey(vv[i]);
                Vector3 s;
                sum.TryGetValue(k, out s);
                sum[k] = s + nn[i];
            }
            var outN = new Vector3[vv.Length];
            for (int i = 0; i < vv.Length; i++) outN[i] = sum[WeldKey(vv[i])].normalized;
            c.normals = outN;
            smoothCache[src] = c;
            return c;
        }

        static bool EnsureOutlineMat()
        {
            if (outlineMat != null && maskMat != null) return true;
            Shader sh = Shader.Find("Hidden/T26Outline"), mask = Shader.Find("Hidden/T26OutlineMask");
            if (sh == null || mask == null) return false;
            maskMat = new Material(mask);
            maskMat.name = "T26_OutlineMaskMat";
            outlineMat = new Material(sh);
            outlineMat.name = "T26_OutlineMat";
            return true;
        }

        void AddOutlinePart(Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject("T26_Outline");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            hlObjs.Add(go);
        }

        public void SetHighlight(bool on)
        {
            if (on == hlOn) return;
            if (on)
            {
                if (!EnsureOutlineMat()) return;
                foreach (var mf in GetComponentsInChildren<MeshFilter>())
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null || mf.sharedMesh == null || mr.forceRenderingOff || !mr.enabled) continue;
                    AddOutlinePart(mf.transform, mf.sharedMesh, maskMat);                   // силуэт
                    AddOutlinePart(mf.transform, SmoothCopy(mf.sharedMesh), outlineMat);    // контур снаружи силуэта
                }
                hlOn = true;
            }
            else
            {
                hlOn = false;
                // сразу отцепляем: иначе контур может скопироваться на остов
                for (int i = 0; i < hlObjs.Count; i++) if (hlObjs[i] != null) { hlObjs[i].transform.SetParent(null); hlObjs[i].SetActive(false); Destroy(hlObjs[i]); }
                hlObjs.Clear();
            }
        }

        // прочность зависит от танка: Т-26 - как в инспекторе (100), БТ-2 - 175, БТ-5 - 260, БТ-7 - 325
        float baseMaxHealth = 100f;
        public static float HpFor(int variant, float t26Hp) { return variant == 4 ? 425f : variant == 3 ? 325f : variant == 2 ? 260f : (variant == 1 ? 175f : t26Hp); }

        void LateUpdate()
        {
            if (hlOn && IsDead) SetHighlight(false);
            if (tank != null && !IsDead)
            {
                float want = HpFor(tank.variant, baseMaxHealth);
                if (!Mathf.Approximately(want, maxHealth))
                {
                    float frac = maxHealth > 0.01f ? Mathf.Clamp01(health / maxHealth) : 1f;
                    maxHealth = want;
                    health = frac * want;
                }
            }
        }

        // режим наблюдателя после смерти игрока: танк скрыт, идёт отсчёт до возрождения
        public bool Spectating { get; private set; }
        public Transform LastWreck { get; private set; }     // остов нашего танка (на него можно смотреть)
        public float RespawnLeft { get { return Mathf.Max(0f, respawnAt - Time.time); } }
        float respawnAt;

        // совместимость со старым кодом: "сломан" = красное состояние
        public bool leftTrackBroken { get { return mods[ModTrack] == T26ModState.Broken && trackSide == 0; } }
        public bool rightTrackBroken { get { return mods[ModTrack] == T26ModState.Broken && trackSide == 1; } }
        public bool gunBroken { get { return mods[ModGun] == T26ModState.Broken; } }
        public bool turretJammed { get { return mods[ModTurret] == T26ModState.Broken; } }
        public bool ammoDamaged { get { return mods[ModAmmo] != T26ModState.Ok; } }

        // хоть что-то повреждено или сломано (жёлтое или красное)
        public bool AnyBroken
        {
            get
            {
                for (int i = 0; i < ModCount; i++) if (mods[i] != T26ModState.Ok) return true;
                return false;
            }
        }

        public T26ModState GetMod(int i) { return mods[i]; }

        // множители: повреждённый модуль работает хуже, сломанный - совсем не работает
        public float TrackMul(int side)   // гусеница одна: повреждена - скорость не падает, сломана - стоит совсем
        {
            T26ModState s = mods[ModTrack];
            return s == T26ModState.Broken ? 0f : 1f;
        }
        // перезарядка дольше ТОЛЬКО при повреждённой боеукладке (x1.6); повреждённая пушка перезарядку не замедляет
        public float ReloadMul { get { return mods[ModAmmo] != T26ModState.Ok ? 1.6f : 1f; } }
        // повреждённая башня крутится заметно медленнее (40% скорости), сломанная заклинивает
        public float TurretMul { get { return mods[ModTurret] == T26ModState.Damaged ? 0.4f : 1f; } }
        // двигатель: повреждённый тянет слабее (60% скорости), сломанный - танк стоит на месте
        public float EngineMul
        {
            get
            {
                T26ModState s = mods[ModEngine];
                return s == T26ModState.Broken ? 0f : (s == T26ModState.Damaged ? 0.6f : 1f);
            }
        }

        T26Tank tank;
        float repairProgress;
        bool repairBlocked;     // ремонт стоит, потому что танк едет
        float smokeEmit;
        float ammoBeep;
        float tickT;
        GUIStyle warnStyle;
        GUIStyle panelStyle;
        GUIStyle numStyle;

        Vector3 startPos;
        Quaternion startRot;

        // новая точка старта/возрождения (база команды): переносим танк туда и запоминаем
        public void SetSpawnPoint(Vector3 pos, Quaternion rot)
        {
            startPos = pos;
            startRot = rot;
            transform.SetPositionAndRotation(pos, rot);
        }
        float invulnUntil;
        GUIStyle hudStyle;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            health = maxHealth;
            baseMaxHealth = maxHealth;
            startPos = transform.position;
            startRot = transform.rotation;
            tank = GetComponent<T26Tank>();

            // звуки: готовим клипы и вешаем двигатель/гусеницы на танк
            T26Audio.Warm();
            if (GetComponent<T26EngineSound>() == null) gameObject.AddComponent<T26EngineSound>();

        }

        // зоны попадания создаём в Start: к этому моменту модель танка уже собрана
        void Start() { BuildZones(); }

        void Zone(Transform parent, int module, Vector3 centerUnits, Vector3 sizeUnits, float vs)
        {
            var go = new GameObject("HitZone_" + module);
            go.transform.SetParent(parent, false);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = centerUnits * vs;
            bc.size = sizeUnits * vs;
            go.AddComponent<T26HitZone>().module = module;
        }

        // Танк состоит из нескольких невидимых коробок. Какая коробка поймала снаряд - тот модуль и задет.
        // Размеры в кубиках (умножаются на voxelSize). Боеукладка - только борта надстройки, то есть только бок.
        void BuildZones()
        {
            float vs = tank != null ? tank.voxelSize : 0.05f;
            int variant = tank != null ? tank.variant : 0;
            T26Body.Make(transform, false, vs, variant);
            if (GetComponent<T26Suspension>() == null) gameObject.AddComponent<T26Suspension>();
            if (GetComponent<Collider>() != null) return;   // у танка уже есть свой коллайдер

            if (tank == null || tank.Turret == null || tank.Gun == null)
            {
                // модель не собрана - запасной вариант: одна общая коробка (модули не задеваются)
                var bc = gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 23f, 0f) * vs;
                bc.size = new Vector3(48f, 46f, 92f) * vs;
                return;
            }

            // Танк состоит из нескольких невидимых коробок. Какая коробка поймала снаряд - тот модуль и задет.
            // Боеукладка - только борта надстройки, то есть только бок. Раскладка у каждого танка своя (T26Layout).
            foreach (var z in T26Layout.Zones(variant))
            {
                Transform parent = z.owner == 1 ? tank.Turret : (z.owner == 2 ? tank.Gun : transform);
                Zone(parent, z.mod, z.center, z.size, vs);
            }
        }

        // смена танка на лету (ангар): убираем старые зоны и строим новые под новую модель
        public void RebuildForVariant()
        {
            foreach (var z in GetComponentsInChildren<T26HitZone>(true))
                if (z != null && z.transform.parent == transform) Destroy(z.gameObject);
            foreach (var bd in GetComponentsInChildren<T26Body>(true))
                if (bd != null) Destroy(bd.gameObject);
            foreach (var d in decals) if (d != null) Destroy(d);
            decals.Clear();
            tankMat = null;
            BuildZones();
        }

        void AddDecal(T26HitResult res, RaycastHit hit, Vector3 shellDir, int module)
        {
            if (tank == null || module == ModTrack) return;   // гусеница крутится: следы на ней не держим

            // след крепим к той части, что двигается вместе с этим местом: корпус, башня или ствол
            Transform zt = hit.collider.transform;
            Transform part; int kind;
            if (tank.Turret != null && zt.parent == tank.Turret) { part = tank.Turret; kind = 1; }
            else if (tank.Gun != null && zt.parent == tank.Gun) { part = tank.Gun; kind = 2; }
            else if (zt.parent == transform) { part = transform.Find("T26_Model"); kind = 0; }
            else return;
            if (part == null) return;

            if (tankMat == null)
            {
                Transform hull = transform.Find("T26_Model/Hull");
                MeshRenderer mr = hull != null ? hull.GetComponent<MeshRenderer>() : null;
                if (mr != null) tankMat = mr.sharedMaterial;
            }
            if (tankMat == null) return;

            GameObject d = T26Dents.Make(res, kind, part, hit.point, shellDir, tankMat, tank.voxelSize, tank.variant);
            if (d == null) return;

            // новый след заменяет старые рядом с собой: наложение двух следов давало мерцание (совпадающие грани кубиков)
            T26Decal nd = d.GetComponent<T26Decal>();
            float clearR = 8f * tank.voxelSize;
            for (int i = decals.Count - 1; i >= 0; i--)
            {
                GameObject o = decals[i];
                if (o == null) { decals.RemoveAt(i); continue; }
                if (o.transform.parent != part) continue;
                T26Decal od = o.GetComponent<T26Decal>();
                if (od != null && nd != null && (od.localCenter - nd.localCenter).sqrMagnitude < clearR * clearR)
                {
                    o.SetActive(false);   // сразу прячем: Destroy сработает только в конце кадра
                    Destroy(o);
                    decals.RemoveAt(i);
                }
            }
            decals.Add(d);
            while (decals.Count > MaxDecals)
            {
                if (decals[0] != null) Destroy(decals[0]);
                decals.RemoveAt(0);
            }
        }

        void ClearDecals()
        {
            for (int i = 0; i < decals.Count; i++) if (decals[i] != null) Destroy(decals[i]);
            decals.Clear();
        }

        // ---- броня
        // Лист брони в точке попадания: толщина и "настоящая" нормаль с учётом наклона
        // (коробки попаданий прямые, поэтому наклон добавляем здесь)
        float ArmorAt(int module, RaycastHit hit, out Vector3 plate)
        {
            plate = hit.normal;
            if (module == ModTrack) return TrackPlate;
            int v = tank != null ? tank.variant : 0;
            float[] t = ArmorFor(v);
            bool turret = tank != null && tank.Turret != null && hit.collider.transform.IsChildOf(tank.Turret);
            if (hit.normal.y > 0.7f) return turret ? t[5] : t[3];

            Transform frame = turret ? tank.Turret : transform;
            Vector3 n = frame.InverseTransformDirection(hit.normal);
            bool side = Mathf.Abs(n.x) > Mathf.Abs(n.z);
            int face = side ? 1 : (n.z >= 0f ? 0 : 2);   // 0 лоб, 1 борт, 2 корма

            float[] slopes = v == 4 ? SlopeT50 : v == 3 ? SlopeBT7 : SlopeNone;
            float s = slopes[(turret ? 3 : 0) + face] * Mathf.Deg2Rad;
            Vector3 axis = side ? new Vector3(Mathf.Sign(n.x), 0f, 0f) : new Vector3(0f, 0f, face == 0 ? 1f : -1f);
            plate = frame.TransformDirection(axis * Mathf.Cos(s) + Vector3.up * Mathf.Sin(s));

            if (!turret) return t[face];
            return v == 3 && face == 2 ? 13f : t[4];
        }

        // Попадание снаряда: угол, приведённая броня, пробитие. Урон и модули страдают только при пробитии.
        public T26HitResult TakeShell(float dmg, float pen, Vector3 shellDir, GameObject attacker, RaycastHit hit, int module)
        {
            if (IsDead || Time.time < invulnUntil) return T26HitResult.Ignored;

            Vector3 plate;
            float armor = ArmorAt(module, hit, out plate);
            float angle = Vector3.Angle(-shellDir, plate);   // 0 = точно по нормали листа, 90 = вскользь
            T26HitResult res;
            if (angle > ricochetAngle) res = T26HitResult.Ricochet;
            else
            {
                float effective = armor / Mathf.Max(0.25f, Mathf.Cos(angle * Mathf.Deg2Rad));   // под углом броня "толще"
                float roll = pen * Random.Range(0.9f, 1.1f);
                res = roll >= effective ? T26HitResult.Penetrated : T26HitResult.NoPen;
            }

            AddDecal(res, hit, shellDir, module);

            // сообщение игроку: стрелял он или стреляли в него
            T26Health ah = attacker != null ? attacker.GetComponent<T26Health>() : null;
            bool attackerPlayer = ah != null && ah.isPlayer;
            bool victimPlayer = isPlayer;
            if (attackerPlayer)
            {
                if (res == T26HitResult.Penetrated) ShowMsg("ПРОБИТИЕ!", new Color(1f, 0.6f, 0.15f));
                else if (res == T26HitResult.NoPen) ShowMsg("НЕ ПРОБИЛ", new Color(0.85f, 0.85f, 0.85f));
                else ShowMsg("РИКОШЕТ", new Color(0.55f, 0.8f, 1f));
            }
            else if (victimPlayer)
            {
                if (res == T26HitResult.Penetrated) ShowMsg("ВАС ПРОБИЛИ!", new Color(1f, 0.3f, 0.25f));
                else if (res == T26HitResult.NoPen) ShowMsg("НЕ ПРОБИЛИ", new Color(0.45f, 0.9f, 0.4f));
                else ShowMsg("РИКОШЕТ", new Color(0.55f, 0.8f, 1f));
            }

            if (res == T26HitResult.Penetrated) TakeDamage(dmg, attacker, hit.point, module);
            return res;
        }

        // ---- сообщение о попадании по центру экрана (ПРОБИТИЕ / НЕ ПРОБИЛ / РИКОШЕТ)
        static string hitMsg;
        static Color hitCol;
        static float hitUntil;
        GUIStyle msgStyle;

        static void ShowMsg(string t, Color c) { hitMsg = t; hitCol = c; hitUntil = Time.time + 1.4f; }

        void DrawHitMsg()
        {
            if (string.IsNullOrEmpty(hitMsg) || Time.time > hitUntil) return;
            if (msgStyle == null)
            {
                msgStyle = new GUIStyle(GUI.skin.label);
                msgStyle.fontSize = 28;
                msgStyle.fontStyle = FontStyle.Bold;
                msgStyle.alignment = TextAnchor.MiddleCenter;
            }
            float a = Mathf.Clamp01((hitUntil - Time.time) / 0.4f);
            Rect r = new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.28f, 600f, 44f);
            msgStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f * a);
            msgStyle.hover.textColor = new Color(0f, 0f, 0f, 0.7f * a);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), hitMsg, msgStyle);
            Color c = hitCol; c.a = a;
            msgStyle.normal.textColor = c;
            msgStyle.hover.textColor = c;
            GUI.Label(r, hitMsg, msgStyle);
        }

        public void TakeDamage(float dmg, GameObject attacker)
        {
            TakeDamage(dmg, attacker, transform.position + Vector3.up);
        }

        public void TakeDamage(float dmg, GameObject attacker, Vector3 hitPoint)
        {
            TakeDamage(dmg, attacker, hitPoint, -1);
        }

        // module - номер модуля, в зону которого попал снаряд (-1 = просто корпус)
        public void TakeDamage(float dmg, GameObject attacker, Vector3 hitPoint, int module)
        {
            if (IsDead || Time.time < invulnUntil) return;
            health -= dmg;
            if (health <= 0f) { Die(attacker, false); return; }
            HitModule(module, hitPoint, attacker);
        }

        // Попали в зону модуля m. Модуль страдает не с первого раза:
        // hitsToDamage попаданий - повреждён (жёлтый), hitsToBreak - сломан (красный).
        // У боеукладки на hitsToBreak-м попадании - взрыв. Попадание в корпус (m = -1) модулей не трогает.
        void HitModule(int m, Vector3 p, GameObject attacker)
        {
            if (m < 0 || m >= ModCount) return;

            // гусеница: пока цела - запоминаем, в какую сторону попали; потом считаем только попадания в ту же сторону
            if (m == ModTrack)
            {
                int side = transform.InverseTransformPoint(p).x > 0f ? 1 : 0;
                if (mods[m] == T26ModState.Ok) trackSide = side;
                else if (side != trackSide) return;
            }
            hits[m]++;

            if (m == ModAmmo)
            {
                // каждое пробитие в боеукладку - отдельный бросок кубика, счётчика попаданий нет:
                //   цела:        2.5% взрыв, 30% повреждение, иначе ничего
                //   повреждена:  33.33% взрыв, иначе ничего
                float roll = Random.value;
                if (mods[m] == T26ModState.Ok)
                {
                    if (roll < ammoInstantBoomChance) { Die(attacker, true); return; }
                    if (roll < ammoInstantBoomChance + ammoDamageChance)
                    {
                        mods[m] = T26ModState.Damaged;
                        if (isPlayer) T26Audio.Warn();
                    }
                }
                else if (roll < ammoDamagedBoomChance) { Die(attacker, true); return; }
            }
            else
            {
                T26ModState want = hits[m] >= hitsToBreak ? T26ModState.Broken
                                 : (hits[m] >= hitsToDamage ? T26ModState.Damaged : T26ModState.Ok);
                if (want > mods[m])
                {
                    mods[m] = want;
                    ApplyModule(m);
                    if (want == T26ModState.Broken && m == ModTrack) TrackDebris(p);
                    if (isPlayer)
                    {
                        if (want == T26ModState.Broken) T26Audio.BrokenAlert();
                        else T26Audio.Warn();
                    }
                }
            }
            CancelRepair();   // попадание в модуль сбивает ремонт
        }

        // передаём состояние модуля в модель танка (дыры в гусенице, опущенный ствол, заклинившая башня)
        void ApplyModule(int m)
        {
            if (tank == null) return;
            bool broken = mods[m] == T26ModState.Broken;
            switch (m)
            {
                case ModTrack:   // у T26Tank: 1 = левая, 0 = правая
                    tank.SetTrackBroken(1, broken && trackSide == 0);
                    tank.SetTrackBroken(0, broken && trackSide == 1);
                    break;
                case ModGun: tank.SetGunBroken(broken); break;
                case ModTurret: tank.turretJammed = broken; break;
            }
        }

        void TrackDebris(Vector3 p)
        {
            for (int i = 0; i < 6; i++)
            {
                float g = Random.Range(0.12f, 0.25f);
                T26Fx.Puff(p, new Vector3(Random.Range(-3f, 3f), Random.Range(2f, 5f), Random.Range(-3f, 3f)), Random.Range(0.12f, 0.2f), Random.Range(0.8f, 1.4f), new Color(g, g, g), false);
            }
        }

        // ---- ремонт
        float StepTime { get { return Mathf.Max(0.1f, repairTime); } }

        // 0..1 - прогресс текущей ступени ремонта (для полоски на иконке)
        public float RepairFraction { get { return repairTarget >= 0 ? Mathf.Clamp01(repairProgress / StepTime) : 0f; } }

        // выбрать модуль для ремонта (клик по иконке или клавиши 1-5)
        public bool SelectRepair(int i)
        {
            if (IsDead || i < 0 || i >= ModCount) return false;
            if (mods[i] == T26ModState.Ok) return false;
            if (isPlayer && repairTarget != i) T26Audio.Click();
            if (repairTarget != i) repairProgress = 0f;
            repairTarget = i;
            return true;
        }

        static readonly int[] AutoOrder = { ModAmmo, ModEngine, ModGun, ModTrack, ModTurret };

        int AutoPick()
        {
            for (int i = 0; i < AutoOrder.Length; i++)
                if (mods[AutoOrder[i]] != T26ModState.Ok) return AutoOrder[i];
            return -1;
        }

        // Вызывать каждый кадр, пока идёт ремонт. Если модуль не выбран, чинит сам (так делают боты).
        // Модуль (жёлтый или красный) чинится целиком за repairTime секунд.
        public void RepairTick(float dt, bool stationary)
        {
            if (repairTarget < 0 || mods[repairTarget] == T26ModState.Ok)
            {
                repairTarget = AutoPick();
                repairProgress = 0f;
                if (repairTarget < 0) return;
            }
            repairBlocked = !stationary;
            if (!stationary) return;

            repairProgress += dt;
            tickT -= dt;
            if (tickT <= 0f) { tickT = 0.45f; T26Audio.Tick(transform.position); }
            if (repairProgress >= StepTime)
            {
                repairProgress = 0f;
                int m = repairTarget;
                mods[m] = T26ModState.Ok;
                hits[m] = 0;
                ApplyModule(m);
                if (m == ModTrack) trackSide = -1;
                T26Audio.RepairDone(transform.position);
                if (mods[m] == T26ModState.Ok) repairTarget = -1;
            }
        }

        public void CancelRepair() { repairProgress = 0f; repairTarget = -1; }

        void ResetModules()
        {
            for (int i = 0; i < ModCount; i++) { mods[i] = T26ModState.Ok; hits[i] = 0; ApplyModule(i); }
            trackSide = -1;
            ClearDecals();
            repairProgress = 0f;
            repairTarget = -1;
            repairMode = false;
        }

        // дым от повреждённого танка, огонь, если повреждена боеукладка
        void Update()
        {
            if (Spectating)
            {
                if (Time.time >= respawnAt) FinishRespawn();
                return;
            }
            if (IsDead) return;

            // пока боеукладка повреждена, у игрока пищит тревога
            if (isPlayer && ammoDamaged)
            {
                ammoBeep -= Time.deltaTime;
                if (ammoBeep <= 0f) { ammoBeep = 1.2f; T26Audio.Warn(); }
            }

            if (!AnyBroken && health > maxHealth * 0.35f) return;
            smokeEmit -= Time.deltaTime;
            if (smokeEmit > 0f) return;
            smokeEmit = ammoDamaged ? 0.12f : 0.3f;
            float k = (tank != null ? tank.voxelSize : 0.05f) / 0.05f;
            Vector3 p = transform.TransformPoint(new Vector3(Random.Range(-0.4f, 0.4f), 1.8f, Random.Range(-1.0f, 0.5f)) * k);
            float g = Random.Range(0.1f, 0.22f);
            T26Fx.Puff(p, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.2f, 2f), Random.Range(-0.3f, 0.3f)) * k, Random.Range(0.3f, 0.5f) * k, Random.Range(1.2f, 1.8f), new Color(g, g, g), true);
            if (ammoDamaged)
                T26Fx.Puff(p, new Vector3(0f, Random.Range(1.5f, 2.5f), 0f) * k, Random.Range(0.2f, 0.35f) * k, Random.Range(0.4f, 0.7f), new Color(1f, 0.55f, 0.1f), false);
        }

        // ---- наблюдатель: после смерти танк скрыт, камера смотрит на остов или на ботов, потом возрождение
        void SetBodyVisible(bool on)
        {
            Transform mdl = transform.Find("T26_Model");
            if (mdl != null) mdl.gameObject.SetActive(on);
            foreach (var z in GetComponentsInChildren<T26HitZone>(true)) z.gameObject.SetActive(on);
            foreach (var b in GetComponentsInChildren<T26Body>(true)) b.gameObject.SetActive(on);
        }

        void StartSpectate()
        {
            Spectating = true;
            respawnAt = noRespawn ? float.MaxValue : Time.time + respawnDelay;
            repairMode = false;
            CancelRepair();
            SetBodyVisible(false);
        }

        void FinishRespawn()
        {
            Spectating = false;
            health = maxHealth;
            IsDead = false;
            ResetModules();
            transform.SetPositionAndRotation(startPos, startRot);
            invulnUntil = Time.time + invulnerableAfterRespawn;
            SetBodyVisible(true);
        }

        void Die(GameObject attacker, bool forceTurretBlow)
        {
            IsDead = true;
            T26Chat.Kill(attacker != null ? attacker.GetComponent<T26Health>() : null, this, forceTurretBlow);
            T26Audio.Explosion(transform.position, true);
            LastWreck = null;
            if (leaveWreck) SpawnWreck(forceTurretBlow);
            if (forceTurretBlow)
            {
                // взрыв боеукладки
                for (int i = 0; i < 4; i++)
                    T26Fx.Boom(transform.position + new Vector3(Random.Range(-1f, 1f), Random.Range(1f, 2.5f), Random.Range(-1.5f, 1.5f)), Random.Range(3f, 5f), new Color(1f, 0.6f, 0.15f));
            }
            T26Fx.Boom(transform.position + Vector3.up * 1.2f, 5f, new Color(1f, 0.45f, 0.1f));
            T26Fx.Boom(transform.position + Vector3.up * 2.2f, 3f, new Color(0.15f, 0.15f, 0.15f));

            if (attacker != null && attacker != gameObject)
            {
                var a = attacker.GetComponent<T26Health>();
                if (a != null) a.kills++;
            }

            if (respawnAtStart)
            {
                StartSpectate();   // игрок: сначала наблюдает, возрождение через respawnDelay секунд
            }
            else
            {
                Destroy(gameObject);
            }
        }

        // копия внешнего вида танка, обгоревшая, горит несколько секунд
        void SpawnWreck(bool forceBlow)
        {
            SetHighlight(false);   // красный контур не должен переехать на остов
            Transform model = transform.Find("T26_Model");
            if (model == null) return;
            float vs = tank != null ? tank.voxelSize : 0.05f;

            var wreck = new GameObject("T26_Wreck");
            wreck.transform.SetPositionAndRotation(transform.position, transform.rotation);
            LastWreck = wreck.transform;
            GameObject clone = Instantiate(model.gameObject, wreck.transform);
            clone.name = "T26_Model";

            // зоны попадания обломкам не нужны
            foreach (var z in clone.GetComponentsInChildren<T26HitZone>()) Destroy(z.gameObject);

            // у следов на обломках своя копия сетки (оригиналы удалятся вместе с танком)
            foreach (var dc in clone.GetComponentsInChildren<T26Decal>())
            {
                var mf = dc.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) { dc.mesh = Instantiate(mf.sharedMesh); mf.sharedMesh = dc.mesh; }
            }

            // своя тёмная копия материала и текстуры
            Renderer[] rends = clone.GetComponentsInChildren<Renderer>();
            Material wreckMat = null;
            Texture wreckTex = null;
            Renderer first = null;
            for (int i = 0; i < rends.Length; i++)
                if (rends[i].GetComponent<T26Decal>() == null) { first = rends[i]; break; }
            if (first != null && first.sharedMaterial != null)
            {
                Material src = first.sharedMaterial;
                wreckMat = new Material(src);
                if (src.mainTexture != null)
                {
                    wreckTex = Instantiate(src.mainTexture);
                    if (wreckMat.HasProperty("_BaseMap")) wreckMat.SetTexture("_BaseMap", wreckTex);
                    if (wreckMat.HasProperty("_MainTex")) wreckMat.SetTexture("_MainTex", wreckTex);
                }
                Color burnt = new Color(0.24f, 0.23f, 0.22f);
                if (wreckMat.HasProperty("_BaseColor")) wreckMat.SetColor("_BaseColor", burnt);
                if (wreckMat.HasProperty("_Color")) wreckMat.SetColor("_Color", burnt);
                for (int i = 0; i < rends.Length; i++) rends[i].sharedMaterial = wreckMat;
            }

                // твёрдый остов: снаряды в него упираются, танки в него упираются и могут его толкать
            {
                var solid = new GameObject("WreckSolid");
                solid.transform.SetParent(wreck.transform, false);
                Vector3[] cs, sz;
                T26Layout.Solids(tank != null ? tank.variant : 0, out cs, out sz);
                for (int i = 0; i < cs.Length; i++)
                {
                    var bc0 = solid.AddComponent<BoxCollider>();
                    bc0.center = cs[i] * vs; bc0.size = sz[i] * vs;
                }
                var rb0 = wreck.AddComponent<Rigidbody>();
                rb0.isKinematic = true;
                T26Body.Make(wreck.transform, true, vs, tank != null ? tank.variant : 0);
            }
        var w = wreck.AddComponent<T26Wreck>();
            w.life = wreckLifetime;
            w.voxel = vs;
            w.mat = wreckMat;
            w.tex = wreckTex;

            // иногда башню срывает взрывом
            Transform turret = clone.transform.Find("Turret");
            if (turret != null && forceBlow)   // башню срывает только взрыв боеукладки
            {
                turret.SetParent(null, true);
                var rb = turret.gameObject.AddComponent<Rigidbody>();
                rb.mass = 8f;
                var bc = turret.gameObject.AddComponent<BoxCollider>();
                Vector3 blCen, blSz;
                T26Layout.TurretBox(tank != null ? tank.variant : 0, out blCen, out blSz);
                bc.center = blCen * vs;
                bc.size = blSz * vs;
                float k = vs / 0.05f;
                rb.AddForce(new Vector3(Random.Range(-3f, 3f), Random.Range(7f, 10f), Random.Range(-3f, 3f)) * (Mathf.Sqrt(k) * (forceBlow ? 1.4f : 1f)), ForceMode.VelocityChange);
                rb.AddTorque(Random.onUnitSphere * Random.Range(2f, 5f), ForceMode.VelocityChange);
                w.turret = turret.gameObject;
                w.turretBody = rb;
                T26Body.Turrets.Add(rb);
                T26Fx.Boom(turret.position + Vector3.up * 0.5f, 3.5f * k, new Color(1f, 0.7f, 0.2f));
            }
            else if (turret != null)
            {
                var tbc = turret.gameObject.AddComponent<BoxCollider>();
                Vector3 tbCen, tbSz;
                T26Layout.TurretBox(tank != null ? tank.variant : 0, out tbCen, out tbSz);
                tbc.center = tbCen * vs;
                tbc.size = tbSz * vs;
            }

            // от взрыва отлетают часть колёс, куски гусениц, листы и заклёпки (пушка и башня остаются)
            T26Parts.Scatter(wreck.transform, clone.transform, vs, forceBlow, wreckLifetime > 0f ? Mathf.Max(1f, wreckLifetime - 0.5f) : 0f, tank != null ? tank.variant : 0);
        }

        // ================================================================== GUI
        static void Bar(float x, float y, float w, float h, float frac)
        {
            frac = Mathf.Clamp01(frac);
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.2f), frac);
            GUI.DrawTexture(new Rect(x, y, w * frac, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Border(Rect r, float w, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - w, r.width, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, w, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - w, r.y, w, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ---- панель модулей: пять ячеек с пиксельными иконками слева над полосой HP
        const float PanelX = 20f, HpWidth = 260f, CellGap = 4f, CellW = (HpWidth - 4f * CellGap) / 5f, CellH = 56f;

        static readonly string[] CellNames = { "Гусеницы", "Пушка", "Башня", "Боекл.", "Мотор" };

        static float PanelTop { get { return Screen.height - 40f - 34f - CellH; } }

        static Rect CellRect(int i)
        {
            return new Rect(PanelX + i * (CellW + CellGap), PanelTop, CellW, CellH);
        }

        // какая ячейка под курсором (координаты экрана, начало внизу слева, как у Input.mousePosition); -1 = никакая
        public int PanelHit(Vector2 screenPos)
        {
            Vector2 p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            for (int i = 0; i < ModCount; i++)
                if (CellRect(i).Contains(p)) return i;
            return -1;
        }

        // пиксельные иконки 16x16 (рисуются кодом, внешние картинки не нужны)
        static readonly string[] IconTrack =
        {
            "................",
            "................",
            "................",
            "..############..",
            ".##############.",
            "################",
            "###..##..##..###",
            "##.##.####.##.##",
            "##.##.####.##.##",
            "###..##..##..###",
            "################",
            ".##############.",
            "..############..",
            "................",
            "................",
            "................"
        };

        static readonly string[] IconGun =
        {
            "................",
            "................",
            "................",
            "................",
            "....######......",
            "...########.....",
            "..##############",
            "..##############",
            "..#########.....",
            "..#########.....",
            "................",
            ".##############.",
            "################",
            "################",
            "................",
            "................"
        };

        static readonly string[] IconTurret =
        {
            "................",
            "................",
            "....########....",
            "...##########...",
            "..###......###..",
            "..##........##..",
            "..##..####..##..",
            "..##..####..##..",
            "..##..####..##..",
            "..##...##...##..",
            "..###......###..",
            "...##########...",
            "....########....",
            "................",
            "................",
            "................"
        };

        static readonly string[] IconAmmo =
        {
            "................",
            "...#....#....#..",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "..###..###..###.",
            "################",
            "################",
            "................",
            "................"
        };

        static readonly string[] IconEngine =
        {
            "................",
            "................",
            "...##..##..##...",
            "...##..##..##...",
            "..############..",
            ".##############.",
            "################",
            "#####..##..#####",
            "#####..##..#####",
            "################",
            ".##############.",
            "..############..",
            "...##......##...",
            "................",
            "................",
            "................"
        };

        static Texture2D[] icons;

        static Texture2D MakeIcon(string[] rows)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    string row = y < rows.Length ? rows[y] : "";
                    bool on = x < row.Length && row[x] == '#';
                    tex.SetPixel(x, 15 - y, on ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            tex.Apply(false, false);
            return tex;
        }

        static void EnsureIcons()
        {
            if (icons != null && icons[0] != null) return;
            icons = new Texture2D[ModCount];
            icons[ModTrack] = MakeIcon(IconTrack);
            icons[ModGun] = MakeIcon(IconGun);
            icons[ModTurret] = MakeIcon(IconTurret);
            icons[ModAmmo] = MakeIcon(IconAmmo);
            icons[ModEngine] = MakeIcon(IconEngine);
        }

        void DrawPanel()
        {
            EnsureIcons();
            if (warnStyle == null)
            {
                warnStyle = new GUIStyle(GUI.skin.label);
                warnStyle.fontSize = 17;
                warnStyle.fontStyle = FontStyle.Bold;
            }
            if (panelStyle == null)
            {
                panelStyle = new GUIStyle(GUI.skin.label);
                panelStyle.fontSize = 9;
                panelStyle.wordWrap = false;
                panelStyle.clipping = TextClipping.Overflow;
                panelStyle.fontStyle = FontStyle.Bold;
                panelStyle.alignment = TextAnchor.MiddleCenter;
            }
            if (numStyle == null)
            {
                numStyle = new GUIStyle(GUI.skin.label);
                numStyle.fontSize = 9;
                numStyle.fontStyle = FontStyle.Bold;
                numStyle.alignment = TextAnchor.UpperLeft;
                numStyle.wordWrap = false;
                numStyle.padding = new RectOffset(0, 0, 0, 0);
            }

            Vector2 mouse = Event.current.mousePosition;
            bool blink = ((int)(Time.time * 3f) & 1) == 0;

            for (int i = 0; i < ModCount; i++)
            {
                Rect r = CellRect(i);
                T26ModState st = mods[i];

                Color bg, fg, tx;
                switch (st)
                {
                    case T26ModState.Damaged:   // жёлтый - повреждён
                        bg = new Color(0.95f, 0.78f, 0.10f, 0.95f);
                        fg = new Color(0.18f, 0.13f, 0.00f, 1f);
                        tx = fg;
                        break;
                    case T26ModState.Broken:    // красный - сломан
                        bg = new Color(0.82f, 0.12f, 0.10f, 0.95f);
                        fg = new Color(1f, 0.90f, 0.88f, 1f);
                        tx = Color.white;
                        break;
                    default:                    // исправен
                        bg = new Color(0.10f, 0.12f, 0.08f, 0.75f);
                        fg = new Color(0.72f, 0.82f, 0.55f, 1f);
                        tx = new Color(0.80f, 0.85f, 0.75f, 1f);
                        break;
                }

                GUI.color = bg;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = fg;
                GUI.DrawTexture(new Rect(r.x + (CellW - 32f) * 0.5f, r.y + 4f, 32f, 32f), icons[i]);

                // рамка: в режиме ремонта светлее, под курсором ярче, выбранный модуль - голубая
                Color bc = new Color(0f, 0f, 0f, 0.8f);
                if (repairMode) bc = new Color(1f, 1f, 1f, 0.45f);
                if (repairMode && st != T26ModState.Ok && r.Contains(mouse)) bc = Color.white;
                if (repairTarget == i) bc = new Color(0.4f, 0.9f, 1f, 1f);
                Border(r, 2f, bc);

                panelStyle.normal.textColor = tx;
                panelStyle.hover.textColor = tx;
                GUI.Label(new Rect(r.x, r.y + 38f, r.width, 12f), CellNames[i], panelStyle);

                // номер клавиши ремонта в углу ячейки
                numStyle.normal.textColor = tx;
                numStyle.hover.textColor = tx;
                GUI.Label(new Rect(r.x + 3f, r.y + 2f, 14f, 12f), (i + 1).ToString(), numStyle);

                // полоска прогресса ремонта снизу ячейки
                if (repairTarget == i) Bar(r.x + 3f, r.yMax - 6f, r.width - 6f, 3f, RepairFraction);
            }
            GUI.color = Color.white;

            // подсказки над панелью
            float hy = PanelTop - 26f;
            if (ammoDamaged && blink)
            {
                warnStyle.normal.textColor = new Color(1f, 0.35f, 0.25f);
                warnStyle.hover.textColor = new Color(1f, 0.35f, 0.25f);
                GUI.Label(new Rect(PanelX, hy - 26f, 700f, 24f), "БОЕУКЛАДКА ПОВРЕЖДЕНА! Чини, иначе взорвёшься", warnStyle);
            }
            if (repairMode)
            {
                warnStyle.normal.textColor = new Color(0.6f, 0.9f, 1f);
                warnStyle.hover.textColor = new Color(0.6f, 0.9f, 1f);
                string hint;
                if (repairTarget >= 0)
                    hint = repairBlocked ? "Ремонт: стой на месте!" : "Ремонт...";
                else
                    hint = AnyBroken ? "РЕМОНТ: выбери модуль мышью или клавишами 1-5 (R - закрыть)" : "Всё исправно (R - закрыть)";
                GUI.Label(new Rect(PanelX, hy, 700f, 24f), hint, warnStyle);
            }
            else if (AnyBroken)
            {
                warnStyle.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
                warnStyle.hover.textColor = new Color(0.8f, 0.85f, 0.9f);
                GUI.Label(new Rect(PanelX, hy, 700f, 24f), "R - ремонт", warnStyle);
            }
        }

        GUIStyle respawnStyle;

        // крупный отсчёт «ВОЗРОЖДЕНИЕ: 10 ... 1» по центру сверху
        void DrawRespawnHud()
        {
            if (respawnStyle == null)
            {
                respawnStyle = new GUIStyle(GUI.skin.label);
                respawnStyle.fontSize = 46;
                respawnStyle.fontStyle = FontStyle.Bold;
                respawnStyle.alignment = TextAnchor.MiddleCenter;
            }
            string t = noRespawn ? "ВАШ ТАНК УНИЧТОЖЕН" : "ВОЗРОЖДЕНИЕ: " + Mathf.Max(1, Mathf.CeilToInt(RespawnLeft));
            Rect r = new Rect(Screen.width * 0.5f - 400f, Screen.height * 0.07f, 800f, 70f);
            respawnStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            respawnStyle.hover.textColor = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(r.x + 3f, r.y + 3f, r.width, r.height), t, respawnStyle);
            respawnStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
            respawnStyle.hover.textColor = new Color(1f, 0.85f, 0.3f);
            GUI.Label(r, t, respawnStyle);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (isPlayer)
            {
                if (hudStyle == null)
                {
                    hudStyle = new GUIStyle(GUI.skin.label);
                    hudStyle.fontSize = 18;
                    hudStyle.fontStyle = FontStyle.Bold;
                    hudStyle.normal.textColor = Color.white;
                    hudStyle.hover.textColor = Color.white;
                }
                if (Spectating) { DrawRespawnHud(); return; }
                float x = 20f, y = Screen.height - 40f;
                Bar(x, y, 260f, 16f, health / maxHealth);
                GUI.Label(new Rect(x, y - 30f, 500f, 28f),
                    "HP " + Mathf.CeilToInt(health) + " / " + Mathf.CeilToInt(maxHealth) + "     Убито: " + kills, hudStyle);
                DrawPanel();
                DrawHitMsg();
                return;
            }

            if (!showBar || IsDead) return;
            Camera c = T26Fx.Cam();
            if (c == null) return;
            Vector3 sp = c.WorldToScreenPoint(transform.position + Vector3.up * 3f);
            if (sp.z < 0f || sp.z > 90f) return;
            Bar(sp.x - 30f, Screen.height - sp.y, 60f, 6f, health / maxHealth);
        }
    }

    // ------------------------------------------------------------------ бот
    public class T26Bot : MonoBehaviour
    {
        [Header("Движение")]
        public float turnSpeed = 60f;
        public float turretTurnSpeed = 70f;

        [Header("Бой")]
        public float detectRange = 80f;
        public float attackRange = 50f;
        public float preferredDistance = 25f;
        public float minDistance = 12f;
        [Tooltip("Насколько точно должна быть наведена башня, чтобы бот выстрелил (градусы)")]
        public float aimToleranceDeg = 5f;
        [Tooltip("Разброс снарядов в градусах (больше = мажет чаще)")]
        public float spreadDeg = 2.5f;
        public float shellDamage = 20f;
        [Tooltip("Пробитие снаряда бота, мм (у игрока по умолчанию 60)")]
        public float shellPenetration = 50f;

        [Header("Арена")]
        public Vector3 arenaCenter;
        public float arenaRadius = 60f;

        T26Tank tank;
        T26Health me;
        T26Health target;
        T26GunElevation elev;
        float aimHeight = 1.1f;   // на какой высоте (м) от земли бот целится в танк; меняется после каждого выстрела
        float trackL, trackR, nextShot, retarget, strafeDir = 1f, strafeTimer;
        Vector3 wanderPoint;
        bool hasWander;

        void Start()
        {
            tank = GetComponent<T26Tank>();
            me = GetComponent<T26Health>();
            elev = GetComponent<T26GunElevation>();
            if (elev == null) elev = gameObject.AddComponent<T26GunElevation>();
            nextShot = Time.time + Random.Range(1f, 3f);
            strafeDir = Random.value < 0.5f ? -1f : 1f;
        }

        T26Health FindTarget()
        {
            T26Health best = null;
            float bestD = detectRange * detectRange;
            foreach (var h in T26Health.All)
            {
                if (h == null || h == me || h.IsDead) continue;
                if (me != null && h.team == me.team) continue;   // по своим не стреляем
                float d = (h.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        Vector3 RandomArenaPoint()
        {
            Vector2 r = Random.insideUnitCircle * arenaRadius * 0.9f;
            return arenaCenter + new Vector3(r.x, 0f, r.y);
        }

        void Update()
        {
            if (tank == null || tank.Turret == null) return;
            float dt = Time.deltaTime;

            retarget -= dt;
            if (retarget <= 0f || target == null || target.IsDead)
            {
                target = FindTarget();
                retarget = 0.4f + Random.value * 0.4f;
            }

            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeDir = Random.value < 0.5f ? -1f : 1f;
                strafeTimer = Random.Range(3f, 6f);
            }

            Vector3 pos = transform.position;
            Vector3 heading = transform.forward;
            float throttle = 0f;
            float tdist = float.MaxValue;

            if (target != null)
            {
                Vector3 aimPoint = target.transform.position + Vector3.up * aimHeight;
                tank.AimTurretAtPoint(aimPoint, turretTurnSpeed * (me != null ? me.TurretMul : 1f));
                if (elev != null) elev.AimAtPoint(aimPoint);

                Vector3 to = target.transform.position - pos;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 dir = dist > 0.01f ? to / dist : transform.forward;

                if (dist > preferredDistance * 1.25f) { heading = dir; throttle = 1f; }          // далеко - сближаемся
                else if (dist < minDistance) { heading = dir; throttle = -0.7f; }                // слишком близко - пятимся
                else { heading = Quaternion.Euler(0f, 90f * strafeDir, 0f) * dir; throttle = 0.6f; }   // кружим вокруг цели

                tdist = dist;
                // башня заклинила - поворачиваем весь танк на цель
                if (me != null && me.turretJammed) { heading = dir; throttle = Mathf.Clamp(throttle, -0.3f, 0.3f); }

                TryFire(aimPoint, dist);
            }
            else
            {
                // нет целей - патрулируем арену
                if (!hasWander || (wanderPoint - pos).sqrMagnitude < 36f)
                {
                    wanderPoint = RandomArenaPoint();
                    hasWander = true;
                }
                Vector3 to = wanderPoint - pos;
                to.y = 0f;
                heading = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
                throttle = 0.6f;
                tank.AimTurretAtPoint(pos + transform.forward * 30f + Vector3.up * 1.5f, turretTurnSpeed * (me != null ? me.TurretMul : 1f));
                if (elev != null) elev.AimAtPoint(pos + transform.forward * 30f + Vector3.up * 1.5f);
            }

            // не уезжать за пределы арены
            Vector3 fromCenter = pos - arenaCenter;
            fromCenter.y = 0f;
            if (fromCenter.magnitude > arenaRadius)
            {
                heading = -fromCenter.normalized;
                throttle = Mathf.Max(throttle, 0.6f);
                hasWander = false;
            }

            // руль и газ
            float angle = Vector3.SignedAngle(transform.forward, heading, Vector3.up);
            float steer = Mathf.Clamp(angle / 25f, -1f, 1f);
            float align = Mathf.Clamp01(1f - Mathf.Abs(angle) / 100f);
            float desired = throttle * T26Specs.Speed(tank.variant) * (throttle > 0f ? Mathf.Max(0.15f, align) : 1f);

            // препятствие впереди (или сзади, если пятимся) - объезжаем
            Vector3 look = transform.forward * (desired >= 0f ? 1f : -1f);
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up, look, out hit, 7f) && !hit.transform.IsChildOf(transform))
            {
                steer = 1f;
                desired *= 0.4f;
            }

            // ремонт: если врага рядом нет - останавливаемся и чиним поломки
            bool wantRepair = me != null && me.AnyBroken && (target == null || tdist > attackRange * 0.9f);
            if (wantRepair) { desired = 0f; steer = 0f; }

            float half = tank.TrackHalfWidth;
            float turnMps = steer * turnSpeed * Mathf.Deg2Rad * half;
            T26Drive.Step(transform, ref trackL, ref trackR, desired + turnMps, desired - turnMps, 6f, half, dt, me);

            if (wantRepair) me.RepairTick(dt, Mathf.Abs(trackL) + Mathf.Abs(trackR) < 0.6f);
            else if (me != null) me.CancelRepair();
        }

        void TryFire(Vector3 aimPoint, float dist)
        {
            if (Time.time < nextShot || dist > attackRange) return;
            if (me != null && me.gunBroken) return;
            if (elev != null && !elev.OnTarget) return;   // ствол ещё не навёлся по высоте
            Transform mz = tank.Muzzle;
            if (mz == null) return;

            Vector3 a = mz.forward; a.y = 0f;
            Vector3 b = aimPoint - mz.position; b.y = 0f;
            if (Vector3.Angle(a, b) > aimToleranceDeg) return;

            // между нами и целью не должно быть препятствий
            Vector3 full = aimPoint - mz.position;
            float len = full.magnitude;
            if (len > 0.01f)
            {
                RaycastHit[] hits = Physics.RaycastAll(mz.position, full / len, len);
                float bestD = float.MaxValue;
                Collider first = null;
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider c = hits[i].collider;
                    if (c == null || c.isTrigger || c.transform.IsChildOf(transform)) continue;
                    if (hits[i].distance < bestD) { bestD = hits[i].distance; first = c; }
                }
                if (first != null && first.GetComponentInParent<T26Health>() != target) return;
            }

            nextShot = Time.time + T26Specs.Reload(tank.variant) * Random.Range(1f, 1.2f) * (me != null ? me.ReloadMul : 1f);
            aimHeight = Random.Range(0.5f, 1.8f);   // в следующий раз целимся в другое место (гусеницы, корпус, башня)
            T26Shell.Fire(tank, gameObject, shellDamage, spreadDeg, null, shellPenetration);
        }
    }
}