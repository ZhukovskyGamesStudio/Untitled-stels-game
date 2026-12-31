using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Turns a <see cref="LevelLayout"/> into scene objects, step by step: the yard, the slabs, the walls of every floor,
    /// lamps and stairs, doors, the city, utilities, furniture, the basement. Everything is instantiated from the prefabs of
    /// <see cref="LevelArt"/>; each part of the house has its own builder over one <see cref="BuildSite"/>.
    /// </summary>
    public sealed class LevelBuilder
    {
        readonly BuildSite m_Site;
        readonly SlabBuilder m_Slabs;
        readonly WallBuilder m_Walls;
        readonly DoorPlacer m_Doors;
        readonly FixtureBuilder m_Fixtures;
        readonly PropPlacer m_Props;
        readonly BasementBuilder m_Basement;
        readonly CityBuilder m_City;
        readonly WaySignPlacer m_Ways;

        /// <summary>Surfaces recorded while building.</summary>
        public LevelShell Shell => m_Site.Shell;
        /// <summary>The furniture placed (not static-batched: styles swap its meshes; <see cref="PropBatches"/> merges it).</summary>
        public List<GameObject> Props => m_Site.Props;
        /// <summary>Meshes made while building (the city's): destroyed with the level.</summary>
        public List<Mesh> Meshes => m_Site.Meshes;

        public LevelBuilder(LevelArt art, LevelLayout layout)
        {
            m_Site = new BuildSite(art, layout);
            m_Slabs = new SlabBuilder(m_Site);
            m_Doors = new DoorPlacer(m_Site);
            m_Walls = new WallBuilder(m_Site, m_Doors);
            m_Fixtures = new FixtureBuilder(m_Site);
            m_Props = new PropPlacer(m_Site);
            m_Basement = new BasementBuilder(m_Site);
            m_City = new CityBuilder(m_Site);
            m_Ways = new WaySignPlacer(m_Site);
        }

        /// <summary>The level's root while it is being built (and after).</summary>
        public GameObject RootObject => m_Site.Root != null ? m_Site.Root.gameObject : null;

        /// <summary>Builds the whole level at once.</summary>
        public GameObject Build()
        {
            foreach (var _ in Steps()) { }
            return RootObject;
        }

        /// <summary>
        /// Builds the level a piece at a time (each step a few hundredths of a second): the drive to the next house builds it
        /// over several frames while the drive scene goes on (<see cref="ActiveLevel.LoadSteps"/>).
        /// </summary>
        public IEnumerable<bool> Steps()
        {
            var l = m_Site.Layout;
            var root = Object.Instantiate(m_Site.Art.LevelRoot);
            root.name = $"Level_{l.Seed}";
            m_Site.Root = root.transform;
            LiveScreens.Clear();
            LiveMirror.Clear();

            FrameBudget.Begin(Game.HouseStep.Slabs);
            // Ground under the building, slabs between floors (holes for stairs and atriums), the roof, the yard and its fence.
            // (a step by the frame's budget between them: together they were a step of up to 80 ms, 2026-12-21 play log)
            for (int f = 0; f < l.Floors; f++)
            {
                m_Slabs.BuildSlab(f);
                if (FrameBudget.Over) yield return true;
            }
            m_Slabs.BuildRoof();
            if (FrameBudget.Over) yield return true;
            m_Slabs.BuildGrates();
            m_Slabs.BuildRisers();
            if (FrameBudget.Over) yield return true;
            m_Slabs.BuildYard();
            yield return true;

            FrameBudget.Begin(Game.HouseStep.Windows);
            m_Walls.CutWindows();
            if (FrameBudget.Over) yield return true;
            FrameBudget.Begin(Game.HouseStep.Walls);
            for (int f = 0; f < l.Floors; f++)
            {
                m_Site.CurrentFloor = f;
                foreach (var step in m_Walls.BuildWalls(f)) yield return step;
            }
            FrameBudget.Begin(Game.HouseStep.Lights);
            foreach (var r in l.Rooms)
            {
                m_Fixtures.BuildLights(r);
                if (FrameBudget.Over) yield return true; // (the whole house's at once was a step of up to 65 ms)
            }
            foreach (var step in m_Fixtures.BuildProbes()) yield return step;
            if (m_Site.Art.LiveMirror != null) m_Site.Place(m_Site.Art.LiveMirror, "LiveMirror", Vector3.zero, Quaternion.identity);
            foreach (var s in l.Stairs)
            {
                m_Fixtures.BuildStair(s);
                if (FrameBudget.Over) yield return true;
            }
            yield return true;
            FrameBudget.Begin(Game.HouseStep.Doors);
            foreach (var step in m_Doors.PlaceDoors()) yield return step;
            foreach (var step in m_Walls.BuildFacade()) yield return step;
            foreach (var step in m_Ways.PlaceSigns()) yield return step; // (a hospital's: hung at the forks, the floor numbers in the stairwells)
            yield return true;
            // static batching a piece at a time (the whole house in one call was the drive's longest frame, ~0.5 s)
            if (Application.isPlaying)
                foreach (var step in StaticBatching.CombineStaticSteps(root)) yield return step;
            yield return true;
            FrameBudget.Begin(Game.HouseStep.City);
            foreach (var step in m_City.BuildCitySteps(l.SizeX, l.SizeZ)) yield return step; // one mesh of its own: not static-batched
            yield return true;
            FrameBudget.Begin(Game.HouseStep.Utilities);
            foreach (var step in m_Fixtures.BuildUtilitiesSteps()) yield return step; // (in one go a step of up to 95 ms)
            yield return true;
            foreach (var step in m_Fixtures.BuildSwitches()) yield return step;
            yield return true;
            FrameBudget.Begin(Game.HouseStep.Props);
            m_Props.PlanDressing();
            if (FrameBudget.Over) yield return true;
            foreach (var step in m_Props.BakeColliders()) yield return step;
            for (int i = 0; i < l.Props.Count; i++)
            {
                m_Props.PlaceProp(i);
                if (FrameBudget.Over) yield return true; // (by the frame's budget: 80 at a time was a 50 ms step)
            }
            m_Fixtures.BuildCodeNotes(); // after the props: they lie on them
            if (FrameBudget.Over) yield return true;
            m_Fixtures.BuildSealedRoom();
            if (FrameBudget.Over) yield return true;
            m_Fixtures.BuildFireLadders();
            m_Fixtures.BuildTheoristFlat();
            if (FrameBudget.Over) yield return true;
            m_Basement.BuildBasement(); // after the props: the lid over the shaft is one
        }
    }
}
