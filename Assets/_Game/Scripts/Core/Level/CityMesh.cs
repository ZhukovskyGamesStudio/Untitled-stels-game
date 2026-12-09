using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A city model (<see cref="CityPropKind"/>, Tools/Blender/street.py): its parts, the slot each is drawn with and where
    /// each sits in the model. The level builder merges every placed copy into the city's one mesh (no objects, no renderers).
    /// </summary>
    [System.Serializable]
    public class CityMesh
    {
        public CityPropKind Kind;
        public Mesh[] Meshes = new Mesh[0];
        public CitySlot[] Slots = new CitySlot[0];
        public Matrix4x4[] Locals = new Matrix4x4[0];
    }
}
