namespace Akamsi.AI;

public enum BtStatus : byte { Success, Failure, Running }

/// <summary>
/// Minimal allocation-free behavior tree. Nodes are built once per archetype of NPC and shared;
/// per-agent state lives in the context (<typeparamref name="TCtx"/>), so thousands of NPCs can share one tree.
/// </summary>
public abstract class BtNode<TCtx>
{
    public string Name { get; init; } = "";
    public abstract BtStatus Tick(TCtx ctx);
}

public sealed class Sequence<TCtx>(params BtNode<TCtx>[] children) : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx)
    {
        foreach (var c in children)
        {
            var s = c.Tick(ctx);
            if (s != BtStatus.Success) return s;
        }
        return BtStatus.Success;
    }
}

public sealed class Selector<TCtx>(params BtNode<TCtx>[] children) : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx)
    {
        foreach (var c in children)
        {
            var s = c.Tick(ctx);
            if (s != BtStatus.Failure) return s;
        }
        return BtStatus.Failure;
    }
}

public sealed class Condition<TCtx>(Func<TCtx, bool> predicate, string name = "") : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx) => predicate(ctx) ? BtStatus.Success : BtStatus.Failure;
}

public sealed class ActionNode<TCtx>(Func<TCtx, BtStatus> action, string name = "") : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx) => action(ctx);
}

public sealed class Inverter<TCtx>(BtNode<TCtx> child) : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx) => child.Tick(ctx) switch
    {
        BtStatus.Success => BtStatus.Failure,
        BtStatus.Failure => BtStatus.Success,
        _ => BtStatus.Running,
    };
}

public sealed class AlwaysSucceed<TCtx>(BtNode<TCtx> child) : BtNode<TCtx>
{
    public override BtStatus Tick(TCtx ctx) { child.Tick(ctx); return BtStatus.Success; }
}

public static class Bt
{
    public static Sequence<T> Seq<T>(params BtNode<T>[] c) => new(c);
    public static Selector<T> Sel<T>(params BtNode<T>[] c) => new(c);
    public static Condition<T> If<T>(Func<T, bool> p) => new(p);
    public static ActionNode<T> Do<T>(Func<T, BtStatus> a) => new(a);
}
