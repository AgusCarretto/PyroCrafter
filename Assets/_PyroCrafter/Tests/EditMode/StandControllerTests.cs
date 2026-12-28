using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>The rules of the stand: who gets served, what may be sold, and for how long a customer waits.</summary>
    public sealed class StandControllerTests
    {
        private const float Patience = 45f;

        private readonly List<Object> _created = new();
        private readonly List<string> _notices = new();
        private readonly List<bool> _waiting = new();
        private readonly List<SaleCompleted> _sales = new();
        private GameTextSO _texts;
        private GameSession _session;
        private StandController _stand;
        private ShellSO _shell;
        private ChemicalSO _powder;
        private FuseSO _fuse;
        private int _visitsEnded;

        [SetUp]
        public void SetUp()
        {
            _notices.Clear();
            _waiting.Clear();
            _sales.Clear();
            _visitsEnded = 0;

            _texts = Asset<GameTextSO>();
            _shell = Asset<ShellSO>(("id", "shell"), ("value", 3), ("maxDoses", 3));
            _powder = Asset<ChemicalSO>(("id", "powder"), ("value", 2));
            _fuse = Asset<FuseSO>(("id", "fuse"));
            _session = Scene<GameSession>(("progressionConfig", Asset<ProgressionConfigSO>()));
            _stand = Scene<StandController>(("texts", _texts), ("session", _session),
                ("config", Asset<StandConfigSO>(("patienceSeconds", Patience))));
            _stand.VisitEnded += () => _visitsEnded++;

            EventBus.Subscribe<NoticeRaised>(OnNotice);
            EventBus.Subscribe<CustomerWaitingChanged>(OnWaiting);
            EventBus.Subscribe<SaleCompleted>(_sales.Add);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            EventBus.Unsubscribe<CustomerWaitingChanged>(OnWaiting);
            EventBus.Unsubscribe<SaleCompleted>(_sales.Add);
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void ApprovedRecipe_IsPaidAtItsPrice_AndEndsTheVisit()
        {
            _session.Products.RecordTest(Recipe(2));
            _stand.WelcomeCustomer();

            Assert.IsTrue(_stand.TrySell(Recipe(2)));
            Assert.AreEqual(7, _session.Wallet.Money, "cardboard 3 + two measures of 2");
            Assert.AreEqual(7, _sales.Single().Price);
            Assert.AreEqual(4, _session.Progression.Xp, "a quarter of 14, rounded");
            Assert.IsFalse(_stand.HasCustomer);
            Assert.AreEqual(1, _visitsEnded);
            Assert.AreEqual(new[] { true, false }, _waiting);
        }

        [TestCase(1, MixValidity.Valid)]
        [TestCase(0, MixValidity.Empty)]
        [TestCase(4, MixValidity.Overloaded)]
        public void UnapprovedFirework_IsRejected_AndThePlayerIsToldToTestIt(int doses, MixValidity validity)
        {
            var firework = Firework(doses);
            Assert.AreEqual(validity, firework.Recipe.Validity);
            // A failed test must not open a way around the rule.
            if (validity != MixValidity.Valid) _session.Products.RecordTest(firework.Recipe);
            _stand.WelcomeCustomer();

            Assert.IsFalse(_stand.Interact(firework), "the player keeps it");
            Assert.AreEqual(0, _session.Wallet.Money);
            Assert.IsEmpty(_sales);
            Assert.IsTrue(_stand.HasCustomer, "the customer keeps waiting");
            // The same words for all three, so an empty tube does not give itself away.
            Assert.AreEqual(_texts.NotApprovedNotice, _notices.Single());
        }

        [Test]
        public void ApprovingOneAmount_DoesNotAllowSellingAnother()
        {
            _session.Products.RecordTest(Recipe(1));
            _stand.WelcomeCustomer();
            Assert.IsFalse(_stand.TrySell(Recipe(2)));
            Assert.AreEqual(0, _session.Wallet.Money);
        }

        [Test]
        public void WithoutACustomer_NothingIsSold()
        {
            _session.Products.RecordTest(Recipe(1));
            Assert.IsFalse(_stand.TrySell(Recipe(1)));

            _stand.WelcomeCustomer();
            _stand.TrySell(Recipe(1));
            Assert.IsFalse(_stand.TrySell(Recipe(1)), "one unit per customer");
            Assert.AreEqual(5, _session.Wallet.Money);
        }

        [Test]
        public void Customer_GivesUpAfterFortyFiveSeconds()
        {
            _stand.WelcomeCustomer();
            _stand.Tick(Patience - 0.1f);
            Assert.IsTrue(_stand.HasCustomer);

            _stand.Tick(0.2f);
            Assert.IsFalse(_stand.HasCustomer);
            Assert.AreEqual(1, _visitsEnded);
            Assert.AreEqual(new[] { true, false }, _waiting);
        }

        [Test]
        public void EveryCustomer_StartsWithFullPatience()
        {
            _stand.WelcomeCustomer();
            _stand.Tick(Patience - 1f);
            _stand.EndVisit();
            _stand.WelcomeCustomer();
            _stand.Tick(Patience - 1f);
            Assert.IsTrue(_stand.HasCustomer);
        }

        [Test]
        public void EndingAVisitTwice_IsAnnouncedOnce()
        {
            _stand.WelcomeCustomer();
            _stand.EndVisit();
            _stand.EndVisit();
            Assert.AreEqual(1, _visitsEnded);
            Assert.AreEqual(new[] { true, false }, _waiting);
        }

        [Test]
        public void ByHand_TheStandOffersToSellOnlyWithACustomerAndAFirework()
        {
            var firework = Firework(1);
            Assert.AreEqual(InteractionKind.None, _stand.GetInteraction(firework).Kind, "so it can rest on the counter");
            _stand.WelcomeCustomer();
            Assert.AreEqual(InteractionKind.Tap, _stand.GetInteraction(firework).Kind);
            Assert.AreEqual(InteractionKind.Blocked, _stand.GetInteraction(null).Kind);
        }

        [Test]
        public void AnotherOperator_CanTakeOver_UnderTheSameRules()
        {
            var seller = new AutomaticOperator { Product = Recipe(1) };
            _stand.Operator = seller;
            _stand.WelcomeCustomer();

            _stand.Tick(1f);
            Assert.AreEqual(0, _session.Wallet.Money, "not even an employee sells what was never approved");

            _session.Products.RecordTest(Recipe(1));
            _stand.Tick(1f);
            Assert.AreEqual(5, _session.Wallet.Money);
            Assert.AreEqual(InteractionKind.None, _stand.GetInteraction(Firework(1)).Kind, "the operator decides");

            _stand.Operator = null;
            Assert.IsInstanceOf<ManualStandOperator>(_stand.Operator, "without an employee, the player serves");
        }

        [Test]
        public void Seller_WithoutShelves_ChargesNothing_AndThePlayerStillServes()
        {
            _session.Products.RecordTest(Recipe(1));
            var seller = new AutomatedStandOperator(_stand, _texts, serviceSeconds: 2f);
            _stand.Operator = seller;
            _stand.WelcomeCustomer();
            _stand.Tick(10f);
            Assert.AreEqual(0, _session.Wallet.Money);
            Assert.AreEqual(0f, seller.Progress);
            Assert.IsTrue(_stand.HasCustomer);
            Assert.AreEqual(InteractionKind.Tap, _stand.GetInteraction(Firework(1)).Kind);
            Assert.IsFalse(_stand.Interact(Firework(2)));
            Assert.AreEqual(_texts.NotApprovedNotice, _notices.Single(), "the same rules as without a seller");
        }

        // An operator with rules of its own.
        private sealed class AutomaticOperator : IStandOperator
        {
            public FireworkRecipe Product;

            public void Attend(StandController stand, float deltaTime) => stand.TrySell(Product);
            public Interaction GetInteraction(StandController stand, ICarryable heldItem) => Interaction.None;
            public bool Interact(StandController stand, ICarryable heldItem) => false;
        }

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);

        private void OnWaiting(CustomerWaitingChanged change) => _waiting.Add(change.IsWaiting);

        private FireworkRecipe Recipe(int doses) =>
            new(_shell, doses == 0 ? new ChemicalDose[0] : new[] { new ChemicalDose(_powder, doses) }, _fuse);

        private FireworkItem Firework(int doses)
        {
            var body = new GameObject("Firework", typeof(BoxCollider));
            _created.Add(body);
            var firework = body.AddComponent<FireworkItem>();
            Fill(firework, ("texts", _texts));
            firework.Initialize(Recipe(doses), ProductStatus.Untested, null);
            return firework;
        }

        private T Asset<T>(params (string, object)[] fields) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            Fill(asset, fields);
            return asset;
        }

        private T Scene<T>(params (string, object)[] fields) where T : Component
        {
            var host = new GameObject(typeof(T).Name);
            _created.Add(host);
            var component = host.AddComponent<T>();
            Fill(component, fields);
            return component;
        }

        private static void Fill(Object target, params (string name, object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = so.FindProperty(name);
                switch (value)
                {
                    case int number: property.intValue = number; break;
                    case float number: property.floatValue = number; break;
                    case string text: property.stringValue = text; break;
                    default: property.objectReferenceValue = (Object)value; break;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
