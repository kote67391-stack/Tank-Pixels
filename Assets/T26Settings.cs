// ============================================================================
//  T26Settings.cs - настройки игры и окно настроек (кнопка слева вверху).
//  Окно на весь экран с вкладками. Кнопка видна в ангаре, а в бою - когда отпущен курсор (Esc).
// ============================================================================
using UnityEngine;

namespace T26Voxel
{
    public static class T26Settings
    {
        public static bool Open { get; private set; }

        static float F(string k, float d) { return PlayerPrefs.GetFloat("T26set_" + k, d); }
        static void F(string k, float v, bool _) { PlayerPrefs.SetFloat("T26set_" + k, v); }
        static int I(string k, int d) { return PlayerPrefs.GetInt("T26set_" + k, d); }
        static void I(string k, int v, bool _) { PlayerPrefs.SetInt("T26set_" + k, v); }

        public static float Volume { get { return F("vol", 1f); } }
        public static float CamSens { get { return F("camSens", 1f); } }
        public static float SniperSens { get { return F("snSens", 1f); } }
        public static bool InvertY { get { return I("invY", 0) == 1; } }
        public static float ArcadeSize { get { return F("arSize", 1f); } }
        public static float SniperSize { get { return F("snSize", 1f); } }
        public static float SniperFov { get { return F("snFov", 18f); } }
        public static Color ArcadeColor { get { return Colors[Mathf.Clamp(I("arCol", 0), 0, Colors.Length - 1)]; } }
        public static Color SniperColor { get { return Colors[Mathf.Clamp(I("snCol", 0), 0, Colors.Length - 1)]; } }
        public static bool Outline { get { return I("outline", 1) == 1; } }

        static readonly Color[] Colors = { Color.white, new Color(0.35f, 1f, 0.4f), new Color(1f, 0.9f, 0.25f), new Color(0.35f, 0.9f, 1f) };
        static readonly string[] ColorNames = { "белый", "зелёный", "жёлтый", "голубой" };

