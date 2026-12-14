using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sonidos sintetizados originales (no se utilizan archivos de MilkChoco).</summary>
[RequireComponent(typeof(AudioSource))]
public class ArenaSounds : MonoBehaviour
{
    AudioSource source;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly System.Random random = new System.Random(6512);
    int gunVariation;
    const int SampleRate = 22050;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.volume = .53f;
    }

    static AudioClip Get(string name, float seconds, Func<float,float,float> signal)
    {
        if (clips.TryGetValue(name, out var c)) return c;
        int size = Mathf.RoundToInt(seconds * SampleRate);
        float[] data = new float[size];
        for (int i = 0; i < size; ++i)
        {
            float t = i / (float)SampleRate;
            float n = (float)(random.NextDouble() * 2 - 1);
            data[i] = Mathf.Clamp(signal(t,n), -1f, 1f);
        }
        c = AudioClip.Create(name, size, 1, SampleRate, false);
        c.SetData(data, 0);
        clips.Add(name, c);
        return c;
    }

    void Play(AudioClip clip, float vol = 1f) { if (source != null) source.PlayOneShot(clip, vol); }
    public void PlayGun()
    {
        int variation = gunVariation++ % 3;
        Play(Get("AZ_rifle_snap_" + variation, .21f, (t,n) =>
        {
            float snap = n * Mathf.Exp(-115f * t) * .75f;
            float body = Mathf.Sin(2f * Mathf.PI * ((170f + variation * 9f) * t - 330f * t * t))
                * Mathf.Exp(-24f * t) * .43f;
            float tail = n * Mathf.Exp(-25f * t) * .12f;
            return snap + body + tail;
        }), .87f);
    }
    public void PlayReload() => Play(Get("AZ_reload_mechanism_v2", 1.48f, (t,n) =>
    {
        float release = Mathf.Exp(-Mathf.Abs(t - .08f) * 115f);
        float magazine = Mathf.Exp(-Mathf.Abs(t - .51f) * 95f);
        float rack = Mathf.Exp(-Mathf.Abs(t - 1.05f) * 80f);
        float lockClick = Mathf.Exp(-Mathf.Abs(t - 1.31f) * 130f);
        float slide = t > .20f && t < .48f ? Mathf.Sin(Mathf.PI * (t - .20f) / .28f) : 0f;
        float mechanical = (release * .34f + magazine * .48f + rack * .42f + lockClick * .43f)
            * (n * .65f + Mathf.Sin(2f * Mathf.PI * 820f * t) * .35f);
        return mechanical + slide * (n * .12f + Mathf.Sin(2f * Mathf.PI * 185f * t) * .11f);
    }), .88f);
    public void PlayJump() => Play(Get("AZ_jump", .2f, (t,n) =>
        Mathf.Sin(2f*Mathf.PI*(260f*t+510f*t*t)) * Mathf.Exp(-12f*t)*.4f), .7f);
    public void PlayDash() => Play(Get("AZ_dash", .28f, (t,n) =>
        (.30f*n+.18f*Mathf.Sin(2f*Mathf.PI*(600f*t-350f*t*t))) * Mathf.Exp(-7f*t)), .85f);
    public void PlayRollStart() => Play(Get("AZ_roll_start", .30f, (t,n) =>
        (.24f*n + .30f*Mathf.Sin(2f*Mathf.PI*(190f*t+440f*t*t))) *
        Mathf.Sin(Mathf.PI * Mathf.Clamp01(t/.30f)) * Mathf.Exp(-4f*t)), .8f);
    public void PlayRollHit() => Play(Get("AZ_roll_hit", .20f, (t,n) =>
        (.35f*n + .32f*Mathf.Sin(2f*Mathf.PI*(230f*t-140f*t*t))) * Mathf.Exp(-16f*t)), .85f);
    public void PlayRollEnd() => Play(Get("AZ_roll_end", .22f, (t,n) =>
        (.12f*n + .32f*Mathf.Sin(2f*Mathf.PI*(520f*t-240f*t*t))) * Mathf.Exp(-12f*t)), .6f);
    public void PlayFootstep() => Play(Get("AZ_step", .12f, (t,n) =>
        (.2f*n+.18f*Mathf.Sin(2f*Mathf.PI*110f*t))*Mathf.Exp(-31f*t)), .25f);
    public void PlayImpact(bool head) => Play(Get(head ? "AZ_head_impact" : "AZ_body_impact", .18f, (t,n) =>
    {
        float thump = Mathf.Sin(2f * Mathf.PI * (head ? 530f : 290f) * t) * Mathf.Exp(-27f * t);
        float crack = n * Mathf.Exp(-75f * t);
        return thump * (head ? .48f : .36f) + crack * (head ? .37f : .27f);
    }), head ? .95f : .72f);
    public void PlayEmpty() => Play(Get("AZ_empty", .06f, (t,n) =>
        Mathf.Sin(2f*Mathf.PI*900f*t)*Mathf.Exp(-70f*t)*.2f), .35f);
    public void PlayHit() => Play(Get("AZ_hurt", .22f, (t,n) =>
        Mathf.Sin(2f*Mathf.PI*(160f*t-40f*t*t))*Mathf.Exp(-8f*t)*.35f), .65f);
    public void PlayKnockout() => Play(Get("AZ_knockout", .4f, (t,n) =>
        Mathf.Sin(2f*Mathf.PI*(480f*t-400f*t*t))*Mathf.Exp(-5f*t)*.4f), 1f);
}
