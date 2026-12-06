using Godot;
using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// One-shot tool that synthesizes original 8-bit / chiptune background music
/// tracks as 16-bit mono WAV files into res://assets/audio/music/.
/// C# port of tools/chiptune_generator.gd — behavior and song data are identical.
///
/// Usage (run once from the editor or a headless script):
///   ChiptuneGenerator.GenerateAll();
/// </summary>
public partial class ChiptuneGenerator : RefCounted
{
    private const int Sr = 22050; // Sample rate. Lower rate = chunkier, more "8-bit".
    private const string OutDir = "res://assets/audio/music";

    // --- Procedural battle-intensity tiers -----------------------------------
    // Waves 1-49 are bucketed every BattleTierSize waves into BattleTierCount
    // tiers. Tier 1 is bit-identical to the classic battle_theme (it reuses that
    // committed file); higher tiers add deterministic layers (extra voices, denser
    // percussion), raise BPM toward the boss theme's tempo, and shift key up
    // late-run. Each tier is generated at most once per session.
    public const int BattleTierCount = 10;
    public const int BattleTierSize = 5;

    private static readonly float[] BattleTierBpmTable = { 144.0f, 150.0f, 154.0f, 158.0f, 162.0f, 166.0f, 168.0f, 168.0f, 168.0f, 168.0f };
    private static readonly int[] BattleTierKeyTable = { 0, 0, 0, 0, 0, 0, 1, 1, 2, 3 };

    /// <summary>Tiers already resolved this session (tier -&gt; path); prevents duplicate renders.</summary>
    private static readonly Dictionary<int, string> _renderedTiers = new();

    /// <summary>How many tracks were actually synthesized this session (test hook).</summary>
    public static int RenderCount { get; private set; }

    /// <summary>Session tier cache (tier -&gt; resolved path), exposed for tests/tools.</summary>
    public static Dictionary<int, string> RenderedTiers => _renderedTiers;

    private readonly record struct Note(int Step, int Midi, int Len);
    private readonly record struct TimedNote(float Start, float Dur, float Hz);

    private sealed class VoiceDef
    {
        public string Wave = "";
        public float Vol;
        public List<Note> Seq = new();
    }

    private sealed class SongDef
    {
        public string Name = "";
        public float Bpm;
        public int Bars;
        public List<VoiceDef> Voices = new();
        public Dictionary<string, List<int>> Drums;
    }

    // --- Pitch ----------------------------------------------------------------

    public static float MidiToHz(float m) => 440.0f * Mathf.Pow(2.0f, (m - 69.0f) / 12.0f);

    // --- Single-voice synthesis ----------------------------------------------

    /// <summary>Render one note into a buffer with a tiny attack and a short release so
    /// successive notes blend instead of clicking.</summary>
    private static float[] SynthNote(float freq, float dur, string wave, float attack, float release)
    {
        int n = Mathf.Max(1, (int)(dur * Sr));
        float[] output = new float[n];
        float phase = 0.0f;
        float inc = freq / Sr;
        for (int i = 0; i < n; i++)
        {
            phase = Mathf.PosMod(phase + inc, 1.0f);
            float s;
            switch (wave)
            {
                case "square": s = phase < 0.5f ? 1.0f : -1.0f; break;
                case "square25": s = phase < 0.25f ? 1.0f : -1.0f; break;
                case "triangle": s = 4.0f * Mathf.Abs(phase - 0.5f) - 1.0f; break;
                case "saw": s = 2.0f * phase - 1.0f; break;
                default: s = Mathf.Sin(Mathf.Tau * phase); break;
            }

            float t = i / (float)Sr;
            float env = 1.0f;
            if (t < attack)
            {
                env = t / Mathf.Max(attack, 0.0001f);
            }

            float rt = dur - t;
            if (rt < release)
            {
                env = Mathf.Min(env, rt / Mathf.Max(release, 0.0001f));
            }

            output[i] = s * env;
        }

        return output;
    }

