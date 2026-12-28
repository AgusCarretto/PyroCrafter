using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Marks a struct as publishable through <see cref="EventBus"/>.</summary>
    public interface IGameEvent { }

    /// <summary>
    /// Typed global events. Lets areas (NPC, UI, Economy...) react to each other without references.
    /// Subscribe in OnEnable and unsubscribe in OnDisable.
    /// </summary>
    [NoAutoStaticsCleanup] // Clear() does it: handlers go away, but the list of channels must survive.
    public static class EventBus
    {
        private static readonly List<Action> ChannelResets = new();

        public static void Subscribe<T>(Action<T> handler) where T : struct, IGameEvent =>
            Channel<T>.Handlers += handler;

        public static void Unsubscribe<T>(Action<T> handler) where T : struct, IGameEvent =>
            Channel<T>.Handlers -= handler;

        public static void Publish<T>(T gameEvent) where T : struct, IGameEvent =>
            Channel<T>.Handlers?.Invoke(gameEvent);

        // Domain Reload is off, so leaked handlers would otherwise survive into the next Play session.
        // It lives here because Unity ignores this attribute inside generic classes.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            foreach (var reset in ChannelResets) reset();
        }

        [NoAutoStaticsCleanup]
        private static class Channel<T> where T : struct, IGameEvent
        {
            public static Action<T> Handlers;

            static Channel() => ChannelResets.Add(() => Handlers = null);
        }
    }
}
