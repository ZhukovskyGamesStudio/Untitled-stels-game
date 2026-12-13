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
        [SerializeField] internal AnimationSettings Animation = new();
    }
}
