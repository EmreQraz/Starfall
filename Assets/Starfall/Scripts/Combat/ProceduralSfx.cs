using UnityEngine;

namespace Starfall.Combat
{
    /// <summary>
    /// Gameplay sounds generated in code (like the spark crackle), so no audio assets are needed.
    /// Each clip is created once and shared.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int SAMPLE_RATE = 22050;

        private static AudioClip blasterShot;
        private static AudioClip alienScreech;
        private static AudioClip alienHit;
        private static AudioClip alienDeath;
        private static AudioClip playerHurt;
        private static AudioClip reload;
        private static AudioClip clank;
        private static AudioClip itemPickup;
        private static AudioClip denied;
        private static AudioClip objectiveComplete;
        private static AudioClip infectedGroan;
        private static AudioClip infectedSnarl;
        private static AudioClip infectedHit;
        private static AudioClip infectedDeath;
        private static AudioClip buttonClick;
        private static AudioClip hatchOpen;
        private static AudioClip alarm;
        private static AudioClip steamWarning;
        private static AudioClip steamBurst;
        private static float filterState;

        public static AudioClip BlasterShot => blasterShot ??= Create("BlasterShot", 0.22f, BlasterSample);
        public static AudioClip AlienScreech => alienScreech ??= Create("AlienScreech", 0.7f, ScreechSample);
        public static AudioClip AlienHit => alienHit ??= Create("AlienHit", 0.12f, HitSample);
        public static AudioClip AlienDeath => alienDeath ??= Create("AlienDeath", 0.9f, DeathSample);
        public static AudioClip PlayerHurt => playerHurt ??= Create("PlayerHurt", 0.25f, HurtSample);
        public static AudioClip Reload => reload ??= Create("Reload", 0.5f, ReloadSample);
        public static AudioClip Clank => clank ??= Create("Clank", 0.35f, ClankSample);
        public static AudioClip ItemPickup => itemPickup ??= Create("ItemPickup", 0.45f, PickupSample);
        public static AudioClip Denied => denied ??= Create("Denied", 0.32f, DeniedSample);
        public static AudioClip ObjectiveComplete => objectiveComplete ??= Create("ObjectiveComplete", 0.75f, ObjectiveSample);

        public static AudioClip InfectedGroan => infectedGroan ??= Create("InfectedGroan", 1.3f, GroanSample);
        public static AudioClip InfectedSnarl => infectedSnarl ??= Create("InfectedSnarl", 0.55f, SnarlSample);
        public static AudioClip InfectedHit => infectedHit ??= Create("InfectedHit", 0.22f, GruntSample);
        public static AudioClip InfectedDeath => infectedDeath ??= Create("InfectedDeath", 1.3f, InfectedDeathSample);
        public static AudioClip ButtonClick => buttonClick ??= Create("ButtonClick", 0.18f, ClickSample);
        public static AudioClip HatchOpen => hatchOpen ??= Create("HatchOpen", 0.9f, HatchSample);
        public static AudioClip Alarm => alarm ??= Create("Alarm", 1.6f, AlarmSample);
        public static AudioClip SteamWarning => steamWarning ??= CreateFiltered("SteamWarning", 0.5f, SteamWarningSample);
        public static AudioClip SteamBurst => steamBurst ??= CreateFiltered("SteamBurst", 1.2f, SteamBurstSample);

        private delegate float SampleFunc(float t, float progress, System.Random rng);

        private static AudioClip Create(string name, float length, SampleFunc sample)
        {
            int count = Mathf.RoundToInt(SAMPLE_RATE * length);
            var data = new float[count];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SAMPLE_RATE;
                data[i] = Mathf.Clamp(sample(t, (float)i / count, rng), -1f, 1f);
            }
            var clip = AudioClip.Create(name, count, 1, SAMPLE_RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFiltered(string name, float length, SampleFunc sample)
        {
            filterState = 0f;   // the steam samples run a one-pole filter over the noise
            return Create(name, length, sample);
        }

        /// <summary>One-pole low-pass: smaller cutoff = darker, softer noise.</summary>
        private static float LowPass(float input, float cutoff)
        {
            filterState += (input - filterState) * cutoff;
            return filterState;
        }

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        private static float Square(float phase) => Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;

        /// <summary>Falling "pew": a pitch sweep from 1800 Hz down to 200 Hz with a noisy attack.</summary>
        private static float BlasterSample(float t, float p, System.Random rng)
        {
            float freq = Mathf.Lerp(1800f, 200f, Mathf.Sqrt(p));
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Square(freq * 0.5f * t) * 0.15f;
            float attack = p < 0.08f ? Noise(rng) * 0.5f : 0f;
            return (tone + attack) * Mathf.Pow(1f - p, 2f) * 0.8f;
        }

        /// <summary>Wobbling, rising-then-falling screech with grit.</summary>
        private static float ScreechSample(float t, float p, System.Random rng)
        {
            float freq = 420f + Mathf.Sin(p * Mathf.PI) * 380f + Mathf.Sin(t * 2f * Mathf.PI * 22f) * 60f;
            float tone = Square(freq * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.25f;
            float envelope = Mathf.Sin(p * Mathf.PI);
            return (tone + Noise(rng) * 0.15f) * envelope * 0.6f;
        }

        private static float HitSample(float t, float p, System.Random rng)
        {
            float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 90f, p) * t);
            return (thump * 0.7f + Noise(rng) * 0.4f) * (1f - p) * 0.8f;
        }

