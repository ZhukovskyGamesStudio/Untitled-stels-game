using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// Everything a family of models brings (P27 step 4, Data/Styles/Families/&lt;family&gt;.asset): its versions of our meshes
    /// and materials, the wear levels of its paint, its whole-model replacements, its architecture kit and the share of the
    /// style's palette that recolours its materials. A loadable of the style config: the style's own family is loaded
    /// always, another (the derelict furniture of an abandoned house) only for a house that is furnished with it.
    /// </summary>
    public class FamilyContent : ScriptableObject
    {
        public ModelFamily Family;
        [Tooltip("The architecture pieces shaped like this family (null: the plain kit)")] public StyleKit Kit;
        public MeshVariants Meshes = new();
        public MaterialVariants Materials = new();
        [Tooltip("Wear levels of a material (derelict painted metal): each object takes one")]
        public WearVariants[] Wear = new WearVariants[0];
        [Tooltip("Models replaced as a whole (scans, the derelict furniture); each replacement loads with a house that places it")]
        public PropReplacement[] Props = new PropReplacement[0];

        [Header("The palette's share (this family's versions of the style config's materials, and their wear levels)")]
        public Material[] Building = new Material[0];
        public Material[] Furniture = new Material[0];
        public Material[] Robots = new Material[0];
        public Material[] Players = new Material[0];
    }
}
