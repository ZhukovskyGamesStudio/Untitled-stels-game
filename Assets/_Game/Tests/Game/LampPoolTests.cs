using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Ceiling lamps that gather their light under themselves (<see cref="LightMath.PoolCookie"/>, the style's
    /// <see cref="StyleWorld.LampPool"/>): the look of a room with depth, for the eye only.
    /// </summary>
    public class LampPoolTests
    {
        float m_Shape;

        [SetUp] public void Keep() => m_Shape = LightMath.PanelShape;
        [TearDown] public void PutBack() => LightMath.PanelShape = m_Shape;

        /// <summary>
        /// The game's lamp (2026-12-10): a flat diffuser set in the ceiling. Its light falls off with the cosine from
        /// straight down, none of it goes level with the lamp or up — and in all it is the pooled lamp's light, so a room
        /// has as much light as it had.
        /// </summary>
        [Test]
        public void TheGamesLampIsAFlatPanelWithThePooledLampsWholeLight()
        {
            Assert.AreEqual(1f, LightMath.PanelShape, "the game's lamp is the flat panel (the cookie asset is drawn at this)");
            const float up = LightMath.SoftCeilingShare;
            for (float y = -1f; y <= 1f; y += 0.05f)
                Assert.AreEqual(Mathf.Clamp01(-y), LightMath.PoolCookie(y, up), 1e-4f, $"at {y:0.00}: the cosine below the ceiling, nothing level with it or above");
            float Flux()
            {
                // (over the sphere, in rings of the cosine: 2π · the cookie · the gain under the lamp)
                float sum = 0f;
                const int n = 2000;
                for (int i = 0; i < n; i++) sum += LightMath.PoolCookie(-1f + (i + 0.5f) * 2f / n, up) * (2f / n);
                return 2f * Mathf.PI * sum * LightMath.PoolGain(1f);
            }
            float flat = Flux();
            LightMath.PanelShape = 0f;
            float pooled = Flux();
            Assert.AreEqual(pooled, flat, pooled * 0.05f, "a flat panel sends the room what the pooled lamp did");
        }

        /// <summary>
        /// What the eye sees against what robots count (<see cref="LightSource.Brightness"/>: the even lamp). Under a
        /// flat panel the two part: straight below it the picture is <see cref="LightMath.PanelBoost"/> times the counted
        /// light, level with a standing body 4 m to the side about the same, further out less. Known and accepted for the
        /// picture (2026-12-10) — whether robots should count the panel's shape too is a balance decision not taken.
        /// </summary>
        [Test]
        public void UnderAFlatPanelThePictureIsBrighterThanRobotsCountAndDimmerFarToTheSide()
        {
            float Seen(float aside, float below = 1.9f) => LightMath.PoolCookie(-below / Mathf.Sqrt(below * below + aside * aside), 0f) * LightMath.PoolGain(1f);
            Assert.AreEqual(LightMath.PanelBoost, Seen(0f), 1e-3f, "straight under the lamp");
            Assert.That(Seen(4f), Is.InRange(0.8f, 1.2f), "4 m aside: the picture and the count agree");
            Assert.That(Seen(7f), Is.InRange(0.5f, 0.8f), "7 m aside (a big room's corner): the picture is the dimmer");
        }

        /// <summary>
        /// The lamp's cookie is an asset drawn once (AssetBuilder.LampCookie, again only under FORCE); the lamp's gain and
        /// the rooms' bounce read <see cref="LightMath.PoolCookie"/> live. The two must be one shape.
        /// </summary>
        [Test]
        public void TheLampsCookieAssetIsDrawnInTheShapeTheGameCounts()
        {
            var lamp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/RoomLight.prefab").GetComponent<RoomLight>();
            var cube = lamp.PoolCookie as Cubemap;
            Assert.IsNotNull(cube, "the pooled cookie is a cube map");
            if (!cube.isReadable) Assert.Ignore("the cookie asset is not readable here");
            const float up = LightMath.SoftCeilingShare;
            int mid = cube.width / 2;
            Assert.AreEqual(LightMath.PoolCookie(-1f, up), cube.GetPixel(CubemapFace.NegativeY, mid, mid).r, 0.03f, "straight down (rebuild the assets with FORCE=1 after changing the lamp's shape)");
            Assert.AreEqual(LightMath.PoolCookie(1f, up), cube.GetPixel(CubemapFace.PositiveY, mid, mid).r, 0.03f, "straight up");
            Assert.AreEqual(LightMath.PoolCookie(0f, up), cube.GetPixel(CubemapFace.PositiveX, mid, mid).r, 0.06f, "level with the lamp");
        }

        [Test]
        public void APooledLampShinesMostlyDownAndNothingMoreGoesUp()
        {
            LightMath.PanelShape = 0f; // (the lamp before the flat panel: still drawn at shape 0)
            const float up = LightMath.SoftCeilingShare;
            Assert.AreEqual(1f, LightMath.PoolCookie(-1f, up), 1e-4f, "straight down: all of it");
            Assert.AreEqual(LightMath.PoolSide, LightMath.PoolCookie(-0.03f, up), 0.03f, "level with the lamp: its side share");
            float before = 2f;
            for (float y = -1f; y <= 1f; y += 0.05f)
            {
                float v = LightMath.PoolCookie(y, up);
                Assert.LessOrEqual(v, before + 1e-4f, $"at {y:0.00}: the light only falls off from straight down to straight up");
                Assert.LessOrEqual(v, LightMath.Cookie(y, up) + 1e-4f, $"at {y:0.00}: never more than the even lamp gives — nothing new reaches a ceiling or the room above");
                before = v;
            }
        }

        /// <summary>
        /// Robots read the even lamp (<see cref="LightSource.Brightness"/>); the player sees the pooled one. The two must
        /// stay close: over all the directions below the lamp the pooled light, boosted, is about what the game counts,
        /// and nowhere is it more than half as much again or less than half.
        /// </summary>
        [Test]
        public void WhatThePlayerSeesStaysNearWhatTheRobotsCount()
        {
            LightMath.PanelShape = 0f; // (the pooled lamp's promise; the flat panel's is the test above)
            float sum = 0f;
            int n = 0;
            for (float down = 0.005f; down < 1f; down += 0.01f, n++)
            {
                float seen = LightMath.PoolCookie(-down, 0f) * LightMath.PoolBoost;
                sum += seen;
                Assert.That(seen, Is.InRange(0.5f, 1.5f), $"{down:0.00} of the way down: the look and the game too far apart");
            }
            Assert.That(sum / n, Is.InRange(0.85f, 1.1f), "in all, a pooled lamp gives the room what an even one does");
        }

        [Test]
        public void TheLampPrefabHasItsPooledCookieAndTheDefaultStyleUsesIt()
        {
            var lamp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/RoomLight.prefab").GetComponent<RoomLight>();
            Assert.IsNotNull(lamp.PoolCookie, "RoomLight has no pooled cookie (rebuild the prefab)");
            Assert.AreNotSame(lamp.SoftCookie, lamp.PoolCookie);
            var style = GameConfig.Load().Styles.Default;
            Assert.Greater(style.World.LampPool, 0f, $"{style.name}: even lamps — every room lit flat, like a toy shop");
            Assert.AreEqual(1f, style.World.LightScale, 1e-3f, $"{style.name}: the lamps' boost is the pooled lamps' own, not every light's");
        }
    }
}
