using System.Numerics;
using System.Runtime.CompilerServices;
using Akamsi.Engine.World;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Akamsi.Physics;

/// <summary>
/// Rigid-body simulation for dynamic props (footballs, thrown cilok, debris). Characters stay kinematic
/// (see CharacterMotor) and interact with bodies through <see cref="PushFromCharacter"/>.
/// Runs at a fixed 60 Hz step with an accumulator, so results do not depend on frame rate.
/// </summary>
public sealed class PhysicsWorld : IDisposable
{
    public const float FixedStep = 1f / 60f;
    private readonly BufferPool _pool = new();
    private readonly Simulation _sim;
    private readonly ThreadDispatcher? _dispatcher;
    private readonly List<(BodyHandle Handle, float Radius)> _bodies = [];
    private float _accumulator;

    public int BodyCount => _bodies.Count;
    public int StaticCount => _sim.Statics.Count;

    public PhysicsWorld(bool multithreaded = false)
    {
        _sim = Simulation.Create(_pool, new NarrowPhase(), new PoseIntegrator(), new SolveDescription(6, 1));
        if (multithreaded) _dispatcher = new ThreadDispatcher(Math.Max(1, Environment.ProcessorCount / 2));
    }

    /// <summary>Builds static geometry: a (double-sided) terrain mesh at <paramref name="terrainStep"/> resolution plus obstacle boxes/cylinders.</summary>
    public void BuildStatic(Terrain terrain, CollisionWorld collision, int terrainStep = 2)
    {
        int step = Math.Max(1, terrainStep);
        int cells = (terrain.Size - 1) / step;
        int triCount = cells * cells * 4;
        _pool.Take<Triangle>(triCount, out var tris);
        float half = terrain.HalfExtent;
        int t = 0;
        for (int z = 0; z < cells; z++)
        for (int x = 0; x < cells; x++)
        {
            float x0 = x * step * terrain.CellSize - half, x1 = (x + 1) * step * terrain.CellSize - half;
            float z0 = z * step * terrain.CellSize - half, z1 = (z + 1) * step * terrain.CellSize - half;
            Vector3 a = new(x0, terrain.HeightAt(x0, z0), z0);
            Vector3 b = new(x1, terrain.HeightAt(x1, z0), z0);
            Vector3 c = new(x0, terrain.HeightAt(x0, z1), z1);
            Vector3 d = new(x1, terrain.HeightAt(x1, z1), z1);
            tris[t++] = new Triangle(a, c, b);
            tris[t++] = new Triangle(b, c, d);
            tris[t++] = new Triangle(a, b, c); // reversed winding: collide from both sides
            tris[t++] = new Triangle(b, d, c);
        }
        var mesh = new Mesh(tris, Vector3.One, _pool);
        _sim.Statics.Add(new StaticDescription(Vector3.Zero, _sim.Shapes.Add(mesh)));

        foreach (var o in collision.Obstacles.Where(o => o.Ring is null)) // polygon footprints are not needed by the ball physics
        {
            var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, o.Yaw);
            TypedIndex shape = o.Circle
                ? _sim.Shapes.Add(new Cylinder(o.HalfExtents.X, o.HalfExtents.Y * 2))
                : _sim.Shapes.Add(new Box(MathF.Max(0.05f, o.HalfExtents.X * 2), MathF.Max(0.05f, o.HalfExtents.Y * 2), MathF.Max(0.05f, o.HalfExtents.Z * 2)));
            _sim.Statics.Add(new StaticDescription(new RigidPose(o.Center, orientation), shape));
        }
    }

    public int AddBall(Vector3 position, float radius, float mass)
    {
        var sphere = new Sphere(radius);
        var inertia = sphere.ComputeInertia(mass);
        var handle = _sim.Bodies.Add(BodyDescription.CreateDynamic(position, inertia, new CollidableDescription(_sim.Shapes.Add(sphere), 0.1f), 0.01f));
        _bodies.Add((handle, radius));
        return _bodies.Count - 1;
    }

    public void GetPose(int body, out Vector3 position, out Quaternion orientation)
    {
        var r = _sim.Bodies.GetBodyReference(_bodies[body].Handle);
        position = r.Pose.Position;
        orientation = r.Pose.Orientation;
    }

    public Vector3 GetVelocity(int body) => _sim.Bodies.GetBodyReference(_bodies[body].Handle).Velocity.Linear;

    public void SetPose(int body, Vector3 position, Vector3 velocity)
    {
        var r = _sim.Bodies.GetBodyReference(_bodies[body].Handle);
        r.Pose.Position = position;
        r.Velocity.Linear = velocity;
        r.Velocity.Angular = Vector3.Zero;
        r.Awake = true;
    }

    public void ApplyImpulse(int body, Vector3 impulse)
    {
        var r = _sim.Bodies.GetBodyReference(_bodies[body].Handle);
        r.Awake = true;
        r.ApplyLinearImpulse(impulse);
    }

    /// <summary>Kicks bodies overlapping a moving character (football dribbling, bumping props).</summary>
    public int PushFromCharacter(Vector3 feet, Vector3 velocity, float radius, float kickStrength = 1f)
    {
        int touched = -1;
        for (int i = 0; i < _bodies.Count; i++)
        {
            var r = _sim.Bodies.GetBodyReference(_bodies[i].Handle);
            Vector3 d = r.Pose.Position - (feet + new Vector3(0, _bodies[i].Radius, 0));
            d.Y = 0;
            float reach = radius + _bodies[i].Radius + 0.05f;
            float dist = d.Length();
            if (dist > reach || dist < 1e-4f) continue;
            Vector3 n = d / dist;
            float approach = MathF.Max(0, Vector3.Dot(velocity, n));
            Vector3 impulse = n * (0.6f + approach * 0.9f * kickStrength) + new Vector3(0, 0.25f + approach * 0.12f, 0);
            r.Awake = true;
            r.ApplyLinearImpulse(impulse * (1f / r.LocalInertia.InverseMass));
            r.Pose.Position += n * (reach - dist);
            touched = i;
        }
        return touched;
    }

    public void Update(float dt)
    {
        _accumulator += MathF.Min(dt, 0.1f);
        while (_accumulator >= FixedStep)
        {
            _sim.Timestep(FixedStep, _dispatcher);
            _accumulator -= FixedStep;
        }
    }

    public void Dispose()
    {
        _sim.Dispose();
        _dispatcher?.Dispose();
        _pool.Clear();
    }

    private struct NarrowPhase : INarrowPhaseCallbacks
    {
        public void Initialize(Simulation simulation) { }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin)
            => a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
            pairMaterial.FrictionCoefficient = 0.6f;
            pairMaterial.MaximumRecoveryVelocity = 2f;
            pairMaterial.SpringSettings = new SpringSettings(30, 1);
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold) => true;

        public void Dispose() { }
    }

    private struct PoseIntegrator : IPoseIntegratorCallbacks
    {
        public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;
        public readonly bool AllowSubstepsForUnconstrainedBodies => false;
        public readonly bool IntegrateVelocityForKinematics => false;
        public void Initialize(Simulation simulation) { }
        public void PrepareForIntegration(float dt) { }

        public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation, BodyInertiaWide localInertia, Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
        {
            velocity.Linear.Y -= new Vector<float>(Akamsi.Engine.Gameplay.CharacterMotor.Gravity * 0.6f) * dt;
            // Mild rolling drag so balls come to rest on grass
            var damp = Vector<float>.One - dt * new Vector<float>(0.45f);
            velocity.Linear.X *= damp;
            velocity.Linear.Z *= damp;
            velocity.Angular.X *= damp;
            velocity.Angular.Y *= damp;
            velocity.Angular.Z *= damp;
        }
    }
}
