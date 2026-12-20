using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// Prefabs of the style architecture (Prefabs/StyleKit, built by the asset builder from Art/Models/StyleKit):
    /// one per <see cref="Level.DecorKind"/>, plus the quad that carries floor and wall finishes. Decoration only:
    /// no colliders, no shadows.
    /// </summary>
    public class StyleKit : ScriptableObject
    {
        [Tooltip("The models of which family the pieces are shaped like")] [SerializeField] internal ModelFamily Family;
        [Tooltip("Indexed by DecorKind; the finish kinds use the Finish quad")]
        [SerializeField] internal GameObject[] Pieces = new GameObject[0];
        [SerializeField] internal GameObject Finish;
        [Tooltip("The bank vault's steel wall cladding and floor plate (every style: a vault looks like a vault)")]
        [SerializeField] internal Material VaultWall, VaultFloor;
        [Tooltip("Metres one texture repeat covers on the vault's walls / floor")]
        [SerializeField] internal float VaultWallTile = 2f, VaultFloorTile = 1f;
        [Tooltip("The metal strip over a doorway where two different floors meet")]
        [SerializeField] internal Material Threshold;
        [Tooltip("The wall angle of suspended ceilings: white painted steel")]
        [SerializeField] internal Material CeilingEdge;
        [Tooltip("The dark reveal between that wall angle and the wall (its Accent part)")]
        [SerializeField] internal Material CeilingGap;
        [Tooltip("The dead rooms' ruin, whatever the style: decals on the floor (rubble, scorch…) and on the walls (the first: a leak from the ceiling)")]
        [SerializeField] internal Material[] RuinFloor = new Material[0], RuinWall = new Material[0];
        [Tooltip("Standing water over a flooded dead room's floor")]
        [SerializeField] internal Material Flood;
        [Tooltip("What hangs on walls for the look of it, indexed by Level.WallThing (framed prints, signs, a thermostat, a grille)")]
        [SerializeField] internal GameObject[] Things = new GameObject[0];
        [Tooltip("A hospital corridor's band in each department's colour, indexed by Level.HospitalUnit (None: unused)")]
        [SerializeField] internal Material[] UnitBands = new Material[0];
    }

    /// <summary>Models made for one style only (its own guard robot): they win over the family's version.</summary>
    [Serializable]
    public class StyleMeshes
    {
        [SerializeField] internal VisualStyle Style;
        [Tooltip("-1 = every object; otherwise only objects registered with this variant (a player's department slot)")]
        public int Variant = -1;
        public Mesh[] From = new Mesh[0];
        public Mesh[] To = new Mesh[0];
    }
}
