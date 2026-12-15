using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot or device whose shell is put together from parts (<see cref="RobotParts"/>, <see cref="DeviceParts"/>): one
    /// call for the places that assemble a copy by hand, where nothing wakes (edit-mode tools and tests).
    /// </summary>
    public static class MadeOfParts
    {
        /// <summary>Puts <paramref name="go"/> together if it is made of parts; true if it is.</summary>
        public static bool Assemble(GameObject go)
        {
            var robot = go.GetComponent<RobotParts>();
            if (robot != null) { robot.Assemble(); return true; }
            var device = go.GetComponent<DeviceParts>();
            if (device != null) { device.Assemble(); return true; }
            return false;
        }

        /// <summary>The behaviour a shell made of parts names in its definition, or null for any other prefab.</summary>
        public static ScriptableObject BehaviourOf(GameObject go)
        {
            var robot = go.GetComponent<RobotParts>();
            if (robot != null) return robot.Definition != null ? robot.Definition.Behaviour : null;
            var device = go.GetComponent<DeviceParts>();
            if (device != null) return device.Definition != null ? device.Definition.Behaviour : null;
            return null;
        }

        /// <summary>Whether the prefab is a shell made of parts.</summary>
        public static bool Is(GameObject go) => go.GetComponent<RobotParts>() != null || go.GetComponent<DeviceParts>() != null;
    }
}