    /// <summary>White-noise burst with an exponential decay - used for hats and snares.</summary>
    private static float[] NoiseBurst(float dur, float decay, int seedV)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)seedV };
        int n = Mathf.Max(1, (int)(dur * Sr));
        float[] output = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Sr;
            output[i] = rng.RandfRange(-1.0f, 1.0f) * Mathf.Exp(-t * decay);
        }

        return output;
    }

    /// <summary>Kick drum: sine with a fast pitch drop (classic 8-bit "thump").</summary>
    private static float[] Kick(float dur)
    {
        int n = Mathf.Max(1, (int)(dur * Sr));
        float[] output = new float[n];
        float phase = 0.0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Sr;
            float f = Mathf.Lerp(170.0f, 44.0f, Mathf.Min(t / dur, 1.0f));
            phase += f / Sr;
            output[i] = Mathf.Sin(Mathf.Tau * phase) * Mathf.Exp(-t * 9.0f);
        }

        return output;
    }

    // --- Sequencing helpers ----------------------------------------------------

    private static Note N(int step, int midi, int len) => new(step, midi, len);

    private static List<Note> Seq(params Note[] notes) => new(notes);

    /// <summary>Convert a list of [step, midi, length_in_steps] into [start_sec, dur_sec, hz].</summary>
    private static List<TimedNote> ToNotes(List<Note> seq, float stepDur)
    {
        var result = new List<TimedNote>();
        foreach (Note e in seq)
        {
            result.Add(new TimedNote(e.Step * stepDur, e.Len * stepDur, MidiToHz(e.Midi)));
        }

        return result;
    }

    /// <summary>Offset a list of per-bar [step, midi, len] patterns into one long sequence.
    /// Each bar is assumed to be 16 steps.</summary>
    private static List<Note> Bars(params List<Note>[] patterns)
    {
        var result = new List<Note>();
        for (int i = 0; i < patterns.Length; i++)
        {
            foreach (Note note in patterns[i])
            {
                result.Add(new Note(note.Step + 16 * i, note.Midi, note.Len));
            }
        }

        return result;
    }

    /// <summary>Root + fifth 8th-note bass pattern for one bar (root, fifth, octave, fifth).</summary>
    private static List<Note> BassRoot5(int root)
    {
        var pat = new List<Note>();
        foreach (int s in new[] { 0, 2, 4, 6, 8, 10, 12, 14 })
        {
            int note = root;
            if (s % 4 == 2)
            {
                note = root + 12;
            }
            else if (s % 4 == 3)
            {
                note = root + 7;
            }

            pat.Add(new Note(s, note, 2));
        }

        return pat;
    }

    /// <summary>Driving 8th-note root/octave bass for one bar.</summary>
    private static List<Note> BassOct(int root)
    {
        var pat = new List<Note>();
        foreach (int s in new[] { 0, 2, 4, 6, 8, 10, 12, 14 })
        {
            pat.Add(new Note(s, root + (s % 4 == 1 ? 12 : 0), 2));
        }

        return pat;
    }

    /// <summary>16th-note broken chord (a,b,c,d repeated) for one bar.</summary>
    private static List<Note> ArpChord(int a, int b, int c, int d)
    {
        int[] chord = { a, b, c, d };
        var pat = new List<Note>();
        for (int i = 0; i < 4; i++)
        {
            pat.Add(new Note(i * 4, chord[i], 1));
        }

        return pat;
    }

    // --- Mixing / rendering ------------------------------------------------------

    private static void MixInto(float[] master, float[] voice)
    {
        int len = Mathf.Min(master.Length, voice.Length);
        for (int i = 0; i < len; i++)
        {
            master[i] += voice[i];
        }
    }

    /// <summary>Place a burst (kick/hat/snare) at start_sec with a volume.</summary>
    private static void Place(float[] master, float[] burst, float startSec, float vol)
    {
        int i0 = (int)(startSec * Sr);
        for (int i = 0; i < burst.Length; i++)
        {
            int idx = i0 + i;
            if (idx >= 0 && idx < master.Length)
            {
                master[idx] += burst[i] * vol;
            }
        }
    }

    /// <summary>Render one voice's note list into its own buffer.</summary>
    private static float[] RenderNotes(List<TimedNote> seq, float totalSec, string wave, float vol)
    {
        float[] buf = new float[(int)(totalSec * Sr)];
        foreach (TimedNote note in seq)
        {
            float[] tone = SynthNote(note.Hz, note.Dur, wave, 0.004f, 0.06f);
            int i0 = (int)(note.Start * Sr);
            for (int i = 0; i < tone.Length; i++)
            {
                int idx = i0 + i;
                if (idx >= 0 && idx < buf.Length)
                {
                    buf[idx] += tone[i] * vol;
                }
            }
        }

        return buf;
    }

    /// <summary>Render percussion (per-bar step patterns expanded across all bars).</summary>
    private static void RenderDrums(float[] master, Dictionary<string, List<int>> drums, int bars, float stepDur)
    {
        float[] kickBurst = Kick(0.14f);
        float[] hatBurst = NoiseBurst(0.05f, 70.0f, 999);
        float[] snareBurst = NoiseBurst(0.12f, 45.0f, 4242);
        float[] openBurst = NoiseBurst(0.12f, 30.0f, 5005);
        float[] crashBurst = NoiseBurst(0.4f, 20.0f, 31337);

        List<int> kickSteps = drums.GetValueOrDefault("kick", new List<int>());
        List<int> hatSteps = drums.GetValueOrDefault("hat", new List<int>());
        List<int> snareSteps = drums.GetValueOrDefault("snare", new List<int>());
        List<int> openSteps = drums.GetValueOrDefault("open", new List<int>());
        List<int> crashSteps = drums.GetValueOrDefault("crash", new List<int>());

        for (int b = 0; b < bars; b++)
        {
            foreach (int s in kickSteps)
            {
                Place(master, kickBurst, (16 * b + s) * stepDur, 0.9f);
            }

            foreach (int s in hatSteps)
            {
                Place(master, hatBurst, (16 * b + s) * stepDur, 0.28f);
            }

            foreach (int s in snareSteps)
            {
                Place(master, snareBurst, (16 * b + s) * stepDur, 0.5f);
            }

            foreach (int s in openSteps)
            {
                Place(master, openBurst, (16 * b + s) * stepDur, 0.25f);
            }
        }

        foreach (int s in crashSteps)
        {
            Place(master, crashBurst, s * stepDur, 0.5f);
        }
    }

    /// <summary>Peak-normalize and add tiny edge fades so the loop point doesn't click.</summary>
    private static void Finish(float[] buf)
    {
        float peak = 0.0f;
        for (int i = 0; i < buf.Length; i++)
        {
            float a = Mathf.Abs(buf[i]);
            if (a > peak)
            {
                peak = a;
            }
        }

        if (peak > 0.0001f)
        {
            float g = 0.9f / peak;
            for (int i = 0; i < buf.Length; i++)
            {
                buf[i] *= g;
            }
        }

        int f = (int)(0.02f * Sr);
        int fadeLen = Mathf.Min(f, buf.Length);
        for (int i = 0; i < fadeLen; i++)
        {
            float e = i / Mathf.Max((float)f, 1.0f);
            buf[i] *= e;
            buf[buf.Length - 1 - i] *= e;
        }
    }

    /// <summary>Render a whole song and write it to OUT_DIR/&lt;name&gt;.wav, or to
    /// `path` when given (e.g. the user:// runtime fallback for a missing tier).</summary>
    private static void RenderSong(SongDef song, string path = "")
    {
        float bpm = song.Bpm;
        int bars = song.Bars;
        float stepDur = 60.0f / bpm / 4.0f;
        float totalSec = bars * 16.0f * stepDur;
        float[] master = new float[(int)(totalSec * Sr)];
        foreach (VoiceDef v in song.Voices)
        {
            List<TimedNote> seq = ToNotes(v.Seq, stepDur);
            float[] voice = RenderNotes(seq, totalSec, v.Wave, v.Vol);
            MixInto(master, voice);
        }

        if (song.Drums != null)
        {
            RenderDrums(master, song.Drums, bars, stepDur);
        }

        Finish(master);
        if (string.IsNullOrEmpty(path))
        {
            path = $"{OutDir}/{song.Name}.wav";
        }

        WriteWav(path, master);
        GD.Print($"Wrote {System.IO.Path.GetFileName(path)} ({totalSec:F2}s)");
    }

    // --- WAV output --------------------------------------------------------------

    private static void WriteWav(string path, float[] buf)
    {
        using FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (f == null)
        {
            GD.PushError($"Cannot write {path}");
            return;
        }

        int dataSize = buf.Length * 2;
        f.StoreBuffer(Encoding.ASCII.GetBytes("RIFF"));
        f.Store32((uint)(36 + dataSize));
        f.StoreBuffer(Encoding.ASCII.GetBytes("WAVE"));
        f.StoreBuffer(Encoding.ASCII.GetBytes("fmt "));
        f.Store32(16); // fmt chunk size
        f.Store16(1); // PCM
        f.Store16(1); // mono
        f.Store32(Sr);
        f.Store32(Sr * 2); // byte rate
        f.Store16(2); // block align
        f.Store16(16); // bits per sample
        f.StoreBuffer(Encoding.ASCII.GetBytes("data"));
        f.Store32((uint)dataSize);
        for (int i = 0; i < buf.Length; i++)
        {
            int v = Mathf.Clamp((int)(buf[i] * 32767.0f), -32768, 32767);
            f.Store16((ushort)(v & 0xFFFF));
        }
    }

    // --- The four tracks -----------------------------------------------------------

    private static void SongMenu()
    {
        // 112 BPM, C major. Intro: C, Am. Loop: C, Am, F, G. Calm, spacey, hopeful.
        List<Note> bass = Bars(
            BassRoot5(36), BassRoot5(33),
            BassRoot5(36), BassRoot5(33), BassRoot5(29), BassRoot5(31));
        List<Note> arp = Bars(
            ArpChord(60, 64, 67, 72), ArpChord(57, 60, 64, 69),
            ArpChord(60, 64, 67, 72), ArpChord(57, 60, 64, 69),
            ArpChord(53, 57, 60, 65), ArpChord(55, 59, 62, 67));
        List<Note> melody = Bars(
            Seq(), Seq(),
            Seq(N(0, 76, 2), N(2, 79, 2), N(4, 84, 2), N(6, 79, 2), N(8, 76, 2), N(10, 79, 2), N(12, 81, 2), N(14, 79, 2)),
            Seq(N(0, 76, 2), N(2, 81, 2), N(4, 84, 2), N(6, 81, 2), N(8, 76, 2), N(10, 81, 2), N(12, 83, 2), N(14, 81, 2)),
            Seq(N(0, 77, 2), N(2, 81, 2), N(4, 84, 2), N(6, 81, 2), N(8, 77, 2), N(10, 81, 2), N(12, 79, 2), N(14, 81, 2)),
            Seq(N(0, 74, 2), N(2, 79, 2), N(4, 83, 2), N(6, 86, 2), N(8, 83, 2), N(10, 79, 2), N(12, 81, 2), N(14, 83, 2)));
        var song = new SongDef
        {
            Name = "menu_theme",
            Bpm = 112.0f,
            Bars = 6,
            Voices = new List<VoiceDef>
            {
                new() { Wave = "triangle", Vol = 0.40f, Seq = bass },
                new() { Wave = "square25", Vol = 0.14f, Seq = arp },
                new() { Wave = "square", Vol = 0.21f, Seq = melody },
            },
            Drums = new Dictionary<string, List<int>>
            {
                { "kick", new List<int> { 0, 8 } },
                { "snare", new List<int>() },
                { "hat", new List<int> { 2, 4, 6, 10, 12, 14 } },
            },
        };
        RenderSong(song);
    }

    private static void SongBattle()
    {
        // 144 BPM, A minor. Am - F - C - G. Driving chase music for the waves.
        // Tier 1 must stay bit-identical to the classic theme, so it delegates to
        // the shared parameterized builder - "same song, more intense" by construction.
        // It renders to the classic battle_theme.wav (tier 1 never gets its own file).
        RenderSong(BuildBattle(1), BattleTierPath(1));
    }

    /// <summary>Shared battle builder. Tier 1 reproduces the classic battle_theme exactly;
    /// higher tiers add deterministic layers (extra voices, denser percussion), raise
    /// BPM toward the boss theme's 168, and shift key up late-run. The base motif
    /// (bass octaves, 16th arpeggio, lead melody) is never replaced - only thickened.</summary>
    private static SongDef BuildBattle(int tier)
    {
        int t = Mathf.Clamp(tier, 1, BattleTierCount);
        int k = TierKeyShift(t);
        float bpm = TierBpm(t);
        bool l2 = t >= 2; // melody octave-up shimmer
        bool l3 = t >= 3; // snare on all 4 beats + open-hat downbeat accent
        bool l4 = t >= 4; // melody octave-down fullness
        bool l5 = t >= 5; // sustained root+5th block-chord pad
        bool l6 = t >= 6; // double-time kick (8ths)
        bool l8 = t >= 8; // driving root/5th/octave bass
        bool l9 = t >= 9; // crash accent on bars 1 &amp; 3

        List<Note> bass = l8
            ? Bars(BassDrive(33 + k), BassDrive(29 + k), BassDrive(36 + k), BassDrive(31 + k))
            : Bars(BassOct(33 + k), BassOct(29 + k), BassOct(36 + k), BassOct(31 + k));
        List<Note> arp = Bars(
            ArpChord(57 + k, 64 + k, 69 + k, 64 + k), ArpChord(53 + k, 60 + k, 65 + k, 60 + k),
            ArpChord(60 + k, 67 + k, 72 + k, 67 + k), ArpChord(55 + k, 62 + k, 67 + k, 62 + k));
        List<Note> melody = Bars(
            Seq(N(0, 81 + k, 1), N(1, 84 + k, 1), N(2, 81 + k, 1), N(4, 79 + k, 2), N(8, 76 + k, 2), N(10, 79 + k, 1), N(12, 81 + k, 2)),
            Seq(N(0, 77 + k, 2), N(2, 81 + k, 2), N(4, 84 + k, 2), N(8, 81 + k, 2), N(10, 79 + k, 1), N(12, 77 + k, 1), N(14, 74 + k, 2)),
            Seq(N(0, 76 + k, 2), N(2, 72 + k, 1), N(4, 76 + k, 2), N(8, 79 + k, 1), N(9, 81 + k, 1), N(10, 84 + k, 2), N(12, 81 + k, 1), N(14, 79 + k, 1)),
            Seq(N(0, 79 + k, 2), N(2, 74 + k, 1), N(4, 79 + k, 1), N(5, 83 + k, 1), N(8, 86 + k, 2), N(10, 83 + k, 2), N(12, 81 + k, 1), N(13, 83 + k, 1), N(14, 84 + k, 2)));

        var voices = new List<VoiceDef>
        {
            new() { Wave = "triangle", Vol = 0.50f, Seq = bass },
            new() { Wave = "square25", Vol = 0.16f, Seq = arp },
            new() { Wave = "square", Vol = 0.22f, Seq = melody },
        };
        if (l2)
        {
            voices.Add(new VoiceDef { Wave = "square", Vol = 0.09f, Seq = Transpose(melody, 12) });
        }

        if (l4)
        {
            voices.Add(new VoiceDef { Wave = "square", Vol = 0.10f, Seq = Transpose(melody, -12) });
        }

        if (l5)
        {
            voices.Add(new VoiceDef
            {
                Wave = "square25",
                Vol = 0.10f,
                Seq = Bars(BlockChords(45 + k), BlockChords(41 + k), BlockChords(48 + k), BlockChords(43 + k)),
            });
        }

        var drums = new Dictionary<string, List<int>>
        {
            { "kick", l6 ? new List<int> { 0, 2, 4, 6, 8, 10, 12, 14 } : new List<int> { 0, 4, 8, 12 } },
            { "snare", l3 ? new List<int> { 0, 4, 8, 12 } : new List<int> { 4, 12 } },
            { "hat", new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 } },
        };
        if (l3)
        {
            drums["open"] = new List<int> { 0 };
        }

        if (l9)
        {
            drums["crash"] = new List<int> { 0, 32 }; // downbeats of bars 1 &amp; 3
        }

        return new SongDef
        {
            Name = $"battle_tier_{t}",
            Bpm = bpm,
            Bars = 4,
            Voices = voices,
            Drums = drums,
        };
    }

    private static float TierBpm(int tier) => BattleTierBpmTable[Mathf.Clamp(tier - 1, 0, BattleTierCount - 1)];

    private static int TierKeyShift(int tier) => BattleTierKeyTable[Mathf.Clamp(tier - 1, 0, BattleTierCount - 1)];

    /// <summary>Transpose a flat [step, midi, len] sequence by `shift` semitones.</summary>
    private static List<Note> Transpose(List<Note> seq, int shift)
    {
        var result = new List<Note>();
        foreach (Note e in seq)
        {
            result.Add(new Note(e.Step, e.Midi + shift, e.Len));
        }

        return result;
    }

    /// <summary>Driving root / fifth / octave / fifth 8th-note bass for one bar.</summary>
    private static List<Note> BassDrive(int root)
    {
        int[] offsets = { 0, 7, 12, 7 };
        var pat = new List<Note>();
        for (int i = 0; i < 8; i++)
        {
            pat.Add(new Note(i * 2, root + offsets[i % 4], 2));
        }

        return pat;
    }

    /// <summary>Sustained root + fifth quarter-note block chord (2 notes at once) for one bar.</summary>
    private static List<Note> BlockChords(int root)
    {
        var pat = new List<Note>();
        foreach (int s in new[] { 0, 8 })
        {
            pat.Add(new Note(s, root, 4));
            pat.Add(new Note(s, root + 7, 4));
        }

        return pat;
    }

    private static void SongBoss()
    {
        // 168 BPM, A minor with a tense pedal bass. Am - F - G - E(maj).
        // Relentless 16th bass + chromatic arpeggio + stabbing lead = boss tension.
        List<Note> bass = Bars(
            ArpChord(33, 45, 33, 45), ArpChord(29, 41, 29, 41),
            ArpChord(31, 43, 31, 43), ArpChord(28, 40, 28, 40));
        List<Note> arp = Bars(
            ArpChord(57, 60, 64, 69), ArpChord(53, 57, 60, 65),
            ArpChord(55, 59, 62, 67), ArpChord(52, 56, 59, 64));
        List<Note> melody = Bars(
            Seq(N(0, 81, 1), N(1, 84, 1), N(2, 88, 2), N(4, 84, 1), N(5, 81, 1), N(6, 84, 1), N(8, 81, 2), N(12, 84, 1), N(13, 88, 1), N(14, 91, 1), N(15, 88, 1)),
            Seq(N(0, 84, 1), N(1, 81, 1), N(2, 77, 2), N(4, 81, 1), N(5, 84, 1), N(6, 81, 1), N(8, 77, 2), N(12, 84, 1), N(13, 81, 1), N(14, 77, 1), N(15, 81, 1)),
            Seq(N(0, 83, 1), N(1, 79, 1), N(2, 74, 2), N(4, 79, 1), N(5, 83, 1), N(6, 86, 1), N(8, 83, 2), N(12, 86, 1), N(13, 83, 1), N(14, 79, 1), N(15, 83, 1)),
            Seq(N(0, 88, 1), N(1, 84, 1), N(2, 80, 2), N(4, 84, 1), N(5, 88, 1), N(6, 92, 1), N(8, 88, 2), N(12, 92, 1), N(13, 88, 1), N(14, 84, 1), N(15, 80, 1)));
        var song = new SongDef
        {
            Name = "boss_theme",
            Bpm = 168.0f,
            Bars = 4,
            Voices = new List<VoiceDef>
            {
                new() { Wave = "triangle", Vol = 0.50f, Seq = bass },
                new() { Wave = "square25", Vol = 0.18f, Seq = arp },
                new() { Wave = "square", Vol = 0.24f, Seq = melody },
            },
            Drums = new Dictionary<string, List<int>>
            {
                { "kick", new List<int> { 0, 4, 8, 12 } },
                { "snare", new List<int> { 4, 12 } },
                { "hat", new List<int> { 0, 2, 4, 6, 8, 10, 12, 14 } },
            },
        };
        RenderSong(song);
    }

    private static void SongGameOver()
    {
        // 70 BPM, A minor. Sparse, descending lament. No drums.
        List<Note> bass = Bars(
            BassRoot5(33), BassRoot5(31), BassRoot5(29), BassRoot5(28));
        List<Note> arp = Bars(
            ArpChord(57, 60, 64, 69), ArpChord(55, 59, 62, 67),
            ArpChord(53, 57, 60, 65), ArpChord(52, 56, 59, 64));
        List<Note> melody = Bars(
            Seq(N(0, 76, 4), N(4, 72, 4), N(8, 69, 4), N(12, 64, 4)),
            Seq(N(0, 67, 4), N(4, 64, 4), N(8, 62, 4), N(12, 59, 4)),
            Seq(N(0, 65, 4), N(4, 60, 4), N(8, 57, 4), N(12, 53, 4)),
            Seq(N(0, 64, 6), N(6, 59, 6), N(12, 55, 4)));
        var song = new SongDef
        {
            Name = "game_over",
            Bpm = 70.0f,
            Bars = 4,
            Voices = new List<VoiceDef>
            {
                new() { Wave = "triangle", Vol = 0.40f, Seq = bass },
                new() { Wave = "square25", Vol = 0.13f, Seq = arp },
                new() { Wave = "square", Vol = 0.20f, Seq = melody },
            },
        };
        RenderSong(song);
    }

    // --- Battle tier file resolution --------------------------------------------

    /// <summary>File base name for a battle tier. Tier 1 intentionally reuses the committed
    /// battle_theme.wav - it is the classic track, no extra copy is ever written.</summary>
    public static string BattleTierName(int tier) => tier <= 1 ? "battle_theme" : $"battle_tier_{tier}";

    /// <summary>res:// path a tier's committed wav would live at.</summary>
    public static string BattleTierPath(int tier) => $"{OutDir}/{BattleTierName(tier)}.wav";

    /// <summary>Resolve the wav to play for a battle tier. Order of preference:
    ///   1. committed + imported res:// file (ResourceLoader.Exists) - the shipped path;
    ///   2. a tier already generated this session (per-run cache - never regenerated);
    ///   3. synthesize once into user:// (writable, no import needed) as a fallback.</summary>
    public static string EnsureBattleTier(int tier)
    {
        if (tier < 1)
        {
            tier = 1;
        }

        if (_renderedTiers.TryGetValue(tier, out string cached))
        {
            return cached;
        }

        string resPath = BattleTierPath(tier);
        if (ResourceLoader.Exists(resPath))
        {
            _renderedTiers[tier] = resPath;
            return resPath;
        }

        string userPath = $"user://nono_music/battle_tier_{tier}.wav";
        if (!FileAccess.FileExists(userPath))
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://nono_music"));
            RenderSong(BuildBattle(tier), userPath);
            RenderCount++;
        }

        _renderedTiers[tier] = userPath;
        return userPath;
    }

    /// <summary>Render a tier's committed file into OUT_DIR (used by GenerateAll).</summary>
    private static void RenderBattleTierFile(int tier)
    {
        if (tier <= 1)
        {
            return; // tier 1 IS battle_theme.wav - never write a duplicate
        }

        RenderSong(BuildBattle(tier), BattleTierPath(tier));
    }

    public static void GenerateAll()
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(OutDir));
        SongMenu();
        SongBattle();
        for (int tier = 2; tier <= BattleTierCount; tier++)
        {
            RenderBattleTierFile(tier);
        }

        SongBoss();
        SongGameOver();
        GD.Print("All chiptune tracks generated.");
    }
}
