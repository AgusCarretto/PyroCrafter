using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PyroCrafter.Tests
{
    public sealed class QualityChoiceTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return TestScene.LoadNewGame();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GraphicsQuality.Choose(GraphicsLevel.High);
            PlayerPrefs.DeleteKey(GraphicsQuality.Key);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseMenu_ChangesTheQuality_AndNothingElse()
        {
            var view = Resources.FindObjectsOfTypeAll<QualityChoiceView>().Single(choice => choice.gameObject.scene.IsValid());
            view.transform.parent.gameObject.SetActive(true);
            yield return null;
            var (high, light) = (view.transform.Find("High").GetComponent<Button>(), view.transform.Find("Light").GetComponent<Button>());
            var (chosen, other) = (high.image.color, light.image.color);
            Assert.AreNotEqual(chosen, other);
            var camera = Camera.main;
            var lights = Object.FindObjectsByType<Light>().Count(lamp => lamp.isActiveAndEnabled);
            var volumes = Object.FindObjectsByType<Volume>().Count(volume => volume.isActiveAndEnabled);

            foreach (var (button, name) in new[] { (light, "Integrated"), (high, "PC"), (light, "Integrated") })
            {
                button.onClick.Invoke();
                // Drawn a few times: any error in the console fails the test.
                for (var i = 0; i < 5; i++) yield return null;
                Assert.AreEqual(name, QualitySettings.names[QualitySettings.GetQualityLevel()]);
                Assert.AreSame(QualitySettings.renderPipeline, GraphicsSettings.currentRenderPipeline);
                Assert.AreEqual((chosen, other), button == high ? (high.image.color, light.image.color) : (light.image.color, high.image.color));
                Assert.AreSame(camera, Camera.main);
                Assert.IsTrue(camera.isActiveAndEnabled);
                Assert.AreEqual(lights, Object.FindObjectsByType<Light>().Count(lamp => lamp.isActiveAndEnabled));
                Assert.AreEqual(volumes, Object.FindObjectsByType<Volume>().Count(volume => volume.isActiveAndEnabled));
            }

            Assert.AreEqual(GraphicsLevel.Light, GraphicsQuality.Chosen);
        }
    }
}
