using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The basement under the entry shaft, where the team arrives.
    /// </summary>
    public sealed class BasementBuilder : SiteBuilder
    {
        public BasementBuilder(BuildSite site) : base(site) { }

        /// <summary>
        /// The basement the team arrives in (<see cref="Basement"/>), from the sewer's kit along the basement's frame: the way
        /// back behind an invisible wall (a few segments, then a cap), the car's stretch with the alcove and its shaft up to the
        /// lid, the shut gate and a segment beyond it closed by a cap; the sewer's lamps; the ladder's ends
        /// (<see cref="ShaftLadder"/>) and the storage robot's link up the shaft. (The street's lamps above, without shadows, are
        /// too high to reach its road: 11 m of range from about 5.5 m over the street, the road 4.9 m under it.)
        /// </summary>
        internal void BuildBasement()
        {
            if (Art.Sewer == null) return;
            var kit = Art.Sewer.GetComponent<SewerLocation>();
            if (kit == null || kit.Segments == null || kit.Segments.Length == 0) return;
            var frame = Layout.Cellar;
            GameObject Put(GameObject prefab, string name, Vector3 local, float yaw = 0f) =>
                prefab != null ? Place(prefab, name, frame.ToWorld(local), frame.Rotation * Quaternion.Euler(0f, yaw, 0f)) : null;
            const float seg = SewerPlan.SegmentLength;
            int seed = Layout.Seed & int.MaxValue;
            GameObject Segment(int i) => kit.Segments[(seed + i * 3) % kit.Segments.Length];
            // the way the car came by: seen, never walked or driven (the invisible wall across the tunnel), then a cap far in the dark
            var back = Put(kit.BackWall, "BasementBackWall", Vector3.zero);
            if (back != null) back.transform.localScale = new Vector3(1f, 0.75f, 1f); // up to the vault (4.5 m), not through the house's floor
            // (in the drive's pattern, DrivePath: the car arrives down this way from the endless tunnel, which carries on past
            // the cap while it arrives — the cap is hidden then)
            var pattern = kit.Tunnel != null && kit.Tunnel.Segments != null && kit.Tunnel.Segments.Length > 0 ? kit.Tunnel : null;
            for (int i = 1; i <= Basement.BackSegments; i++)
            {
                Put(pattern != null ? pattern.Segments[DrivePath.VariantOf(-i) % pattern.Segments.Length] : Segment(i + 5), $"BasementBack{i}", new Vector3(-i * seg, 0f, 0f));
                int side = DrivePath.LampSideOf(-i);
                var lamp = Put(kit.Lamp, $"BasementBackLamp{i}", new Vector3(-i * seg + seg / 2f, 2.3f, side * 3.55f), side > 0 ? 90f : -90f);
                SewerLamp.Set(lamp, DriveTunnel.LampColor, DriveTunnel.LampIntensity);
            }
            var cap = Put(kit.Cap, "BasementBackCap", new Vector3(-Basement.BackSegments * seg, 0f, 0f));
            if (pattern != null)
            {
                var approach = Put(pattern.gameObject, "BasementApproach", Vector3.zero).GetComponent<DriveTunnel>();
                approach.To = -Basement.BackSegments - 1;
                approach.HideWhileFollowing = cap;
                approach.BecomeApproach();
            }
            // the car's stretch; its last segment has the alcove with the shaft and the ladder (its lid from below is the sewer's: here the real one is in the floor)
            for (int i = 0; i < Basement.CarSegments; i++)
            {
                bool alcove = i == Basement.CarSegments - 1 && kit.Alcove != null;
                // (the kit's alcove is in its left wall: turned round about its middle when it stands in the right one, Basement.AlcoveSide)
                bool turned = alcove && Basement.AlcoveSide < 0;
                var go = Put(alcove ? kit.Alcove : Segment(i), alcove ? "BasementAlcove" : $"BasementSegment{i}", new Vector3((turned ? i + 1 : i) * seg, 0f, 0f), turned ? 180f : 0f);
                if (alcove) SetChild(go, "MetalShutLid", false);
            }
            // the gate the team opens from the far side after the house: shut here, its lever and the housing over the vault left out
            // (the housing would stand up through the house's floor)
            if (kit.GatePrefab != null)
            {
                var gate = Put(kit.GatePrefab.gameObject, "BasementGate", new Vector3(Basement.GateX, 0f, 0f));
                SetChild(gate, "ConcreteHousing", false);
                foreach (var lever in gate.GetComponentsInChildren<GateLever>(true)) lever.gameObject.SetActive(false);
                if (gate.TryGetComponent<SewerGate>(out var g) && g.LeverLight != null) g.LeverLight.gameObject.SetActive(false);
            }
            for (int i = 0; i < Basement.BeyondSegments; i++) Put(Segment(i + 2), $"BasementBeyond{i}", new Vector3(Basement.GateX + i * seg, 0f, 0f));
            Put(kit.Cap, "BasementFarCap", new Vector3(Basement.GateX + Basement.BeyondSegments * seg, 0f, 0f), 180f);
            // lamps: the car's stretch lit on alternate walls (opposite the alcove beside it), the way back dimmer and dimmer
            var warm = new Color(1f, 0.8f, 0.55f);
            void Lamp(string name, float x, int side, float share, float range)
            {
                SewerLamp.Scale(Put(kit.Lamp, name, new Vector3(x, 2.3f, side * 3.55f), side > 0 ? 90f : -90f), warm, share, range);
            }
            // (at the lamps' full strength: this is where the team arrives and finds the ladder)
            Lamp("BasementLamp", seg * 0.5f, Basement.AlcoveSide, 1f, 12f);
            Lamp("BasementLamp", seg * 1.5f, -Basement.AlcoveSide, 1f, 12f);
            Lamp("BasementLamp", Basement.AlcoveX, -Basement.AlcoveSide, 1f, 12f);
            // the ladder's ends: under the lid in the lobby (built with it, as a prop) and at its foot
            var shaft = Layout.HatchPosition;
            var path = Basement.ClimbPath(frame, shaft, Layout.ShaftExit);
            if (Art.ShaftLadder != null)
            {
                var foot = Place(Art.ShaftLadder, "ShaftLadderFoot", Basement.LadderFoot(frame), Quaternion.identity);
                if (foot.TryGetComponent<ShaftLadder>(out var ladder)) ladder.Setup(path, shaft, OpenKeys.Shaft);
            }
            // the storage robot's way up and down: a navmesh link from the ladder's foot to the lobby's floor, open with the lid
            if (Art.ShaftLink != null)
            {
                var go = Place(Art.ShaftLink, "ShaftLink", Vector3.zero, Quaternion.identity);
                if (go.TryGetComponent<Unity.AI.Navigation.NavMeshLink>(out var link))
                {
                    link.startPoint = path[0];
                    link.endPoint = path[path.Length - 1];
                    link.UpdateLink();
                    foreach (var lid in Root.GetComponentsInChildren<ShaftHatch>(true)) if (!lid.Exit) lid.Link = link; // (the entry's)
                    link.activated = false;
                }
            }
        }

        /// <summary>Shows or hides a child (any depth) of a placed kit piece by its name.</summary>
        static void SetChild(GameObject go, string name, bool on)
        {
            if (go == null) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == name) t.gameObject.SetActive(on);
        }
    }
}
