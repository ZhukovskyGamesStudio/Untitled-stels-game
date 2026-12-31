using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furniture of the layout: each piece placed, recorded into the shell, dressed (screens, pictures), its grey
    /// stand-ins stepping aside where the server lays the real thing.
    /// </summary>
    public sealed class PropPlacer : SiteBuilder
    {
        public PropPlacer(BuildSite site) : base(site) { }

        Dictionary<int, HashSet<int>> m_Dressed;   // the spots where the server lays the real thing (PropDressing): their stand-ins hide

        /// <summary>
        /// A piece's screens with nothing to show (the models' glowing screen material): off, static, no signal, the boot menu
        /// or cracked, by whose screen it is and the house's seed (<see cref="ScreenLooks"/>) — before the style dresses the
        /// piece. Little displays keep their glow.
        /// </summary>
        void DressScreens(GameObject go, PropKind kind, int seed)
        {
            var screens = Art.Screens;
            if (screens == null || screens.Length == 0 || screens[0] == null) return;
            int picture = ScreenLooks.DisplayOf(kind);
            bool used = ScreenLooks.InUse(kind);
            if (used && picture < 0) return; // (its screens are its own business: the terminal's pictures, the console's)
            if (picture >= 0 && Art.Displays != null)
            {
                // an appliance's own little display: what such a thing shows, or dark (never dark on what the players use)
                bool dark = !used && ScreenLooks.DisplayDark(seed);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.sharedMaterial != screens[0]) continue;
                    r.sharedMaterial = dark ? screens[1 + (int)ScreenLook.Off] : Art.Displays;
                    if (!dark) LiveScreens.AddDisplay(r, picture);
                }
                return;
            }
            var look = ScreenLooks.Pick(seed, ScreenLooks.KindOf(kind));
            var to = 1 + (int)look < screens.Length ? screens[1 + (int)look] : null;
            if (to == null) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.sharedMaterial != screens[0]) continue;
                var size = r.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < ScreenLooks.SmallScreen) continue;
                r.sharedMaterial = to;
                LiveScreens.Add(r, look);
            }
        }

        /// <summary>The piece's own picture (<see cref="PropPictures"/>): its board's writing, its mirror's state.</summary>
        void DressPictures(GameObject go, PropKind kind, int seed, bool broken)
        {
            if (Art.Pictures == null || !PropPictures.TryPick(kind, Layout.Kind, seed, out var pick, broken) || (int)pick.Kind >= Art.Pictures.Length) return;
            var material = Art.Pictures[(int)pick.Kind];
            if (material == null) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (pick.Part != null ? !r.name.StartsWith(pick.Part, System.StringComparison.Ordinal) : r.sharedMaterial != Art.Mirror) continue;
                r.sharedMaterial = material;
                LiveScreens.AddPicture(r, pick.Faces);
                if (pick.Kind != PictureKind.Mirror) continue;
                var room = Layout.RoomAt(go.transform.position + Vector3.up * 0.3f);
                LiveMirror.Add(r, room != null ? room.Center + Vector3.up * 1.5f : go.transform.position + go.transform.forward, room != null ? room.Id : -1);
            }
        }

        /// <summary>The <paramref name="i"/>-th prop of the layout placed and set up (its index is what its drawers, its uses and its looks go by).</summary>
        internal GameObject PlaceProp(int i)
        {
            var l = Layout;
            var p = l.Props[i];
            var prefab = Art.Prop(p.Kind, p.Look);
            if (prefab == null) return null;
            var go = Place(prefab, p.Kind.ToString(), p.Position, Quaternion.Euler(0, p.RotationY, 0));
            RecordProp(go, p.Kind, LevelLayout.FloorOf(p.Position.y));
            if (go.TryGetComponent<Items.SafeBox>(out var safe))
            {
                safe.Configure(i, l.Seed);
                if (l.CodeSafeOf(i) is { } code) safe.SetCode(code.Alphabet, code.Code); // a keypad instead of the dial
            }
            if (go.TryGetComponent<Interactable>(out var use)) use.Configure(i);
            if (go.TryGetComponent<Items.Storage>(out var storage)) storage.Configure(i);
            if (go.TryGetComponent<DeskChair>(out var chair) && ConsoleSeats.ConsoleOf(l, i) is var console and >= 0) chair.StandAt(console, l.Props[console]);
            if (go.TryGetComponent<PropVariants>(out var variants)) variants.Dress(LevelRandom.Mix(l.Seed, Salt.PropVariants, i)); // its coats, its books
            if (go.TryGetComponent<AccentParts>(out var accent)) accent.Wear(DecorLooks.AccentOf(l)); // (a ward's beds, curtains and sofa in the hospital's colour)
            if (go.TryGetComponent<PropFiller>(out var filler)) filler.Fill(l.Seed, i, m_Dressed != null && m_Dressed.TryGetValue(i, out var dressed) ? dressed : null); // its books and magazines
            if (!PropLooks.IsBroken(p.Look)) DressScreens(go, p.Kind, LevelRandom.Mix(l.Seed, Salt.Screens, i));
            DressPictures(go, p.Kind, LevelRandom.Mix(l.Seed, Salt.Pictures, i), PropLooks.IsBroken(p.Look));
            if (go.TryGetComponent<SecurityTerminal>(out var terminal))
                foreach (var t in l.Terminals)
                    if (t.prop == i) terminal.Configure(i, t.kind, l.KioskTerminals.Contains(i));
            Props.Add(go);
            return go;
        }

        /// <summary>
        /// The collision shapes of the furniture to come, worked out on a worker thread: left to the first copy of a piece
        /// as it is placed, one big mesh was a step of up to 30 ms. Done at once outside a budgeted build, by the placing.
        /// </summary>
        internal IEnumerable<bool> BakeColliders()
        {
            if (!FrameBudget.Running) yield break;
            var seen = new HashSet<GameObject>();
            var shapes = new HashSet<(EntityId mesh, bool convex, MeshColliderCookingOptions how)>();
            foreach (var p in Layout.Props)
            {
                if (FrameBudget.Over) yield return true;
                var prefab = Art.Prop(p.Kind, p.Look);
                if (prefab == null || !seen.Add(prefab)) continue;
                foreach (var c in prefab.GetComponentsInChildren<MeshCollider>(true))
                    if (c.sharedMesh != null && c.sharedMesh.isReadable) shapes.Add((c.sharedMesh.GetEntityId(), c.convex, c.cookingOptions));
            }
            foreach (var step in FrameBudget.Await(Task.Run(() =>
            {
                foreach (var (mesh, convex, how) in shapes) Physics.BakeMesh(mesh, convex, how);
            }))) yield return step;
        }

        /// <summary>The footprint of the placed model on the map (glowing bits such as lamp shades and screens are left out).</summary>
        void RecordProp(GameObject go, PropKind kind, int floor)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name.StartsWith("Eye")) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any || kind is PropKind.Hatch or PropKind.ShaftHatch) return;
            Shell.Props.Add(new MapProp { Floor = floor, Kind = kind, Area = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z) });
        }

        /// <summary>Which spots get the real thing (the server's dressing, worked out here from the same seed): the stand-ins step aside.</summary>
        internal void PlanDressing()
        {
            var dressing = Stealth.Configs.Tuning.LevelOf(Layout.Kind).Loot.Dressing ?? new Items.DressingSettings();
            m_Dressed = Items.PropDressing.Dressed(Items.PropDressing.Plan(Layout, Items.PropDressing.Stream(Layout), dressing,
                kind => Art.Prop(kind) is { } prefab ? prefab.GetComponent<Items.PropSpots>()?.Set : null));
        }
    }
}
