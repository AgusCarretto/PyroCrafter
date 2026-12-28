using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace PyroCrafter.Tests
{
    internal static class AllocationAssert
    {
        /// <summary>Fails if the per-frame work of a component leaves garbage behind.</summary>
        public static void UpdateIsFree(MonoBehaviour behaviour)
        {
            var method = behaviour.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            IsFree((Action)Delegate.CreateDelegate(typeof(Action), behaviour, method), behaviour.GetType().Name);
        }

        public static void IsFree(Action action, string what)
        {
            // The first call may allocate things that are only created once.
            action();
            Assert.That(() => action(), Is.Not.AllocatingGCMemory(), what);
        }
    }
}
