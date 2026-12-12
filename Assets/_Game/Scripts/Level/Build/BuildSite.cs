using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The house being built: its layout, the prefabs it is built from, the root everything goes under, and what the
    /// builders record while they build (the shell, the furniture, the meshes made). Every <see cref="SiteBuilder"/> works on one.
    /// </summary>
    public sealed class BuildSite
    {
        public readonly LevelArt Art;
        public readonly LevelLayout Layout;
        public readonly HousePlan Plan;
        /// <summary>The level's root while it is being built (and after).</summary>
        public Transform Root;
        /// <summary>The floor whose walls are being built.</summary>
        internal int CurrentFloor;

        /// <summary>Surfaces recorded while building.</summary>
        public LevelShell Shell { get; } = new();
        /// <summary>The furniture placed (not static-batched: styles swap its meshes; <see cref="PropBatches"/> merges it).</summary>
        public List<GameObject> Props { get; } = new();
        /// <summary>Meshes made while building (the city's): destroyed with the level.</summary>
        public List<Mesh> Meshes { get; } = new();

        public BuildSite(LevelArt art, LevelLayout layout)
        {
            Art = art;
            Layout = layout;
            Plan = layout.Plan;
        }

        public GameObject Place(GameObject prefab, string name, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(prefab, position, rotation, Root);
            go.name = name;
            return go;
        }

        /// <summary>A unit-cube prefab stretched to <paramref name="size"/> (and turned by <paramref name="rotation"/>).</summary>
        public GameObject Block(GameObject prefab, string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = Place(prefab, name, center, rotation ?? Quaternion.identity);
            go.transform.localScale = size;
            return go;
        }
    }
}