        static Rect button, panel;
        static GUIStyle head, label, value;
        static string drag;
        static int tab;
        static readonly string[] Tabs = { "ЗВУК", "МЫШЬ", "АРКАДНЫЙ ПРИЦЕЛ", "СНАЙПЕРСКИЙ ПРИЦЕЛ", "ПРОЧЕЕ" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; drag = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply() { AudioListener.volume = Volume; }

        // точка (координаты GUI: ноль сверху) над кнопкой или открытым окном
        public static bool Contains(Vector2 p) { return Open || button.Contains(p); }
        public static Rect ButtonRect { get { return button; } }

        public static void Close()
        {
            if (!Open) return;
            Open = false; drag = null;
            PlayerPrefs.Save();
        }

        static void Styles(float h)
        {
            if (head == null)
            {
                head = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
                value = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            }
            head.fontSize = Mathf.RoundToInt(h * 0.022f);
            label.fontSize = Mathf.RoundToInt(h * 0.026f);
            value.fontSize = Mathf.RoundToInt(h * 0.026f);
        }

        // рисует кнопку, а если настройки открыты - окно на весь экран; сам обрабатывает мышь
        public static void Draw()
        {
            Event ev = Event.current;
            float w = Screen.width, h = Screen.height, m = h * 0.035f;
            Styles(h);
            button = new Rect(m, m, h * 0.22f, h * 0.06f);

            if (!Open)
            {
                Box(button, button.Contains(ev.mousePosition) ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
                Text(button, "НАСТРОЙКИ", head, Color.white);
                if (Click(button)) Open = true;
                return;
            }

            Color orange = new Color(1f, 0.62f, 0.15f);
            Box(new Rect(0, 0, w, h), new Color(0.05f, 0.06f, 0.07f, 0.98f));
            var title = new GUIStyle(head) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(h * 0.05f) };
            Text(new Rect(m, m, w * 0.5f, h * 0.08f), "НАСТРОЙКИ", title, Color.white);

            Rect back = new Rect(w - h * 0.22f - m, m, h * 0.22f, h * 0.065f);
            Box(back, back.Contains(ev.mousePosition) ? new Color(1f, 0.72f, 0.25f) : orange);
            Text(back, "НАЗАД", head, new Color(0.1f, 0.06f, 0f));
            if (Click(back)) { Close(); return; }

            // вкладки
            float tw = (w - m * 2f) / Tabs.Length, ty = m + h * 0.11f, th = h * 0.065f;
            var ts = new GUIStyle(head) { fontSize = Mathf.RoundToInt(Mathf.Min(h * 0.022f, tw * 0.075f)) };
            for (int i = 0; i < Tabs.Length; i++)
            {
                Rect r = new Rect(m + i * tw, ty, tw - 4f, th);
                bool sel = i == tab;
                Box(r, sel || r.Contains(ev.mousePosition) ? new Color(0.22f, 0.23f, 0.26f) : new Color(0.12f, 0.13f, 0.15f));
                if (sel) Box(new Rect(r.x, r.yMax - 4f, r.width, 4f), orange);
                Text(r, Tabs[i], ts, sel ? orange : Color.white);
                if (Click(r)) { tab = i; drag = null; }
            }

            float cw = Mathf.Min(w - m * 2f, h * 1.25f), x = (w - cw) * 0.5f, y = ty + th + h * 0.06f, rh = h * 0.07f;
            if (tab == 0)
            {
                Slider(x, ref y, cw, rh, "vol", "Громкость", Volume, 0f, 1f, Mathf.RoundToInt(Volume * 100f) + "%");
                AudioListener.volume = Volume;
            }
            else if (tab == 1)
            {
                Slider(x, ref y, cw, rh, "camSens", "Вращение камеры (аркадный)", CamSens, 0.2f, 3f, CamSens.ToString("0.00"));
                Slider(x, ref y, cw, rh, "snSens", "Чувствительность в снайперском", SniperSens, 0.2f, 3f, SniperSens.ToString("0.00"));
                if (Row(x, ref y, cw, rh, "Инвертировать по вертикали", InvertY ? "да" : "нет")) I("invY", InvertY ? 0 : 1, true);
            }
            else if (tab == 2)
            {
                Slider(x, ref y, cw, rh, "arSize", "Размер плюсика", ArcadeSize, 0.5f, 2f, Mathf.RoundToInt(ArcadeSize * 100f) + "%");
                if (Row(x, ref y, cw, rh, "Цвет", ColorNames[Mathf.Clamp(I("arCol", 0), 0, 3)])) I("arCol", (I("arCol", 0) + 1) % Colors.Length, true);
                Preview(w * 0.5f, y + h * 0.12f, h * 0.06f * ArcadeSize, ArcadeColor);
            }
            else if (tab == 3)
            {
                Slider(x, ref y, cw, rh, "snSize", "Размер плюсика", SniperSize, 0.5f, 2f, Mathf.RoundToInt(SniperSize * 100f) + "%");
                if (Row(x, ref y, cw, rh, "Цвет", ColorNames[Mathf.Clamp(I("snCol", 0), 0, 3)])) I("snCol", (I("snCol", 0) + 1) % Colors.Length, true);
                // меньше угол обзора = сильнее приближение, поэтому ползунок "вверх ногами"
                Slider(x, ref y, cw, rh, "snFov", "Приближение", SniperFov, 35f, 8f, "x" + (60f / SniperFov).ToString("0.0"));
                Preview(w * 0.5f, y + h * 0.12f, h * 0.07f * SniperSize, SniperColor);
            }
            else
            {
                if (Row(x, ref y, cw, rh, "Красный контур врага", Outline ? "вкл" : "выкл")) I("outline", Outline ? 0 : 1, true);
                if (Row(x, ref y, cw, rh, "Полный экран", Screen.fullScreen ? "да" : "нет"))
                    Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
                if (Row(x, ref y, cw, rh, "Сбросить настройки", ">>")) ResetAll();
            }

            if (ev.type == EventType.MouseUp) { drag = null; PlayerPrefs.Save(); }
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { Close(); ev.Use(); }
            // клики не проходят дальше, под окно
            if (ev.type == EventType.MouseDown) ev.Use();
        }

        // образец плюсика выбранного цвета и размера
        static void Preview(float cx, float cy, float size, Color c)
        {
            float t = Mathf.Max(2f, size * 0.12f);
            Box(new Rect(cx - size * 0.5f - 2f, cy - t * 0.5f - 2f, size + 4f, t + 4f), new Color(0f, 0f, 0f, 0.6f));
            Box(new Rect(cx - t * 0.5f - 2f, cy - size * 0.5f - 2f, t + 4f, size + 4f), new Color(0f, 0f, 0f, 0.6f));
            Box(new Rect(cx - size * 0.5f, cy - t * 0.5f, size, t), c);
            Box(new Rect(cx - t * 0.5f, cy - size * 0.5f, t, size), c);
        }

        static void ResetAll()
        {
            foreach (var k in new[] { "vol", "camSens", "snSens", "invY", "arSize", "snSize", "snFov", "arCol", "snCol", "outline" })
                PlayerPrefs.DeleteKey("T26set_" + k);
            PlayerPrefs.Save();
        }

        static bool Row(float x, ref float y, float w, float rh, string name, string val)
        {
            Rect r = new Rect(x, y, w, rh - 2f);
            y += rh;
            if (r.Contains(Event.current.mousePosition)) Box(r, new Color(1f, 1f, 1f, 0.08f));
            Text(r, name, label, Color.white);
            Text(r, val, value, Color.white);
            return Click(r);
        }

        static void Slider(float x, ref float y, float w, float rh, string key, string name, float v, float min, float max, string shown)
        {
            Event ev = Event.current;
            Rect r = new Rect(x, y, w, rh - 2f);
            y += rh;
            Text(r, name, label, Color.white);
            Text(r, shown, value, Color.white);
            Rect track = new Rect(x + w * 0.55f, r.y + r.height * 0.5f - 2f, w * 0.29f, 4f);
            Rect grab = new Rect(track.x - 8f, r.y, track.width + 16f, r.height);
            float k = Mathf.InverseLerp(min, max, v);
            Box(track, new Color(1f, 1f, 1f, 0.2f));
            Box(new Rect(track.x, track.y, track.width * k, track.height), new Color(1f, 0.62f, 0.15f));
            Box(new Rect(track.x + track.width * k - 5f, r.y + r.height * 0.2f, 10f, r.height * 0.6f), Color.white);
            if (ev.type == EventType.MouseDown && ev.button == 0 && grab.Contains(ev.mousePosition)) { drag = key; ev.Use(); Set(); }
            else if (ev.type == EventType.MouseDrag && drag == key) { ev.Use(); Set(); }

            void Set() { F(key, Mathf.Lerp(min, max, Mathf.Clamp01((ev.mousePosition.x - track.x) / track.width)), true); }
        }

        static bool Click(Rect r)
        {
            Event ev = Event.current;
            if (ev.type != EventType.MouseDown || ev.button != 0 || !r.Contains(ev.mousePosition)) return false;
            ev.Use();
            return true;
        }

        static void Box(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Text(Rect r, string t, GUIStyle st, Color c)
        {
            st.normal.textColor = c;
            st.hover.textColor = c;
            GUI.Label(r, t, st);
        }
    }
}
