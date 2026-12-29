using System;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>A waypoint to stand on, and what is within reach from it.</summary>
    public readonly struct Stop
    {
        public readonly Transform Waypoint;
        public readonly Vector3 Point;

        public Stop(Transform waypoint, Vector3 point) => (Waypoint, Point) = (waypoint, point);
    }

    /// <summary>
    /// One kind of errand: what is waiting to be carried and where it goes. Everything here is asked again every frame,
    /// so it must not allocate.
    /// </summary>
    public interface IHaulLine
    {
        /// <returns>The next thing to fetch, or null. Never something that anyone is holding.</returns>
        ICarryable FindNext(out Stop stop);

        /// <returns>False if there is nowhere to leave it right now.</returns>
        bool TryFindPlace(ICarryable item, out Stop stop);

        /// <summary>Leaves it at the place just found.</summary>
        /// <returns>False if they still have it, and it goes somewhere else now.</returns>
        bool TryPut(ICarryable item);
    }

    /// <summary>
    /// The rules of the one who carries things around: one at a time, and the first errands go before the rest.
    /// Nothing is ever reserved. The plan is made anew every frame from what is really there, so if the player
    /// takes something first, there is simply something else to do.
    /// </summary>
    public sealed class LogisticsWork
    {
        private readonly Transform _hands;
        private readonly IHaulLine[] _lines;
        // Of what they carry, or of what they are after.
        private IHaulLine _line;
        private (ICarryable, ICarryable, bool) _announced;

        /// <summary>What they carry or look for is no longer the same, or they were paused.</summary>
        public event Action Changed;

        /// <param name="lines">From the most to the least urgent.</param>
        public LogisticsWork(Transform hands, params IHaulLine[] lines) => (_hands, _lines) = (hands, lines);

        public ICarryable Carried { get; private set; }

        /// <summary>What they are going for. Null once they have it.</summary>
        public ICarryable Target { get; private set; }

        /// <summary>Paused, they still finish with what they carry: the player may need it.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>False if there is nothing to do, or nowhere to leave what they carry.</summary>
        public bool HasStop { get; private set; }

        public Stop Stop { get; private set; }

        /// <summary>Decides where to go now.</summary>
        public void Plan()
        {
            Target = null;
            HasStop = false;
            Stop = default;
            if (Carried != null)
            {
                HasStop = _line.TryFindPlace(Carried, out var place);
                Stop = place;
            }
            else if (!IsPaused)
            {
                foreach (var line in _lines)
                {
                    Target = line.FindNext(out var stop);
                    if (Target == null) continue;
                    (_line, HasStop, Stop) = (line, true, stop);
                    break;
                }
            }

            Announce();
        }

        /// <summary>To be called at the stop, right after planning: picks up what is there, or leaves what they carry.</summary>
        public void Reach()
        {
            if (!HasStop) return;
            if (Carried != null)
            {
                if (_line.TryPut(Carried)) Carried = null;
            }
            else
            {
                Target.Grab(_hands);
                Carried = Target;
            }

            Plan();
        }

        public void TogglePause() => SetPaused(!IsPaused);

        public void SetPaused(bool isPaused)
        {
            IsPaused = isPaused;
            Plan();
        }

        private void Announce()
        {
            if (ReferenceEquals(Carried, _announced.Item1) && ReferenceEquals(Target, _announced.Item2) && IsPaused == _announced.Item3) return;
            _announced = (Carried, Target, IsPaused);
            Changed?.Invoke();
        }
    }
}
