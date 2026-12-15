using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// One neck of the ceiling motion sensor: the ring segments of its cable (pivots under the body's root, hub first) and
    /// where the cable leaves the hub and meets its head at rest — set by the asset builder from the model, bent along
    /// <see cref="NeckCurve"/> by <see cref="MotionSensor"/> every frame.
    /// </summary>
    [Serializable]
    public sealed class MotionNeck
    {
        [Tooltip("The cable's segment pivots, from the hub to the head.")]
        [SerializeField] internal Transform[] Segments = new Transform[0];
        [Tooltip("Where along the cable each segment sits, 0 at the hub, 1 at the head (from the model's rest pose).")]
        [SerializeField] internal float[] At = new float[0];
        [Tooltip("Where the cable leaves the hub and in which direction (the sensor's local space).")]
        [SerializeField] internal Vector3 Start, StartDirection;
        [Tooltip("Where the cable meets the back of the head and in which direction (the head pivot's local space).")]
        [SerializeField] internal Vector3 End, EndDirection;
    }
}
