using System.Reflection;
using NUnit.Framework;
using Stealth.Net;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>On a peer that does not drive, the car is put where its driver has it at the start of its frame, before anyone riding in it is placed.</summary>
    public class CarTransformTests
    {
        [TestCase("Car")]
        [TestCase("Van")]
        public void TheCarIsPlacedWhenItAsksNotAtNetcodesOwnMoment(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Vehicles/{name}.prefab");
            var transforms = prefab.GetComponentsInChildren<Unity.Netcode.Components.NetworkTransform>(true);
            Assert.AreEqual(1, transforms.Length, "one thing moves the car");
            Assert.IsInstanceOf<CarTransform>(transforms[0]);
            Assert.AreEqual(typeof(CarTransform), transforms[0].GetType().GetMethod("OnUpdate").DeclaringType, "Netcode's moment is left empty");
            Assert.Less(OrderOf<Car>(), OrderOf<Player.PlayerController>(), "the car has moved before its riders are put on their places");
        }

        static int OrderOf<T>() => typeof(T).GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
    }
}
