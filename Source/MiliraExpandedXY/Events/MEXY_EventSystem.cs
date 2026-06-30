using System;
using System.Collections.Generic;

namespace MiliraExpandedXY.Events;

public static class MEXY_EventSystem
{
    private static readonly Dictionary<Type, List<Delegate>> SubscribersByEventType = new();
    private static readonly object SyncRoot = new();

    public static void Subscribe<TEvent>(Action<TEvent> handler)
        where TEvent : struct, IMEXYEvent
    {
        if (handler == null)
        {
            return;
        }

        Type eventType = typeof(TEvent);
        lock (SyncRoot)
        {
            if (!SubscribersByEventType.TryGetValue(eventType, out List<Delegate> handlers))
            {
                handlers = new List<Delegate>(4);
                SubscribersByEventType[eventType] = handlers;
            }

            if (!handlers.Contains(handler))
            {
                handlers.Add(handler);
            }
        }
    }

    public static void Unsubscribe<TEvent>(Action<TEvent> handler)
        where TEvent : struct, IMEXYEvent
    {
        if (handler == null)
        {
            return;
        }

        Type eventType = typeof(TEvent);
        lock (SyncRoot)
        {
            if (!SubscribersByEventType.TryGetValue(eventType, out List<Delegate> handlers))
            {
                return;
            }

            handlers.Remove(handler);
            if (handlers.Count == 0)
            {
                SubscribersByEventType.Remove(eventType);
            }
        }
    }

    public static void Publish<TEvent>(TEvent evt)
        where TEvent : struct, IMEXYEvent
    {
        Type eventType = typeof(TEvent);
        Delegate[] snapshot;

        lock (SyncRoot)
        {
            if (!SubscribersByEventType.TryGetValue(eventType, out List<Delegate> handlers) || handlers.Count == 0)
            {
                return;
            }

            snapshot = handlers.ToArray();
        }

        for (int i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i] is Action<TEvent> action)
            {
                action(evt);
            }
        }
    }

    public static void ClearAll()
    {
        lock (SyncRoot)
        {
            SubscribersByEventType.Clear();
        }
    }
}
