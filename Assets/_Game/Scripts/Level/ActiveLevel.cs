using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The level currently built on this peer (layout + scene root).</summary>
    public static class ActiveLevel
    {
        public static LevelLayout Layout { get; private set; }
        public static GameObject Root { get; private set; }
        /// <summary>Surfaces of the house (walls, floors, openings) that visual styles dress.</summary>
        public static LevelShell Shell { get; private set; }
        /// <summary>The prefabs the level was built from (the hammer's hole cuts its slab with them).</summary>
        public static LevelArt Art { get; private set; }
        /// <summary>The furniture placed in the house (one object per prop).</summary>
        public static IReadOnlyList<GameObject> Props => s_Props;
        static readonly List<GameObject> s_Props = new();
        static readonly List<Mesh> s_Meshes = new();

        /// <summary>The level stands whole (not being built a piece at a time).</summary>
        public static bool Ready { get; private set; }

        /// <summary>A piece of furniture added to the standing house (the cheat's showroom): the next one of <see cref="Props"/>.</summary>
        public static void AddProp(GameObject prop) => s_Props.Add(prop);

        /// <summary>Builds <paramref name="layout"/> from the prefabs in <paramref name="art"/>, replacing the previous level.</summary>
        public static GameObject Load(LevelLayout layout, LevelArt art)
        {
            foreach (var _ in LoadSteps(layout, art)) { }
            return Root;
        }

        /// <summary>Turns the directional lights (the moon or the sun) to where the sky's light stands over this house.</summary>
        static void AimSky(LevelLayout layout, DayTime time, WeatherSettings settings)
        {
            if (layout == null) return;
            var rotation = HouseWeather.SkyRotation(layout.Seed, time, settings);
            foreach (var source in LightSource.All)
                if (source != null && source.Light != null && source.Light.type == LightType.Directional) source.transform.rotation = rotation;
        }

        /// <summary>
        /// The same a piece at a time (<see cref="LevelBuilder.Steps"/>): the layout and the root are there from the first
        /// step, <see cref="Ready"/> only after the last.
        /// </summary>
        public static IEnumerable<bool> LoadSteps(LevelLayout layout, LevelArt art)
        {
            FrameBudget.Begin(Game.HouseStep.Clear);
            foreach (var step in ClearSteps()) yield return step; // the house before comes down a piece at a time (on the drive)
            Scopes.Begin(Scope.House); // this house's own values from here (none of the gap between the two)
            ShadowCache.Begin(); // (whether this house's lamps use the shadow cache: the player's setting as it is now)
            Layout = layout;
            Art = art;
            // the moon or the sun where it stands over this house (before the build: the window patches of the bounce follow it)
            if (Application.isPlaying) AimSky(layout, VisualStyles.Daytime, Stealth.Configs.Tuning.LevelOf(layout.Kind).Weather);
            var builder = new LevelBuilder(art, layout);
            Shell = builder.Shell;
            foreach (var _ in builder.Steps())
            {
                Root = builder.RootObject;
                yield return true;
            }
            Root = builder.RootObject;
            s_Props.AddRange(builder.Props);
            s_Meshes.AddRange(builder.Meshes);
            if (Application.isPlaying && Root.TryGetComponent<LightBudget>(out var budget)) budget.ApplyNow();
            Ready = true;
        }

        /// <summary>
        /// Pieces of the old house (children of its root, meshes) destroyed a frame when it comes down a piece at a time: a
        /// destroy's work comes at the frame's end, where the frame's budget does not see it.
        /// </summary>
        const int DismantlePerFrame = 60;

        /// <summary>The house being taken down a piece at a time.</summary>
        static GameObject s_Leaving;
        static readonly List<Mesh> s_LeavingMeshes = new();

        /// <summary>What is left of a house whose taking down was cut short (another house, the session's end) goes at once.</summary>
        static void DropLeaving()
        {
            if (s_Leaving != null)
            {
                LetLightsGo(s_Leaving);
                Object.Destroy(s_Leaving);
            }
            s_Leaving = null;
            foreach (var m in s_LeavingMeshes)
                if (m != null) Object.Destroy(m);
            s_LeavingMeshes.Clear();
        }

        /// <summary>
        /// Takes the level away a piece at a time: at once it is no longer the level (no layout, no root — the next can be
        /// built meanwhile), its navmesh is gone at once, then its pieces are destroyed a batch a step (one destroy of a
        /// whole house was a long frame on the drive). Outside play mode, at once.
        /// </summary>
        public static IEnumerable<bool> ClearSteps()
        {
            var root = Root;
            if (root == null || !Application.isPlaying) { Clear(); yield break; }
            var meshes = new List<Mesh>(s_Meshes);
            s_Meshes.Clear();
            Root = null;
            Clear(); // (the rest of the state; the root is ours now)
            s_Leaving = root;
            s_LeavingMeshes.AddRange(meshes);
            root.name += " (leaving)";
            if (root.TryGetComponent<Unity.AI.Navigation.NavMeshSurface>(out var surface)) surface.enabled = false; // its navmesh off now
            var t = root.transform;
            int n = 0;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                if (t == null) yield break;
                if (i >= t.childCount) continue;
                Object.Destroy(t.GetChild(i).gameObject);
                if (++n % DismantlePerFrame != 0) continue;
                FrameBudget.EndFrame();
                yield return true;
            }
            while (s_Leaving == root && s_LeavingMeshes.Count > 0)
            {
                for (int k = 0; k < DismantlePerFrame && s_LeavingMeshes.Count > 0; k++)
                {
                    int last = s_LeavingMeshes.Count - 1;
                    if (s_LeavingMeshes[last] != null) Object.Destroy(s_LeavingMeshes[last]);
                    s_LeavingMeshes.RemoveAt(last);
                }
                FrameBudget.EndFrame();
                yield return true;
            }
            if (s_Leaving == root) DropLeaving();
            FrameBudget.EndFrame(); // (what is destroyed is gone before the next house goes up)
            yield return true;
        }

        /// <summary>The lights that outlive the house leave its budget whole before the next house's budget meets them (a destroy waits for the frame's end).</summary>
        static void LetLightsGo(GameObject root)
        {
            if (Application.isPlaying && root.TryGetComponent<LightBudget>(out var budget)) budget.enabled = false;
        }

        public static void Clear()
        {
            Ready = false;
            DropLeaving();
            if (Root != null)
            {
                LetLightsGo(Root);
                if (Application.isPlaying) Object.Destroy(Root);
                else Object.DestroyImmediate(Root);
            }
            Root = null;
            Layout = null;
            Shell = null;
            ShadowRests.Forget();
            ShadowCache.Forget(); // (the house's shadow meshes go with it: none stays among the cache's casters)
            s_Props.Clear();
            foreach (var m in s_Meshes)
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            s_Meshes.Clear();
            Scopes.Begin(Scope.House); // the house is gone: its scoped values with it
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Layout = default;
            Root = default;
            s_Leaving = default;
            s_LeavingMeshes.Clear();
            Shell = default;
            Art = default;
            s_Props.Clear();
            s_Meshes.Clear();
            Ready = default;
        }
    }
}
