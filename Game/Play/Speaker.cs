using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Raylib_cs;
using R = Raylib_cs.Raylib;

namespace Doomrender;

internal static class Speaker
{
    private const int Rate = 11025;
    private static byte[]? wadBytes;
    private static WadFile? wad;
    private static readonly Dictionary<string, Sound> clips = new(StringComparer.Ordinal);
    private static readonly List<(string Name, Sound Alias)> voices = [];
    private static Music music;
    private static bool musicLoaded;
    private static AudioStream stream;
    private static bool streamOn;
    private static DoomFm.Player? fm;
    private static readonly short[] chunk = new short[2048];
    private static GCHandle musicPin;
    private static byte[]? musicBytes;
    public static bool MusicOn { get; private set; }
    public static string Track { get; private set; } = "";
    public static float MusicVolume { get; private set; } = 0.45f;
    private static string[] playlist = [];
    private static int wadGeneration = -1;

    public static void Engage()
    {
        if (!R.IsAudioDeviceReady()) return;
        ActiveWad.EnsureDefault();
        if (ActiveWad.Bytes == null || ActiveWad.File == null)
        {
            if (wad != null || wadGeneration != ActiveWad.Generation)
            {
                Stop();
                wad = null;
                wadBytes = null;
                wadGeneration = ActiveWad.Generation;
                playlist = [];
            }
            return;
        }
        if (wad != null && wadGeneration == ActiveWad.Generation) return;
        Stop();
        wadBytes = ActiveWad.Bytes;
        wad = ActiveWad.File;
        wadGeneration = ActiveWad.Generation;
        playlist = [];
    }

    public static void StartMusic(string? lump)
    {
        Engage();
        if (wad == null || wadBytes == null || string.IsNullOrEmpty(lump)) return;
        StopMusic();
        if (!TryLump(lump, out var found) || !found.Name.StartsWith("D_", StringComparison.Ordinal)) return;
        var score = DoomSong.Read(wadBytes.AsSpan(found.Position, found.Size));
        if (score.Length == 0) return;
        fm = DoomFm.Player.Open(Instruments(), score, 22050);
        if (fm != null)
        {
            R.SetAudioStreamBufferSizeDefault(chunk.Length);
            stream = R.LoadAudioStream(22050, 16, 1);
            R.SetAudioStreamVolume(stream, MusicVolume);
            R.PlayAudioStream(stream);
            Feed();
            Feed();
            streamOn = MusicOn = true;
            Track = lump;
            return;
        }
        var wav = SongWav(score);
        if (musicPin.IsAllocated) musicPin.Free();
        musicBytes = wav;
        musicPin = GCHandle.Alloc(musicBytes, GCHandleType.Pinned);
        unsafe
        {
            var kind = (sbyte*)Marshal.StringToHGlobalAnsi(".wav");
            try
            {
                music = R.LoadMusicStreamFromMemory(kind, (byte*)musicPin.AddrOfPinnedObject(), wav.Length);
            }
            finally
            {
                Marshal.FreeHGlobal((nint)kind);
            }
        }
        music.Looping = true;
        R.SetMusicVolume(music, MusicVolume);
        R.PlayMusicStream(music);
        musicLoaded = MusicOn = true;
        Track = lump;
    }

    public static void StepTrack(int delta)
    {
        Engage();
        if (wad == null || wadBytes == null || delta == 0) return;
        if (playlist.Length == 0) playlist = DoomSong.Playlist(wad, wadBytes);
        if (playlist.Length == 0) return;
        int index = Array.IndexOf(playlist, Track);
        index = index < 0 ? 0 : (index + delta % playlist.Length + playlist.Length) % playlist.Length;
        StartMusic(playlist[index]);
    }

    public static void NudgeVolume(int steps)
    {
        if (steps == 0) return;
        MusicVolume = Math.Clamp(MusicVolume + steps * 0.05f, 0f, 1f);
        if (streamOn) R.SetAudioStreamVolume(stream, MusicVolume);
        else if (musicLoaded) R.SetMusicVolume(music, MusicVolume);
    }

    public static void ToggleMusic()
    {
        if (!musicLoaded && !streamOn) return;
        MusicOn = !MusicOn;
        if (streamOn)
        {
            if (MusicOn) R.ResumeAudioStream(stream);
            else R.PauseAudioStream(stream);
            return;
        }
        if (MusicOn) R.ResumeMusicStream(music);
        else R.PauseMusicStream(music);
    }

