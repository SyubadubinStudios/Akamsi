using System.Numerics;
using Akamsi.AI;
using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Gameplay;
using Akamsi.Networking;
using Akamsi.Rendering;
using Akamsi.UI;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;
using CameraMode = Akamsi.Engine.Gameplay.CameraMode;

namespace Akamsi.Client;

/// <summary>
/// Plays a <see cref="GameSession"/> on screen: reads keyboard/mouse into <see cref="InputState"/>, drives the
/// third-person camera, renders the world and draws the HUD. Optionally mirrors an online server through
/// <see cref="GameClient"/> (prediction for the local player, interpolated remote players).
/// </summary>
public sealed class GameView : IDisposable
{
    public GameSession Session { get; }
    public WorldRenderer Renderer { get; }
    public CameraRig Camera { get; } = new();
    public GameClient? Net { get; private set; }
    public bool Paused { get; set; }
    public bool ShowDebug { get; set; }
    public bool InputEnabled { get; set; } = true;
    public float MouseSensitivity { get; set; } = 0.0045f;
    public Hud Hud { get; }

    private readonly Dictionary<int, Entity> _remoteEntities = new();
    private readonly SessionAudio _audio;
    private InputState _input;
    private bool _orbiting;

    public GameView(GameSession session, WorldRenderer renderer, Ui ui, bool isBackdrop = false)
    {
        Session = session;
        Renderer = renderer;
        Hud = new Hud(this, ui);
        if (session.World.IsAlive(session.Player))
        {
            var p = session.World.Get<Transform>(session.Player).Position;
            Camera.Yaw = session.World.Get<CharacterBody>(session.Player).Yaw;
            Camera.Target = p + new Vector3(0, 1.45f, 0);
            Camera.Position = p + new Vector3(0, 4, -8);
        }
        session.Toast += t => ui.Toasts.Show(t);
        _audio = new SessionAudio(session, Camera, isBackdrop);
    }

    /// <summary>Connects to a dedicated server: the local player becomes server-authoritative.</summary>
    public void ConnectOnline(string host, int port, string name)
    {
        Net?.Dispose();
        Net = new GameClient { PlayerName = name };
        Net.ChatReceived += (id, text) =>
        {
            if (_remoteEntities.TryGetValue(id, out var e)) Session.Bubbles.Show(e, text, Session.Time, 4f, Session.World.Get<Named>(e).Value);
            else Hud.Ui.Toasts.Show(text);
        };
        Net.Connect(host, port);
    }

