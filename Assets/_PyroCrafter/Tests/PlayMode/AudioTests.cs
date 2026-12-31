using System.Collections;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Data;
using PyroCrafter.NPC;
using PyroCrafter.UI;
using PyroCrafter.Workshop;
using PyroCrafter.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PyroCrafter.Tests
{
    public sealed class AudioTests
    {
        private static readonly Vector3 Yard = new(0f, 0.05f, -8f);

        private static readonly char[] Digits = "_0123456789".ToCharArray();

        private AudioService _sounds;

        [UnitySetUp]
        public IEnumerator OpenNeighborhood()
        {
            yield return TestScene.LoadNewGame();
            yield return null;
            Object.FindAnyObjectByType<PedestrianAgent>().enabled = false;
            _sounds = Object.FindAnyObjectByType<AudioService>();
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        [UnityTest]
        public IEnumerator ManyAtOnce_AreKeptUnderALimit_AndTheOldestGivesWay()
        {
            for (var i = 0; i < 16; i++)
            {
                _sounds.PlayOnce(SoundId.Pop, Yard);
                yield return new WaitForSecondsRealtime(0.03f);
            }

            Assert.LessOrEqual(Playing(SoundId.Pop), 6);
            foreach (SoundId sound in System.Enum.GetValues(typeof(SoundId)))
                for (var i = 0; i < 6; i++) _sounds.PlayOnce(sound, Yard);
            Assert.LessOrEqual(_sounds.VoiceCount, 24);
            Assert.LessOrEqual(Sources().Count(source => source.isPlaying), 24);
        }

        [UnityTest]
        public IEnumerator Sounds_HaveAPlace_FadeWithDistance_AndNeverRepeatExactly()
        {
            for (var i = 0; i < 4; i++) _sounds.PlayLoop(SoundId.PutOnWood, Yard);
            yield return null;
            var sources = Sources();
            Assert.AreEqual(4, sources.Length);
            Assert.AreEqual(4, sources.Select(source => source.pitch).Distinct().Count());
            foreach (var source in sources)
            {
                Assert.That(source.pitch, Is.InRange(0.94f, 1.06f));
                Assert.AreEqual(1f, source.spatialBlend);
                Assert.AreEqual(AudioRolloffMode.Custom, source.rolloffMode);
                var fall = source.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
                Assert.Greater(fall.Evaluate(4f / source.maxDistance), 2f * fall.Evaluate(20f / source.maxDistance), "closer is louder");
                Assert.AreEqual(0f, fall.Evaluate(1f), 0.001f);
                Assert.IsTrue(source.TryGetComponent<AudioLowPassFilter>(out _), "and duller from afar");
            }
        }

        [UnityTest]
        public IEnumerator Explosions_AreHeardFromFarAway_AndNeverTheSameVersionTwice()
        {
            var last = string.Empty;
            for (var i = 0; i < 12; i++)
            {
                var burst = _sounds.PlayHeld(SoundId.Burst, Yard);
                Assert.AreNotEqual(last, burst.clip.name);
                last = burst.clip.name;
                Assert.AreEqual(AudioRolloffMode.Logarithmic, burst.rolloffMode);
                Assert.Greater(burst.maxDistance, 100f);
                Assert.Greater(burst.minDistance, 5f);
                Assert.IsTrue(burst.TryGetComponent<AudioLowPassFilter>(out _), "duller from afar");
                _sounds.StopLoop(burst);
            }

            yield return null;
            Assert.IsEmpty(Sources(), "all of them back in their own pool");
        }

        [UnityTest]
        public IEnumerator TheYard_IsMuffledFromInside_ButNotWhatIsInTheRoom()
        {
            var player = Object.FindAnyObjectByType<FirstPersonController>().GetComponent<CharacterController>();
            foreach (var (place, isInside) in new[] { (new Vector3(0f, 0.1f, 0f), true), (new Vector3(0f, 0.1f, -8f), false), (new Vector3(-5.5f, 0.1f, 0.5f), true) })
            {
                player.enabled = false;
                player.transform.position = place;
                player.enabled = true;
                yield return null;
                yield return null;
                Assert.AreEqual(isInside, _sounds.IsInside, $"{place}");
            }

            var (outside, inside) = (_sounds.PlayHeld(SoundId.Burst, Yard), _sounds.PlayHeld(SoundId.PutOnWood, new Vector3(0f, 1f, 1f)));
            Assert.AreEqual(("Outdoors", "Indoors"), (outside.outputAudioMixerGroup.name, inside.outputAudioMixerGroup.name));
            var mixer = outside.outputAudioMixerGroup.audioMixer;
            Assert.IsNotNull(mixer.FindSnapshot("Inside"));
            Assert.IsNotNull(mixer.FindSnapshot("Outside"));
            AllocationAssert.UpdateIsFree(_sounds);
        }

        [UnityTest]
        public IEnumerator AFountain_SoundsAsStrongAsItLooks()
        {
            var desk = new Workbench();
            desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "fountains");
            var cone = new Workbench(ShellKind.Fountain).Craft("PPV");
            cone.PlaceOn(Yard, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            cone.Ignite();
            var volumes = new System.Collections.Generic.List<float>();
            for (var until = Time.time + 12f; cone != null && Time.time < until;)
            {
                var jet = Sources().FirstOrDefault(source => source.isPlaying && source.clip == _sounds.ClipOf(SoundId.Fountain));
                if (jet != null) volumes.Add(jet.volume);
                yield return null;
            }

            Assert.Greater(volumes.Count, 60);
            var best = volumes.IndexOf(volumes.Max());
            Assert.That(best / (float)volumes.Count, Is.InRange(0.25f, 0.8f), "at its best in the middle");
            Assert.Less(volumes[2], volumes[best] * 0.6f, "it wakes up");
            Assert.Less(volumes[^1], volumes[best] * 0.4f, "and dies down");
            yield return null;
            Assert.IsFalse(Sources().Any(source => source.isPlaying && source.clip == _sounds.ClipOf(SoundId.Fountain)), "over when it is over");
        }

        [UnityTest]
        public IEnumerator Ambience_GoesFromBirdsToCrickets()
        {
            var ambience = Object.FindAnyObjectByType<NeighborhoodAmbience>();
            var (day, night) = (ambience.transform.Find("Day").GetComponent<AudioSource>(), ambience.transform.Find("Night").GetComponent<AudioSource>());
            Assert.AreEqual(1f, ambience.DayShare);
            Assert.IsTrue(day.isPlaying && day.loop && !night.isPlaying);
            Assert.AreEqual(0f, day.spatialBlend, "all around");

            Object.FindAnyObjectByType<DayNightCycleManager>().SkipToNight();
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(ambience.DayShare, Is.InRange(0.1f, 0.95f), "little by little");
            Assert.IsTrue(day.isPlaying && night.isPlaying);
            for (var until = Time.unscaledTime + 8f; ambience.DayShare > 0f && Time.unscaledTime < until;) yield return null;
            Assert.IsTrue(night.isPlaying && !day.isPlaying);
            AllocationAssert.UpdateIsFree(ambience);
        }

        [UnityTest]
        public IEnumerator PauseMenu_HasThreeSliders_ThatAreHeardAndRemembered()
        {
            VolumeSettings.Set(VolumeChannel.Effects, 1f);
            var loop = _sounds.PlayLoop(SoundId.FuseHiss, Yard, 0.5f);
            var before = loop.volume;
            Assert.Greater(before, 0f);
            var day = Object.FindAnyObjectByType<NeighborhoodAmbience>().transform.Find("Day").GetComponent<AudioSource>();
            var views = Resources.FindObjectsOfTypeAll<VolumeSliderView>().Where(view => view.gameObject.scene.IsValid()).ToArray();
            Assert.AreEqual(3, views.Length);
            views[0].transform.parent.gameObject.SetActive(true);
            yield return null;
            var sliders = views.ToDictionary(view => view.name, view => view.GetComponentInChildren<Slider>());
            Assert.AreEqual(VolumeSettings.LevelOf(VolumeChannel.Master), sliders["Master Volume"].value, 0.001f);

            sliders["Effects Volume"].value = 0.5f;
            Assert.AreEqual(before * 0.25f, loop.volume, 0.001f);
            sliders["Ambience Volume"].value = 0f;
            Assert.AreEqual(0f, day.volume);
            Assert.IsFalse(day.isPlaying);
            sliders["Master Volume"].value = 0.6f;
            Assert.AreEqual(0.36f, AudioListener.volume, 0.001f);
            Assert.AreEqual("60 %", sliders["Master Volume"].transform.parent.Find("Value").GetComponent<TMPro.TMP_Text>().text);

            yield return TestScene.Reload();
            yield return null;
            Assert.AreEqual(0.36f, AudioListener.volume, 0.001f, "still there after opening the game again");
            Assert.AreEqual(0.5f, VolumeSettings.LevelOf(VolumeChannel.Effects), 0.001f);
        }

        [UnityTest]
        public IEnumerator EachProduct_SoundsLikeWhatItIs()
        {
            var desk = new Workbench();
            desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "bombs_2", "bombs_3", "rockets");
            Time.timeScale = 3f;
            yield return Light(desk.Craft(1), Yard, SoundId.FuseHiss, SoundId.Pop);
            yield return Light(desk.Craft(3), Yard, SoundId.FuseHiss, SoundId.StrongPop);
            var bomb = new Workbench(ShellKind.Capsule);
            yield return Light(bomb.Craft("PR", "PV", "PA"), Yard, SoundId.TipCharge, SoundId.Burst, SoundId.Crackle);
            var rocket = new Workbench(ShellKind.Rocket);
            yield return Light(rocket.Craft("PPV"), Yard, SoundId.Launch, SoundId.SkyBurst);
            desk.Unlock("rockets_whistle", "rockets_rain");
            yield return Light(rocket.Craft("PRS"), Yard, SoundId.Launch, SoundId.Whistle, SoundId.SkyBurst);
            yield return Light(rocket.Craft("PV", "PAS"), Yard, SoundId.HeavyLaunch, SoundId.Whistle, SoundId.RainBurst);
        }

        [UnityTest]
        public IEnumerator Whistle_EndsRightBeforeTheBurst()
        {
            var desk = new Workbench();
            desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs", "rockets", "rockets_whistle", "rockets_rain");
            var bench = new Workbench(ShellKind.Rocket);
            foreach (var (mix, burst) in new[] { (new[] { "PRS" }, SoundId.SkyBurst), (new[] { "PV", "PAS" }, SoundId.RainBurst) })
            {
                var rocket = bench.Craft(mix);
                rocket.PlaceOn(Yard, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                rocket.Ignite();
                var (from, to, last) = (0f, 0f, 0f);
                for (var until = Time.time + 12f; to == 0f && Time.time < until;)
                {
                    yield return null;
                    var isWhistling = Playing(SoundId.Whistle) > 0;
                    if (isWhistling && from == 0f) from = Time.time;
                    if (isWhistling) last = Time.time;
                    if (Playing(burst) > 0) to = Time.time;
                }

                Assert.Greater(from, 0f, "it whistled");
                Assert.That(to - last, Is.InRange(0.04f, 0.25f), "seconds of silence before the burst");
                Assert.That(to - from, Is.InRange(0.6f, 0.9f), "seconds from the first note");
            }
        }

        [UnityTest]
        public IEnumerator TheDoor_IsUnlocked_Opened_AndShut_OutLoud()
        {
            var desk = new Workbench();
            var door = Object.FindAnyObjectByType<GarageDoor>();
            door.Interact(null);
            Assert.AreEqual(1, Playing(SoundId.Refuse), "locked");
            desk.Unlock("penny_cracker_2", "penny_cracker_3", "bombs");
            Assert.AreEqual(1, Playing(SoundId.DoorUnlock));
            door.Interact(null);
            Assert.AreEqual(1, Playing(SoundId.DoorOpen));
            yield return new WaitForSeconds(1f);
            door.Interact(null);
            Assert.AreEqual(0, Playing(SoundId.DoorShut), "not until it gets there");
            yield return new WaitForSeconds(0.85f);
            Assert.AreEqual(1, Playing(SoundId.DoorShut));
        }

        private IEnumerator Light(FireworkItem firework, Vector3 at, params SoundId[] expected)
        {
            firework.PlaceOn(at, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            firework.Ignite();
            Assert.IsTrue(firework.IsLit);
            var missing = expected.ToList();
            for (var until = Time.time + 12f; missing.Count > 0 && Time.time < until;)
            {
                missing.RemoveAll(sound => Playing(sound) > 0);
                yield return null;
            }

            Assert.IsEmpty(missing);
            for (var until = Time.time + 10f; firework != null && Time.time < until;) yield return null;
        }

        private int Playing(SoundId sound)
        {
            // All of its versions but the number at the end.
            var name = _sounds.ClipOf(sound).name.TrimEnd(Digits);
            return Sources().Count(source => source.isPlaying && source.clip.name.TrimEnd(Digits) == name);
        }

        private static AudioSource[] Sources() => Object.FindObjectsByType<AudioSource>().Where(source => source.name.StartsWith("SoundSource")).ToArray();
    }
}
