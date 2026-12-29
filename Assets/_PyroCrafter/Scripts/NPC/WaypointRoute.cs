using System.Collections.Generic;
using UnityEngine;

namespace PyroCrafter.NPC
{
    /// <summary>
    /// Ways through the house for the staff. Each waypoint hangs from the one before it, all from a single one,
    /// so there is only one way between any two. It has nothing to do with the NavMesh, which is just for the customers.
    /// </summary>
    public static class WaypointRoute
    {
        /// <param name="route">Emptied, and filled with every waypoint on the way, both ends included.</param>
        public static void Find(Transform from, Transform to, List<Transform> route)
        {
            route.Clear();
            var meeting = from;
            // IsChildOf is also true for the waypoint itself.
            while (!to.IsChildOf(meeting))
            {
                route.Add(meeting);
                meeting = meeting.parent;
            }

            route.Add(meeting);
            var down = route.Count;
            for (var waypoint = to; waypoint != meeting; waypoint = waypoint.parent) route.Insert(down, waypoint);
        }
    }
}
