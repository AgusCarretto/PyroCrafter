using System;
using System.Collections.Generic;
using PyroCrafter.Core;
using UnityEngine;
using Random = System.Random;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// Every sound of the game, made out of noise, sines and filters. Nothing is recorded, and the same sound always comes
    /// out identical, down to the last sample.
    /// </summary>
    public static class SoundSynth
    {
        public const int SampleRate = 44100;
        /// <summary>A decibel under the limit, so nothing clips on its own.</summary>
        public const float Peak = 0.89f;

        private const float Tau = Mathf.PI * 2f;

        /// <summary>How many versions there are of a sound, so that what is heard often never repeats itself.</summary>
        public static int VariationsOf(SoundId sound) => sound switch
        {
            SoundId.Pop or SoundId.StrongPop or SoundId.Burst or SoundId.SkyBurst => 3,
            SoundId.HarshBurst or SoundId.Crackle or SoundId.PutOnWood or SoundId.PutOnConcrete or SoundId.PaperRoll or SoundId.PlasticClick or SoundId.BoxThud => 2,
            _ => 1
        };

        public static bool IsAmbience(SoundId sound) => sound is SoundId.DayAmbience or SoundId.NightAmbience;

        public static float[] Render(SoundId sound, int variation)
        {
            // A seed of its own for each file keeps them all different and always the same.
            var seed = ((int)sound + 1) * 101 + variation;
            var shift = variation / 2f;
            var samples = sound switch
            {
                SoundId.FuseHiss => FuseHiss(seed),
                SoundId.Pop => Blast(seed, 0.75f, 0.06f + shift * 0.08f, 1.1f, 0.3f, SmallEcho),
                SoundId.StrongPop => Blast(seed, 1.15f, 0.3f + shift * 0.1f, 1f, 0.45f, SmallEcho),
                SoundId.Burst => Blast(seed, 1.9f, 0.62f + shift * 0.12f, 0.8f, 0.6f, YardEcho),
                SoundId.SkyBurst => Blast(seed, 3.4f, 0.88f + shift * 0.12f, 0.4f, 0.95f, SkyEcho),
                SoundId.DryClick => DryClick(seed),
                SoundId.HarshBurst => HarshBurst(seed),
                SoundId.TipCharge => TipCharge(seed),
                SoundId.Crackle => Crackle(seed),
                SoundId.Launch => Launch(seed),
                SoundId.Climb => Climb(seed),
                SoundId.Whistle => Whistle(seed),
                SoundId.Lighter => Lighter(seed),
                SoundId.PutOnWood => PutOnWood(seed),
                SoundId.PutOnConcrete => PutOnConcrete(seed),
                SoundId.PaperRoll => PaperRoll(seed),
                SoundId.PlasticClick => PlasticClick(seed),
                SoundId.BoxThud => BoxThud(seed),
                SoundId.Refill => Refill(seed),
                SoundId.DoorUnlock => DoorUnlock(seed),
                SoundId.DoorOpen => DoorOpen(seed),
                SoundId.DoorShut => DoorShut(seed),
                SoundId.CashIn => CashIn(seed),
                SoundId.StandBell => StandBell(seed),
                SoundId.Purchase => Purchase(seed),
                SoundId.Approval => Approval(seed),
                SoundId.LevelUp => LevelUp(seed),
                SoundId.Refuse => Refuse(seed),
                SoundId.DayAmbience => DayAmbience(seed),
                SoundId.NightAmbience => NightAmbience(seed),
                SoundId.Fountain => Fountain(seed),
                _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null)
            };
            return Finish(samples, IsLoop(sound));
        }

        public static bool IsLoop(SoundId sound) => IsAmbience(sound) || sound is SoundId.FuseHiss or SoundId.Climb or SoundId.TipCharge;

        // ---- Explosions

        private static readonly (float Delay, float Gain, float Cutoff)[] SmallEcho = { (0.085f, 0.16f, 1500f), (0.19f, 0.08f, 900f) };
        private static readonly (float Delay, float Gain, float Cutoff)[] YardEcho = { (0.11f, 0.26f, 1300f), (0.24f, 0.15f, 850f), (0.43f, 0.08f, 600f) };
        // Far apart: up there, the first thing to answer is the other side of the street.
        private static readonly (float Delay, float Gain, float Cutoff)[] SkyEcho =
            { (0.24f, 0.34f, 1100f), (0.47f, 0.24f, 800f), (0.79f, 0.17f, 600f), (1.18f, 0.11f, 450f), (1.66f, 0.07f, 340f) };

        /// <param name="size">From a firecracker, 0, to the biggest one, 1. It goes deeper and lasts longer.</param>
        /// <param name="crack">Of the sharp edge at the start.</param>
        /// <param name="air">Of the rumble that stays behind.</param>
        private static float[] Blast(int seed, float seconds, float size, float crack, float air, (float Delay, float Gain, float Cutoff)[] echo)
        {
            var track = new Track(seconds, seed);
            var tune = track.Between(0.94f, 1.06f);

            // The punch: a drop to the bottom of what speakers can give, driven a little so that small ones hear it too.
            var (low, high, sweep) = (Mathf.Lerp(98f, 37f, size) * tune, Mathf.Lerp(420f, 165f, size) * tune, Mathf.Lerp(0.012f, 0.05f, size));
            var (punch, weight) = (Mathf.Lerp(0.032f, 0.24f, size), Mathf.Lerp(0.5f, 0.9f, size));
            var angle = 0f;
            track.Add(0f, seconds, time =>
            {
                angle += Tau * (low + (high - low) * Mathf.Exp(-time / sweep)) / SampleRate;
                return weight * Drive(1.9f * Mathf.Sin(angle)) * Decay(time, 0.0008f, punch);
            });

            var edge = new Filter();
            track.Add(0f, 0.09f, time => crack * edge.High(track.Noise(), 1700f, 0.8f) * Decay(time, 0.0002f, 0.004f + 0.005f * size));

            // The body closes from bright to dull, as the pressure drops.
            var body = new Filter();
            var (open, closing, fade) = (Mathf.Lerp(7200f, 4300f, size) * tune, Mathf.Lerp(0.02f, 0.09f, size), Mathf.Lerp(0.035f, 0.15f, size));
            track.Add(0f, seconds, time => 1.5f * body.Low(track.Noise(), 260f + open * Mathf.Exp(-time / closing), 0.8f) * Decay(time, 0.0006f, fade));

            var rumble = new Filter();
            var (depth, stay) = (Mathf.Lerp(420f, 170f, size), Mathf.Lerp(0.09f, 0.6f, size));
            track.Add(0f, seconds, time => air * 5f * rumble.Low(track.Noise(), depth, 0.7f) * Decay(time, 0.02f, stay));
            return Echo(Saturate(track.Samples, 1.25f), echo);
        }

        // Torn and uneven, to tell it apart from a clean one with the eyes closed.
        private static float[] HarshBurst(int seed)
        {
            var track = new Track(1.5f, seed);
            var (tear, low) = (new Filter(), new Filter());
            var gate = 1f;
            track.Add(0f, 1.2f, time =>
            {
                if (track.Chance(70f)) gate = track.Between(0.15f, 1f);
                return Drive(5f * tear.Band(track.Noise(), 900f + 2600f * Mathf.Exp(-time / 0.12f), 0.7f) * gate) * Decay(time, 0.0008f, 0.17f);
            });
            var angle = 0f;
            track.Add(0f, 1.2f, time =>
            {
                angle += Tau * (44f + 120f * Mathf.Exp(-time / 0.03f)) / SampleRate;
                return 0.9f * Drive(3f * Mathf.Sin(angle)) * Decay(time, 0.001f, 0.17f);
            });
            track.Add(0f, 1.4f, time => 4f * low.Low(track.Noise(), 260f, 0.7f) * Decay(time, 0.02f, 0.3f));
            for (var i = 0; i < 9; i++) Snap(track, track.Between(0.08f, 0.75f), track.Between(0.15f, 0.4f));
            return Echo(Saturate(track.Samples, 1.6f), YardEcho);
        }

        // It should have been an explosion: a puff and nothing else.
        private static float[] DryClick(int seed)
        {
            var track = new Track(0.5f, seed);
            var puff = new Filter();
            Knock(track, 0f, 0.7f, (1850f, 0.6f, 0.006f), (3100f, 0.3f, 0.004f), (640f, 0.5f, 0.012f));
            Knock(track, 0.055f, 0.35f, (1500f, 0.6f, 0.005f), (2700f, 0.3f, 0.004f));
            track.Add(0.02f, 0.45f, time => 0.75f * puff.Band(track.Noise(), 700f + 1500f * Mathf.Exp(-time / 0.06f), 0.8f) * Decay(time, 0.015f, 0.08f));
            return track.Samples;
        }

        private static float[] Crackle(int seed)
        {
            var track = new Track(1.6f, seed);
            // Slow at first, then all at once, and a few that arrive late.
            for (var i = 0; i < 64; i++)
            {
                var when = i < 50 ? 0.12f + 0.85f * Mathf.Sqrt(track.Between(0f, 1f)) : track.Between(0.9f, 1.35f);
                Snap(track, when, track.Between(0.25f, 1f));
            }

            return Echo(track.Samples, SmallEcho);
        }

        // A single dry pop, tiny and sharp.
        private static void Snap(Track track, float at, float gain)
        {
            var (ring, edge) = (new Filter(), new Filter());
            var (pitch, fade, knock) = (track.Between(1700f, 4600f), track.Between(0.0018f, 0.005f), track.Between(260f, 620f));
            track.Add(at, 0.05f, time =>
            {
                var noise = track.Noise();
                return gain * (1.5f * ring.Band(noise, pitch, 1.6f) + 0.5f * edge.High(noise, 5000f, 0.7f)) * Decay(time, 0.0002f, fade)
                       + gain * 0.16f * Mathf.Sin(Tau * knock * time) * Decay(time, 0.0005f, 0.005f);
            });
        }

        // ---- What burns

        private static float[] FuseHiss(int seed) => Loop(2.4f, 0.3f, seed, (track, seconds) =>
        {
            var (hiss, body, flutter) = (new Filter(), new Filter(), new Filter());
            track.Add(0f, seconds, _ =>
            {
                var noise = track.Noise();
                var wave = Mathf.Clamp(0.62f + 9f * flutter.Low(track.Noise(), 14f, 0.7f), 0.2f, 1.2f);
                return wave * (0.22f * hiss.High(noise, 3800f, 0.8f) + 0.7f * body.Band(noise, 1900f, 0.8f));
            });
            for (var i = 0; i < seconds * 42f; i++) Snap(track, track.Between(0f, seconds - 0.05f), track.Between(0.08f, 0.42f));
        });

        // Sparks, and over them a shimmer that climbs. It is cut by the explosion.
        private static float[] TipCharge(int seed) => Loop(1.8f, 0.25f, seed, (track, seconds) =>
        {
            var hiss = new Filter();
            track.Add(0f, seconds, time => 0.22f * hiss.High(track.Noise(), 5200f, 0.8f) * (0.6f + 0.4f * Mathf.Min(1f, time / 0.8f)));
            var notes = new[] { 1180f, 1770f, 2360f, 3540f, 4720f };
            for (var i = 0; i < notes.Length; i++)
            {
                var (pitch, phase, rate) = (notes[i], track.Between(0f, Tau), track.Between(9f, 17f));
                var angle = 0f;
                var gain = 0.1f / (1f + i * 0.5f);
                track.Add(0f, seconds, time =>
                {
                    angle += Tau * pitch * (1f + 0.42f * Mathf.Min(1f, time / 0.95f)) / SampleRate;
                    return gain * Mathf.Sin(angle) * (0.55f + 0.45f * Mathf.Sin(Tau * rate * time + phase)) * Mathf.Min(1f, 0.25f + time);
                });
            }

            for (var i = 0; i < 70; i++) Snap(track, track.Between(0f, seconds - 0.05f), track.Between(0.1f, 0.4f));
        });

        private static float[] Launch(int seed)
        {
            var track = new Track(1.8f, seed);
            var (jet, air, floor) = (new Filter(), new Filter(), new Filter());
            // The pressure opens at once and then goes away with it.
            track.Add(0f, 1.8f, time =>
            {
                var pitch = 420f + 2300f * Mathf.Min(1f, time / 0.14f) * Mathf.Exp(-Mathf.Max(0f, time - 0.14f) / 0.75f);
                return 1.5f * jet.Band(track.Noise(), pitch, 0.75f) * Decay(time, 0.045f, 0.42f);
            });
            track.Add(0f, 1.5f, time => 0.4f * air.High(track.Noise(), 4800f, 0.7f) * Decay(time, 0.02f, 0.2f));
            track.Add(0f, 1.2f, time => 4f * floor.Low(track.Noise(), 190f, 0.8f) * Decay(time, 0.03f, 0.22f));
            var angle = 0f;
            track.Add(0f, 0.5f, time =>
            {
                angle += Tau * (58f + 90f * Mathf.Exp(-time / 0.03f)) / SampleRate;
                return 0.55f * Mathf.Sin(angle) * Decay(time, 0.002f, 0.1f);
            });
            return Echo(track.Samples, SmallEcho);
        }

        // The whole life of a jet, as long as it takes to be seen: it wakes up, roars and dies out.
        private static float[] Fountain(int seed)
        {
            const float seconds = 5.2f, end = 4.6f;
            var track = new Track(seconds, seed);
            var (hiss, body, floor, flutter) = (new Filter(), new Filter(), new Filter(), new Filter());
            track.Add(0f, seconds, time =>
            {
                var (power, noise) = (Power(time), track.Noise());
                var spit = Mathf.Clamp(0.8f + 7f * flutter.Low(track.Noise(), 18f, 0.7f), 0.4f, 1.25f);
                return power * spit * (0.32f * hiss.High(noise, 4400f - 1200f * power, 0.8f) + 0.9f * body.Band(noise, 700f + 900f * power, 0.7f))
                       + 2.2f * power * power * floor.Low(track.Noise(), 170f, 0.8f);
            });
            for (var i = 0; i < 420; i++)
            {
                var at = track.Between(0f, end);
                if (track.Between(0f, 1f) < Power(at)) Snap(track, at, track.Between(0.15f, 0.75f));
            }

            return Echo(track.Samples, SmallEcho);

            static float Power(float time)
            {
                var share = time / end;
                return share < 0.45f ? 0.08f + 0.92f * Mathf.Pow(share / 0.45f, 1.6f) : share < 0.68f ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (share - 0.68f) / 0.4f), 1.4f);
            }
        }

        private static float[] Climb(int seed) => Loop(2.2f, 0.3f, seed, (track, seconds) =>
        {
            var (jet, air, flutter) = (new Filter(), new Filter(), new Filter());
            track.Add(0f, seconds, _ =>
            {
                var noise = track.Noise();
                var wave = Mathf.Clamp(0.7f + 7f * flutter.Low(track.Noise(), 22f, 0.7f), 0.3f, 1.2f);
                return wave * (0.9f * jet.Band(noise, 1150f, 0.9f) + 0.22f * air.High(noise, 4500f, 0.7f));
            });
        });

        // Air through a hole, not a tone generator: the breath follows the note, which trembles more and more.
        private static float[] Whistle(int seed)
        {
            const float seconds = 3f;
            var track = new Track(seconds, seed);
            var (breath, flutter, drift) = (new Filter(), new Filter(), new Filter());
            var angle = 0f;
            track.Add(0f, seconds, time =>
            {
                var climb = time / seconds;
                var pitch = Mathf.Lerp(1050f, 2750f, 1f - Mathf.Pow(1f - climb, 1.7f));
                pitch *= 1f + (0.006f + 0.016f * climb) * Mathf.Sin(Tau * 6.3f * time) + 0.35f * drift.Low(track.Noise(), 5f, 0.7f);
                angle += Tau * pitch / SampleRate;
                var tone = 0.62f * Mathf.Sin(angle) + 0.2f * Mathf.Sin(2f * angle + 0.6f) + 0.07f * Mathf.Sin(3f * angle);
                var wind = 1.9f * breath.Band(track.Noise(), pitch, 5f);
                var body = Mathf.Clamp(0.8f + 6f * flutter.Low(track.Noise(), 30f, 0.7f), 0.35f, 1.15f);
                return (tone * body * 0.8f + wind) * Mathf.Min(1f, time / 0.12f) * Mathf.Lerp(1f, 0.72f, climb);
            });
            return Echo(track.Samples, SmallEcho);
        }

        // The lid, the wheel against the flint and the flame that catches, on the beats of its animation.
        private static float[] Lighter(int seed)
        {
            var track = new Track(0.75f, seed);
            var (scrape, flame) = (new Filter(), new Filter());
            Knock(track, 0.12f, 0.55f, (2140f, 0.5f, 0.05f), (3490f, 0.42f, 0.04f), (5230f, 0.3f, 0.028f), (7410f, 0.18f, 0.016f));
            Knock(track, 0.137f, 0.25f, (1720f, 0.6f, 0.02f), (4100f, 0.4f, 0.014f));
            var grit = 1f;
            track.Add(0.22f, 0.1f, time =>
            {
                if (track.Chance(420f)) grit = track.Between(0.1f, 1f);
                return 1.2f * grit * scrape.Band(track.Noise(), 3900f + 1500f * time / 0.1f, 1.1f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 0.1f));
            });
            track.Add(0.29f, 0.45f, time => 2.3f * flame.Low(track.Noise(), 380f + 900f * Mathf.Exp(-time / 0.05f), 0.8f) * Decay(time, 0.035f, 0.1f));
            return track.Samples;
        }

        // ---- What hands do

        private static float[] PutOnWood(int seed)
        {
            var track = new Track(0.3f, seed);
            var tune = track.Between(0.92f, 1.1f);
            Knock(track, 0f, 0.9f, (172f * tune, 1f, 0.03f), (415f * tune, 0.55f, 0.02f), (790f * tune, 0.3f, 0.012f), (1650f * tune, 0.14f, 0.006f));
            Knock(track, track.Between(0.035f, 0.05f), 0.25f, (230f * tune, 1f, 0.018f), (900f * tune, 0.4f, 0.008f));
            return track.Samples;
        }

        private static float[] PutOnConcrete(int seed)
        {
            var track = new Track(0.3f, seed);
            var (grit, thud) = (new Filter(), new Filter());
            var tune = track.Between(0.92f, 1.1f);
            Knock(track, 0f, 0.6f, (118f * tune, 1f, 0.022f), (290f * tune, 0.4f, 0.01f));
            track.Add(0f, 0.2f, time => 2.2f * thud.Low(track.Noise(), 700f, 0.7f) * Decay(time, 0.001f, 0.016f));
            track.Add(0.004f, 0.25f, time => 0.35f * grit.Band(track.Noise(), 3000f, 0.8f) * Decay(time, 0.004f, 0.035f));
            return track.Samples;
        }

        private static float[] PaperRoll(int seed)
        {
            var track = new Track(0.62f, seed);
            // Three strokes of the hand, each with its own little creases.
            for (var stroke = 0; stroke < 3; stroke++)
            {
                var (rub, body) = (new Filter(), new Filter());
                var (start, length, pitch) = (stroke * 0.17f + track.Between(0f, 0.02f), track.Between(0.17f, 0.23f), track.Between(2100f, 3300f));
                track.Add(start, length, time =>
                {
                    var noise = track.Noise();
                    return (0.7f * rub.Band(noise, pitch + 1100f * time / length, 0.8f) + 0.6f * body.Band(noise, 620f, 0.9f)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / length));
                });
                for (var i = 0; i < 9; i++) Snap(track, start + track.Between(0.01f, length), track.Between(0.05f, 0.24f));
            }

            return track.Samples;
        }

        private static float[] PlasticClick(int seed)
        {
            var track = new Track(0.22f, seed);
            var tune = track.Between(0.93f, 1.08f);
            Knock(track, 0f, 0.5f, (1320f * tune, 0.6f, 0.007f), (2750f * tune, 0.4f, 0.005f), (480f * tune, 0.5f, 0.01f));
            Knock(track, 0.052f, 1f, (980f * tune, 0.8f, 0.012f), (2210f * tune, 0.5f, 0.008f), (3900f * tune, 0.25f, 0.004f), (330f * tune, 0.6f, 0.016f));
            return track.Samples;
        }

        private static float[] BoxThud(int seed)
        {
            var track = new Track(0.5f, seed);
            var (body, flap) = (new Filter(), new Filter());
            var tune = track.Between(0.93f, 1.07f);
            Knock(track, 0f, 0.8f, (84f * tune, 1f, 0.05f), (156f * tune, 0.6f, 0.035f), (310f * tune, 0.25f, 0.02f));
            track.Add(0f, 0.4f, time => 2.6f * body.Low(track.Noise(), 620f, 0.9f) * Decay(time, 0.002f, 0.038f));
            track.Add(0.03f, 0.3f, time => 0.35f * flap.Band(track.Noise(), 1700f, 0.8f) * Decay(time, 0.012f, 0.04f));
            return track.Samples;
        }

        // Grains that pour and settle.
        private static float[] Refill(int seed)
        {
            var track = new Track(0.6f, seed);
            var stream = new Filter();
            track.Add(0f, 0.55f, time => 0.5f * stream.Band(track.Noise(), 3300f + 900f * time, 0.8f) * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(time / 0.55f), 0.6f)));
            for (var i = 0; i < 60; i++) Snap(track, 0.03f + 0.5f * track.Between(0f, 1f), track.Between(0.08f, 0.35f));
            return track.Samples;
        }

        // ---- The door

        private static float[] DoorUnlock(int seed)
        {
            var track = new Track(0.75f, seed);
            Knock(track, 0f, 0.4f, (2600f, 0.5f, 0.012f), (4300f, 0.4f, 0.008f));
            Knock(track, 0.13f, 0.5f, (1900f, 0.5f, 0.016f), (3700f, 0.4f, 0.01f), (700f, 0.5f, 0.012f));
            // The shackle springs open.
            Knock(track, 0.29f, 1f, (940f, 0.8f, 0.035f), (1530f, 0.6f, 0.05f), (2870f, 0.45f, 0.045f), (4650f, 0.25f, 0.025f), (260f, 0.6f, 0.02f));
            Knock(track, 0.36f, 0.4f, (1530f, 0.6f, 0.03f), (3300f, 0.4f, 0.02f));
            return track.Samples;
        }

        private static float[] DoorOpen(int seed)
        {
            var track = new Track(0.95f, seed);
            Knock(track, 0f, 0.75f, (520f, 0.8f, 0.018f), (1240f, 0.5f, 0.012f), (2900f, 0.3f, 0.007f));
            Knock(track, 0.075f, 0.6f, (390f, 0.8f, 0.018f), (980f, 0.4f, 0.01f));
            // Hinges stick and slip: small jerks, not a note.
            var (low, high, swish) = (new Filter(), new Filter(), new Filter());
            var wait = 0f;
            var jerk = 0f;
            track.Add(0.13f, 0.7f, time =>
            {
                wait -= 1f / SampleRate;
                if (wait <= 0f)
                {
                    wait = track.Between(0.8f, 1.25f) / (75f + 65f * Mathf.Sin(Mathf.PI * time / 0.7f));
                    jerk = 1f;
                }

                jerk *= 0.985f;
                var rub = jerk * track.Noise();
                return (6f * low.Band(rub, 760f + 260f * time, 6f) + 4.5f * high.Band(rub, 1850f + 300f * time, 7f)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 0.7f));
            });
            track.Add(0.1f, 0.8f, time => 0.5f * swish.Low(track.Noise(), 420f, 0.7f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 0.8f)));
            return track.Samples;
        }

        private static float[] DoorShut(int seed)
        {
            var track = new Track(0.7f, seed);
            var body = new Filter();
            Knock(track, 0f, 1f, (78f, 1f, 0.07f), (134f, 0.7f, 0.05f), (265f, 0.35f, 0.03f), (510f, 0.2f, 0.018f));
            track.Add(0f, 0.5f, time => 2.4f * body.Low(track.Noise(), 520f, 0.8f) * Decay(time, 0.0015f, 0.04f));
            Knock(track, 0.045f, 0.5f, (1150f, 0.7f, 0.014f), (2650f, 0.5f, 0.009f), (620f, 0.5f, 0.014f));
            return Echo(track.Samples, new[] { (0.045f, 0.16f, 900f), (0.092f, 0.08f, 600f) });
        }

        // ---- Notes

        private static float[] CashIn(int seed)
        {
            var track = new Track(1.5f, seed);
            var drawer = new Filter();
            // Cha: keys and springs. Ching: the bell, and the coins after it.
            Knock(track, 0f, 0.55f, (820f, 0.6f, 0.012f), (1900f, 0.5f, 0.01f), (240f, 0.7f, 0.02f));
            Knock(track, 0.06f, 0.4f, (1100f, 0.6f, 0.01f), (2500f, 0.4f, 0.008f));
            track.Add(0.05f, 0.14f, time => 0.55f * drawer.Band(track.Noise(), 1600f + 3000f * time, 0.9f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 0.14f)));
            Bell(track, 0.16f, 0.6f, 2093f, 0.34f);
            Bell(track, 0.185f, 0.42f, 2637f, 0.3f);
            for (var i = 0; i < 6; i++) Knock(track, 0.24f + i * 0.045f + track.Between(0f, 0.02f), 0.13f, (track.Between(4200f, 6400f), 1f, 0.03f), (track.Between(6800f, 8600f), 0.6f, 0.02f));
            return track.Samples;
        }

        private static float[] StandBell(int seed)
        {
            var track = new Track(1.9f, seed);
            Bell(track, 0f, 0.8f, 1318.5f, 0.42f);
            Bell(track, 0.24f, 0.75f, 1046.5f, 0.5f);
            return track.Samples;
        }

        private static float[] Purchase(int seed)
        {
            var track = new Track(1f, seed);
            Marimba(track, 0f, 0.6f, 659.3f);
            Marimba(track, 0.1f, 0.65f, 830.6f);
            Marimba(track, 0.2f, 0.75f, 987.8f);
            return track.Samples;
        }

        // C major, from the bottom up, over a soft chord that stays.
        private static float[] Approval(int seed)
        {
            var track = new Track(2.1f, seed);
            var notes = new[] { 523.3f, 659.3f, 784f, 1046.5f };
            for (var i = 0; i < notes.Length; i++)
            {
                Marimba(track, i * 0.095f, 0.7f, notes[i]);
                Marimba(track, i * 0.095f, 0.35f, notes[i] / 2f);
            }

            Bell(track, 0.285f, 0.16f, 2093f, 0.5f);
            Pad(track, 0.05f, 2f, 0.07f, 261.6f, 329.6f, 392f, 523.3f);
            return Echo(track.Samples, SmallEcho);
        }

        // One step further than an approval: it goes up twice, and the last chord opens.
        private static float[] LevelUp(int seed)
        {
            var track = new Track(2.9f, seed);
            var steps = new[] { (0f, new[] { 392f, 493.9f, 587.3f }), (0.2f, new[] { 440f, 554.4f, 659.3f }), (0.4f, new[] { 523.3f, 659.3f, 784f, 1174.7f }) };
            foreach (var (at, chord) in steps)
                for (var i = 0; i < chord.Length; i++) Marimba(track, at + i * 0.018f, 0.5f, chord[i]);
            Bell(track, 0.62f, 0.2f, 1568f, 0.7f);
            Bell(track, 0.74f, 0.16f, 2093f, 0.7f);
            Pad(track, 0.4f, 2.4f, 0.085f, 261.6f, 392f, 523.3f, 659.3f, 587.3f);
            return Echo(track.Samples, SmallEcho);
        }

        // Two muffled notes down. It says no without telling anyone off.
        private static float[] Refuse(int seed)
        {
            var track = new Track(0.5f, seed);
            Knock(track, 0f, 0.8f, (233f, 1f, 0.05f), (466f, 0.25f, 0.025f), (915f, 0.1f, 0.01f));
            Knock(track, 0.12f, 0.85f, (185f, 1f, 0.07f), (370f, 0.25f, 0.03f), (727f, 0.1f, 0.01f));
            return track.Samples;
        }

        private static void Marimba(Track track, float at, float gain, float pitch)
        {
            var mallet = new Filter();
            track.Add(at, 1.4f, time => gain * (Mathf.Sin(Tau * pitch * time) * Decay(time, 0.002f, 0.3f)
                + 0.22f * Mathf.Sin(Tau * pitch * 3.93f * time) * Decay(time, 0.001f, 0.07f) + 0.07f * Mathf.Sin(Tau * pitch * 9.2f * time) * Decay(time, 0.0005f, 0.02f)));
            track.Add(at, 0.03f, time => gain * 0.3f * mallet.Band(track.Noise(), 1500f, 0.9f) * Decay(time, 0.0005f, 0.004f));
        }

        private static void Bell(Track track, float at, float gain, float pitch, float fade) => Knock(track, at, gain,
            (pitch * 0.5f, 0.16f, fade * 1.2f), (pitch, 0.6f, fade), (pitch * 1.19f, 0.14f, fade * 0.7f), (pitch * 2f, 0.24f, fade * 0.55f),
            (pitch * 2.52f, 0.14f, fade * 0.4f), (pitch * 3.01f, 0.08f, fade * 0.25f));

        private static void Pad(Track track, float at, float seconds, float gain, params float[] chord)
        {
            foreach (var pitch in chord)
            {
                var phase = track.Between(0f, Tau);
                track.Add(at, seconds, time => gain * (Mathf.Sin(Tau * pitch * time + phase) + 0.6f * Mathf.Sin(Tau * pitch * 1.004f * time))
                    * Mathf.Min(1f, time / 0.18f) * Mathf.Pow(Mathf.Clamp01(1f - time / seconds), 1.6f));
            }
        }

        // Anything struck: each of its parts rings at its own pitch and dies in its own time.
        private static void Knock(Track track, float at, float gain, params (float Pitch, float Gain, float Fade)[] parts)
        {
            foreach (var (pitch, share, fade) in parts)
                track.Add(at, fade * 8f, time => gain * share * Mathf.Sin(Tau * pitch * time) * Decay(time, 0.0006f, fade));
        }

        // ---- The neighbourhood

        private static float[] DayAmbience(int seed) => Loop(22f, 2f, seed, (track, seconds) =>
        {
            Breeze(track, seconds, 480f, 1f);
            // Few and far apart, each bird with its own song.
            for (var i = 0; i < 11; i++)
            {
                var at = (i + track.Between(0.1f, 0.8f)) * seconds / 11.5f;
                var (pitch, notes, gain, kind) = (track.Between(2700f, 4300f), track.Whole(2, 6), track.Between(0.035f, 0.1f), track.Whole(0, 3));
                for (var note = 0; note < notes; note++) Chirp(track, at + note * (kind == 0 ? 0.13f : 0.2f), gain, pitch * (kind == 1 ? 1f - note * 0.05f : 1f), kind);
            }
        });

        private static void Chirp(Track track, float at, float gain, float pitch, int kind)
        {
            var length = kind == 2 ? 0.16f : 0.085f;
            var angle = 0f;
            track.Add(at, length, time =>
            {
                var share = Mathf.Clamp01(time / length);
                var bend = kind == 0 ? 1f + 0.22f * share : kind == 1 ? 1.15f - 0.25f * share : 1f + 0.09f * Mathf.Sin(Tau * 24f * time);
                angle += Tau * pitch * bend / SampleRate;
                return gain * (Mathf.Sin(angle) + 0.12f * Mathf.Sin(2f * angle)) * Mathf.Pow(Mathf.Sin(Mathf.PI * share), 1.5f);
            });
        }

        private static float[] NightAmbience(int seed) => Loop(18f, 1.5f, seed, (track, seconds) =>
        {
            Breeze(track, seconds, 260f, 0.75f);
            // Three crickets that never agree.
            foreach (var (pitch, every, pulses, gain, start) in new[]
                         { (4150f, 0.83f, 3, 0.085f, 0.1f), (4620f, 1.12f, 4, 0.05f, 0.42f), (3720f, 1.57f, 2, 0.06f, 0.77f) })
                for (var at = start; at < seconds - 0.3f; at += every * track.Between(0.94f, 1.08f))
                {
                    var loudness = gain * track.Between(0.6f, 1f);
                    for (var pulse = 0; pulse < pulses; pulse++)
                        track.Add(at + pulse * 0.042f, 0.03f, time => loudness * Mathf.Sin(Tau * pitch * time) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / 0.03f)));
                }
        });

        private static void Breeze(Track track, float seconds, float pitch, float gain)
        {
            var (air, floor, leaves) = (new Filter(), new Filter(), new Filter());
            var (first, second) = (track.Between(0f, Tau), track.Between(0f, Tau));
            track.Add(0f, seconds, time =>
            {
                // Comes and goes over several seconds, and is back where it was when the loop starts again.
                var swell = 0.56f + 0.26f * Mathf.Sin(Tau * 2f * time / seconds + first) + 0.17f * Mathf.Sin(Tau * 5f * time / seconds + second);
                var noise = track.Noise();
                var wind = floor.High(air.Low(noise, pitch * (0.6f + 0.8f * swell), 0.6f), 110f, 0.6f);
                return gain * swell * (1.5f * wind + 0.06f * swell * leaves.Band(noise, 3600f, 0.6f));
            });
        }

        // ---- Tools

        private delegate void Drawing(Track track, float seconds);

        // The end is melted into the beginning, so it goes round without a seam.
        private static float[] Loop(float seconds, float overlap, int seed, Drawing draw)
        {
            var track = new Track(seconds + overlap, seed);
            draw(track, seconds + overlap);
            var (length, melt) = ((int)(seconds * SampleRate), (int)(overlap * SampleRate));
            var loop = new float[length];
            Array.Copy(track.Samples, loop, length);
            for (var i = 0; i < melt; i++)
            {
                var share = i / (float)melt * Mathf.PI / 2f;
                loop[i] = track.Samples[i] * Mathf.Sin(share) + track.Samples[length + i] * Mathf.Cos(share);
            }

            return loop;
        }

        // Each answer comes back duller than the last, and smeared by everything it bounced off.
        private static float[] Echo(float[] dry, (float Delay, float Gain, float Cutoff)[] answers)
        {
            var wet = (float[])dry.Clone();
            foreach (var (delay, gain, cutoff) in answers)
            {
                var filter = new Filter();
                var (first, second) = (new Smear(557, 0.6f), new Smear(1259, 0.55f));
                for (int i = (int)(delay * SampleRate), from = 0; i < wet.Length; i++, from++)
                    wet[i] += gain * second.Next(first.Next(filter.Low(dry[from], cutoff, 0.7f) * 1.6f));
            }

            return wet;
        }

        private static float[] Saturate(float[] samples, float drive)
        {
            var loudest = LoudestOf(samples);
            for (var i = 0; i < samples.Length; i++) samples[i] = Drive(samples[i] / loudest * drive * 1.6f);
            return samples;
        }

        private static float[] Finish(float[] samples, bool isLoop)
        {
            // Whatever is not centred would click at both ends.
            var (previous, output) = (0f, 0f);
            for (var i = 0; i < samples.Length && !isLoop; i++)
            {
                output = 0.9985f * (output + samples[i] - previous);
                previous = samples[i];
                samples[i] = output;
            }

            var scale = Peak / Mathf.Max(LoudestOf(samples), 1e-6f);
            var fade = (int)(0.02f * SampleRate);
            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] *= scale;
                if (!isLoop && i >= samples.Length - fade) samples[i] *= (samples.Length - 1 - i) / (float)fade;
            }

            return samples;
        }

        private static float LoudestOf(IReadOnlyList<float> samples)
        {
            var loudest = 0f;
            for (var i = 0; i < samples.Count; i++) loudest = Mathf.Max(loudest, Mathf.Abs(samples[i]));
            return loudest;
        }

        private static float Decay(float time, float attack, float fade) => time < attack ? time / attack : Mathf.Exp(-(time - attack) / fade);

        private static float Drive(float value) => (float)Math.Tanh(value);

        /// <summary>A strip of samples that things are laid on, with its own dice.</summary>
        private sealed class Track
        {
            public readonly float[] Samples;
            private readonly Random _random;

            public Track(float seconds, int seed) => (Samples, _random) = (new float[(int)(seconds * SampleRate)], new Random(seed));

            /// <summary>White noise, from -1 to 1.</summary>
            public float Noise() => (float)(_random.NextDouble() * 2.0 - 1.0);

            public float Between(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());

            public int Whole(int from, int below) => _random.Next(from, below);

            /// <summary>Whether something that happens this many times per second does so in this sample.</summary>
            public bool Chance(float perSecond) => _random.NextDouble() < perSecond / SampleRate;

            /// <param name="sampleAt">Its argument is the time since its own start.</param>
            public void Add(float at, float seconds, Func<float, float> sampleAt)
            {
                var start = (int)(at * SampleRate);
                var count = Mathf.Min((int)(seconds * SampleRate), Samples.Length - start);
                for (var i = 0; i < count; i++) Samples[start + i] += sampleAt(i / (float)SampleRate);
            }
        }

        /// <summary>A two-pole filter that stays stable while its pitch moves.</summary>
        private sealed class Filter
        {
            private float _first, _second;

            public float Low(float input, float pitch, float sharpness) => Next(input, pitch, sharpness).Low;
            public float Band(float input, float pitch, float sharpness) => Next(input, pitch, sharpness).Band;
            public float High(float input, float pitch, float sharpness) => Next(input, pitch, sharpness).High;

            private (float Low, float Band, float High) Next(float input, float pitch, float sharpness)
            {
                var g = Mathf.Tan(Mathf.PI * Mathf.Min(pitch, SampleRate * 0.45f) / SampleRate);
                var k = 1f / sharpness;
                var a = 1f / (1f + g * (g + k));
                var v3 = input - _second;
                var v1 = a * _first + a * g * v3;
                var v2 = _second + a * g * _first + a * g * g * v3;
                _first = 2f * v1 - _first;
                _second = 2f * v2 - _second;
                return (v2, k * v1, input - k * v1 - v2);
            }
        }

        /// <summary>Spreads a sharp sound over time without changing its colour.</summary>
        private sealed class Smear
        {
            private readonly float[] _past;
            private readonly float _gain;
            private int _at;

            public Smear(int length, float gain) => (_past, _gain) = (new float[length], gain);

            public float Next(float input)
            {
                var delayed = _past[_at];
                var stored = input + _gain * delayed;
                _past[_at] = stored;
                _at = (_at + 1) % _past.Length;
                return delayed - _gain * stored;
            }
        }
    }
}
