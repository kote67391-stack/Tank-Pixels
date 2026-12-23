// ============================================================================
//  T26Audio.cs - звуки для воксельных Т-26.
//  Файлов со звуками не нужно: все клипы синтезируются кодом при первом использовании.
//  Громкость всего сразу: T26Audio.Master (0..1).
//
//  T26Audio       - клипы и простые вызовы (выстрел, взрыв, попадание, ремонт, тревоги)
//  T26EngineSound - двигатель и лязг гусениц, вешается на каждый танк сам
// ============================================================================
using UnityEngine;

namespace T26Voxel
{
    public static class T26Audio
    {
        public static float Master = 0.5f;

        const int SR = 32000;
        const float TwoPi = 6.2831853f;

        static bool ready;
        static AudioClip shot, boomBig, boomSmall, impact, clang, ricochet, engine, tracks, tick, warn, broken, done, click, fire;
        static readonly System.Random rng = new System.Random(7);

        static float Rnd() { return (float)(rng.NextDouble() * 2.0 - 1.0); }
        static float Rnd01() { return (float)rng.NextDouble(); }
        static float Soft(float x) { return (float)System.Math.Tanh(x); }

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * SR);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            c.hideFlags = HideFlags.HideAndDontSave;
            return c;
        }

        static void Ensure()
        {
            if (ready && shot != null) return;
            ready = true;
            Build();
        }

        public static void Warm() { Ensure(); }

        public static AudioClip EngineClip { get { Ensure(); return engine; } }
        public static AudioClip TracksClip { get { Ensure(); return tracks; } }
        public static AudioClip FireClip { get { Ensure(); return fire; } }

        static void Build()
        {
            const float dt = 1f / SR;

            // выстрел орудия: треск + низкий удар
            {
                float lp = 0f, lp2 = 0f, ph = 0f;
                shot = Make("T26_Shot", 0.9f, t =>
                {
                    lp += (Rnd() - lp) * 0.30f;
                    lp2 += (lp - lp2) * 0.35f;
                    ph += TwoPi * (42f + 110f * Mathf.Exp(-t * 20f)) * dt;
                    float body = Mathf.Sin(ph) * Mathf.Exp(-t * 8f);
                    float crack = Rnd() * Mathf.Exp(-t * 70f);
                    float boom = lp2 * 4f * Mathf.Exp(-t * 6f);
                    return Soft(boom * 0.8f + body * 0.9f + crack * 0.5f);
                });
            }

            // большой взрыв (гибель танка, боеукладка)
            {
                float lp = 0f, lp2 = 0f, ph = 0f;
                boomBig = Make("T26_BoomBig", 2.4f, t =>
                {
                    lp += (Rnd() - lp) * 0.18f;
                    lp2 += (lp - lp2) * 0.22f;
                    ph += TwoPi * (34f + 30f * Mathf.Exp(-t * 3f)) * dt;
                    float crack = Rnd() * Mathf.Exp(-t * 40f);
                    return Soft(lp2 * 9f * Mathf.Exp(-t * 2.0f) + Mathf.Sin(ph) * 0.9f * Mathf.Exp(-t * 1.8f) + crack * 0.5f);
                });
            }

            // взрыв поменьше
            {
                float lp = 0f, lp2 = 0f, ph = 0f;
                boomSmall = Make("T26_BoomSmall", 1.1f, t =>
                {
                    lp += (Rnd() - lp) * 0.25f;
                    lp2 += (lp - lp2) * 0.30f;
                    ph += TwoPi * (50f + 50f * Mathf.Exp(-t * 6f)) * dt;
                    float crack = Rnd() * Mathf.Exp(-t * 60f);
                    return Soft(lp2 * 7f * Mathf.Exp(-t * 4.5f) + Mathf.Sin(ph) * 0.8f * Mathf.Exp(-t * 4f) + crack * 0.4f);
                });
            }

            // снаряд попал в землю или стену
            {
                float lp = 0f, lp2 = 0f, ph = 0f;
                impact = Make("T26_Impact", 0.5f, t =>
                {
                    lp += (Rnd() - lp) * 0.20f;
                    lp2 += (lp - lp2) * 0.30f;
                    ph += TwoPi * 80f * dt;
                    return Soft(lp2 * 6f * Mathf.Exp(-t * 11f) + Mathf.Sin(ph) * 0.6f * Mathf.Exp(-t * 14f));
                });
            }

            // удар по броне танка (металлический звон)
            clang = Make("T26_Clang", 0.8f, t =>
            {
                float s = Mathf.Sin(TwoPi * 523f * t) * Mathf.Exp(-t * 7f)
                        + Mathf.Sin(TwoPi * 871f * t) * 0.7f * Mathf.Exp(-t * 9f)
                        + Mathf.Sin(TwoPi * 1423f * t) * 0.5f * Mathf.Exp(-t * 12f)
                        + Mathf.Sin(TwoPi * 2230f * t) * 0.3f * Mathf.Exp(-t * 16f)
                        + Rnd() * Mathf.Exp(-t * 90f) * 0.8f;
                return s * 0.45f;
            });

            // рикошет / непробитие: высокий звон с падающим тоном
            {
                float ph = 0f;
                ricochet = Make("T26_Ricochet", 0.7f, t =>
                {
                    ph += TwoPi * (1800f + 1400f * Mathf.Exp(-t * 9f)) * dt;
                    return (Mathf.Sin(ph) * 0.5f + Mathf.Sin(ph * 2.01f) * 0.2f) * Mathf.Exp(-t * 7f) * Mathf.Min(1f, t * 300f)
                         + Rnd() * Mathf.Exp(-t * 80f) * 0.5f;
                });
            }

            // двигатель: петля ровно из целого числа периодов
            {
                float lp = 0f;
                engine = Make("T26_Engine", 1f, t =>
                {
                    float v = 0f;
                    for (int h = 1; h <= 7; h++) v += Mathf.Sin(TwoPi * 38f * h * t) / h;
                    float pulse = 0.75f + 0.25f * Mathf.Sin(TwoPi * 8f * t);
                    lp += (Rnd() - lp) * 0.10f;
                    return v * 0.35f * pulse + lp * 0.5f;
                });
            }

            // лязг гусениц: 11 щелчков в секунду
            tracks = Make("T26_Tracks", 1f, t =>
            {
                float tt = ((t * 11f) % 1f) / 11f;
                float env = Mathf.Exp(-tt * 110f);
                return (Rnd() * 0.8f + Mathf.Sin(TwoPi * 160f * t) * 0.4f) * env * 0.8f;
            });

            // ремонт: стук ключа
            tick = Make("T26_Tick", 0.15f, t =>
                (Mathf.Sin(TwoPi * 1900f * t) + 0.6f * Mathf.Sin(TwoPi * 2850f * t)) * Mathf.Exp(-t * 45f) * 0.5f
                + Rnd() * Mathf.Exp(-t * 300f) * 0.3f);

            // предупреждение: модуль повреждён
            warn = Make("T26_Warn", 0.2f, t =>
                (Mathf.Sin(TwoPi * 880f * t) + 0.3f * Mathf.Sin(TwoPi * 1760f * t)) * 0.35f * Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 9f));

            // тревога: модуль сломан (два низких тона)
            broken = Make("T26_Broken", 0.5f, t =>
            {
                float tt = t < 0.25f ? t : t - 0.25f;
                float f = t < 0.25f ? 620f : 410f;
                return Mathf.Sign(Mathf.Sin(TwoPi * f * t)) * 0.22f * Mathf.Min(1f, tt * 200f) * Mathf.Exp(-tt * 7f);
            });

            // модуль починен (два восходящих тона)
            done = Make("T26_RepairDone", 0.5f, t =>
            {
                float tt = t < 0.12f ? t : t - 0.12f;
                float f = t < 0.12f ? 660f : 990f;
                return Mathf.Sin(TwoPi * f * t) * 0.35f * Mathf.Min(1f, tt * 200f) * Mathf.Exp(-tt * 8f);
            });

            // щелчок интерфейса
            click = Make("T26_Click", 0.06f, t =>
                Rnd() * Mathf.Exp(-t * 120f) * 0.5f + Mathf.Sin(TwoPi * 1200f * t) * Mathf.Exp(-t * 90f) * 0.3f);

            // треск огня (петля)
            {
                float lp = 0f, lp3 = 0f, pop = 0f;
                fire = Make("T26_Fire", 2f, t =>
                {
                    lp += (Rnd() - lp) * 0.08f;
                    lp3 += (Rnd() - lp3) * 0.5f;
                    pop *= 0.985f;
                    if (Rnd01() < 0.0009f) pop = 0.4f + Rnd01() * 0.6f;
                    return lp * 0.9f + lp3 * pop * 0.9f;
                });
            }
        }

        // ------------------------------------------------------------ проигрывание
        public static AudioSource PlayAt(AudioClip c, Vector3 pos, float vol, float pitch, float minDist, float maxDist)
        {
            if (c == null) return null;
            var go = new GameObject("T26_Snd");
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = c;
            s.volume = Mathf.Clamp01(vol * Master);
            s.pitch = pitch;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.dopplerLevel = 0f;
            s.Play();
            Object.Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.1f);
            return s;
        }

        static void Play2D(AudioClip c, float vol, float pitch)
        {
            if (c == null) return;
            var go = new GameObject("T26_Snd2D");
            var s = go.AddComponent<AudioSource>();
            s.clip = c;
            s.volume = Mathf.Clamp01(vol * Master);
            s.pitch = pitch;
            s.spatialBlend = 0f;
            s.Play();
            Object.Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        public static void Shot(Vector3 p) { Ensure(); PlayAt(shot, p, T26Settings.ShotVolume, Random.Range(0.92f, 1.08f), 10f, 120f); }
        public static void Explosion(Vector3 p, bool big) { Ensure(); PlayAt(big ? boomBig : boomSmall, p, T26Settings.BoomVolume, Random.Range(0.9f, 1.1f), 14f, 150f); }
        public static void Impact(Vector3 p) { Ensure(); PlayAt(impact, p, 0.8f * T26Settings.HitVolume, Random.Range(0.85f, 1.15f), 6f, 80f); }
        public static void Clang(Vector3 p) { Ensure(); PlayAt(clang, p, 0.9f * T26Settings.HitVolume, Random.Range(0.85f, 1.2f), 6f, 90f); }
        public static void Ricochet(Vector3 p) { Ensure(); PlayAt(ricochet, p, 0.9f * T26Settings.HitVolume, Random.Range(0.9f, 1.15f), 6f, 90f); }
        public static void Tick(Vector3 p) { Ensure(); PlayAt(tick, p, 0.5f * T26Settings.UiVolume, Random.Range(0.9f, 1.15f), 3f, 30f); }
        public static void RepairDone(Vector3 p) { Ensure(); PlayAt(done, p, 0.6f * T26Settings.UiVolume, 1f, 5f, 40f); }
        public static void Warn() { Ensure(); Play2D(warn, 0.6f * T26Settings.UiVolume, 1f); }
        public static void BrokenAlert() { Ensure(); Play2D(broken, 0.7f * T26Settings.UiVolume, 1f); }
        public static void Click() { Ensure(); Play2D(click, 0.7f * T26Settings.UiVolume, 1f); }
    }

    // ------------------------------------------------------------------ двигатель и гусеницы
    // Вешается на танк сам (из T26Health). Тон и громкость растут от скорости и поворота.
    public class T26EngineSound : MonoBehaviour
    {
        AudioSource eng, trk;
        T26Health hp;
        Vector3 lastPos;
        float lastYaw;
        float load;

        AudioSource MakeSrc(AudioClip c, float blend, float minD, float maxD)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = blend;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minD;
            s.maxDistance = maxD;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            s.Play();
            return s;
        }

        void Start()
        {
            hp = GetComponent<T26Health>();
            bool player = hp != null && hp.isPlayer;
            float blend = player ? 0.5f : 1f;   // у своего танка звук не уезжает в сторону
            eng = MakeSrc(T26Audio.EngineClip, blend, 8f, 70f);
            trk = MakeSrc(T26Audio.TracksClip, blend, 8f, 60f);
            lastPos = transform.position;
            lastYaw = transform.eulerAngles.y;
        }

        void Update()
        {
            if (eng == null || trk == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed = (transform.position - lastPos).magnitude / dt;
            float yawRate = Mathf.Abs(Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y)) / dt;
            lastPos = transform.position;
            lastYaw = transform.eulerAngles.y;

            float target = Mathf.Clamp01(speed / 6f + yawRate / 150f * 0.6f);
            load = Mathf.Lerp(load, target, 1f - Mathf.Exp(-6f * dt));

            bool dead = hp != null && hp.IsDead;
            T26ModState es = hp != null ? hp.GetMod(T26Health.ModEngine) : T26ModState.Ok;
            // повреждённый двигатель "плавает" по тону, сломанный молчит
            float wobble = es == T26ModState.Damaged ? 1f + 0.12f * Mathf.Sin(Time.time * 17f) : 1f;
            eng.pitch = (0.75f + 0.65f * load) * wobble;
            eng.volume = (dead || es == T26ModState.Broken) ? 0f : (0.18f + 0.30f * load) * T26Audio.Master * T26Settings.EngineVolume;
            trk.pitch = 0.7f + 0.9f * load;
            trk.volume = dead ? 0f : load * 0.45f * T26Audio.Master * T26Settings.EngineVolume;
        }
    }
}