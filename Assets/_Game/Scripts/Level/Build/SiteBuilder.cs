using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A builder of one part of the house (walls, slabs, doors…): works on a <see cref="BuildSite"/> and reaches what it
    /// shares through these shortcuts.
    /// </summary>
    public abstract class SiteBuilder
    {
        protected readonly BuildSite Site;

        protected SiteBuilder(BuildSite site) => Site = site;

        protected LevelArt Art => Site.Art;
        protected LevelLayout Layout => Site.Layout;
        protected HousePlan Plan => Site.Plan;
        protected Transform Root => Site.Root;
        protected int CurrentFloor => Site.CurrentFloor;
        protected LevelShell Shell => Site.Shell;
        protected List<GameObject> Props => Site.Props;
        protected List<Mesh> Meshes => Site.Meshes;

        protected GameObject Place(GameObject prefab, string name, Vector3 position, Quaternion rotation) => Site.Place(prefab, name, position, rotation);

        protected GameObject Block(GameObject prefab, string name, Vector3 center, Vector3 size, Quaternion? rotation = null) =>
            Site.Block(prefab, name, center, size, rotation);
    }
}
