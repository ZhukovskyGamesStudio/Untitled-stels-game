using System;
using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>
    /// Tuning of one kind of robot or device: a separate asset next to its prefab (…Config.asset), so that changing the
    /// numbers never conflicts with changing the prefab.
    /// </summary>
    public abstract class DetectorProfile : ScriptableObject
    {
        [Tooltip("How its body is animated. A robot made of parts (RobotParts) reads its definition's animation set instead.")]
        [SerializeField] internal AnimationSettings Animation = new();
    }
}
