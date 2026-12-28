namespace Doomrender;

// Sound Blaster and AdLib played the MUS score through the OPL chip.
// GENMIDI is that chip's instrument bank: 128 melodic programs and 47 drums.
public static class DoomFm
{
    private const int Voices = 18;
    private static readonly float[] Sine = BuildSine();
    private static readonly float[] Multiple = [0.5f, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 12, 12, 15, 15];
    private static readonly byte[] Loudness =
    [
        0, 1, 3, 5, 6, 8, 10, 11, 13, 14, 16, 17, 19, 20, 22, 23,
        25, 26, 27, 29, 30, 32, 33, 34, 36, 37, 39, 41, 43, 45, 47, 49,
        50, 52, 54, 55, 57, 59, 60, 61, 63, 64, 66, 67, 68, 69, 71, 72,
        73, 74, 75, 76, 77, 79, 80, 81, 82, 83, 84, 84, 85, 86, 87, 88,
        89, 90, 91, 92, 92, 93, 94, 95, 96, 96, 97, 98, 99, 99, 100, 101,
        101, 102, 103, 103, 104, 105, 105, 106, 107, 107, 108, 109, 109, 110, 110, 111,
        112, 112, 113, 113, 114, 114, 115, 115, 116, 117, 117, 118, 118, 119, 119, 120,
        120, 121, 121, 122, 122, 123, 123, 123, 124, 124, 125, 125, 126, 126, 127, 127
    ];

    public static short[] Render(ReadOnlySpan<byte> genmidi, SongEvent[] events, int rate, int frames)
    {
        var player = Player.Open(genmidi, events, rate);
        if (player == null || frames <= 0) return [];
        var pcm = new short[frames];
        player.Read(pcm);
        return pcm;
    }

    public sealed class Player
    {
        private readonly Bank bank;
        private readonly SongEvent[] events;
        private readonly int rate;
        private readonly Voice[] voice = new Voice[Voices];
        private readonly int[] program = new int[16];
        private readonly int[] volume = new int[16];
        private readonly int[] bend = new int[16];
        private readonly float length;
        private float time;
        private float tremolo;
        private int cursor;

        private Player(Bank bank, SongEvent[] events, int rate)
        {
            this.bank = bank;
            this.events = events;
            this.rate = rate;
            Array.Fill(volume, 127);
            float end = 1;
            foreach (var ev in events) end = Math.Max(end, ev.Time);
            length = end + 0.4f;
        }

        public static Player? Open(ReadOnlySpan<byte> genmidi, SongEvent[] events, int rate)
        {
            if (!TryBank(genmidi, out var bank) || events.Length == 0 || rate < 8000) return null;
            return new Player(bank, events, rate);
        }

        public void Read(Span<short> dst)
        {
            for (int i = 0; i < dst.Length; i++)
            {
                if (time >= length)
                {
                    time = 0;
                    cursor = 0;
                    Array.Clear(voice);
                    Array.Clear(program);
                    Array.Clear(bend);
                    Array.Fill(volume, 127);
                }
                while (cursor < events.Length && events[cursor].Time <= time)
                {
                    var ev = events[cursor++];
                    int channel = Math.Clamp(ev.Channel, 0, 15);
                    switch (ev.Kind)
                    {
                        case SongKind.Program:
                            program[channel] = ev.A;
                            break;
                        case SongKind.Volume:
                            volume[channel] = ev.A;
                            break;
                        case SongKind.Bend:
                            bend[channel] = (ev.A >> 1) - 64;
                            Retune(voice, channel, bend[channel], rate);
                            break;
                        case SongKind.NoteOff:
                            Release(voice, channel, ev.A);
                            break;
                        case SongKind.NoteOn:
                            NoteOn(voice, bank, channel, ev.A, ev.B, program[channel], volume[channel], bend[channel], rate);
                            break;
                    }
                }
                tremolo += 3.7f / rate;
                if (tremolo >= 1) tremolo -= 1;
                float wobble = Sine[(int)(tremolo * 1024) & 1023];
                float sample = 0;
                for (int v = 0; v < voice.Length; v++)
                {
                    if (!voice[v].On) continue;
                    sample += voice[v].Tick(wobble, rate);
                }
                float clipped = sample * 0.14f;
                clipped = clipped / (1f + MathF.Abs(clipped));
                dst[i] = (short)(clipped * 28000f);
                time += 1f / rate;
            }
        }
    }

    private static void NoteOn(Voice[] voice, Bank bank, int channel, int key, int velocity, int program, int level, int bend, int rate)
    {
        if (velocity <= 0)
        {
            Release(voice, channel, key);
            return;
        }
        Patch patch;
        int note = key;
        if (channel == 15)
        {
            if (key < 35 || key > 81) return;
            patch = bank.Drum[key - 35];
            note = 60;
        }
        else patch = bank.Melody[program & 127];
        float gain = Gain(velocity, level);
        Start(voice, patch, 0, channel, key, note, bend, gain, rate);
        if ((patch.Flags & 4) != 0)
            Start(voice, patch, 1, channel, key, note, bend, gain, rate);
    }

