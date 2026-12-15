using System;
using Stealth.Enemies;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Stealth.Tests
{
    /// <summary>
    /// A robot or device prefab as the game shows it. A shell made of parts (<see cref="RobotParts"/>, <see cref="DeviceParts"/>)
    /// holds no model, so it is copied into the scene and put together (the copy goes on <see cref="Dispose"/>); any other
    /// prefab is looked at as it is.
    /// </summary>
    public sealed class AssembledRobot : IDisposable
    {
        /// <summary>The robot to look at: the assembled copy, or the prefab itself.</summary>
        public GameObject Go { get; }

        readonly bool m_Copy;

        public AssembledRobot(GameObject prefab)
        {
            if (!MadeOfParts.Is(prefab)) { Go = prefab; return; }
            Go = Object.Instantiate(prefab);
            Go.name = prefab.name;
            MadeOfParts.Assemble(Go);
            m_Copy = true;
        }

        public void Dispose()
        {
            if (m_Copy && Go != null) Object.DestroyImmediate(Go);
        }
    }
}
