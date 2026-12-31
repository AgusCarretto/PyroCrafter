using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.NPC;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace PyroCrafter.Tests
{
    /// <summary>Rockets and volcanoes grow with what they have inside: on the bench, finished, in the hand and wherever they are put.</summary>
    public sealed class ShapeTests
    {
        private static readonly Vector3 Yard = new(0f, 0.05f, -8f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Workbench _rockets;
        private Workbench _volcanoes;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestScene.LoadNewGame();
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            var desk = new Workbench();
            desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets", "rockets_whistle", "rockets_rain", "fountains", "quick_hands", "shelves");
            _rockets = new Workbench(ShellKind.Rocket);
            _volcanoes = new Workbench(ShellKind.Fountain);
        }

        [UnityTest]
        public IEnumerator EachRocket_IsBiggerThanTheOneBefore_AndHasItsOwnPieces()
        {
            // Every version from its smallest to its biggest: A, B and C.
            var sizes = new[] { new[] { "P" }, new[] { "PPPRRR" }, new[] { "PS" }, new[] { "PPPRRS" }, new[] { "P", "P" }, new[] { "PPPRRR", "PPPAAA" } }.Select(mix =>
            {
                var rocket = Craft(_rockets, mix);
                var box = rocket.GetComponent<BoxCollider>().size;
                var drawn = Bounds(rocket);
                Assert.AreEqual(box.y, drawn.size.y, 0.006f, "as tall as what is touched");
                Assert.LessOrEqual(drawn.size.x, box.x + 0.006f);
                Assert.AreEqual(rocket.Recipe.HasWhistle, Has(rocket, "Whistle"));
                Assert.AreEqual(mix.Length > 1 ? "Great" : rocket.Recipe.HasWhistle ? "Round" : "Simple", Piece(rocket, "Nose").Cast<Transform>().Single(nose => nose.gameObject.activeSelf).name);
                Assert.AreEqual(mix.Length, new[] { "Band 1", "Band 2" }.Count(band => Has(rocket, band)));
                Assert.Greater(Piece(rocket, "Band 1").GetComponent<Renderer>().bounds.size.y, 0.03f, "a wide band");
                var size = (box.y, Piece(rocket, "Tube").GetComponent<Renderer>().bounds.size.x, Piece(rocket, "Stick").GetComponent<Renderer>().bounds.size.y);
                Object.DestroyImmediate(rocket.gameObject);
                return size;
            }).ToArray();
            for (var i = 1; i < sizes.Length; i++)
                Assert.IsTrue(sizes[i].Item1 > sizes[i - 1].Item1 && sizes[i].Item2 > sizes[i - 1].Item2 && sizes[i].Item3 > sizes[i - 1].Item3, $"{i}: {sizes[i - 1]} {sizes[i]}");
            Assert.Greater(sizes[0].Item1, 0.3f);
            Assert.Less(sizes[^1].Item1, 0.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Volcano_GetsAThickLayerPerMeasure_InItsColor()
        {
            var (height, width) = (0f, 0f);
            foreach (var mix in new[] { "P", "PP", "PPR", "PPRA", "PPRAA" })
            {
                var volcano = Craft(_volcanoes, mix);
                var box = volcano.GetComponent<BoxCollider>().size;
                var layers = Layers(volcano.transform);
                Assert.AreEqual(mix.Length, layers.Length);
                foreach (var layer in layers) Assert.Greater(layer.bounds.size.y, 0.025f);
                Assert.Greater(box.y, height + 0.02f);
                Assert.Greater(box.x, width + 0.01f);
                (height, width) = (box.y, box.x);
                Assert.AreEqual(box.y, Bounds(volcano).size.y, 0.004f);
                if (mix == "PPRAA")
                {
                    // Powder at the bottom, and then the pigments.
                    var paints = layers.Select(PaintOf).ToArray();
                    Assert.IsTrue(paints.Take(2).All(paint => paint.r > paint.b * 2f && paint.g > paint.b * 2f), "golden");
                    Assert.AreEqual((1, 2), (paints.Count(paint => paint.r > 3f * paint.g), paints.Count(paint => paint.b > 2f * paint.r)));
                }

                Object.DestroyImmediate(volcano.gameObject);
            }

            Assert.Greater(height, 0.2f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Benches_ShowEachPieceAsItGoesIn()
        {
            var open = _rockets.Station.transform.Find("Work/Open Tube");
            _rockets.Load("P");
            var (tall, mound) = (Top(open), open.Find("Mouth/Powder").position.y);
            Assert.IsFalse(open.Find("Whistle").gameObject.activeSelf);
            Assert.Greater(PaintOf(open.Find("Band 1").GetComponent<Renderer>()).b, 0.8f, "white without pigments");
            _rockets.Use(_rockets.Additive("pigment_red"));
            Assert.Less(PaintOf(open.Find("Band 1").GetComponent<Renderer>()).b, 0.3f, "red at once");
            _rockets.Use(_rockets.Additive("whistle_mix"));
            Assert.IsTrue(open.Find("Whistle").gameObject.activeSelf);
            _rockets.Use(_rockets.Separator);
            Assert.IsFalse(open.Find("Band 2").gameObject.activeSelf, "nothing in it yet");
            _rockets.Use(_rockets.Jar);
            _rockets.Use(_rockets.Additive("pigment_blue"));
            Assert.Greater(PaintOf(open.Find("Band 2").GetComponent<Renderer>()).b, 0.8f);
            Assert.Greater(Top(open), tall + 0.03f);
            Assert.Greater(open.Find("Mouth/Powder").position.y, mound + 0.03f, "the powder goes up with the edge");
            _rockets.Station.Interact(null);
            _rockets.Use(_rockets.Stick);
            var guided = _rockets.Station.transform.Find("Work/Rocket").GetComponent<BoxCollider>().size.y;
            var before = Object.FindObjectsByType<FireworkItem>();
            _rockets.Use(_rockets.Fuse);
            var rocket = Object.FindObjectsByType<FireworkItem>().Except(before).Single();
            Assert.AreEqual(guided, rocket.GetComponent<BoxCollider>().size.y, 0.0001f, "it comes out as it was seen");

            var cone = _volcanoes.Station.transform.Find("Work/Open Cone");
            _volcanoes.Load("P");
            for (var measures = 2; measures <= 5; measures++)
            {
                tall = Top(cone);
                _volcanoes.Use(measures % 2 == 0 ? _volcanoes.Additive("pigment_green") : _volcanoes.Jar);
                Assert.AreEqual(measures, Layers(cone).Length);
                Assert.Greater(Top(cone), tall + 0.02f);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator BigOnes_FitOnTheShelves_InTheStand_AndInTheHand()
        {
            var shelf = Object.FindAnyObjectByType<StandShelves>().Shelves[0];
            var shown = new List<FireworkItem>();
            for (var i = 0; i < shelf.SpotCount; i++)
            {
                var item = i % 2 == 0 ? Craft(_rockets, "PPPRRS", "PPPAAA") : Craft(_volcanoes, "PPRAA");
                _rockets.Session.Products.RecordTest(item.Recipe);
                Assert.IsTrue(shelf.TryPut(item, i));
                shown.Add(item);
            }

            yield return new WaitForSeconds(0.2f);
            Fits.WithoutTouching(shown);

            // The stick, and not the tube, is what goes into the stand.
            var stand = Object.FindAnyObjectByType<LaunchStand>();
            foreach (var mix in new[] { new[] { "P" }, new[] { "PPPRRR", "PPPAAA" } })
            {
                var rocket = Craft(_rockets, mix);
                Assert.IsTrue(stand.TryPut(rocket));
                yield return null;
                var stick = Piece(rocket, "Stick").position - stand.transform.position;
                Assert.Less(new Vector2(stick.x, stick.z).magnitude, 0.001f);
                var top = stand.transform.Find("Tube").GetComponent<Renderer>().bounds.max.y;
                Assert.Greater(rocket.FuseTip.position.y, top, "the cord hangs over the tube");
                Assert.Less(Piece(rocket, "Stick").GetComponent<Renderer>().bounds.min.y, top - 0.08f);
                Object.DestroyImmediate(rocket.gameObject);
            }

            // Three in the hand, one behind the other, and none in front of the cross.
            _rockets.Unlock("carry_more", "carry_three");
            var player = Object.FindAnyObjectByType<PlayerInteractor>();
            var view = Camera.main;
            var held = new[] { Craft(_volcanoes, "PPRAA"), Craft(_volcanoes, "PPRAA"), Craft(_volcanoes, "PPRAA") };
            foreach (var item in held) Assert.IsTrue(player.TryHold(item));
            yield return null;
            for (var i = 0; i < held.Length; i++)
            {
                Assert.Greater(view.transform.InverseTransformPoint(held[i].transform.position).x - held[i].Width / 2f, 0.02f);
                for (var j = i + 1; j < held.Length; j++)
                    Assert.Greater(Vector3.Distance(held[i].transform.position, held[j].transform.position), held[i].Width - 0.002f, "one inside another");
            }
        }

        [UnityTest]
        public IEnumerator Jet_ComesOutOfTheNozzle_AndNothingFloatsOrSinks([Values("P", "PPRAA")] string mix)
        {
            var volcano = Craft(_volcanoes, mix);
            volcano.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            var drawn = Bounds(volcano);
            Assert.IsTrue(Physics.Raycast(drawn.center, Vector3.down, out var ground, 1f, 1 << 0, QueryTriggerInteraction.Ignore));
            Assert.AreEqual(ground.point.y, drawn.min.y, 0.004f);
            volcano.Ignite();
            var effect = Object.FindAnyObjectByType<PyroEffect>();
            var jet = effect.transform.Find("Jet").GetComponent<ParticleSystem>();
            for (var until = Time.time + 6f; !jet.isEmitting && Time.time < until;) yield return null;
            var nozzle = Piece(volcano, "Crater/Nozzle").GetComponent<Renderer>().bounds;
            Assert.AreEqual(nozzle.max.y, jet.transform.position.y, 0.002f, "from its edge");
            Assert.That(jet.shape.radius, Is.InRange(0.3f * nozzle.extents.x, nozzle.extents.x), "as wide as it");
        }

        [UnityTest]
        public IEnumerator JustMade_TheyStayStandingWhereTheyWereLeft()
        {
            // One right after the other, and the last one with nobody after it.
            var made = new[] { "P", "PPRAA" }.Select(mix => Craft(_volcanoes, mix))
                .Concat(new[] { new[] { "PR" }, new[] { "PRS" }, new[] { "PR", "PA" }, new[] { "PPPRRR" }, new[] { "PPRRS" } }.Select(mix => Craft(_rockets, mix))).ToArray();
            var spots = made.Select(item => item.transform.position).ToArray();
            yield return new WaitForSeconds(1f);
            for (var i = 0; i < made.Length; i++)
            {
                Assert.Less(Vector3.Distance(spots[i], made[i].transform.position), 0.02f, made[i].DisplayName);
                Assert.Greater(made[i].transform.up.y, 0.99f, made[i].DisplayName);
            }
        }

        private static FireworkItem Craft(Workbench bench, params string[] mix)
        {
            bench.Refill();
            return bench.Craft(mix);
        }

        private static Transform Piece(FireworkItem item, string path) => item.transform.Find("Body/" + path);

        private static bool Has(FireworkItem item, string path) => Piece(item, path).gameObject.activeInHierarchy;

        private static float Top(Transform piece) => piece.GetComponent<BoxCollider>().size.y;

        // From the bottom up.
        private static Renderer[] Layers(Transform root) => root.GetComponentsInChildren<Renderer>(true)
            .Where(piece => piece.name.StartsWith("Tier ") && piece.gameObject.activeSelf).OrderBy(piece => piece.transform.localPosition.y).ToArray();

        private static Color PaintOf(Renderer piece)
        {
            if (!piece.HasPropertyBlock()) return piece.sharedMaterial.GetColor(BaseColor);
            var paint = new MaterialPropertyBlock();
            piece.GetPropertyBlock(paint);
            return paint.GetColor(BaseColor);
        }

        // Of its casing: the cord hangs from it.
        private static Bounds Bounds(FireworkItem item) => Fits.BoundsOf(item.transform.Find("Body").GetComponentsInChildren<Renderer>());
    }

    internal static class Fits
    {
        public static Bounds BoundsOf(IEnumerable<Renderer> pieces) => pieces.Where(piece => piece.enabled).Select(piece => piece.bounds)
            .Aggregate((all, next) => { all.Encapsulate(next); return all; });

        /// <summary>What is seen of each one, and not only what is touched, keeps clear of the others and of the boards.</summary>
        public static void WithoutTouching(IReadOnlyList<FireworkItem> items)
        {
            Physics.SyncTransforms();
            var drawn = items.Select(item => BoundsOf(item.GetComponentsInChildren<Renderer>())).ToArray();
            for (var i = 0; i < drawn.Length; i++)
            {
                for (var j = i + 1; j < drawn.Length; j++) Assert.IsFalse(drawn[i].Intersects(drawn[j]), $"{items[i].DisplayName} and {items[j].DisplayName}");
                // Raised a little: it is resting on the board below.
                var hits = Physics.OverlapBox(drawn[i].center + Vector3.up * 0.01f, drawn[i].extents - Vector3.one * 0.005f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(piece => piece.GetComponentInParent<FireworkItem>() != items[i]);
                CollectionAssert.IsEmpty(hits.Select(piece => piece.name), items[i].DisplayName);
            }
        }
    }
}
