using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The only place the game's code searches the whole scene (EncapsulationTests.SceneIsSearchedOnlyBySceneQuery): a
    /// search is a dependency on everything at once, so each one has a name here that says why it must see all of it.
    /// Anything else gets its references from the builder, a field or a registry.
    /// </summary>
    public static class SceneQuery
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        /// <summary>
        /// Every renderer in the scene — the house, the car, the players: a style dresses them all
        /// (<see cref="VisualStyles"/>), the development audit looks for pink ones.
        /// </summary>
        public static Renderer[] AllRenderers() => Object.FindObjectsByType<Renderer>();

        /// <summary>Every light in the scene: the shadow budget picks up lights that appeared (robots, doors, lamps).</summary>
        public static Light[] AllLights() => Object.FindObjectsByType<Light>();

        /// <summary>The scene's global post-processing volume (the styles' grade goes on it), or null.</summary>
        public static Volume GlobalVolume()
        {
            foreach (var v in Object.FindObjectsByType<Volume>())
                if (v.isGlobal) return v;
            return null;
        }

        /// <summary>The camera the picture is seen through: the local player's, else Unity's main camera (menus, the camp).</summary>
        public static Camera ViewCamera()
        {
            var me = LocalPlayer;
            return me != null && me.Camera != null ? me.Camera : Camera.main;
        }
    }
}
