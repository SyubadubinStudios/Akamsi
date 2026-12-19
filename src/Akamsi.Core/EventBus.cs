namespace Akamsi.Core;

/// <summary>
/// Typed, single-threaded publish/subscribe bus for gameplay events (quests, AI perception, UI toasts).
/// Events are value types; handlers are stored per event type, so publishing does not box.
/// </summary>
public sealed class EventBus
{
    private readonly Dictionary<Type, object> _handlers = new();

    public void Subscribe<T>(Action<T> handler) where T : struct
    {
        if (_handlers.TryGetValue(typeof(T), out object? existing))
            _handlers[typeof(T)] = (Action<T>)existing + handler;
        else
            _handlers[typeof(T)] = handler;
    }

    public void Unsubscribe<T>(Action<T> handler) where T : struct
    {
        if (!_handlers.TryGetValue(typeof(T), out object? existing)) return;
        var updated = (Action<T>?)existing - handler;
        if (updated is null) _handlers.Remove(typeof(T));
        else _handlers[typeof(T)] = updated;
    }

    public void Publish<T>(in T evt) where T : struct
    {
        if (_handlers.TryGetValue(typeof(T), out object? h)) ((Action<T>)h)(evt);
    }

    public void Clear() => _handlers.Clear();
}
