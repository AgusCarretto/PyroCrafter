using System.Collections;
using System.Reflection;
using NUnit.Framework;
using PyroCrafter.Core;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    public sealed class PoolServiceTests
    {
        private PoolService _pool;
        private Light _prefab;

        [SetUp]
        public void SetUp()
        {
            _pool = new GameObject("Pool").AddComponent<PoolService>();
            _prefab = new GameObject("Prefab").AddComponent<Light>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_pool != null) Object.Destroy(_pool.gameObject);
            Object.Destroy(_prefab.gameObject);
        }

        [Test]
        public void Released_IsHiddenAndHandedOutAgain()
        {
            var first = _pool.Get(_prefab);
            var second = _pool.Get(_prefab);
            Assert.AreNotSame(first, second, "both in use");

            _pool.Release(_prefab, first);
            Assert.IsFalse(first.gameObject.activeSelf);
            Assert.AreSame(first, _pool.Get(_prefab));
            Assert.IsTrue(first.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Destroyed_LeavesNothingBehindForTheNextPlaySession()
        {
            _pool.Release(_prefab, _pool.Get(_prefab));
            Object.Destroy(_pool.gameObject);
            yield return null;

            // What Unity does on entering Play Mode. With Domain Reload off, its static list of pools gets that far.
            var reset = typeof(ObjectPool<>).Assembly.GetType("UnityEngine.Pool.PoolManager")
                ?.GetMethod("Reset", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assume.That(reset, Is.Not.Null, "Unity changed this internally: check it by pressing Play twice instead");
            Assert.DoesNotThrow(() => reset.Invoke(null, null));
        }
    }
}