    private static void Start(Voice[] voice, Patch patch, int half, int channel, int key, int note, int bend, float gain, int rate)
    {
        int slot = -1;
        float quiet = float.MaxValue;
        for (int i = 0; i < voice.Length; i++)
        {
            if (!voice[i].On) { slot = i; break; }
            if (voice[i].Carrier.Level < quiet) { quiet = voice[i].Carrier.Level; slot = i; }
        }
        var part = patch.Part[half];
        bool second = half != 0;
        voice[slot] = new Voice
        {
            On = true,
            Channel = channel,
            Key = key,
            Note = (patch.Flags & 1) != 0 ? patch.Fixed : note,
            Offset = (patch.Flags & 1) != 0 ? 0 : part.Offset,
            Detune = second ? (patch.Fine / 2 - 64) / 32f : 0,
            Bend = bend,
            Feedback = (part.Feedback >> 1) & 7,
            Additive = (part.Feedback & 1) != 0,
            Modulator = Operator.Make(part.Modulator, gain, false, part.Feedback, rate),
            Carrier = Operator.Make(part.Carrier, gain, true, part.Feedback, rate)
        };
        voice[slot].Tune(rate);
    }

    private static void Release(Voice[] voice, int channel, int key)
    {
        for (int i = 0; i < voice.Length; i++)
            if (voice[i].On && voice[i].Channel == channel && voice[i].Key == key)
                voice[i].Release();
    }

    private static void Retune(Voice[] voice, int channel, int bend, int rate)
    {
        for (int i = 0; i < voice.Length; i++)
        {
            if (!voice[i].On || voice[i].Channel != channel) continue;
            voice[i].Bend = bend;
            voice[i].Tune(rate);
        }
    }

    private static float Gain(int velocity, int channel)
    {
        int midi = 2 * (Loudness[Math.Clamp(channel, 0, 127)] + 1);
        int full = (Loudness[Math.Clamp(velocity, 0, 127)] * midi) >> 9;
        return Math.Clamp(full / 63f, 0, 1);
    }

    private static bool TryBank(ReadOnlySpan<byte> lump, out Bank bank)
    {
        bank = default;
        if (lump.Length < 8 + 175 * 36) return false;
        if (lump[0] != (byte)'#' || lump[7] != (byte)'#') return false;
        bank.Melody = new Patch[128];
        bank.Drum = new Patch[47];
        for (int i = 0; i < 128; i++) bank.Melody[i] = Patch.Read(lump, 8 + i * 36);
        for (int i = 0; i < 47; i++) bank.Drum[i] = Patch.Read(lump, 8 + (128 + i) * 36);
        return true;
    }

    private static float[] BuildSine()
    {
        var sine = new float[1024];
        for (int i = 0; i < sine.Length; i++)
            sine[i] = MathF.Sin(i / 1024f * MathF.PI * 2);
        return sine;
    }

    private struct Bank
    {
        public Patch[] Melody;
        public Patch[] Drum;
    }

    private struct Patch
    {
        public int Flags;
        public int Fine;
        public int Fixed;
        public Half[] Part;

        public static Patch Read(ReadOnlySpan<byte> lump, int at)
        {
            return new Patch
            {
                Flags = BitConverter.ToUInt16(lump[at..]),
                Fine = lump[at + 2],
                Fixed = lump[at + 3],
                Part = [Half.Read(lump, at + 4), Half.Read(lump, at + 20)]
            };
        }
    }

    private struct Half
    {
        public Op Modulator;
        public Op Carrier;
        public int Feedback;
        public int Offset;

        public static Half Read(ReadOnlySpan<byte> lump, int at) => new()
        {
            Modulator = Op.Read(lump, at),
            Feedback = lump[at + 6],
            Carrier = Op.Read(lump, at + 7),
            Offset = BitConverter.ToInt16(lump[(at + 14)..])
        };
    }

    private struct Op
    {
        public int Tremolo;
        public int Attack;
        public int Sustain;
        public int Wave;
        public int Level;

        public static Op Read(ReadOnlySpan<byte> lump, int at) => new()
        {
            Tremolo = lump[at],
            Attack = lump[at + 1],
            Sustain = lump[at + 2],
            Wave = lump[at + 3] & 3,
            Level = lump[at + 5] & 63
        };
    }

    private struct Operator
    {
        public int Mult;
        public int Wave;
        public float Tl;
        public float Sustain;
        public bool Hold;
        public float Attack;
        public float Decay;
        public float Release;
        public float Level;
        public int Stage;
        public uint Phase;
        public uint Step;
        public bool Tremolo;
        public bool Vibrato;

