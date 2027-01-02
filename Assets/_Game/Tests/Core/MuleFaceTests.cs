using NUnit.Framework;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The life of Linus's face: he blinks and opens his eyes again, his lids never add up to more than shut, his eyes
    /// follow a player and never leave his sockets, he shuts them under a hand and in his sleep, and is scared only when he bolts.
    /// </summary>
    public class MuleFaceTests
    {
        const float Frame = 1f / 60f;
        static readonly MuleSettings s_Settings = new();

        static MuleFace Face(int seed = 5) => new(new System.Random(seed), s_Settings);

        static float ShutOf(MuleLids l) => l.Shut > 0f ? 0.5f + 0.5f * l.Shut : 0.5f * l.Half;

        [Test]
        public void TheLidsGoRoundTheBallOnTheirWayDown()
        {
            var open = new MuleLids(0f, 1f, 0f);
            Assert.AreEqual((0f, 0f, 1f), (open.Half, open.Shut, open.Smile));
            var half = new MuleLids(0.5f, 1f, 0f);
            Assert.AreEqual((1f, 0f, 0.5f), (half.Half, half.Shut, half.Smile), "half way: all of the middle shape");
            var shut = new MuleLids(1f, 1f, 1f);
            Assert.AreEqual((0f, 1f, 0f, 0f), (shut.Half, shut.Shut, shut.Smile, shut.Wide), "shut: nothing on top of it");
            Assert.AreEqual(1f, new MuleLids(3f, 0f, 0f).Shut);
        }

        [Test]
        public void HeBlinksNowAndThenAndOpensHisEyesAgain()
        {
            var face = Face();
            int blinks = 0;
            float closed = 0f, longest = 0f;
            bool was = false;
            for (float t = 0f; t < 120f; t += Frame)
            {
                face.Step(Frame, MuleMood.Calm, null, false, s_Settings);
                bool shut = ShutOf(face.Lids) > 0.9f;
                if (shut && !was) blinks++;
                closed = shut ? closed + Frame : 0f;
                longest = Mathf.Max(longest, closed);
                was = shut;
            }
            Assert.That(blinks, Is.InRange(18, 60), "every few seconds, at times twice");
            Assert.Less(longest, 0.15f, "never shut for long with no one near");
        }

        [Test]
        public void SatWithAFriendHeShutsHisEyesSlowly()
        {
            var face = Face();
            float closed = 0f, longest = 0f;
            for (float t = 0f; t < 60f; t += Frame)
            {
                face.Step(Frame, MuleMood.Calm, Vector2.zero, true, s_Settings);
                closed = ShutOf(face.Lids) > 0.9f ? closed + Frame : 0f;
                longest = Mathf.Max(longest, closed);
            }
            Assert.Greater(longest, 0.25f, "a slow blink");
            Assert.Less(longest, MuleFace.SlowBlinkTime);
        }

        [Test]
        public void HisEyesFollowAPlayerAsFarAsTheyGo()
        {
            var face = Face();
            for (int i = 0; i < 60; i++) face.Step(Frame, MuleMood.Calm, new Vector2(8f, 4f), false, s_Settings);
            Assert.Less(Vector2.Distance(new Vector2(8f, 4f), face.Eyes), 2.3f, "on the player");
            for (int i = 0; i < 600; i++)
            {
                face.Step(Frame, MuleMood.Calm, i < 300 ? new Vector2(-70f, 50f) : null, false, s_Settings);
                Assert.LessOrEqual(Mathf.Abs(face.Eyes.x), s_Settings.EyeTurn.x + 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(face.Eyes.y), s_Settings.EyeTurn.y + 1e-4f);
            }
        }

        [Test]
        public void AFaceForEveryMood()
        {
            Assert.AreEqual(MuleMood.Asleep, MuleFace.MoodOf(BotMode.Waiting, BotMotion.Curled, true), "a hand does not wake him");
            Assert.AreEqual(MuleMood.Glad, MuleFace.MoodOf(BotMode.Waiting, BotMotion.Sit, true));
            Assert.AreEqual(MuleMood.Scared, MuleFace.MoodOf(BotMode.Hiding, BotMotion.Floor, false));
            Assert.AreEqual(MuleMood.Calm, MuleFace.MoodOf(BotMode.Coming, BotMotion.Floor, false));

            MuleFace After(MuleMood mood)
            {
                var face = Face();
                for (int i = 0; i < 60; i++) face.Step(Frame, mood, null, false, s_Settings);
                return face;
            }
            Assert.AreEqual(1f, After(MuleMood.Asleep).Lids.Shut, 1e-4f);
            var glad = After(MuleMood.Glad);
            Assert.AreEqual(MuleFace.GladShut, ShutOf(glad.Lids), 1e-3f, "half shut under a hand");
            Assert.Greater(glad.Lids.Smile, 0.2f);
            var scared = After(MuleMood.Scared);
            Assert.Greater(scared.Lids.Wide, 0.5f);
            Assert.AreEqual(MuleFace.EarsLaidBack, scared.EarsBack, 1e-3f);
            Assert.AreEqual(0f, After(MuleMood.Calm).EarsBack);
        }

        [Test]
        public void HisEyesTurnByHisHeadNotByHisBody()
        {
            static Vector2 Look(Quaternion head, Vector3 to) => StorageBotRules.FromHead(head * Vector3.forward, head * Vector3.up, to);
            var level = Look(Quaternion.identity, new Vector3(1f, 1f, 1f));
            Assert.AreEqual(45f, level.x, 1e-3f, "to his right");
            Assert.AreEqual(35.264f, level.y, 1e-2f, "and up");
            // a take turns his head to the right: one straight ahead of his body is to his eyes' left
            Assert.AreEqual(-26f, Look(Quaternion.AngleAxis(26f, Vector3.up), Vector3.forward).x, 1e-3f);
            // his nose down: the same one is over it
            Assert.AreEqual(15f, Look(Quaternion.AngleAxis(15f, Vector3.right), Vector3.forward).y, 1e-3f);
        }

        [Test]
        public void OneEarFlicksAtATimeAndComesBack()
        {
            var face = Face();
            float left = 0f, right = 0f;
            int still = 0;
            for (int i = 0; i < 7200; i++)
            {
                face.Step(Frame, MuleMood.Calm, null, false, s_Settings);
                Assert.AreEqual(0f, face.Flick.x * face.Flick.y, "never both");
                left = Mathf.Max(left, face.Flick.x);
                right = Mathf.Max(right, face.Flick.y);
                if (face.Flick == Vector2.zero) still++;
            }
            Assert.Greater(left, MuleFace.FlickTurn * 0.8f);
            Assert.Greater(right, MuleFace.FlickTurn * 0.8f);
            Assert.Greater(still, 6000, "mostly still");
        }
    }
}
