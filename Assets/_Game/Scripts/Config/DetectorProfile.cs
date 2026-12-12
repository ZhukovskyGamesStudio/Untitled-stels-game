using System;
using UnityEngine;

namespace Stealth.Enemies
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
