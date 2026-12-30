using System.Numerics;
using System.Runtime.CompilerServices;
using Raylib_cs;
using R = Raylib_cs.Raylib;

[assembly: InternalsVisibleTo("Tests")]

namespace Doomrender;

public sealed class Player
{
    private const float DefaultEye = 1.6f, Gravity = 24;
    // Doom adds command / 32 each tic and retains 29/32 after moving.
    // Convert steady speed at 35 Hz using 32 map units per world unit.
    private const float CommandSpeed = 35f / (3 * 32);
    private const float StepResponse = 34f;
    private WalkSpace? space;
    private Encounter? cast;
    internal Level? PlayMap { get; private set; }
    public int Health => cast?.Health ?? 100;
    public bool Dead => cast is { Dead: true };
    public int Ammo => cast?.Ammo ?? 50;
    internal string WeaponFrame => cast?.WeaponFrame ?? "PISGA0";
    internal string? FlashFrame => cast?.FlashFrame;
    internal float WeaponY => cast?.WeaponY ?? 32;
    public int Awake => cast?.Awake ?? 0;
    public int Alive => cast?.Alive ?? 0;
    public bool Music => Speaker.MusicOn;
    public string Track => Speaker.Track;
    public int MusicLevel => (int)MathF.Round(Speaker.MusicVolume * 100f);
    internal IReadOnlyDictionary<Edge,DoorMotion>? Doors => space?.Doors;
    private Vector2 position, velocity;
    private float feet, verticalSpeed, yaw, pitch;
    private float eyeOffset, eyeVelocity;
    private float eye = DefaultEye;
    private bool grounded;

