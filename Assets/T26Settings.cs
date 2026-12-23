// ============================================================================
//  T26Settings.cs - настройки игры и окно настроек (кнопка слева вверху).
//  Видна в ангаре, а в бою - когда отпущен курсор (Esc). Всё запоминается.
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
        public static bool Ring { get { return I("ring", 1) == 1; } }
        public static bool Outline { get { return I("outline", 1) == 1; } }

        static readonly Color[] Colors = { Color.white, new Color(0.35f, 1f, 0.4f), new Color(1f, 0.9f, 0.25f), new Color(0.35f, 0.9f, 1f) };
        static readonly string[] ColorNames = { "белый", "зелёный", "жёлтый", "голубой" };

        static Rect button, panel;
        static GUIStyle head, label, value;
        static string drag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; drag = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply() { AudioListener.volume = Volume; }

        // точка (координаты GUI: ноль сверху) над кнопкой или открытым окном
        public static bool Contains(Vector2 p) { return button.Contains(p) || (Open && panel.Contains(p)); }
        public static Rect ButtonRect { get { return button; } }
        public static Rect PanelRect { get { return panel; } }

        public static void Close()
        {
            if (!Open) return;
            Open = false; drag = null;
            PlayerPrefs.Save();
        }

        // рисует кнопку и окно, сам обрабатывает мышь
        public static void Draw()
        {
            Event ev = Event.current;
            float h = Screen.height, m = h * 0.035f;
            if (head == null)
            {
                head = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
                value = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            }
            head.fontSize = Mathf.RoundToInt(h * 0.022f);
            label.fontSize = Mathf.RoundToInt(h * 0.019f);
            value.fontSize = Mathf.RoundToInt(h * 0.019f);

            button = new Rect(m, m, h * 0.22f, h * 0.06f);
            float rh = h * 0.037f;
            panel = new Rect(m, button.yMax + 8f, h * 0.68f, rh * 18f + 20f);

            Box(button, button.Contains(ev.mousePosition) || Open ? new Color(0.3f, 0.31f, 0.34f, 0.95f) : new Color(0.16f, 0.17f, 0.19f, 0.92f));
            var bs = new GUIStyle(head) { alignment = TextAnchor.MiddleCenter };
            Text(button, "НАСТРОЙКИ", bs, Color.white);
            if (Click(button)) { if (Open) Close(); else Open = true; }
            if (!Open) return;

            Box(panel, new Color(0.06f, 0.07f, 0.08f, 0.95f));
            float x = panel.x + 14f, w = panel.width - 28f, y = panel.y + 10f;

            Title(x, ref y, w, rh, "ЗВУК");
            Slider(x, ref y, w, rh, "vol", "Громкость", Volume, 0f, 1f, Mathf.RoundToInt(Volume * 100f) + "%");
            AudioListener.volume = Volume;

            Title(x, ref y, w, rh, "МЫШЬ");
            Slider(x, ref y, w, rh, "camSens", "Вращение камеры (аркадный)", CamSens, 0.2f, 3f, CamSens.ToString("0.00"));
            Slider(x, ref y, w, rh, "snSens", "Чувствительность в снайперском", SniperSens, 0.2f, 3f, SniperSens.ToString("0.00"));
            if (Row(x, ref y, w, rh, "Инвертировать мышь по вертикали", InvertY ? "да" : "нет")) I("invY", InvertY ? 0 : 1, true);

            Title(x, ref y, w, rh, "АРКАДНЫЙ ПРИЦЕЛ");
            Slider(x, ref y, w, rh, "arSize", "Размер плюсика", ArcadeSize, 0.5f, 2f, Mathf.RoundToInt(ArcadeSize * 100f) + "%");
            if (Row(x, ref y, w, rh, "Цвет", ColorNames[Mathf.Clamp(I("arCol", 0), 0, 3)])) I("arCol", (I("arCol", 0) + 1) % Colors.Length, true);

            Title(x, ref y, w, rh, "СНАЙПЕРСКИЙ ПРИЦЕЛ");
            Slider(x, ref y, w, rh, "snSize", "Размер плюсика", SniperSize, 0.5f, 2f, Mathf.RoundToInt(SniperSize * 100f) + "%");
            if (Row(x, ref y, w, rh, "Цвет", ColorNames[Mathf.Clamp(I("snCol", 0), 0, 3)])) I("snCol", (I("snCol", 0) + 1) % Colors.Length, true);
            // меньше угол обзора = сильнее приближение, поэтому ползунок "вверх ногами"
            Slider(x, ref y, w, rh, "snFov", "Приближение", SniperFov, 35f, 8f, "x" + (60f / SniperFov).ToString("0.0"));

            Title(x, ref y, w, rh, "ПРОЧЕЕ");
            if (Row(x, ref y, w, rh, "Кружок разброса", Ring ? "вкл" : "выкл")) I("ring", Ring ? 0 : 1, true);
            if (Row(x, ref y, w, rh, "Красный контур врага", Outline ? "вкл" : "выкл")) I("outline", Outline ? 0 : 1, true);
            if (Row(x, ref y, w, rh, "Полный экран", Screen.fullScreen ? "да" : "нет"))
                Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if (Row(x, ref y, w, rh, "Сбросить настройки", ">>")) ResetAll();

            if (ev.type == EventType.MouseUp) { drag = null; PlayerPrefs.Save(); }
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { Close(); ev.Use(); }
            // клики по окну не проходят дальше
            if (ev.type == EventType.MouseDown && panel.Contains(ev.mousePosition)) ev.Use();
        }

        static void ResetAll()
        {
            foreach (var k in new[] { "vol", "camSens", "snSens", "invY", "arSize", "snSize", "snFov", "arCol", "snCol", "ring", "outline" })
                PlayerPrefs.DeleteKey("T26set_" + k);
            PlayerPrefs.Save();
        }

        static void Title(float x, ref float y, float w, float rh, string t)
        {
            Text(new Rect(x, y, w, rh), t, head, new Color(1f, 0.62f, 0.15f));
            y += rh;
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
