// ============================================================================
//  T26Chat.cs - чат в правом верхнем углу: 5 последних строк.
//  В Inspector ничего вешать не надо: создаётся сам (его создаёт T26Controller, он же ловит сообщения об убийствах).
//
//  Enter - открыть строку ввода, Enter - отправить, Esc - отменить.
//  Пока пишешь, танк не едет и не стреляет (T26Chat.Typing).
//  Сообщения об убийствах приходят из T26Health автоматически.
//  Чат локальный (сети в игре нет): свои сообщения видишь только ты.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace T26Voxel
{
    public class T26Chat : MonoBehaviour
    {
        public const int Lines = 5;
        const float ShowTime = 14f;      // сколько секунд строка видна, потом гаснет
        const float FadeTime = 2f;

        struct Msg { public string text; public Color color; public float time; }

        static readonly List<Msg> msgs = new List<Msg>();
        static T26Chat inst;

        // идёт набор текста: управление танком отключается
        public static bool Typing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { msgs.Clear(); inst = null; Typing = false; }

        static void Ensure()
        {
            if (inst != null) return;
            var go = new GameObject("T26_Chat");
            inst = go.AddComponent<T26Chat>();
        }

        // вызывается один раз при старте игры
        public static void Init()
        {
            if (inst != null) return;
            Ensure();
            Post("Enter - написать в чат", new Color(0.7f, 0.75f, 0.8f));
        }

        public static void Post(string text, Color color)
        {
            Ensure();
            msgs.Add(new Msg { text = text, color = color, time = Time.time });
            if (msgs.Count > 60) msgs.RemoveAt(0);
        }

        // сообщение об убийстве: attacker может быть null (например, взрыв боеукладки без убийцы)
        public static void Kill(T26Health attacker, T26Health victim, bool ammoBoom)
        {
            string v = victim != null ? victim.DisplayName : "?";
            bool victimIsPlayer = victim != null && victim.isPlayer;
            bool byOther = attacker != null && attacker != victim;
            bool playerKilled = byOther && attacker.isPlayer;

            string text;
            if (byOther) text = attacker.DisplayName + " уничтожил " + v + (ammoBoom ? " (взрыв боеукладки)" : "");
            else text = ammoBoom ? v + ": взрыв боеукладки" : v + " уничтожен";

            Color c = playerKilled ? new Color(0.55f, 1f, 0.5f)
                    : (victimIsPlayer ? new Color(1f, 0.45f, 0.4f) : new Color(0.85f, 0.85f, 0.85f));
            Post(text, c);
        }

        string input = "";
        bool focusPending;
        GUIStyle lineStyle, inputStyle;

        void OnDestroy() { if (inst == this) { inst = null; Typing = false; } }

        void HandleKeys(Event e)
        {
            if (e.type != EventType.KeyDown) return;
            if (T26Hangar.Active) return;
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
            if (!Typing)
            {
                if (enter) { Typing = true; input = ""; focusPending = true; e.Use(); }
                return;
            }
            if (enter)
            {
                string t = input.Trim();
                if (t.Length > 0) Post("Игрок: " + t, new Color(0.6f, 0.85f, 1f));
                Typing = false; input = "";
                GUI.FocusControl(null);
                e.Use();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                Typing = false; input = "";
                GUI.FocusControl(null);
                e.Use();
            }
        }

        void OnGUI()
        {
            Event e = Event.current;
            HandleKeys(e);

            if (lineStyle == null)
            {
                lineStyle = new GUIStyle(GUI.skin.label);
                lineStyle.fontSize = 15;
                lineStyle.fontStyle = FontStyle.Bold;
                lineStyle.wordWrap = false;
                lineStyle.clipping = TextClipping.Clip;
                lineStyle.alignment = TextAnchor.MiddleLeft;
                lineStyle.padding = new RectOffset(8, 8, 0, 0);

                inputStyle = new GUIStyle(GUI.skin.textField);
                inputStyle.fontSize = 15;
                inputStyle.normal.textColor = Color.white;
                inputStyle.focused.textColor = Color.white;
            }

            const float W = 440f, LineH = 22f, Margin = 12f;
            float x = Screen.width - W - Margin, y = T26Settings.ShowFps ? 24f : Margin;   // сверху - счётчик FPS

            // какие строки показывать: последние Lines, пока не погасли (при наборе - все пять)
            int start = Mathf.Max(0, msgs.Count - Lines);
            float maxA = 0f;
            for (int i = start; i < msgs.Count; i++)
                maxA = Mathf.Max(maxA, Typing ? 1f : Mathf.Clamp01((ShowTime - (Time.time - msgs[i].time)) / FadeTime));

            if (maxA > 0.01f)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.35f * maxA);
                GUI.DrawTexture(new Rect(x, y, W, Lines * LineH + 6f), Texture2D.whiteTexture);
                GUI.color = Color.white;

                int row = 0;
                for (int i = msgs.Count - 1; i >= start; i--, row++)   // новые сверху, старые ниже
                {
                    Msg m = msgs[i];
                    float a = Typing ? 1f : Mathf.Clamp01((ShowTime - (Time.time - m.time)) / FadeTime);
                    if (a <= 0.01f) continue;
                    Rect r = new Rect(x, y + 3f + row * LineH, W, LineH);
                    lineStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f * a);
                    lineStyle.hover.textColor = new Color(0f, 0f, 0f, 0.8f * a);
                    GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), m.text, lineStyle);
                    Color c = m.color; c.a = a;
                    lineStyle.normal.textColor = c;
                    lineStyle.hover.textColor = c;
                    GUI.Label(r, m.text, lineStyle);
                }
            }

            if (Typing)
            {
                Rect ir = new Rect(x, y + Lines * LineH + 10f, W, 28f);
                GUI.SetNextControlName("t26chat");
                input = GUI.TextField(ir, input, 80, inputStyle);
                if (focusPending && e.type == EventType.Repaint) { GUI.FocusControl("t26chat"); focusPending = false; }
            }
        }
    }
}