    public Camera3D Camera
    {
        get
        {
            Vector3 viewEye = new(position.X, feet + eye + eyeOffset, position.Y);
            Vector3 horizontal = new(MathF.Cos(yaw), 0, MathF.Sin(yaw));
            var view = horizontal * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch);
            return new(viewEye, viewEye + view, Vector3.UnitY, 72, CameraProjection.Perspective);
        }
    }

    public bool Spawn(Level map)
    {
        Speaker.Stop();
        PlayMap = map.Copy();
        eye = map.Spawn != null ? DoomMap.Eye : DefaultEye;
        space = new WalkSpace(PlayMap);
        if (!space.Start(out position, out feet, out yaw))
        {
            space = null;
            cast = null;
            return false;
        }
        cast = new Encounter(PlayMap, space);
        cast.Start();
        velocity = default;
        eyeOffset = eyeVelocity = 0;
        pitch = verticalSpeed = 0;
        grounded = true;
        return true;
    }

    public void Update(float dt, Vector2 mouseDelta)
    {
        static int Key(KeyboardKey k) => R.IsKeyDown(k) ? 1 : 0;
        Vector2 move = new(Key(KeyboardKey.W) - Key(KeyboardKey.S), Key(KeyboardKey.D) - Key(KeyboardKey.A));
        Vector2 turn = new(Key(KeyboardKey.Right) - Key(KeyboardKey.Left), Key(KeyboardKey.Down) - Key(KeyboardKey.Up));
        if (R.IsKeyPressed(KeyboardKey.M)) Speaker.ToggleMusic();
        if (R.IsKeyPressed(KeyboardKey.Comma)) Speaker.StepTrack(-1);
        if (R.IsKeyPressed(KeyboardKey.Period)) Speaker.StepTrack(1);
        if (R.IsKeyPressed(KeyboardKey.PageUp)) Speaker.NudgeVolume(1);
        if (R.IsKeyPressed(KeyboardKey.PageDown)) Speaker.NudgeVolume(-1);
        int weapon = 0;
        for (int key = 1; key <= 9; key++)
            if (R.IsKeyPressed(KeyboardKey.One + key - 1)) weapon = key;
        bool allWeapons = false;
#if DEBUG
        allWeapons = R.IsKeyPressed(KeyboardKey.Backspace);
#endif
        Advance(dt, move, Key(KeyboardKey.LeftShift) + Key(KeyboardKey.RightShift) > 0,
            mouseDelta * .0025f + turn * (dt * 1.8f), R.IsKeyPressed(KeyboardKey.Space),
            R.IsMouseButtonDown(MouseButton.Left) || R.IsKeyDown(KeyboardKey.F),
            weapon, allWeapons);
        Speaker.Update();
    }

    public void Quiet() => Speaker.Stop();

    internal void Advance(float dt, Vector2 move, bool run = false, Vector2 look = default, bool use = false,
        bool fire = false, int weapon = 0, bool allWeapons = false)
    {
        if (space == null) return;
        yaw += look.X;
        pitch = Math.Clamp(pitch - look.Y, -1.52f, 1.52f);
        if (Dead)
        {
            cast?.Update(Math.Clamp(dt, 0, .25f), position, yaw, feet, false, 0, pitch, feet + eye + eyeOffset);
            return;
        }
        Vector2 forward = new(MathF.Cos(yaw), MathF.Sin(yaw));
        if (use && !DoorMotion.Use(space.Doors.Values, position, forward) &&
            !space.UseCeilingDoor(position, forward) && grounded)
            space.UseLift();
        // Independent forward and lateral thrust preserves the classic diagonal speed boost.
        var right = new Vector2(-forward.Y, forward.X);
        var target = (forward * (move.X * (run ? 50 : 25)) +
                      right * (move.Y * (run ? 40 : 24))) * CommandSpeed;

        // Keep travel well below the collision radius even after a slow frame.
        dt = Math.Clamp(dt, 0, .25f);
        if (dt == 0)
        {
            cast?.Update(0, position, yaw, feet, fire, weapon, pitch, feet + eye + eyeOffset, allWeapons);
            return;
        }
        int steps = (int)MathF.Ceiling(dt * 120);
        float h = dt / steps;
        // Quicker than vanilla: reach 90% in 230 ms, brake or reverse harder.
        float drive = 1 - MathF.Exp(-10 * h);
        float brake = 1 - MathF.Exp(-16 * h);
        float decay = MathF.Exp(-StepResponse * h);
        for (int i = 0; i < steps; i++)
        {
            foreach (var door in space.Doors.Values) door.Advance(position,h);
            space.AdvanceDoors(position, h);
            float ride = space.AdvanceLifts(h);
            if (grounded) feet += ride;
            if (grounded)
            {
                velocity += (target - velocity) * (Vector2.Dot(velocity, target) < 0 || move == default ? brake : drive);
                if (move == default && velocity.LengthSquared() < .02f) velocity = default;
            }

            cast?.Repel(ref position, WalkSpace.Radius);
            cast?.Obstruct();
            float floor = space.Move(ref position, ref velocity, feet, grounded, h);
            if (grounded && feet - floor <= WalkSpace.Step)
            {
                // Keep traction on stairs. Counter the body's height change at the eye.
                eyeOffset += feet - floor;
                feet = floor;
            }
            else
            {
                verticalSpeed -= Gravity * h;
                feet += verticalSpeed * h;
                grounded = feet <= floor;
                if (grounded)
                {
                    feet = floor;
                    verticalSpeed = 0;
                }
            }

            // Critically damped recovery keeps camera speed continuous across treads.
            float impulse = (eyeVelocity + StepResponse * eyeOffset) * h;
            eyeOffset = (eyeOffset + impulse) * decay;
            eyeVelocity = (eyeVelocity - StepResponse * impulse) * decay;
            eyeOffset = Math.Clamp(eyeOffset, -eye / 2, space.Ceiling - feet - eye - .1f);
            if (MathF.Abs(eyeOffset) < .0001f && MathF.Abs(eyeVelocity) < .005f)
                eyeOffset = eyeVelocity = 0;
        }
        cast?.Update(dt, position, yaw, feet, fire, weapon, pitch, feet + eye + eyeOffset, allWeapons);
        if (cast?.ConsumeFace() is { } face) yaw = face;
        if (cast != null) position += cast.ConsumePull();
        space.Blockers([]);
    }
}