    public static void Update()
    {
        if (streamOn && MusicOn && fm != null)
        {
            for (int i = 0; i < 4 && R.IsAudioStreamProcessed(stream); i++)
                Feed();
            return;
        }
        if (musicLoaded && MusicOn) R.UpdateMusicStream(music);
    }

    private static void Feed()
    {
        if (fm == null) return;
        fm.Read(chunk);
        R.UpdateAudioStream(stream, chunk, chunk.Length);
    }

    public static void Stop()
    {
        StopMusic();
        foreach (var voice in voices)
        {
            R.StopSound(voice.Alias);
            R.UnloadSoundAlias(voice.Alias);
        }
        voices.Clear();
        foreach (var clip in clips.Values) R.UnloadSound(clip);
        clips.Clear();
    }

    public static void Play(string? name, Vector2 from, Vector2 listener, float yaw)
    {
        Engage();
        if (wad == null || wadBytes == null || string.IsNullOrEmpty(name)) return;
        // Sound names are stored without the DS prefix. DSHTGN already starts with
        // those letters, so the lump is always DS plus the sound name.
        string lumpName = "DS" + name;
        if (!TryLump(lumpName, out var lump) &&
            !(name.StartsWith("DS", StringComparison.Ordinal) && TryLump(name, out lump)))
            return;
        if (!clips.TryGetValue(lump.Name, out var source))
        {
            if (!DoomPcm.TryRead(wadBytes.AsSpan(lump.Position, lump.Size), out int rate, out var samples)) return;
            var wav = PcmWav(samples, rate);
            unsafe
            {
                fixed (byte* data = wav)
                {
                    var kind = (sbyte*)Marshal.StringToHGlobalAnsi(".wav");
                    try
                    {
                        var wave = R.LoadWaveFromMemory(kind, data, wav.Length);
                        source = R.LoadSoundFromWave(wave);
                        R.UnloadWave(wave);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal((nint)kind);
                    }
                }
            }
            clips[lump.Name] = source;
        }
        Sound alias = default;
        bool found = false;
        int idle = -1;
        for (int i = 0; i < voices.Count; i++)
        {
            if (R.IsSoundPlaying(voices[i].Alias)) continue;
            if (voices[i].Name == lump.Name)
            {
                alias = voices[i].Alias;
                found = true;
                break;
            }
            if (idle < 0) idle = i;
        }
        if (!found && idle >= 0)
        {
            R.UnloadSoundAlias(voices[idle].Alias);
            alias = R.LoadSoundAlias(source);
            voices[idle] = (lump.Name, alias);
            found = true;
        }
        if (!found)
        {
            if (voices.Count >= 24)
            {
                R.StopSound(voices[0].Alias);
                R.UnloadSoundAlias(voices[0].Alias);
                alias = R.LoadSoundAlias(source);
                voices[0] = (lump.Name, alias);
            }
            else
            {
                alias = R.LoadSoundAlias(source);
                voices.Add((lump.Name, alias));
            }
        }
        var to = from - listener;
        float dist = to.Length();
        float volume = Math.Clamp(1f / (1f + dist * 0.28f), 0.08f, 1f);
        float pan = 0.5f;
        if (dist > 0.05f)
        {
            var right = new Vector2(-MathF.Sin(yaw), MathF.Cos(yaw));
            pan = Math.Clamp(0.5f + 0.5f * Vector2.Dot(to / dist, right), 0, 1);
        }
        // Pitch and stereo are applied as designed. The shipped DMX build swapped them.
        R.SetSoundVolume(alias, volume);
        R.SetSoundPan(alias, pan);
        R.SetSoundPitch(alias, 0.97f + Random.Shared.NextSingle() * 0.06f);
        R.PlaySound(alias);
    }

    private static bool TryLump(string name, out WadLump lump)
    {
        lump = default;
        if (wad == null) return false;
        string stem = name;
        while (stem.Length > 3 && char.IsDigit(stem[^1])) stem = stem[..^1];
        WadLump? prefix = null;
        foreach (var candidate in wad.Lumps)
        {
            if (candidate.Size <= 0) continue;
            if (candidate.Name == name)
            {
                lump = candidate;
                return true;
            }
            if (prefix == null && candidate.Name.StartsWith(stem, StringComparison.Ordinal))
                prefix = candidate;
        }
        if (prefix == null) return false;
        lump = prefix.Value;
        return true;
    }

    private static void StopMusic()
    {
        if (streamOn)
        {
            R.StopAudioStream(stream);
            R.UnloadAudioStream(stream);
            streamOn = false;
            fm = null;
            MusicOn = false;
            Track = "";
        }
        if (!musicLoaded) return;
        R.StopMusicStream(music);
        R.UnloadMusicStream(music);
        if (musicPin.IsAllocated) musicPin.Free();
        musicBytes = null;
        musicLoaded = MusicOn = false;
        Track = "";
    }

