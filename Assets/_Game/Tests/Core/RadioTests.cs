using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The players' radios (Core/Audio/Radio): what each fault does to the voice, and how a radio is received at a distance.</summary>
    public class RadioTests
    {
        const int Rate = 48000, Frame = Rate / 50;

        /// <summary>A voice-like buzz: the first harmonics of a pitch.</summary>
        static float[] Buzz(float hz, float seconds)
        {
            var x = new float[(int)(Rate * seconds)];
            for (int i = 0; i < x.Length; i++)
                for (int h = 1; h <= 4; h++) x[i] += 0.15f / h * Mathf.Sin(2f * Mathf.PI * (hz * h * i / Rate % 1f));
            return x;
        }

        static float[] Bent(float[] said, float pitch, float tempo)
        {
            var shifter = new VoiceShifter(Rate);
            var heard = new List<float>();
            var part = new float[Frame];
            for (int at = 0; at + Frame <= said.Length; at += Frame)
            {
                shifter.Feed(said, at, Frame);
                for (int n; (n = shifter.Read(part, 0, Frame, pitch, tempo)) > 0;) heard.AddRange(part.Take(n));
            }
            shifter.Rest();
            for (int n; (n = shifter.Read(part, 0, Frame, pitch, tempo)) > 0;) heard.AddRange(part.Take(n));
            Assert.AreEqual(0f, shifter.Held, 1e-4f, "all of it played");
            return heard.ToArray();
        }

        static float PitchOf(float[] x)
        {
            var finder = new PitchFinder(Rate);
            var found = new List<float>();
            for (int at = Rate / 5; at + Frame <= x.Length * 4 / 5; at += Frame) found.Add(finder.Find(x, at, Frame));
            found.Sort();
            return found[found.Count / 2];
        }

        [Test]
        public void AVoiceNotBentComesOutAsItWentIn()
        {
            var said = Buzz(140f, 0.6f);
            var heard = Bent(said, 1f, 1f);
            for (int i = Rate / 20; i < said.Length - Rate / 20; i++) Assert.AreEqual(said[i], heard[i], 1e-3f, $"sample {i}");
        }

        [Test]
        public void PitchAndSpeedAreBentEachOnItsOwn([Values(0.63f, 1f, 1.59f)] float pitch, [Values(0.8f, 1f, 1.25f)] float tempo)
        {
            var said = Buzz(150f, 1.2f);
            var heard = Bent(said, pitch, tempo);
            Assert.AreEqual(said.Length / tempo, heard.Length, Rate * 0.05f, "as long as the speed makes it");
            Assert.AreEqual(150f * pitch, PitchOf(heard), 150f * pitch * 0.03f, "as high as the pitch makes it");
            float loud = Rms(heard, Rate / 5, heard.Length * 4 / 5) / Rms(said, Rate / 5, said.Length * 4 / 5);
            Assert.That(loud, Is.InRange(0.8f, 1.2f), "no holes and no beating at the seams");
        }

        static float Rms(float[] x, int from, int to)
        {
            double sum = 0;
            for (int i = from; i < to; i++) sum += x[i] * x[i];
            return (float)Math.Sqrt(sum / (to - from));
        }

        [Test]
        public void APitchIsFoundInAVoiceAndNoneInAHiss([Values(85f, 120f, 210f, 330f)] float hz)
        {
            Assert.AreEqual(hz, PitchOf(Buzz(hz, 0.5f)), hz * 0.02f);
            var rng = new System.Random(1);
            Assert.AreEqual(0f, PitchOf(Enumerable.Range(0, Rate / 2).Select(_ => (float)rng.NextDouble() * 0.4f - 0.2f).ToArray()), "a hiss has no pitch");
            Assert.AreEqual(0f, PitchOf(new float[Rate / 2]), "nor silence");
        }

        [Test]
        public void TheMusicalRadioSingsTheTuneWhateverIsSpoken()
        {
            var s = new RadioSettings();
            var tune = new RadioTune();
            var notes = new HashSet<float>();
            var rng = new System.Random(5);
            for (int i = 0; i < 1500; i++) // half a minute of talk that wanders two semitones either way
            {
                float hz = 140f * Mathf.Pow(2f, ((float)rng.NextDouble() * 4f - 2f) / 12f);
                tune.Step(hz, 0.02f, s);
                notes.Add(tune.Note);
                float sung = 12f * Mathf.Log(hz * tune.Pitch / 140f, 2f);
                if (i > 500) Assert.AreEqual(tune.Note, sung, 0.8f, $"frame {i}: on the note");
                Assert.That(tune.Pitch, Is.InRange(VoiceShifter.LowestPitch, VoiceShifter.HighestPitch));
            }
            Assert.Greater(notes.Count, 6, "a tune, not a drone");
            float before = tune.Pitch;
            tune.Step(0f, 0.02f, s);
            Assert.AreEqual(before, tune.Pitch, "a hiss is left where it is");
        }

        static List<(int word, double at)> Sent(RadioSettings s, int seed, params (double from, int frames)[] lines)
        {
            var jam = new RadioJam();
            var rng = new System.Random(seed);
            var sent = new List<(int, double)>();
            var data = new byte[4];
            for (int t = 0; t < 1500; t++)
            {
                double now = t * 0.02;
                foreach (var (from, frames) in lines)
                {
                    int n = t - (int)Math.Round(from / 0.02);
                    if (n < 0 || n >= frames) continue;
                    BitConverter.TryWriteBytes(data, t);
                    jam.Say(data, 4, 0.5f, now, rng, s);
                }
                while (jam.Next(now + 1e-6, s, out var f)) { sent.Add((BitConverter.ToInt32(f.Data, 0), now)); jam.Done(f); }
            }
            Assert.AreEqual(0, jam.Waiting);
            return sent;
        }

        [Test]
        public void TheJammingRadioHoldsSomeLinesAndRepeatsSomeAlwaysInOrder()
        {
            var healthy = Sent(new RadioSettings { JamChance = 0f, RepeatChance = 0f }, 1, (0, 50), (3, 50));
            Assert.AreEqual(100, healthy.Count);
            Assert.IsTrue(healthy.All(x => Math.Abs(x.at - x.word * 0.02) < 0.03), "nothing wrong: at once");

            var s = new RadioSettings { JamChance = 1f, RepeatChance = 0f };
            var held = Sent(s, 2, (0, 50), (1.5, 50));
            Assert.AreEqual(100, held.Count, "late, but nothing lost");
            Assert.That(held[0].at, Is.InRange(s.JamMin - 0.05, s.JamMax + 0.05), "seconds later");
            CollectionAssert.IsOrdered(held.Select(x => x.word).ToList(), "a later line never overtakes an earlier one");

            var twice = Sent(new RadioSettings { JamChance = 0f, RepeatChance = 1f }, 3, (0, 50));
            CollectionAssert.AreEqual(Enumerable.Range(0, 50).Concat(Enumerable.Range(0, 50)), twice.Select(x => x.word), "the line and the line again");
            for (int i = 1; i < twice.Count; i++) Assert.GreaterOrEqual(twice[i].at - twice[i - 1].at, 0.019, "at the pace of speech");
            Assert.AreEqual(5, Sent(new RadioSettings { JamChance = 0f, RepeatChance = 1f }, 3, (0, 5)).Count, "a cough is not repeated");
        }

        [Test]
        public void TheDynamoRadioTalksOnlyWhileItIsCranked()
        {
            var s = new RadioSettings();
            var d = new RadioDynamo();
            Assert.IsFalse(d.Spend(0.02f), "not cranked: nothing goes out");
            d.Crank(s);
            int frames = 0;
            while (d.Spend(0.02f)) frames++;
            Assert.AreEqual(s.CrankSeconds, frames * 0.02f, 0.021f, "a turn is worth its seconds");
            for (int i = 0; i < 50; i++) d.Crank(s);
            Assert.AreEqual(s.ChargeMost, d.Charge, "and cannot be stored up for a speech");
        }

        [Test]
        public void ARadioIsHeardAcrossTheWholeHouseQuieterAndNoisierWithEveryMetre()
        {
            var s = new RadioSettings();
            var last = RadioRules.Receive(0f, s);
            Assert.AreEqual(0f, last.Static, "side by side: clean");
            for (float d = 5f; d <= 400f; d += 5f)
            {
                var now = RadioRules.Receive(d, s);
                Assert.That(now.Gain, Is.InRange(s.Quietest, last.Gain), $"{d} m");
                Assert.LessOrEqual(now.Cutoff, last.Cutoff + 0.01f);
                Assert.GreaterOrEqual(now.Static, last.Static);
                last = now;
            }
            Assert.AreEqual(1f, last.Static, "at the end of the map: all the static there is");
            var voice = new VoiceSettings();
            VoiceAcoustics.Blocked(0.35f * 0.35f, voice, out float walls, out _); // two walls
            Assert.Greater(RadioRules.Receive(60f, s).Gain, 3f * walls * VoiceAcoustics.DistanceGain(60f, voice), "across the house, through walls: several times louder than the voice itself");
            Assert.Greater(RadioRules.Receive(voice.MaxDistance * 3f, s).Gain, 0.2f, "and heard far past where the voice dies");

            var near = RadioRules.Mix(1f, 22000f, RadioRules.Receive(1f, s));
            Assert.AreEqual(1f, near.Gain, "face to face: the voice itself");
            Assert.AreEqual(22000f, near.Cutoff);
        }

        [Test]
        public void TheDriftingRadioWandersSlowlyBetweenBassAndHelium()
        {
            var s = new RadioSettings();
            float low = 9f, high = 0f, was = RadioRules.Drift(0, 3, s).pitch;
            for (double t = 0; t < 120; t += 0.02)
            {
                var (pitch, tempo) = RadioRules.Drift(t, 3, s);
                low = Mathf.Min(low, pitch);
                high = Mathf.Max(high, pitch);
                Assert.Less(Mathf.Abs(12f * Mathf.Log(pitch / was, 2f)), 0.5f, "never a jump");
                Assert.That(tempo, Is.InRange(1f / (1f + s.DriftSpeed) - 0.01f, 1f + s.DriftSpeed + 0.01f));
                was = pitch;
            }
            Assert.Less(low, 0.72f, "a dull bass");
            Assert.Greater(high, 1.4f, "helium");
            Assert.AreNotEqual(RadioRules.Drift(10, 1, s).pitch, RadioRules.Drift(10, 2, s).pitch, "every radio at its own place");
        }

        [Test]
        public void TheVoiceIsNeverHurriedWithNothingWaitingNorLeftFarBehind()
        {
            var s = new RadioSettings();
            Assert.AreEqual(1f, RadioRules.Pace(1.25f, 0f, s));
            Assert.AreEqual(1.25f, RadioRules.Pace(1.25f, 0.5f, s));
            Assert.AreEqual(0.8f, RadioRules.Pace(0.8f, 0.5f, s));
            Assert.AreEqual(1f, RadioRules.Pace(0.8f, s.DriftBehind + 0.1f, s));
        }

        [Test]
        public void TheEchoingRadioKeepsToOneRoomOfTheHouse()
        {
            Assert.AreEqual(-1, RadioRules.EchoRoom(7, 0, 0), "no rooms: nowhere");
            var rooms = new HashSet<int>();
            for (int seed = 0; seed < 60; seed++)
            {
                int room = RadioRules.EchoRoom(seed, 1, 12);
                Assert.That(room, Is.InRange(0, 11));
                Assert.AreEqual(room, RadioRules.EchoRoom(seed, 1, 12), "the same on every peer");
                rooms.Add(room);
            }
            Assert.Greater(rooms.Count, 6, "another house, another room");
        }

        [Test]
        public void StaticIsHeardOnlyWhileSomebodySpeaks()
        {
            var noise = new RadioStatic(Rate, 1);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(0f, noise.Next(false, 0.1f));
            float sum = 0f;
            for (int i = 0; i < Rate; i++) { float v = noise.Next(true, 0.1f); sum += v * v; }
            Assert.That(Mathf.Sqrt(sum / Rate), Is.InRange(0.02f, 0.2f));
            for (int i = 0; i < Rate / 2; i++) noise.Next(false, 0.1f);
            Assert.AreEqual(0f, noise.Next(false, 0.1f), "and closes after them");
        }
    }
}
