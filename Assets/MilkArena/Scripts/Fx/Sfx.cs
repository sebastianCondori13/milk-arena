using System;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Sonidos sintetizados al arrancar. Para usar audio real basta con cambiar el clip de cada Id.</summary>
    public static class Sfx
    {
        public enum Id
        {
            Rifle, Revolver, Empty, MagOut, MagIn, Bolt, Swap, Tink, Step, Jump, Land,
            HitBody, HitHead, Kill, Hurt, Explosion, Throw, MortarFire, Roll, Splat, Pad, Pickup, Deliver,
            Shotgun, Pump, ShellIn, Heal, BubblePop, StepSnow, CrateBreak, Count,
        }

        const int Rate = 44100;
        // Cuatro canales fuera de la rotación de pasos, impactos y menús.
        const int Voices = 24, Accents = 4;
        static int accentNext;

        static AudioClip[] clips;
        static AudioSource[] sources;
        static int next;
        static System.Random rng;

        static void Ensure()
        {
            if (sources != null && sources[0] != null) return;
            rng = new System.Random(1234);
            var root = new GameObject("Audio");
            UnityEngine.Object.DontDestroyOnLoad(root);
            sources = new AudioSource[Voices + Accents];
            for (int i = 0; i < sources.Length; i++)
            {
                var go = new GameObject("Voz" + i);
                go.transform.SetParent(root.transform);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 3f;
                s.maxDistance = 70f;
                s.dopplerLevel = 0f;
                if (i >= Voices)
                {
                    s.priority = 40;
                    s.minDistance = 9f;
                    s.maxDistance = 82f;
                }
                sources[i] = s;
            }
            if (clips == null) Build();
            var boom = clips[(int)Id.Explosion];
            if (boom && boom.loadState == AudioDataLoadState.Unloaded) boom.LoadAudioData();
            AudioListener.volume = MilkInput.Volume;
        }

        /// <summary>Genera todos los sonidos al arrancar, para que el primer disparo no dé un tirón.</summary>
        public static void Prepare() => Ensure();

        public static void Play2D(Id id, float volume = 1f)
        {
            Ensure();
            var s = Voice();
            s.spatialBlend = 0f;
            s.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            s.clip = clips[(int)id];
            s.volume = volume;
            s.Play();
        }

        public static void Play3D(Id id, Vector3 position, float volume = 1f)
        {
            Ensure();
            bool priority = id == Id.Explosion;
            var s = priority ? Accent() : Voice();
            s.transform.position = position;
            s.spatialBlend = priority ? .83f : .9f;
            s.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            s.clip = clips[(int)id];
            s.volume = volume;
            s.Play();
        }

        // v3.5: cada arma con su propio disparo (Resources/Sfx/Gun_<arma>.wav) y pisadas grabadas con variantes
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> extra = new System.Collections.Generic.Dictionary<string, AudioClip>();
        static AudioClip Extra(string name)
        {
            if (!extra.TryGetValue(name, out var c)) { c = Resources.Load<AudioClip>("Sfx/" + name); extra[name] = c; }
            return c;
        }

        /// <summary>El disparo propio del arma (si no tiene grabación, el de su familia). position null = en 2D, para el que dispara.</summary>
        public static void PlayGun(WeaponId weapon, Vector3? position, float volume)
        {
            Ensure();
            float pitch = 1f;
            string name = "Gun_" + weapon;
            if (weapon == WeaponId.Cucharon) name = "Melee_Swing";
            var clip = Extra(name);
            // Sin grabación propia: la de un pariente con otro tono
            if (clip == null && weapon == WeaponId.Chispa) { clip = Extra("Gun_Gotero"); pitch = 1.18f; }
            if (clip == null && weapon == WeaponId.Mantequera) { clip = Extra("Gun_Trabuco"); pitch = 1.2f; }
            if (clip == null)
            {
                bool shot = weapon == WeaponId.SB18 || weapon == WeaponId.Mantequera || weapon == WeaponId.Trabuco || weapon == WeaponId.Sniper || weapon == WeaponId.Catalejo;
                clip = clips[(int)(shot ? Id.Shotgun : MilkCatalog.IsPrimary(weapon) ? Id.Rifle : Id.Revolver)];
            }
            PlayClip(clip, position, volume, pitch);
        }

        /// <summary>Un sonido grabado suelto (Resources/Sfx/name.wav). Devuelve false si no existe.</summary>
        public static bool PlayNamed(string name, Vector3? position, float volume, float pitch = 1f)
        {
            Ensure();
            var clip = Extra(name);
            if (clip == null) return false;
            PlayClip(clip, position, volume, pitch);
            return true;
        }

        /// <summary>El grabado si existe; si no, el de siempre.</summary>
        public static void PlayOr(string name, Id fallback, float volume)
        {
            if (!PlayNamed(name, null, volume)) Play2D(fallback, volume);
        }

        public static void PlayOr3D(string name, Id fallback, Vector3 position, float volume)
        {
            if (!PlayNamed(name, position, volume, UnityEngine.Random.Range(0.94f, 1.06f))) Play3D(fallback, position, volume);
        }

        /// <summary>Largo de un sonido grabado (0 si no existe), para ajustar el tono de la recarga a su tiempo.</summary>
        public static float Length(string name)
        {
            var clip = Extra(name);
            return clip != null ? clip.length : 0f;
        }

        /// <summary>Una pisada: elige una de las variantes grabadas para que no suene siempre igual.</summary>
        public static void PlayStep(bool snow, Vector3 position, float volume)
        {
            Ensure();
            string b = snow ? "StepSnow_" : "Step_";
            var clip = Extra(b + UnityEngine.Random.Range(0, 4));
            if (clip == null) clip = clips[(int)(snow ? Id.StepSnow : Id.Step)];
            PlayClip(clip, position, volume, 1f);
        }

        static void PlayClip(AudioClip clip, Vector3? position, float volume, float pitch)
        {
            var s = Voice();
            if (position.HasValue) { s.transform.position = position.Value; s.spatialBlend = 0.9f; }
            else s.spatialBlend = 0f;
            s.pitch = pitch * UnityEngine.Random.Range(0.95f, 1.05f);
            s.clip = clip;
            s.volume = volume;
            s.Play();
        }

        static AudioSource Accent()
        {
            int best = Voices;
            float oldest = -1f;
            for (int i=0; i<Accents; i++)
            {
                int k = Voices + (accentNext+i)%Accents;
                var s = sources[k];
                if (!s.isPlaying) { best=k; break; }
                if (s.time > oldest) { oldest=s.time; best=k; }
            }
            accentNext = (best-Voices+1)%Accents;
            return sources[best];
        }

        static AudioSource Voice()
        {
            for (int i = 0; i < Voices; i++)
            {
                int k = (next + i) % Voices;
                if (!sources[k].isPlaying)
                {
                    next = k + 1;
                    return sources[k];
                }
            }
            next = (next + 1) % Voices;
            return sources[next];
        }

        // ------------------------------------------------------------ síntesis

        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Clip(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                data[i] = f(i / (float)Rate);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float gain = 0.92f / peak;
            for (int i = 0; i < n; i++)
            {
                float fade = Mathf.Clamp01((n - i) / 220f);
                data[i] *= gain * fade;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sine(float t, float hz) => Mathf.Sin(t * hz * Mathf.PI * 2f);

        static Func<float, float> Shot(float crack, float body, float thumpHz, float tail)
        {
            float low = 0f, band = 0f;
            float cutoff = 1f - Mathf.Exp(-2f * Mathf.PI * 3200f / Rate);
            return t =>
            {
                float n = Noise();
                low += cutoff * (n - low);
                band = n - low;
                float s = band * Mathf.Exp(-t / crack) * 0.7f;
                s += low * Mathf.Exp(-t / body) * 1.25f;
                float sweep = thumpHz * (1f + 2.4f * Mathf.Exp(-t / 0.012f));
                s += Mathf.Sin(t * sweep * Mathf.PI * 2f) * Mathf.Exp(-t / tail) * 0.95f;
                return Mathf.Clamp(s, -1f, 1f);
            };
        }

        static Func<float, float> Click(float hz, float decay, float noiseAmount)
        {
            return t => (Sine(t, hz) * 0.7f + Sine(t, hz * 1.73f) * 0.3f + Noise() * noiseAmount) * Mathf.Exp(-t / decay);
        }

        static void Build()
        {
            clips = new AudioClip[(int)Id.Count];
            void Set(Id id, float seconds, Func<float, float> f) => clips[(int)id] = Clip(id.ToString(), seconds, f);

            Set(Id.Rifle, 0.32f, Shot(0.012f, 0.05f, 120f, 0.055f));
            Set(Id.Revolver, 0.5f, Shot(0.018f, 0.09f, 88f, 0.1f));
            Set(Id.Shotgun, 0.8f, Shot(0.03f, 0.16f, 62f, 0.2f));
            Set(Id.Pump, 0.36f, t => Click(900f, 0.03f, 0.45f)(t) + (t > 0.17f ? Click(1250f, 0.025f, 0.5f)(t - 0.17f) * 1.1f : 0f));
            Set(Id.ShellIn, 0.12f, t => Click(1700f, 0.018f, 0.35f)(t) + (t > 0.04f ? Click(800f, 0.025f, 0.2f)(t - 0.04f) * 0.7f : 0f));
            Set(Id.Heal, 0.7f, t => (Sine(t, 660f + t * 900f) * 0.5f + Sine(t, 990f + t * 1350f) * 0.35f + Sine(t, 1320f) * 0.15f) * Mathf.Exp(-t / 0.22f) * Mathf.Clamp01(t * 60f));
            Set(Id.Empty, 0.08f, Click(2600f, 0.012f, 0.2f));
            Set(Id.MagOut, 0.16f, t => Click(1500f, 0.02f, 0.25f)(t) + Click(620f, 0.04f, 0.05f)(Mathf.Max(0f, t - 0.05f)) * (t > 0.05f ? 0.8f : 0f));
            Set(Id.MagIn, 0.18f, t => Click(1120f, 0.025f, 0.32f)(t) + (t > 0.07f ? Click(2100f, 0.018f, 0.2f)(t - 0.07f) * 0.8f : 0f));
            Set(Id.Bolt, 0.24f, t => Click(1800f, 0.015f, 0.25f)(t) + (t > 0.1f ? Click(980f, 0.03f, 0.4f)(t - 0.1f) * 1.3f : 0f));
            Set(Id.Swap, 0.14f, t => Click(1300f, 0.022f, 0.2f)(t) + (t > 0.06f ? Click(760f, 0.03f, 0.1f)(t - 0.06f) * 0.7f : 0f));
            Set(Id.Tink, 0.16f, t => (Sine(t, 4300f) * 0.5f + Sine(t, 6450f) * 0.34f + Sine(t, 8100f) * 0.16f) * Mathf.Exp(-t / 0.032f));

            float stepLow = 0f;
            Set(Id.Step, 0.08f, t =>
            {
                stepLow += 0.07f * (Noise() - stepLow);
                return stepLow * Mathf.Exp(-t / 0.018f) + Sine(t, 150f) * Mathf.Exp(-t / 0.014f) * 0.06f;
            });
            Set(Id.Jump, 0.2f, t => Mathf.Sin(t * (290f + t * 2300f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.06f) * 0.7f);
            float landLow = 0f;
            Set(Id.Land, 0.16f, t =>
            {
                landLow += 0.05f * (Noise() - landLow);
                return landLow * 2.4f * Mathf.Exp(-t / 0.04f) + Sine(t, 92f) * Mathf.Exp(-t / 0.05f);
            });

            Set(Id.HitBody, 0.09f, t => Mathf.Sin(t * (1450f - t * 8200f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.024f) + Noise() * 0.14f * Mathf.Exp(-t / 0.01f));
            Set(Id.HitHead, 0.26f, t => (Sine(t, 1780f) * 0.62f + Sine(t, 2670f) * 0.38f) * Mathf.Exp(-t / 0.07f));
            Set(Id.Kill, 0.46f, t => (t < 0.12f ? Sine(t, 1320f) * Mathf.Exp(-t / 0.05f) : (Sine(t, 1980f) * 0.7f + Sine(t, 2640f) * 0.3f) * Mathf.Exp(-(t - 0.12f) / 0.1f)));

            float hurtLow = 0f;
            Set(Id.Hurt, 0.16f, t =>
            {
                hurtLow += 0.14f * (Noise() - hurtLow);
                return hurtLow * 1.5f * Mathf.Exp(-t / 0.05f) + Mathf.Sin(t * (340f - t * 900f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.05f) * 0.65f;
            });

            float exLow = 0f, exLow2 = 0f;
            Set(Id.Explosion, 1.5f, t =>
            {
                float n = Noise();
                exLow += 0.05f * (n - exLow);
                exLow2 += 0.012f * (n - exLow2);
                float rumble = exLow2 * 5.5f * Mathf.Exp(-t / 0.5f);
                float blast = exLow * 2.4f * Mathf.Exp(-t / 0.2f);
                float boom = Mathf.Sin(t * (46f + 170f * Mathf.Exp(-t / 0.05f)) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.28f);
                return Mathf.Clamp(rumble + blast + boom, -1f, 1f);
            });

            float airLow = 0f;
            Set(Id.Throw, 0.26f, t =>
            {
                airLow += 0.18f * (Noise() - airLow);
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.26f) * Mathf.PI);
                return airLow * env;
            });
            Set(Id.MortarFire, 0.6f, t =>
            {
                exLow += 0.09f * (Noise() - exLow);
                return exLow * 1.6f * Mathf.Exp(-t / 0.11f) + Mathf.Sin(t * (160f - t * 110f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.2f);
            });
            float rollLow = 0f;
            Set(Id.Roll, 0.6f, t =>
            {
                rollLow += (0.08f + t * 0.4f) * (Noise() - rollLow);
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI);
                return rollLow * env * 0.8f + Mathf.Sin(t * (420f + t * 1700f) * Mathf.PI * 2f) * env * 0.26f;
            });
            Set(Id.Pad, 0.42f, t => Mathf.Sin(t * (180f + t * 2600f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.16f));
            Set(Id.Pickup, 0.3f, t => (t < 0.1f ? Sine(t, 880f) : Sine(t, 1320f)) * Mathf.Exp(-(t < 0.1f ? t : t - 0.1f) / 0.09f));
            Set(Id.Deliver, 0.7f, t =>
            {
                float n = t < 0.14f ? 784f : t < 0.28f ? 988f : 1319f;
                float local = t < 0.14f ? t : t < 0.28f ? t - 0.14f : t - 0.28f;
                return (Sine(t, n) * 0.7f + Sine(t, n * 2f) * 0.3f) * Mathf.Exp(-local / 0.16f);
            });
            float wetLow = 0f;
            Set(Id.Splat, 0.42f, t =>
            {
                wetLow += 0.1f * (Noise() - wetLow);
                return wetLow * 2.1f * Mathf.Exp(-t / 0.1f) + Mathf.Sin(t * (290f - t * 400f) * Mathf.PI * 2f) * Mathf.Exp(-t / 0.08f);
            });

            // v3.4: grabaciones de ElevenLabs en Resources/Sfx/<Id>.wav reemplazan al sintetizado
            for (int i = 0; i < (int)Id.Count; i++)
            {
                var rec = Resources.Load<AudioClip>("Sfx/" + (Id)i);
                if (rec != null) clips[i] = rec;
            }
        }
    }
}