    private static ReadOnlySpan<byte> Instruments()
    {
        if (wad == null || wadBytes == null || !TryLump("GENMIDI", out var lump)) return [];
        return wadBytes.AsSpan(lump.Position, lump.Size);
    }

    private static byte[] SongWav(SongEvent[] events)
    {
        float length = 1;
        foreach (var ev in events) length = Math.Max(length, ev.Time);
        length = Math.Min(length + 0.05f, 150f);
        int frames = Math.Max(1, (int)(length * Rate));
        var pcm = new short[frames];
        var playing = new Voice[24];
        var level = new float[16];
        Array.Fill(level, 100f);
        int cursor = 0;
        for (int i = 0; i < frames; i++)
        {
            float time = i / (float)Rate;
            while (cursor < events.Length && events[cursor].Time <= time)
            {
                var ev = events[cursor++];
                int channel = Math.Clamp(ev.Channel, 0, 15);
                if (ev.Kind == SongKind.Volume) level[channel] = ev.A;
                else if (ev.Kind == SongKind.NoteOff)
                {
                    for (int v = 0; v < playing.Length; v++)
                        if (playing[v].On && playing[v].Channel == channel && playing[v].Key == ev.A)
                            playing[v].On = false;
                }
                else if (ev.Kind == SongKind.NoteOn)
                {
                    int slot = -1;
                    for (int v = 0; v < playing.Length; v++)
                        if (!playing[v].On) { slot = v; break; }
                    if (slot < 0) slot = 0;
                    playing[slot] = new Voice(true, channel, ev.A, 0, (ev.B / 127f) * (level[channel] / 127f), channel == 15, 0);
                }
            }
            float mix = 0;
            for (int v = 0; v < playing.Length; v++)
            {
                if (!playing[v].On) continue;
                if (playing[v].Drum)
                {
                    playing[v].DrumTime += 1f / Rate;
                    if (playing[v].DrumTime > 0.15f) { playing[v].On = false; continue; }
                    playing[v].Noise = unchecked(playing[v].Noise * 1103515245 + 12345);
                    float burst = ((playing[v].Noise & 65535) / 32768f) - 1f;
                    mix += burst * playing[v].Amp * (1f - playing[v].DrumTime / 0.15f);
                    continue;
                }
                float freq = 440f * MathF.Pow(2f, (playing[v].Key - 69) / 12f);
                playing[v].Phase += freq / Rate;
                if (playing[v].Phase >= 1f) playing[v].Phase -= 1f;
                mix += (playing[v].Phase < 0.5f ? 0.7f : -0.7f) * playing[v].Amp;
            }
            pcm[i] = (short)(Math.Clamp(mix * 0.22f, -1f, 1f) * 28000f);
        }
        return Wav(pcm, Rate);
    }

    private static byte[] PcmWav(byte[] samples, int rate)
    {
        var pcm = new short[samples.Length];
        for (int i = 0; i < samples.Length; i++) pcm[i] = (short)((samples[i] - 128) << 8);
        return Wav(pcm, rate);
    }

    private static byte[] Wav(short[] pcm, int rate)
    {
        int data = pcm.Length * 2;
        var wav = new byte[44 + data];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
        BitConverter.GetBytes(36 + data).CopyTo(wav, 4);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
        BitConverter.GetBytes(16).CopyTo(wav, 16);
        BitConverter.GetBytes((short)1).CopyTo(wav, 20);
        BitConverter.GetBytes((short)1).CopyTo(wav, 22);
        BitConverter.GetBytes(rate).CopyTo(wav, 24);
        BitConverter.GetBytes(rate * 2).CopyTo(wav, 28);
        BitConverter.GetBytes((short)2).CopyTo(wav, 32);
        BitConverter.GetBytes((short)16).CopyTo(wav, 34);
        Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
        BitConverter.GetBytes(data).CopyTo(wav, 40);
        Buffer.BlockCopy(pcm, 0, wav, 44, data);
        return wav;
    }

    private struct Voice(bool on, int channel, int key, float phase, float amp, bool drum, float drumTime)
    {
        public bool On = on;
        public int Channel = channel;
        public int Key = key;
        public float Phase = phase;
        public float Amp = amp;
        public bool Drum = drum;
        public float DrumTime = drumTime;
        public uint Noise = 1;
    }
}
