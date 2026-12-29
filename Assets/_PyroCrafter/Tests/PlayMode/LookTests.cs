using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.UI;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PyroCrafter.Tests
{
    /// <summary>What only decorates: it must clean up after itself, and what it says must fit.</summary>
    public sealed class LookTests
    {
        private static readonly Vector3 Yard = new(0f, 0.03f, -7f);

        private Workbench _bench;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestScene.LoadNewGame();
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _bench = new Workbench();
        }

        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator ScorchMarks_StayOnTheGround_UpToALimit_AndFadeAway()
        {
            var aftermath = Object.FindAnyObjectByType<YardAftermath>();
            var recipe = _bench.Craft(1).Recipe;
            EventBus.Publish(new FireworkTested(recipe, Yard + Vector3.up * 3f));
            EventBus.Publish(new FireworkTested(recipe, Yard, BurstPlace.InHand));
            Assert.AreEqual(0, Marks(aftermath), "in the air and in the hand");

            EventBus.Publish(new FireworkTested(recipe, Yard));
            Assert.AreEqual(1, Marks(aftermath));
            var mark = aftermath.GetComponentsInChildren<MeshRenderer>().Single().transform.position;
            Assert.AreEqual(0f, Vector3.Distance(mark, new Vector3(Yard.x, mark.y, Yard.z)), 0.01f);
            Assert.Less(mark.y, 0.05f, "lying on the ground");
            AllocationAssert.UpdateIsFree(aftermath);

            for (var i = 0; i < 40; i++) EventBus.Publish(new FireworkTested(recipe, Yard + Vector3.right * (i * 0.1f)));
            Assert.AreEqual(14, Marks(aftermath), "the oldest ones are reused");

            Time.timeScale = 30f;
            yield return new WaitForSeconds(24f);
            Assert.AreEqual(0, Marks(aftermath), "gone by themselves");
        }

        [UnityTest]
        public IEnumerator Prompt_ShowsOneChipPerKey_AndHintsWithoutAny()
        {
            // Nothing else may change it meanwhile.
            Object.FindAnyObjectByType<PlayerInteractor>().enabled = false;
            yield return null;
            var separator = InteractionPromptChanged.Separator;
            EventBus.Publish(new InteractionPromptChanged($"[E / Clic] Soltar fosforito{separator}[F] Encender{separator}[Clic der.] Lanzar"));
            CollectionAssert.AreEqual(new[] { "E / Clic", "Soltar fosforito", "F", "Encender", "Clic der.", "Lanzar" }, ChipTexts());

            EventBus.Publish(new InteractionPromptChanged("Falta la mecha"));
            CollectionAssert.AreEqual(new[] { "Falta la mecha" }, ChipTexts());

            EventBus.Publish(new InteractionPromptChanged("Se desbloquea con Fosforito doble  [Tab]"));
            CollectionAssert.AreEqual(new[] { "Tab", "Se desbloquea con Fosforito doble" }, ChipTexts());

            EventBus.Publish(new InteractionPromptChanged(string.Empty));
            CollectionAssert.IsEmpty(ChipTexts());
        }

        [UnityTest]
        public IEnumerator SaleToast_SaysHowMuch_AndLeaves()
        {
            EventBus.Publish(new SaleCompleted(_bench.Craft(1).Recipe, 12));
            StringAssert.Contains("+$12,00", GameObject.Find("Sale Toast").GetComponentInChildren<TMP_Text>().text);
            yield return new WaitForSeconds(2.2f);
            Assert.IsNull(GameObject.Find("Sale Toast"));
        }

        [UnityTest]
        public IEnumerator ScreenShade_ComesAndGoes_EvenWhilePaused()
        {
            var shade = GameObject.Find("Screen Shade").GetComponent<UnityEngine.UI.Image>();
            Assert.IsFalse(shade.enabled);
            Time.timeScale = 0f;
            EventBus.Publish(new ModalToggled(true));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0.55f, shade.color.a, 0.01f);
            EventBus.Publish(new ModalToggled(false));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(shade.enabled);
        }

        [UnityTest]
        public IEnumerator Texts_FitWhereTheyAreShown()
        {
            Object.FindAnyObjectByType<DayNightCycleManager>().SkipToNight();
            EventBus.Publish(new ShopToggled(true));
            yield return new WaitForSeconds(0.4f);
            // The pack that needs a skill is the longest: it also says that it is locked.
            var labels = GameObject.Find("Restock Shop").GetComponentsInChildren<TMP_Text>()
                .Concat(new[] { "Clock", "Wallet", "Progress" }.SelectMany(name => GameObject.Find(name).GetComponentsInChildren<TMP_Text>()));
            foreach (var label in labels)
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, $"'{label.text}' does not fit");
        }

        [UnityTest]
        public IEnumerator FixedPieces_AreDrawnTogether_AndWhateverMovesIsNot()
        {
            yield return null;
            foreach (var name in new[] { "Grass", "Wall Right", "Desk Top", "Counter Top", "Street" })
                Assert.IsTrue(GameObject.Find(name).GetComponent<MeshRenderer>().isPartOfStaticBatch, name);

            var moving = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(piece => piece.isPartOfStaticBatch
                && (piece.GetComponentInParent<Rigidbody>(true) || piece.GetComponentInParent<AssemblyStation>(true)
                    || piece.GetComponentInParent<StandShelf>(true) || piece.GetComponentInParent<PedestrianAgent>(true)
                    || piece.GetComponentInParent<SellerAgent>(true) || piece.GetComponentInParent<PlayerInteractor>(true)));
            CollectionAssert.IsEmpty(moving.Select(piece => piece.name));
        }

        // Otherwise the graphics card paints the whole lawn first, and then everything that covers it.
        [UnityTest]
        public IEnumerator Ground_IsDrawnAfterWhatStandsOnIt()
        {
            yield return null;
            var ground = new[] { "Yard Ground", "Grass", "Far Grass" }.Select(name => GameObject.Find(name).GetComponent<MeshRenderer>()).ToArray();
            var highest = Object.FindObjectsByType<MeshRenderer>().Except(ground).Max(piece => piece.sortingOrder);
            foreach (var layer in ground)
            {
                Assert.Greater(layer.sortingOrder, highest, layer.name);
                highest = layer.sortingOrder;
            }
        }

        [UnityTest]
        public IEnumerator Hud_IsNotRedrawn_WhileNothingChanges()
        {
            Object.FindAnyObjectByType<DayNightCycleManager>().enabled = false;
            yield return new WaitForSeconds(0.5f);
            var redrawn = new List<string>();
            foreach (var graphic in GameObject.Find("HUD").GetComponentsInChildren<UnityEngine.UI.Graphic>())
            {
                graphic.RegisterDirtyVerticesCallback(() => redrawn.Add(graphic.name));
                graphic.RegisterDirtyLayoutCallback(() => redrawn.Add(graphic.name));
            }

            for (var i = 0; i < 30; i++) yield return null;
            CollectionAssert.IsEmpty(redrawn.Distinct());
        }

        private static int Marks(YardAftermath aftermath) => aftermath.GetComponentsInChildren<MeshRenderer>().Length;

        private static string[] ChipTexts() => Object.FindObjectsByType<PromptChip>()
            .OrderBy(chip => chip.transform.GetSiblingIndex())
            .SelectMany(chip => chip.GetComponentsInChildren<TMP_Text>()).Select(label => label.text).ToArray();
    }
}
