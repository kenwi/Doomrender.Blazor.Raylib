using System.Numerics;
using System.Runtime.CompilerServices;
using Raylib_cs;
using R = Raylib_cs.Raylib;

[assembly: InternalsVisibleTo("Tests")]

namespace Doomrender;

public sealed class Player
{
    private const float Eye = 1.6f, Gravity = 24;
    private WalkSpace? space;
    private Vector2 position, velocity;
    private float feet, verticalSpeed, yaw, pitch;
    private bool grounded;

    public Camera3D Camera
    {
        get
        {
            Vector3 eye = new(position.X, feet + Eye, position.Y);
            Vector3 horizontal = new(MathF.Cos(yaw), 0, MathF.Sin(yaw));
            var view = horizontal * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch);
            return new(eye, eye + view, Vector3.UnitY, 72, CameraProjection.Perspective);
        }
    }

    public bool Spawn(Level map)
    {
        space = new WalkSpace(map);
        if (!space.Start(out position, out feet, out yaw))
        {
            space = null;
            return false;
        }
        velocity = default;
        pitch = verticalSpeed = 0;
        grounded = true;
        return true;
    }

    public void Update(float dt, Vector2 mouseDelta)
    {
        static int Key(KeyboardKey k) => R.IsKeyDown(k) ? 1 : 0;
        Vector2 move = new(Key(KeyboardKey.W) - Key(KeyboardKey.S), Key(KeyboardKey.D) - Key(KeyboardKey.A));
        Vector2 turn = new(Key(KeyboardKey.Right) - Key(KeyboardKey.Left), Key(KeyboardKey.Down) - Key(KeyboardKey.Up));
        Advance(dt, move, Key(KeyboardKey.LeftShift) + Key(KeyboardKey.RightShift) > 0,
            mouseDelta * .0025f + turn * (dt * 1.8f));
    }

    internal void Advance(float dt, Vector2 move, bool run = false, Vector2 look = default)
    {
        if (space == null) return;
        yaw += look.X;
        pitch = Math.Clamp(pitch - look.Y, -1.52f, 1.52f);
        Vector2 forward = new(MathF.Cos(yaw), MathF.Sin(yaw));
        // Independent forward and lateral thrust preserves the classic diagonal speed boost.
        var wish = forward * move.X + new Vector2(-forward.Y, forward.X) * (.8f * move.Y);
        var target = wish * (run ? 11f : 5.5f);

        // Keep travel well below the collision radius even after a slow frame.
        dt = Math.Clamp(dt, 0, .25f);
        if (dt == 0) return;
        int steps = (int)MathF.Ceiling(dt * 120);
        float h = dt / steps;
        // Scale the 35 Hz ground friction to each collision substep.
        float retention = MathF.Pow(29f / 32f, 35 * h);
        for (int i = 0; i < steps; i++)
        {
            if (grounded)
            {
                velocity = velocity * retention + target * (1 - retention);
                if (move == default && velocity.LengthSquared() < .02f) velocity = default;
            }

            float floor = space.Move(ref position, ref velocity, feet, grounded, h);
            verticalSpeed -= Gravity * h;
            feet += verticalSpeed * h;
            grounded = feet <= floor;
            if (grounded)
            {
                feet = floor;
                verticalSpeed = 0;
            }
        }
    }
}
