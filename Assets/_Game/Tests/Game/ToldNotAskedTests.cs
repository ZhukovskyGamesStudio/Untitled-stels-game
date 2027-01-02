using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The things of a house are told when its state changes; none of them asks every frame.</summary>
    public class ToldNotAskedTests
    {
        sealed class FakeHouse : IWorldState
        {
            readonly KeySet m_Open = new();
            public void Switch(int key) => m_Open.Flip(key);
            public bool IsOpened(int key) => m_Open.Contains(key);
            public IKeySet Opened => m_Open;
            public int VaultSolved => 0;
            public int TerminalCharges(int terminal) => 0;
            public LiftState LiftAt(int lift) => default;
            public CodeEntry SafeEntry(int safe) => default;
            public double Now => 0;
        }

        static readonly Type[] Told =
        {
            typeof(StateInteractable), typeof(DoorPart), typeof(AutoDoor), typeof(Storage), typeof(WorldItem), typeof(VaultPanel), typeof(HatchLock),
            typeof(LiftButton), typeof(LiftDoor), typeof(LightSource), typeof(RoomLight),
            typeof(SafeBox), typeof(SafeKeypad), typeof(VaultConsole), typeof(StairLook),
        };

        /// <summary>Hundreds of these stand in a house: one that only waits for a word costs the frame nothing.</summary>
        [Test]
        public void WhatAHouseIsFullOfHasNoUpdate()
        {
            string[] frames = { "Update", "LateUpdate", "FixedUpdate" };
            // (a cage turns its prisoner's face to the players: the one of them that really moves every frame)
            var asking = typeof(AutoDoor).Assembly.GetTypes().Where(t => t != typeof(Cage) && Told.Any(b => b.IsAssignableFrom(t)))
                .Where(t => frames.Any(f => t.GetMethod(f, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null))
                .Select(t => t.Name).ToArray();
            Assert.IsEmpty(asking, "follow its keys with a KeyWatch, and move with WhileMoving, instead of asking in an Update");
        }

        /// <summary>One room's switch is that room's business: its lamps hear of it, the rest of the house does not.</summary>
        [Test]
        public void AChangeIsToldOnlyToThoseItConcerns()
        {
            var was = World.State;
            var state = new FakeHouse();
            int near = 0, far = 0;
            int here = OpenKeys.Lights(3), there = OpenKeys.Lights(4);
            void Broken() => throw new InvalidOperationException("broken listener");
            void Near() => near++;
            void Far() => far++;
            World.Changed.Listen(here, Broken);
            World.Changed.Listen(here, Near);
            World.Changed.Listen(there, Far);
            try
            {
                World.Set(state);
                World.Tell();
                near = far = 0;
                UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken listener");
                state.Switch(here);
                World.Tell();
                Assert.AreEqual((1, 0), (near, far), "switched: its own lamps, though one of them threw");
                World.Tell();
                Assert.AreEqual((1, 0), (near, far), "nothing changed: nobody is asked to look");
                state.Switch(OpenKeys.Storage(8, 1));
                World.Tell();
                Assert.AreEqual((1, 0), (near, far), "a drawer opened: no lamp hears of it");
                state.Switch(there);
                World.Tell();
                Assert.AreEqual((1, 1), (near, far), "the other room's");
                UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken listener");
                World.Set(new FakeHouse()); // (another house: nothing is open in it)
                World.Tell();
                Assert.AreEqual((2, 2), (near, far), "what was open is shut again");
            }
            finally
            {
                World.Changed.Unlisten(here, Broken);
                World.Changed.Unlisten(here, Near);
                World.Changed.Unlisten(there, Far);
                World.Set(was);
                World.Tell();
            }
            Assert.AreEqual(0, World.Changed.CountOf(here) + World.Changed.CountOf(there));
        }

        /// <summary>With its grille off a vent is a way in: E is the climb's there (<see cref="Stealth.Player.PullUp"/>), not the grille's.</summary>
        [Test]
        public void AGrilleTakenOffIsNoLongerAThingToUse()
        {
            var was = World.State;
            var go = new GameObject("Grille", typeof(VentGrille));
            try
            {
                var grille = go.GetComponent<VentGrille>();
                grille.Configure(3);
                var house = new FakeHouse();
                World.Set(house);
                Assert.IsTrue(grille.Usable(null), "screwed on");
                house.Switch(OpenKeys.Crawl(3));
                Assert.IsFalse(grille.Usable(null), "off");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                World.Set(was);
                World.Tell();
            }
        }
    }
}
