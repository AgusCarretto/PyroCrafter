using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class GraphicsQualityTests
    {
        private string _prefix;
        private int _level;

        [SetUp]
        public void SetUp()
        {
            (_prefix, _level) = (GraphicsQuality.Prefix, QualitySettings.GetQualityLevel());
            GraphicsQuality.Prefix = "EditModeTests.Graphics.";
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
            GraphicsQuality.Prefix = _prefix;
            QualitySettings.SetQualityLevel(_level, true);
        }

        [Test]
        public void EachLevel_IsInTheProject_WithItsOwnRenderer()
        {
            var assets = new[] { GraphicsLevel.High, GraphicsLevel.Light }.Select(level =>
            {
                var index = System.Array.IndexOf(QualitySettings.names, GraphicsQuality.NameOf(level));
                Assert.GreaterOrEqual(index, 0, GraphicsQuality.NameOf(level));
                return QualitySettings.GetRenderPipelineAssetAt(index);
            }).ToArray();
            CollectionAssert.AllItemsAreNotNull(assets);
            CollectionAssert.AllItemsAreUnique(assets);
        }

        [Test]
        public void Choice_IsAppliedAndRemembered_AndTheBestOneIsTheDefault()
        {
            Assert.AreEqual(GraphicsLevel.High, GraphicsQuality.Chosen);
            GraphicsQuality.Choose(GraphicsLevel.Light);
            Assert.AreEqual((GraphicsLevel.Light, "Integrated"), (GraphicsQuality.Chosen, NameNow));

            // Like opening the game again: the project starts with the other one.
            QualitySettings.SetQualityLevel(System.Array.IndexOf(QualitySettings.names, "PC"), true);
            GraphicsQuality.Apply();
            Assert.AreEqual("Integrated", NameNow);
            GraphicsQuality.Choose(GraphicsLevel.High);
            Assert.AreEqual("PC", NameNow);

            PlayerPrefs.SetString(GraphicsQuality.Key, "a level that is gone");
            GraphicsQuality.Apply();
            Assert.AreEqual("PC", NameNow);
        }

        private static string NameNow => QualitySettings.names[QualitySettings.GetQualityLevel()];
    }
}
