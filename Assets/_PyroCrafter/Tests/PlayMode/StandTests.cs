using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>Runs the stand in the real street: the walk, the alert, the sale, the waiting and the night.</summary>
    public sealed class StandTests
    {
        private const float Speed = 4f;

        private StandController _stand;
        private PedestrianAgent _pedestrian;
        private GameObject _body;
        private DayNightCycleManager _cycle;
        private GameSession _session;
        private FireworkItem _firework;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync("Neighborhood");
            yield return null;
            _stand = Object.FindAnyObjectByType<StandController>();
            _pedestrian = Object.FindAnyObjectByType<PedestrianAgent>();
            _body = _pedestrian.transform.Find("Body").gameObject;
            _cycle = Object.FindAnyObjectByType<DayNightCycleManager>();
            _session = Object.FindAnyObjectByType<GameSession>();
            Time.timeScale = Speed;
        }

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator Customer_WalksToTheCounter_ThenRingsAndTheAlertShows()
        {
            Assert.IsFalse(_body.activeSelf, "nobody at the start");
            Assert.IsNull(Alert);

            yield return WaitUntil(() => _body.activeSelf, 7f, "someone sets off");
            Assert.IsTrue(_pedestrian.GetComponent<NavMeshAgent>().isOnNavMesh);
            Assert.IsFalse(_stand.HasCustomer, "still walking");
            Assert.IsNull(Alert, "still walking");

            yield return WaitForCustomer();
            Assert.Less(Vector3.Distance(_pedestrian.transform.position, _stand.transform.position), 1.6f);
            var bell = Object.FindAnyObjectByType<AudioService>().ClipOf(SoundId.StandBell);
            Assert.IsTrue(Object.FindObjectsByType<AudioSource>().Any(source => source.clip == bell), "bell");

            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual("¡Hay gente en el puesto!", Alert.GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(1f, Alert.GetComponent<CanvasGroup>().alpha, 0.01f);
            Assert.AreEqual(1f, Alert.transform.localScale.x, 0.01f);
            Assert.Less(Vector3.Angle(_pedestrian.transform.forward, Vector3.back), 5f, "faces the counter");
        }

        [UnityTest]
        public IEnumerator Selling_NeedsApproval_ThenPays_UsesTheItem_AndTheCustomerLeaves()
        {
            Craft(doses: 1);
            yield return WaitForCustomer();

            Assert.IsFalse(_stand.Interact(_firework));
            StringAssert.Contains("patio", GameObject.Find("Notice").GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(0, _session.Wallet.Money);
            Assert.IsTrue(_stand.HasCustomer);

            EventBus.Publish(new FireworkTested(_firework.Recipe, Vector3.zero));
            Assert.IsTrue(_stand.Interact(_firework));
            Assert.AreEqual(5, _session.Wallet.Money);
            StringAssert.Contains("$5", GameObject.Find("Wallet").GetComponentInChildren<TMP_Text>().text);
            var till = Object.FindAnyObjectByType<AudioService>().ClipOf(SoundId.CashIn);
            Assert.IsTrue(Object.FindObjectsByType<AudioSource>().Any(source => source.clip == till), "till");

            yield return new WaitForSeconds(1f);
            Assert.IsTrue(_firework == null, "handed over");
            Assert.IsNull(Alert);
            Assert.IsTrue(_body.activeSelf, "walks away instead of vanishing");
            yield return WaitUntil(() => !_body.activeSelf, 15f, "leaves the street");
            yield return WaitForCustomer();
        }

        [UnityTest]
        public IEnumerator WaitingCustomer_IsServedDirectly_LikeAtTheCounter()
        {
            Craft(doses: 1);
            var customer = _pedestrian.GetComponent<IInteractable>();
            Assert.IsNotNull(customer, "the customer can be used");
            yield return WaitForCustomer();

            foreach (var held in new ICarryable[] { null, _firework })
            {
                Assert.AreEqual(_stand.GetInteraction(held).Kind, customer.GetInteraction(held).Kind);
                Assert.AreEqual(_stand.GetInteraction(held).Label, customer.GetInteraction(held).Label);
            }

            Assert.IsFalse(customer.Interact(_firework), "not approved yet");
            StringAssert.Contains("patio", GameObject.Find("Notice").GetComponentInChildren<TMP_Text>().text);
            Assert.AreEqual(0, _session.Wallet.Money);

            EventBus.Publish(new FireworkTested(_firework.Recipe, Vector3.zero));
            Assert.IsTrue(customer.Interact(_firework));
            Assert.AreEqual(5, _session.Wallet.Money);

            Assert.AreEqual(InteractionKind.None, customer.GetInteraction(_firework).Kind, "already leaving");
            Assert.IsFalse(customer.Interact(_firework));
            Assert.AreEqual(5, _session.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator Customer_CanBeAimedAtFromBehindTheCounter_OnlyWhileWaiting()
        {
            var prompt = string.Empty;
            Action<InteractionPromptChanged> onPrompt = change => prompt = change.Text;
            EventBus.Subscribe(onPrompt);
            try
            {
                yield return WaitUntil(() => _body.activeSelf, 7f, "someone sets off");
                yield return PlayerView.LookFrom(Chest + new Vector3(0f, 0.3f, -2f), Chest);
                Assert.IsEmpty(prompt, "on the way");

                yield return WaitForCustomer();
                var eye = new Vector3(_stand.transform.position.x, 1.62f, Chest.z - 2.7f);
                yield return PlayerView.LookFrom(eye, Chest);
                StringAssert.Contains("fosforito aprobado", prompt);

                _stand.EndVisit();
                PlayerView.LookAt(Chest);
                yield return null;
                yield return null;
                Assert.IsEmpty(prompt, "leaving");
            }
            finally
            {
                EventBus.Unsubscribe(onPrompt);
            }
        }

        [UnityTest]
        public IEnumerator Unattended_TheCustomerLeavesAfterFortyFiveSeconds()
        {
            yield return WaitForCustomer();
            var arrivedAt = Time.time;
            yield return WaitUntil(() => !_stand.HasCustomer, 50f, "gives up");
            Assert.AreEqual(45f, Time.time - arrivedAt, 1f);
            yield return WaitUntil(() => !_body.activeSelf, 15f, "leaves the street");
            Assert.IsNull(Alert);
            Assert.AreEqual(0, _session.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator Nightfall_SendsTheCustomerHome_AndNobodyComesUntilMorning([Values] bool isWaiting)
        {
            if (isWaiting) yield return WaitForCustomer();
            else yield return WaitUntil(() => _body.activeSelf, 7f, "someone sets off");

            _cycle.SkipToNight();
            Assert.IsFalse(_stand.HasCustomer);
            yield return WaitUntil(() => !_body.activeSelf, 25f, "leaves the street");

            // Well past the pause between two customers.
            for (var until = Time.time + 25f; Time.time < until;)
            {
                yield return null;
                Assert.IsFalse(_body.activeSelf, "a customer at night");
            }

            _cycle.SleepUntilMorning();
            yield return WaitForCustomer();
        }

        [UnityTest]
        public IEnumerator WaitingAndAiming_DoNotAllocatePerFrame()
        {
            Craft(doses: 1);
            yield return WaitUntil(() => _body.activeSelf, 7f, "someone sets off");
            AllocationAssert.UpdateIsFree(_pedestrian);
            yield return WaitForCustomer();
            AllocationAssert.UpdateIsFree(_pedestrian);
            AllocationAssert.UpdateIsFree(_stand);
            AllocationAssert.IsFree(() => _stand.GetInteraction(_firework), "aiming at the counter");
            var customer = _pedestrian.GetComponent<IInteractable>();
            AllocationAssert.IsFree(() => customer.GetInteraction(_firework), "aiming at the customer");
        }

        private Vector3 Chest => _pedestrian.transform.position + Vector3.up * 1.2f;

        // Inactive objects are not found, so null means it is hidden.
        private static GameObject Alert => GameObject.Find("Stand Alert");

        private IEnumerator WaitForCustomer() => WaitUntil(() => _stand.HasCustomer, 35f, "a customer arrives");

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            var giveUpAt = Time.time + seconds;
            while (!condition() && Time.time < giveUpAt) yield return null;
            Assert.IsTrue(condition(), what);
        }

        private void Craft(int doses)
        {
            var parts = Object.FindObjectsByType<CraftPart>();
            var station = Object.FindAnyObjectByType<AssemblyStation>();
            var hand = new GameObject("Hand").transform;
            Use(parts.Single(p => p.Component is ShellSO));
            station.Interact(null);
            for (var i = 0; i < doses; i++) Use(parts.Single(p => p.Component is ChemicalSO));
            station.Interact(null);
            Use(parts.Single(p => p.Component is FuseSO));
            _firework = Object.FindAnyObjectByType<FireworkItem>();
            _firework.Grab(hand);

            void Use(CraftPart part)
            {
                part.Grab(hand);
                station.Interact(part);
            }
        }
    }
}
