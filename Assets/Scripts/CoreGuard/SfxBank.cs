using System;
using UnityEngine;

// 効果音は実行時に波形を合成して作る（外部ファイル不要）。
public static class SfxBank
{
    const int SR = 44100;
    public static AudioClip Move, Rotate, Lock, Drop, Armor, Ring, Impact, CoreHit, Warn, GameOver, Start, Side;

    public static void Init()
    {
        if (Move != null) return;
        Move = Make("move", 0.035f, t => Sq(520 * t) * Env(t, 0.035f) * 0.18f);
        Rotate = Make("rotate", 0.05f, t => Sq(Sweep(t, 700, 1000, 0.05f)) * Env(t, 0.05f) * 0.16f);
        Side = Make("side", 0.08f, t => Tri(Sweep(t, 400, 900, 0.08f)) * Env(t, 0.08f) * 0.35f);
        var rnd = new System.Random(1);
        Lock = Make("lock", 0.12f, t => (Mathf.Sin(2 * Mathf.PI * Sweep(t, 180, 90, 0.12f)) * 0.8f + Noise(rnd) * 0.2f) * Exp(t, 30) * 0.45f);
        Drop = Make("drop", 0.2f, t => (Mathf.Sin(2 * Mathf.PI * Sweep(t, 240, 50, 0.2f)) * 0.8f + Noise(rnd) * 0.3f) * Exp(t, 18) * 0.55f);
        Armor = Arp("armor", new[] { 660f, 880f, 1320f }, 0.06f, 0.25f);
        Ring = Arp("ring", new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.07f, 0.3f);
        Start = Arp("start", new[] { 440f, 660f, 880f }, 0.08f, 0.25f);
        Impact = Make("impact", 0.3f, LowNoise(rnd, 0.3f, 14, 0.5f, 110));
        CoreHit = Make("corehit", 0.7f, LowNoise(rnd, 0.7f, 5, 0.9f, 55));
        Warn = Make("warn", 0.2f, t => (t < 0.06f || (t > 0.11f && t < 0.17f) ? Sq(880 * t) : 0) * 0.12f);
        GameOver = Make("gameover", 1.0f, t => Sq(Sweep(t, 440, 90, 1.0f)) * Env(t, 1.0f) * 0.22f);
    }

    static AudioClip Make(string name, float dur, Func<float, float> f)
    {
        int n = Mathf.CeilToInt(SR * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR), -1f, 1f);
        var clip = AudioClip.Create(name, n, 1, SR, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Arp(string name, float[] notes, float step, float vol)
    {
        float dur = notes.Length * step + 0.15f;
        return Make(name, dur, t =>
        {
            int i = Mathf.Min(notes.Length - 1, (int)(t / step));
            float lt = t - i * step;
            return Tri(notes[i] * t) * Exp(lt, 10) * vol;
        });
    }

    static Func<float, float> LowNoise(System.Random rnd, float dur, float decay, float vol, float bass)
    {
        float lp = 0;
        return t =>
        {
            lp = Mathf.Lerp(lp, Noise(rnd), 0.18f);
            float b = Mathf.Sin(2 * Mathf.PI * Sweep(t, bass * 1.6f, bass * 0.6f, dur));
            return (lp * 1.6f + b * 0.6f) * Exp(t, decay) * vol;
        };
    }

    static float Sq(float phase) => (phase % 1f) < 0.5f ? 1f : -1f;
    static float Tri(float phase) { float p = phase % 1f; return p < 0.5f ? 4 * p - 1 : 3 - 4 * p; }
    static float Sweep(float t, float f0, float f1, float d) => f0 * t + (f1 - f0) * t * t / (2 * d);
    static float Env(float t, float d) { float k = 1 - t / d; return k * k; }
    static float Exp(float t, float k) => Mathf.Exp(-t * k);
    static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
}
