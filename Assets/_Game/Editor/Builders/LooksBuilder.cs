using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Level;
using Unity.Loading;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's other models of the containers (<see cref="PropLooks"/>): broken ones and look-alikes from
    /// Tools/Blender/broken_furniture.py and plain_furniture.py (Art/Models/Props/Looks) → Prefabs/Props/Looks, named
    /// "&lt;Kind&gt;_broken2". What a model kept of its kind's own is painted as that prefab is; what was made anew (planks, racks,
    /// trays) goes by its name (<see cref="NewParts"/>). Nothing opens there: no Storage, no loose things.
    /// </summary>
    public static class LooksBuilder
    {
        internal const string LookPrefabs = LevelPrefabBuilder.PropPrefabs + "/Looks";

        /// <summary>
        /// The parts the two scripts make anew, by how their names begin (the longest one counts): the material the prefab
        /// wears, and what it is made of under the surface sets (surface, colour — <see cref="SurfacesBuilder"/>).
        /// </summary>
        internal static readonly Dictionary<string, (string material, string surface, string color)> NewParts = new()
        {
            // broken: weathered boards nailed over, their nails, drawer runners, the pale inside of a board, fallen plaster
            ["Plank"] = ("Wood", "timber", "9A8768"), ["Nail"] = ("Metal", "iron", "55504A"), ["Runner"] = ("Metal", "galvanized", "8A8D8F"),
            ["Core"] = ("Wood", "timber", "C9AE82"), ["Rubble"] = ("PropBody", "plaster_ceiling", "A8A297"),
            // look-alikes: painted and plated frames, trays, boards, bins, bags
            ["Frame"] = ("Rack", "powdercoat", "3A3D42"), ["FrameBlue"] = ("Rack", "powdercoat", "3F5C7A"), ["FrameRed"] = ("Rack", "powdercoat", "A8452E"),
            ["Chrome"] = ("Metal", "chrome", "C8CCCE"), ["Steel"] = ("Metal", "steel_matt", "B6BABC"), ["Brass"] = ("Metal", "brass", "B08D57"), // (bare "steel" lies on a tray in pale and dark blotches)
            ["White"] = ("PropBody", "powdercoat", "DEDFDB"), ["Board"] = ("PropBody", "laminate", "CFC9BC"), ["Oak"] = ("Wood", "wood", "A47A4E"),
            ["Castor"] = ("Rubber", "rubber", "2A2A2D"), ["Bin"] = ("PropBody", "plastic", "8C9094"), ["BinBlue"] = ("PropBody", "plastic", "4A6F96"),
            ["Bag"] = ("ClothGrey", "cloth", "D9D6CC"), ["BagBlue"] = ("ClothGrey", "cloth", "7F9DB5"), ["Linen"] = ("ClothBeige", "cloth", "E4E2DA"),
            ["Tower"] = ("Rack", "plastic", "26282B"),
        };

        /// <summary>Small bits nothing bumps into.</summary>
        static readonly string[] s_NoCollider = { "Nail", "Rubble", "Core", "Runner" };

        /// <summary>What a screen or a lamp of a broken piece wears instead of its glow.</summary>
        static readonly Dictionary<string, string> s_Dead = new()
        {
            ["PropScreen"] = "ScreenOff", ["ApplianceDisplay"] = "ScreenOff", ["LampShade"] = "ClothBeige", ["LampBulb"] = "PropBody", ["LampLit"] = "PropBody",
        };

        /// <summary>The new part's row its name falls under, if it is one.</summary>
        internal static bool IsNew(string part, out (string material, string surface, string color) row)
        {
            string best = null;
            foreach (string name in NewParts.Keys)
                if (part.StartsWith(name, System.StringComparison.Ordinal) && (best == null || name.Length > best.Length)) best = name;
            row = best != null ? NewParts[best] : default;
            return best != null;
        }

        /// <summary>After the kinds' own prefabs: a look is painted by its kind's.</summary>
        internal static void BuildLooks(LevelArt art)
        {
            var list = new List<PropPrefab>();
            foreach (var kind in PropLooks.Kinds())
            {
                var own = art.Prop(kind);
                if (own == null) { Debug.LogWarning($"[Builder] no {kind}: its other models are left out"); continue; }
                foreach (byte look in PropLooks.Of(kind))
                {
                    string name = kind + PropLooks.Suffix(look), file = FileOf(kind) + PropLooks.Suffix(look);
                    if (!RoomsBuilder.HasModel(file)) { Debug.LogWarning($"[Builder] no model {file} yet: it is left out"); continue; }
                    var prefab = Prefab($"{LookPrefabs}/{name}.prefab", () => Look(name, file, kind, look, own));
                    var id = LoadableObjectIdEditorUtility.CreateLoadableObjectId(prefab);
                    list.Add(new PropPrefab { Kind = kind, Look = look, Prefab = new Loadable<GameObject>(in id) });
                }
            }
            // (loadable, as the rooms' pieces are: a house loads only those it places — HouseManifest.Looks)
            static Object Of(PropPrefab p) => p.Prefab != null ? LoadableObjectIdEditorUtility.LoadableObjectIdToObject(p.Prefab.LoadableObjectId) : null;
            if (art.LookProps != null && art.LookProps.Length == list.Count
                && art.LookProps.Zip(list, (a, b) => a.Kind == b.Kind && a.Look == b.Look && Of(a) == Of(b) && Of(a) != null).All(x => x)) return;
            art.LookProps = list.ToArray();
            EditorUtility.SetDirty(art);
        }

        /// <summary>The kind's model file: MedFridge → med_fridge.</summary>
        internal static string FileOf(PropKind kind) =>
            string.Concat(kind.ToString().Select((c, i) => char.IsUpper(c) ? (i > 0 ? "_" : "") + char.ToLowerInvariant(c) : c.ToString()));

        static GameObject Look(string name, string file, PropKind kind, byte look, GameObject own)
        {
            var go = LevelPrefabBuilder.PropObject(name, file, "PropBody", "PropAccent", "PropScreen");
            var parts = own.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (IsNew(r.name, out var row)) r.sharedMaterial = M(row.material);
                else if (Like(parts, r.name) is { } model)
                {
                    r.sharedMaterial = PropLooks.IsBroken(look) && s_Dead.TryGetValue(model.sharedMaterial.name, out string dead) ? M(dead) : model.sharedMaterial;
                    r.shadowCastingMode = model.shadowCastingMode;
                }
                else Debug.LogWarning($"[Builder] {name}: nothing in {kind} is like its part {r.name}");
                if (s_NoCollider.Any(n => r.name.StartsWith(n, System.StringComparison.Ordinal)))
                    foreach (var c in r.GetComponents<Collider>()) Object.DestroyImmediate(c);
            }
            if (PropLooks.IsPlain(look)) RoomsBuilder.OwnLamp(go, kind); // (whole: its lamp burns as the kind's does)
            return go;
        }

        /// <summary>The kind's part a kept one is of: the same name, else of the same role (Body, Accent, Trim, Eye) the one named most alike.</summary>
        static MeshRenderer Like(MeshRenderer[] own, string part)
        {
            string role = Role(part);
            MeshRenderer best = null;
            int most = -1;
            foreach (var r in own)
            {
                if (r.name == part) return r;
                if (Role(r.name) != role) continue;
                int same = 0;
                while (same < r.name.Length && same < part.Length && r.name[same] == part[same]) same++;
                if (same <= most) continue;
                most = same;
                best = r;
            }
            return best;
        }

        static string Role(string part) =>
            part.StartsWith("Eye") ? "Eye" : part.StartsWith("Accent") ? "Accent" : part.StartsWith("Trim") ? "Trim" : part.StartsWith("Body") ? "Body" : null;
    }
}
