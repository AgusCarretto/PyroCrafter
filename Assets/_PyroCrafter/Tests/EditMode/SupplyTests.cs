using System.Collections.Generic;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Workshop;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    /// <summary>Finite materials, the boxes that refill them, and the shop that sells them.</summary>
    public sealed class SupplyTests
    {
        private readonly List<Object> _created = new();
        private readonly List<OrderPlaced> _orders = new();
        private readonly List<string> _notices = new();
        private ShellSO _cardboard;
        private ChemicalSO _powder;
        private FuseSO _fuse;
        private SupplyPackSO _cardboardPack, _powderPack, _fusePack;
        private GameSession _session;
        private SupplyShop _shop;
        private GameTextSO _texts;
        private ShopConfigSO _config;

        private SupplyStock Stock => _session.Stock;

        [SetUp]
        public void SetUp()
        {
            _orders.Clear();
            _notices.Clear();
            _cardboard = Component<ShellSO>("cardboard", 10);
            _powder = Component<ChemicalSO>("powder", 20);
            _fuse = Component<FuseSO>("fuse", 10);
            _cardboardPack = Pack(_cardboard, 10, 10);
            _powderPack = Pack(_powder, 20, 10);
            _fusePack = Pack(_fuse, 10, 5);
            _texts = Asset<GameTextSO>();

            var config = _config = Asset<ShopConfigSO>();
            var so = new SerializedObject(config);
            var packs = new[] { _cardboardPack, _powderPack, _fusePack };
            so.FindProperty("packs").arraySize = packs.Length;
            so.FindProperty("emergencyPack").arraySize = packs.Length;
            for (var i = 0; i < packs.Length; i++)
            {
                so.FindProperty("packs").GetArrayElementAtIndex(i).objectReferenceValue = packs[i];
                Write(so.FindProperty("emergencyPack").GetArrayElementAtIndex(i), packs[i].Contents.Component, 2);
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            _session = Scene<GameSession>();
            so = new SerializedObject(_session);
            so.FindProperty("progressionConfig").objectReferenceValue = Asset<ProgressionConfigSO>();
            so.FindProperty("skillTree").objectReferenceValue = Asset<SkillTreeSO>();
            so.ApplyModifiedPropertiesWithoutUndo();
            _shop = Scene<SupplyShop>();
            so = new SerializedObject(_shop);
            so.FindProperty("texts").objectReferenceValue = _texts;
            so.FindProperty("session").objectReferenceValue = _session;
            so.FindProperty("config").objectReferenceValue = config;
            so.FindProperty("delivery").objectReferenceValue = Scene<DeliveryPoint>();
            so.ApplyModifiedPropertiesWithoutUndo();

            EventBus.Subscribe<OrderPlaced>(_orders.Add);
            EventBus.Subscribe<NoticeRaised>(OnNotice);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<OrderPlaced>(_orders.Add);
            EventBus.Unsubscribe<NoticeRaised>(OnNotice);
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void Stock_StartsFull_AndRunsOut()
        {
            Assert.AreEqual(10, Stock.UnitsOf(_cardboard));
            for (var i = 0; i < 10; i++) Assert.IsTrue(Stock.TryTake(_cardboard));
            Assert.AreEqual(0, Stock.UnitsOf(_cardboard));
            Assert.IsFalse(Stock.TryTake(_cardboard), "nothing left");
            Assert.AreEqual(0, Stock.UnitsOf(_cardboard));
            Assert.AreEqual(20, Stock.UnitsOf(_powder), "each material on its own");
        }

        [Test]
        public void Box_FillsUpToCapacity_AndKeepsTheRest()
        {
            Take(_powder, 5);
            var batch = new SupplyBatch(_powder, 20);
            Assert.AreEqual(RefillResult.Refilled, batch.RefillInto(Stock, _powder));
            Assert.AreEqual(20, Stock.UnitsOf(_powder));
            Assert.AreEqual(15, batch.Units);

            Assert.AreEqual(RefillResult.AlreadyFull, batch.RefillInto(Stock, _powder));
            Assert.AreEqual(15, batch.Units);
        }

        [Test]
        public void Box_IsUsedUp_WhenEverythingFits()
        {
            Take(_fuse, 8);
            var batch = new SupplyBatch(_fuse, 3);
            batch.RefillInto(Stock, _fuse);
            Assert.AreEqual(5, Stock.UnitsOf(_fuse));
            Assert.AreEqual(0, batch.Units);
        }

        [Test]
        public void Box_OfAnotherMaterial_ChangesNothing()
        {
            Take(_powder, 5);
            Take(_fuse, 5);
            var batch = new SupplyBatch(_fuse, 10);
            Assert.AreEqual(RefillResult.WrongSupply, batch.RefillInto(Stock, _powder));
            Assert.AreEqual(15, Stock.UnitsOf(_powder));
            Assert.AreEqual(5, Stock.UnitsOf(_fuse));
            Assert.AreEqual(10, batch.Units);
        }

        [Test]
        public void Buying_TakesTheMoney_AndOrdersThePack()
        {
            _session.Wallet.AddMoney(12);
            Assert.IsTrue(_shop.TryBuy(_powderPack));
            Assert.AreEqual(2, _session.Wallet.Money);
            Assert.AreEqual(_powder, _orders[0].Items[0].Component);
            Assert.AreEqual(20, _orders[0].Items[0].Units);
        }

        [Test]
        public void Buying_WithoutEnoughMoney_IsRefused()
        {
            _session.Wallet.AddMoney(9);
            Assert.IsFalse(_shop.TryBuy(_cardboardPack));
            Assert.AreEqual(9, _session.Wallet.Money);
            Assert.IsEmpty(_orders);
            CollectionAssert.AreEqual(new[] { _texts.NotEnoughMoneyNotice }, _notices);
        }

        [Test]
        public void EmergencyPack_NeedsAnEmptyMaterialThatCannotBeAfforded()
        {
            Assert.IsFalse(_shop.IsEmergencyPackAvailable, "poor but stocked");
            Take(_cardboard, 9);
            Assert.IsFalse(_shop.IsEmergencyPackAvailable, "one left");
            Take(_cardboard, 1);
            Assert.IsTrue(_shop.IsEmergencyPackAvailable);

            // Enough for the cheapest pack, but that one is fuses and what is missing is cardboard.
            _session.Wallet.AddMoney(5);
            Assert.IsTrue(_shop.IsEmergencyPackAvailable, "would be stuck otherwise");

            _session.Wallet.AddMoney(5);
            Assert.IsFalse(_shop.IsEmergencyPackAvailable, "can pay for it");
            Assert.IsFalse(_shop.TryClaimEmergencyPack());
            Assert.IsEmpty(_orders);
        }

        [Test]
        public void EmergencyPack_IsFree_AndBringsALittleOfEverything()
        {
            Take(_powder, 20);
            Assert.IsTrue(_shop.TryClaimEmergencyPack());
            Assert.AreEqual(0, _session.Wallet.Money);
            Assert.AreEqual(3, _orders[0].Items.Count);
            foreach (var item in _orders[0].Items) Assert.AreEqual(2, item.Units);
        }

        [Test]
        public void Separators_AreSoldOnlyAfterTheirSkill_AndNeverCauseAnEmergency()
        {
            var skill = Asset<SkillNodeSO>();
            TestAssets.Write(skill, ("id", "double"), ("displayName", "Fosforito doble"), ("cost", 1));
            var separator = Component<SeparatorSO>("separator", 10);
            TestAssets.Write(separator, ("requiredSkill", skill));
            var pack = Pack(separator, 10, 5);
            var so = new SerializedObject(_config);
            so.FindProperty("packs").arraySize++;
            so.FindProperty("packs").GetArrayElementAtIndex(3).objectReferenceValue = pack;
            so.ApplyModifiedPropertiesWithoutUndo();

            Take(separator, 10);
            Assert.IsFalse(_shop.IsEmergencyPackAvailable, "single fireworks can still be made");

            _session.Wallet.AddMoney(5);
            Assert.IsFalse(_shop.TryBuy(pack));
            Assert.AreEqual(5, _session.Wallet.Money);
            StringAssert.Contains("Fosforito doble", _notices[^1]);

            _session.Progression.AddXp(100);
            Assert.IsTrue(_session.Skills.TryUnlock(skill));
            Assert.IsTrue(_shop.TryBuy(pack));
            Assert.AreEqual(0, _session.Wallet.Money);
            Assert.AreEqual(separator, _orders[0].Items[0].Component);
        }

        [Test]
        public void ProjectPacks_LeaveAProfit_OnEveryGoodFosforito()
        {
            var config = AssetDatabase.LoadAssetAtPath<ShopConfigSO>("Assets/_PyroCrafter/Data/Config/ShopConfig.asset");
            ShellSO shell = null;
            ChemicalSO powder = null;
            FuseSO fuse = null;
            foreach (var item in config.EmergencyPack)
                switch (item.Component)
                {
                    case ShellSO s: shell = s; break;
                    case ChemicalSO c: powder = c; break;
                    case FuseSO f: fuse = f; break;
                }

            float CostOf(CraftComponentSO component)
            {
                foreach (var pack in config.Packs)
                    if (pack.Contents.Component == component) return pack.Price / (float)pack.Contents.Units;
                throw new AssertionException($"nobody sells {component.name}");
            }

            var (shellCost, doseCost, fuseCost) = (CostOf(shell), CostOf(powder), CostOf(fuse));
            for (var doses = 1; doses <= shell.MaxDoses; doses++)
            {
                var recipe = new FireworkRecipe(shell, new[] { new ChemicalDose(powder, doses) }, fuse);
                Assert.Greater(recipe.SalePrice, 2f * (shellCost + doses * doseCost + fuseCost), $"{doses} doses");
            }
        }

        private void Take(CraftComponentSO component, int units)
        {
            for (var i = 0; i < units; i++) Stock.TryTake(component);
        }

        private void OnNotice(NoticeRaised notice) => _notices.Add(notice.Text);

        private SupplyPackSO Pack(CraftComponentSO component, int units, int price)
        {
            var pack = Asset<SupplyPackSO>();
            var so = new SerializedObject(pack);
            Write(so.FindProperty("contents"), component, units);
            so.FindProperty("price").intValue = price;
            so.ApplyModifiedPropertiesWithoutUndo();
            return pack;
        }

        private static void Write(SerializedProperty amount, CraftComponentSO component, int units)
        {
            amount.FindPropertyRelative("component").objectReferenceValue = component;
            amount.FindPropertyRelative("units").intValue = units;
        }

        private T Component<T>(string id, int capacity) where T : CraftComponentSO
        {
            var asset = Asset<T>();
            var so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("stockCapacity").intValue = capacity;
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            return asset;
        }

        private T Scene<T>() where T : Component
        {
            var host = new GameObject(typeof(T).Name);
            _created.Add(host);
            return host.AddComponent<T>();
        }
    }
}