        public static Operator Make(Op op, float gain, bool carrier, int feedback, int rate)
        {
            bool additive = (feedback & 1) != 0;
            int level = op.Level;
            if (carrier)
                level = 63 - (int)(gain * 63);
            else if (additive && level != 63)
                level = Math.Max(level, 63 - (int)(gain * 63));
            int sustain = op.Sustain >> 4;
            return new Operator
            {
                Mult = op.Tremolo & 15,
                Wave = op.Wave,
                Tl = MathF.Pow(10f, -(level * 0.75f) / 20f),
                Sustain = MathF.Pow(10f, -((sustain == 15 ? 48f : sustain * 3f)) / 20f),
                Hold = (op.Tremolo & 0x20) != 0,
                Attack = Coef(op.Attack >> 4, rate, true),
                Decay = Coef(op.Attack & 15, rate, false),
                Release = Coef(op.Sustain & 15, rate, false),
                Tremolo = (op.Tremolo & 0x80) != 0,
                Vibrato = (op.Tremolo & 0x40) != 0
            };
        }

        public float Tick(float wobble, ref float previous, ref float previous2, int feedback, bool modulator)
        {
            Phase += Step;
            if (Vibrato) Phase += (uint)(int)(Step * (wobble * 0.008f));
            float shaped = previous;
            if (modulator && feedback > 0)
            {
                float fed = (previous + previous2) * 0.5f * (1 << (feedback - 1)) * 0.12f;
                shaped = Sample(Phase + (uint)(int)(fed * 2147483648f));
                previous2 = previous;
                previous = shaped * Level * Tl;
            }
            else if (modulator)
            {
                shaped = Sample(Phase);
                previous2 = previous;
                previous = shaped * Level * Tl;
            }
            Advance();
            float amp = Level * Tl;
            if (Tremolo) amp *= 1f - 0.12f * (0.5f + 0.5f * wobble);
            return (modulator ? previous / Math.Max(Tl * Level, 0.0001f) : Sample(Phase)) * amp;
        }

        public float Sample(uint phase)
        {
            int index = (int)(phase >> 22) & 1023;
            float sine = Sine[index];
            return Wave switch
            {
                1 => index < 512 ? sine : 0,
                2 => MathF.Abs(sine),
                3 => index < 256 || (index >= 512 && index < 768) ? MathF.Abs(sine) : 0,
                _ => sine
            };
        }

        public void Advance()
        {
            if (Stage == 0)
            {
                Level += (1f - Level) * Attack;
                if (Level >= 0.98f) { Level = 1; Stage = Decay > 0 ? 1 : 2; }
            }
            else if (Stage == 1)
            {
                float target = Hold ? Sustain : 0;
                Level += (target - Level) * Decay;
                if (MathF.Abs(Level - target) < 0.02f) { Level = target; Stage = Hold ? 2 : 3; }
            }
            else if (Stage == 3)
            {
                Level += (0 - Level) * (Release > 0 ? Release : 0.002f);
                if (Level < 0.002f) Level = 0;
            }
        }

        public void LetGo()
        {
            Stage = 3;
        }

        private static float Coef(int rate, int sampleRate, bool attack)
        {
            if (rate <= 0) return attack ? 0.0001f : 0;
            if (attack && rate >= 15) return 1;
            float seconds = (attack ? 0.045f : 0.20f) * MathF.Pow(2f, (13 - Math.Clamp(rate, 1, 14)) * 0.5f);
            return 1f - MathF.Exp(-4f / Math.Max(1f, seconds * sampleRate));
        }
    }

    private struct Voice
    {
        public bool On;
        public int Channel;
        public int Key;
        public int Note;
        public int Offset;
        public float Detune;
        public int Bend;
        public int Feedback;
        public bool Additive;
        public Operator Modulator;
        public Operator Carrier;
        public float ModPrevious;
        public float ModPrevious2;

        public void Tune(int rate)
        {
            float note = Note + Offset + Detune + Bend / 32f;
            while (note < 0) note += 12;
            while (note > 95) note -= 12;
            float hz = 440f * MathF.Pow(2f, (note - 69f) / 12f);
            Modulator.Step = Step(hz * Multiple[Modulator.Mult], rate);
            Carrier.Step = Step(hz * Multiple[Carrier.Mult], rate);
        }

        public float Tick(float wobble, int rate)
        {
            float mod = Modulator.Tick(wobble, ref ModPrevious, ref ModPrevious2, Feedback, true);
            uint extra = Additive ? 0 : (uint)(int)(mod * 0.85f * 2147483648f);
            Carrier.Phase += extra;
            float car = Carrier.Tick(wobble, ref ModPrevious, ref ModPrevious2, 0, false);
            Carrier.Phase -= extra;
            if (Modulator.Level <= 0 && Carrier.Level <= 0 && Modulator.Stage == 3) On = false;
            return Additive ? car + mod * 0.5f : car;
        }

        public void Release()
        {
            Modulator.LetGo();
            Carrier.LetGo();
        }

        private static uint Step(float hz, int rate) =>
            (uint)Math.Clamp(hz / rate * 4294967296.0, 0, 4294967295.0);
    }
}