        /// <summary>Long descending gurgle that fades into noise.</summary>
        private static float DeathSample(float t, float p, System.Random rng)
        {
            float freq = Mathf.Lerp(520f, 60f, p) + Mathf.Sin(t * 2f * Mathf.PI * 14f) * 40f;
            float tone = Square(freq * t) * (1f - p) * 0.35f;
            return (tone + Noise(rng) * 0.25f * p) * (1f - p) * 0.8f;
        }

        private static float HurtSample(float t, float p, System.Random rng)
        {
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 70f, p) * t);
            return (tone * 0.8f + Noise(rng) * 0.3f) * Mathf.Pow(1f - p, 1.5f);
        }

        /// <summary>Metal hitting the floor: a few inharmonic ringing partials over a noisy knock.</summary>
        private static float ClankSample(float t, float p, System.Random rng)
        {
            float ring = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.4f
                         + Mathf.Sin(2f * Mathf.PI * 1310f * t) * 0.3f
                         + Mathf.Sin(2f * Mathf.PI * 2270f * t) * 0.2f;
            float knock = p < 0.05f ? Noise(rng) * 0.8f : 0f;
            return (ring * Mathf.Exp(-p * 9f) + knock) * 0.8f;
        }

        /// <summary>Bright two-note chime (a fifth up) with a soft shimmer.</summary>
        private static float PickupSample(float t, float p, System.Random rng)
        {
            float freq = p < 0.35f ? 880f : 1320f;
            float local = p < 0.35f ? p / 0.35f : (p - 0.35f) / 0.65f;
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.15f;
            float envelope = Mathf.Min(1f, local * 20f) * Mathf.Exp(-local * 4f);
            return tone * envelope * 0.7f;
        }

        /// <summary>Low double buzz: "not yet".</summary>
        private static float DeniedSample(float t, float p, System.Random rng)
        {
            bool gap = p > 0.42f && p < 0.55f;
            if (gap) return 0f;
            float tone = Square(140f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.3f;
            float local = p < 0.42f ? p / 0.42f : (p - 0.55f) / 0.45f;
            return tone * (1f - local * 0.6f) * 0.6f;
        }

        /// <summary>Rising three-note arpeggio (C, E, G).</summary>
        private static float ObjectiveSample(float t, float p, System.Random rng)
        {
            int note = Mathf.Min(2, (int)(p * 3.2f));
            float freq = note == 0 ? 523f : note == 1 ? 659f : 784f;
            float local = p * 3.2f - note;
            float decay = note == 2 ? Mathf.Exp(-(p - 0.625f) * 6f) : Mathf.Exp(-local * 3f);
            float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.12f;
            return tone * Mathf.Min(1f, local * 30f) * decay * 0.7f;
        }

        /// <summary>Two mechanical clicks with a short servo whine between them.</summary>
        private static float ReloadSample(float t, float p, System.Random rng)
        {
            float click = (p < 0.04f || (p > 0.78f && p < 0.83f)) ? Noise(rng) * 0.9f : 0f;
            float whine = p > 0.15f && p < 0.7f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(600f, 900f, p) * t) * 0.12f : 0f;
            return click + whine;
        }

        /// <summary>Slow, wet, human groan: a low voice with a wobbling pitch, breath noise and a rasp.</summary>
        private static float GroanSample(float t, float p, System.Random rng)
        {
            float freq = 95f + Mathf.Sin(p * Mathf.PI) * 35f + Mathf.Sin(t * 2f * Mathf.PI * 5.5f) * 8f;
            float voice = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * freq * 2.02f * t) * 0.25f
                          + Square(freq * 0.5f * t) * 0.08f;
            float rasp = Noise(rng) * (0.12f + 0.1f * Mathf.Abs(Mathf.Sin(t * 2f * Mathf.PI * 31f)));
            float envelope = Mathf.Sin(Mathf.Clamp01(p * 1.1f) * Mathf.PI) * (0.8f + 0.2f * Mathf.Sin(t * 13f));
            return (voice + rasp) * envelope * 0.7f;
        }

        /// <summary>Short rising snarl before a lunge.</summary>
        private static float SnarlSample(float t, float p, System.Random rng)
        {
            float freq = Mathf.Lerp(130f, 260f, p) + Mathf.Sin(t * 2f * Mathf.PI * 40f) * 25f;
            float tone = Square(freq * t) * 0.25f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.2f;
            return (tone + Noise(rng) * 0.3f) * Mathf.Sin(p * Mathf.PI) * 0.75f;
        }

        /// <summary>Dull grunt of a body taking a hit.</summary>
        private static float GruntSample(float t, float p, System.Random rng)
        {
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 90f, p) * t);
            float thud = Mathf.Sin(2f * Mathf.PI * 60f * t) * Mathf.Exp(-p * 10f);
            return (tone * 0.5f + thud * 0.5f + Noise(rng) * 0.25f) * Mathf.Pow(1f - p, 1.3f);
        }

        /// <summary>A falling, choking moan that ends in a body hitting the floor.</summary>
        private static float InfectedDeathSample(float t, float p, System.Random rng)
        {
            float moan = 0f;
            if (p < 0.75f)
            {
                float k = p / 0.75f;
                float freq = Mathf.Lerp(160f, 55f, k) + Mathf.Sin(t * 2f * Mathf.PI * 9f) * 10f;
                moan = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + Noise(rng) * 0.2f * k) * (1f - k);
            }
            float thudT = p - 0.78f;
            float thud = thudT > 0f ? (Mathf.Sin(2f * Mathf.PI * 55f * thudT) * 0.9f + Noise(rng) * 0.4f) * Mathf.Exp(-thudT * 25f) : 0f;
            return (moan + thud) * 0.8f;
        }

        /// <summary>Hard plastic click with a short electronic beep.</summary>
        private static float ClickSample(float t, float p, System.Random rng)
        {
            float click = p < 0.08f ? Noise(rng) * (1f - p / 0.08f) : 0f;
            float beep = p > 0.25f && p < 0.85f ? Mathf.Sin(2f * Mathf.PI * 1500f * t) * 0.3f : 0f;
            return (click + beep) * 0.8f;
        }

        /// <summary>Pneumatic hiss that ends with a latch clunk.</summary>
        private static float HatchSample(float t, float p, System.Random rng)
        {
            float hiss = Noise(rng) * 0.35f * Mathf.Sin(Mathf.Clamp01(p / 0.7f) * Mathf.PI);
            float clunkT = p - 0.72f;
            float clunk = clunkT > 0f ? (Mathf.Sin(2f * Mathf.PI * 140f * clunkT) + Noise(rng) * 0.4f) * Mathf.Exp(-clunkT * 30f) : 0f;
            return (hiss + clunk * 0.7f) * 0.8f;
        }

        /// <summary>Two-tone lockdown klaxon.</summary>
        private static float AlarmSample(float t, float p, System.Random rng)
        {
            float freq = Mathf.Repeat(p * 4f, 1f) < 0.5f ? 660f : 520f;
            float tone = Square(freq * t) * 0.18f + Mathf.Sin(2f * Mathf.PI * freq * t) * 0.25f;
            float edge = Mathf.Min(1f, Mathf.Min(p, 1f - p) * 30f);
            return tone * edge * 0.7f;
        }

        /// <summary>Pressure building up: a thin hiss rising in volume and brightness, with valve ticks.</summary>
        private static float SteamWarningSample(float t, float p, System.Random rng)
        {
            float noise = Noise(rng);
            float hiss = noise - LowPass(noise, Mathf.Lerp(0.05f, 0.4f, p));   // high-passed: thin and sharp
            float tick = Mathf.Repeat(t, 0.11f) < 0.004f ? Noise(rng) * 0.6f : 0f;
            return (hiss * 0.5f * p * p + tick * (1f - p)) * 0.9f;
        }

        /// <summary>A pressure valve venting: a hard burst that settles into a roaring hiss and fades out.</summary>
        private static float SteamBurstSample(float t, float p, System.Random rng)
        {
            float noise = Noise(rng);
            float roar = LowPass(noise, 0.35f);
            float attack = Mathf.Clamp01(t / 0.03f);
            float body = p < 0.75f ? 1f - p * 0.3f : (1f - p) / 0.25f * 0.775f;
            float flutter = 1f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * 23f);
            return (roar * 1.3f + noise * 0.25f) * attack * body * flutter * 0.75f;
        }
    }
}