    // ------------------------------------------------------------------ input
    private InputState ReadInput(Ui ui)
    {
        var i = new InputState { CameraYaw = Camera.Yaw };
        if (!InputEnabled || Paused || ui.KeyboardCaptured) return i;
        float x = 0, y = 0;
        if (Raylib.IsKeyDown(KeyboardKey.W) || Raylib.IsKeyDown(KeyboardKey.Up)) y += 1;
        if (Raylib.IsKeyDown(KeyboardKey.S) || Raylib.IsKeyDown(KeyboardKey.Down)) y -= 1;
        if (Raylib.IsKeyDown(KeyboardKey.D) || Raylib.IsKeyDown(KeyboardKey.Right)) x += 1;
        if (Raylib.IsKeyDown(KeyboardKey.A) || Raylib.IsKeyDown(KeyboardKey.Left)) x -= 1;
        // Gamepad (first pad) for couch play
        if (Raylib.IsGamepadAvailable(0))
        {
            float gx = Raylib.GetGamepadAxisMovement(0, GamepadAxis.LeftX), gy = -Raylib.GetGamepadAxisMovement(0, GamepadAxis.LeftY);
            if (MathF.Abs(gx) > 0.15f) x += gx;
            if (MathF.Abs(gy) > 0.15f) y += gy;
            float rx = Raylib.GetGamepadAxisMovement(0, GamepadAxis.RightX), ry = Raylib.GetGamepadAxisMovement(0, GamepadAxis.RightY);
            if (MathF.Abs(rx) > 0.15f || MathF.Abs(ry) > 0.15f) Camera.Rotate(-rx * 0.05f, ry * 0.03f);
            i.Jump |= Raylib.IsGamepadButtonPressed(0, GamepadButton.RightFaceDown);
            i.Interact |= Raylib.IsGamepadButtonPressed(0, GamepadButton.RightFaceLeft);
            i.Primary |= Raylib.IsGamepadButtonDown(0, GamepadButton.RightTrigger2);
            i.Sprint |= Raylib.IsGamepadButtonDown(0, GamepadButton.LeftTrigger2);
        }
        i.Move = new Vector2(x, y);
        i.Sprint |= Raylib.IsKeyDown(KeyboardKey.LeftShift);
        i.Jump |= Raylib.IsKeyPressed(KeyboardKey.Space);
        i.Interact |= Raylib.IsKeyPressed(KeyboardKey.E) || Raylib.IsKeyPressed(KeyboardKey.Enter);
        i.Primary |= Raylib.IsMouseButtonDown(MouseButton.Left) && !ui.PointerOverUi && !Session.Dialogue.Open;
        i.Secondary = Raylib.IsKeyDown(KeyboardKey.Q);
        if (!Session.Dialogue.Open)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.One)) i.CompanionCommand = (int)AiCommand.Follow;
            if (Raylib.IsKeyPressed(KeyboardKey.Two)) i.CompanionCommand = (int)AiCommand.Wait;
            if (Raylib.IsKeyPressed(KeyboardKey.Three)) i.CompanionCommand = (int)AiCommand.Help;
            if (Raylib.IsKeyPressed(KeyboardKey.Four)) i.CompanionCommand = (int)AiCommand.Fetch;
            if (Raylib.IsKeyPressed(KeyboardKey.Five)) i.CompanionCommand = (int)AiCommand.Retreat;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Z)) i.EmoteRequest = Emotes.Wave;
        if (Raylib.IsKeyPressed(KeyboardKey.X)) i.EmoteRequest = Emotes.Laugh;
        if (Raylib.IsKeyPressed(KeyboardKey.C)) i.EmoteRequest = Emotes.Cheer;
        if (Raylib.IsKeyPressed(KeyboardKey.V)) i.EmoteRequest = Emotes.Think;

        // Camera: right-drag (or middle-drag) to orbit, wheel to zoom, F for first person
        if ((Raylib.IsMouseButtonPressed(MouseButton.Right) || Raylib.IsMouseButtonPressed(MouseButton.Middle)) && !ui.PointerOverUi) _orbiting = true;
        if (!Raylib.IsMouseButtonDown(MouseButton.Right) && !Raylib.IsMouseButtonDown(MouseButton.Middle)) _orbiting = false;
        if (_orbiting)
        {
            var d = Raylib.GetMouseDelta();
            Camera.Rotate(-d.X * MouseSensitivity, d.Y * MouseSensitivity * 0.8f);
        }
        if (Raylib.IsKeyDown(KeyboardKey.Q) && !Session.Dialogue.Open) Camera.Rotate(1.6f * Raylib.GetFrameTime(), 0);
        if (!ui.PointerOverUi && ui.Wheel != 0) Camera.Zoom(ui.Wheel * 1.2f);
        if (Raylib.IsKeyPressed(KeyboardKey.F)) Camera.Mode = Camera.Mode == CameraMode.ThirdPerson ? CameraMode.FirstPerson : CameraMode.ThirdPerson;
        if (Raylib.IsKeyPressed(KeyboardKey.F3)) ShowDebug = !ShowDebug;
        return i;
    }

    // ------------------------------------------------------------------ update
    public void Update(Ui ui, float dt)
    {
        _input = ReadInput(ui);
        Session.PumpAsync();
        if (Paused) { _audio.Update(dt, paused: true); return; }

        bool online = Net is { Status: ClientStatus.Connected };
        if (online && Session.World.IsAlive(Session.Player))
        {
            ref var t = ref Session.World.Get<Transform>(Session.Player);
            ref var b = ref Session.World.Get<CharacterBody>(Session.Player);
            Net!.Tick(_input, ref t, ref b, dt, Session.Terrain, Session.Collision);
            SyncRemotes(dt);
        }
        else Net?.Poll();
        Session.Update(dt, _input, simulatePlayer: !online);

        if (Session.ShakeRequest > 0) { Camera.AddShake(Session.ShakeRequest); Session.ShakeRequest = 0; }
        if (Session.World.IsAlive(Session.Player))
        {
            var p = Session.World.Get<Transform>(Session.Player).Position;
            // Gentle auto-follow behind the player when moving and not orbiting.
            if (!_orbiting && _input.Move.Y > 0.1f && Camera.Mode == CameraMode.ThirdPerson)
            {
                float yaw = Session.World.Get<CharacterBody>(Session.Player).Yaw;
                Camera.Yaw = MathX.LerpAngle(Camera.Yaw, yaw, MathX.Damp(1.2f, dt));
            }
            Camera.Follow(p, dt, Session.Terrain, Session.Collision);
        }
        _audio.Update(dt, paused: false);
    }

    private void SyncRemotes(float dt)
    {
        foreach (var (id, rp) in Net!.Remotes)
        {
            if (id == Net.LocalId) continue;
            if (!_remoteEntities.TryGetValue(id, out var e) || !Session.World.IsAlive(e))
            {
                e = Session.SpawnCharacter(rp.Transform.Position, rp.Transform.Yaw, Looks.Random((ulong)id * 977), rp.Name, Faction.Player, isAi: false);
                _remoteEntities[id] = e;
            }
            ref var t = ref Session.World.Get<Transform>(e);
            ref var b = ref Session.World.Get<CharacterBody>(e);
            t.Position = rp.Transform.Position;
            b.Yaw = rp.Transform.Yaw;
            b.AnimSpeed01 = rp.AnimSpeed01;
            b.AnimPhase = rp.AnimPhase;
        }
        foreach (var id in _remoteEntities.Keys.ToArray())
        {
            if (Net.Remotes.ContainsKey(id)) continue;
            Session.World.Destroy(_remoteEntities[id]);
            _remoteEntities.Remove(id);
        }
    }

    // ------------------------------------------------------------------ draw
    private bool _prepared;

    private RenderOptions BuildOptions(bool postProcess)
    {
        Vector3 flashPos = default, flashDir = default;
        if (Session.World.IsAlive(Session.Player))
        {
            var p = Session.World.Get<Transform>(Session.Player).Position;
            float yaw = Session.World.Get<CharacterBody>(Session.Player).Yaw;
            flashPos = p + new Vector3(0, 1.3f, 0) + MathX.Forward(yaw) * 0.4f;
            var camFwd = Camera.Forward;
            flashDir = Vector3.Normalize(MathX.Forward(yaw) * 0.7f + new Vector3(camFwd.X, MathF.Min(camFwd.Y, 0) - 0.12f, camFwd.Z) * 0.3f);
        }
        return new RenderOptions
        {
            PostProcess = postProcess, FlashlightOn = Session.FlashlightOn, FlashlightPos = flashPos, FlashlightDir = flashDir,
            Selected = Entity.Null, Hovered = Session.InteractTarget, Wind = Session.Env.Rain > 0.2f ? 2.2f : 1f,
        };
    }

    /// <summary>Scene pass (call before BeginDrawing / outside any texture mode).</summary>
    public void RenderWorld(int width, int height, float dt)
    {
        var opt = BuildOptions(true);
        Renderer.RenderOffscreen(Session.World, Session.Terrain, Session.Env, Camera, width, height, opt, Paused ? 0 : dt);
        _prepared = true;
    }

    /// <summary>Composites the world and draws the HUD. Renders the scene first if <see cref="RenderWorld"/> wasn't called.</summary>
    public void Draw(Rectangle dest, float dt, bool postProcess = true, bool hud = true)
    {
        if (!_prepared) Renderer.RenderOffscreen(Session.World, Session.Terrain, Session.Env, Camera, (int)dest.Width, (int)dest.Height, BuildOptions(postProcess), Paused ? 0 : dt);
        _prepared = false;
        Renderer.Composite(dest, Session.Env, postProcess);
        if (hud) Hud.Draw(dest, dt);
    }

    public void Dispose()
    {
        _audio.Dispose();
        Net?.Dispose();
        Session.Dispose();
    }
}
