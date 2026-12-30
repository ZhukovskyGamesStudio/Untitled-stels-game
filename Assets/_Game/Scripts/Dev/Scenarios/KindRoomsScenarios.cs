using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Loading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): KindRoomsScenario.
    /// </summary>
    public sealed class KindRoomsScenarios : DevScenarioSet
    {
        internal KindRoomsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "kindrooms": one room type seen in several houses — a new house of a kind (`-housekind`, the hospital
        /// by default; `-specialty` for one kind of hospital) one after another (`-houses`, 4), and in each every room of the wanted types or posts (`-kinds`, KINDS: Infirmary, Cardiologist) shot
        /// from up to three of its corners, robots frozen; the kind «Plates» is the plates by the doors, «Signs» the hanging signs and the floor numbers. For a new room: does it read, and does it differ house to house.
        /// </summary>
        internal IEnumerator KindRoomsScenario()
        {
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var only = Arg("-kinds");
            var wanted = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            var kind = Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Hospital;
            int houses = int.TryParse(Arg("-houses"), out int n) ? n : 4;
            // (`-specialty Dental`: only hospitals of that specialty — the others are left unshot, up to 40 tries)
            bool special = Enum.TryParse<HospitalSpecialty>(Arg("-specialty"), out var spec);
            int tries = 0;
            yield return new WaitForSeconds(6f);
            int shots = 0;
            for (int h = 0; h < houses; h++)
            {
                var before = ActiveLevel.Layout;
                GameManager.Instance.StartHouseServer(kind);
                float t0 = Time.realtimeSinceStartup;
                while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return new WaitForSeconds(8f); // (built, its maps loaded, the lamps settled)
                var l = ActiveLevel.Layout;
                if (l == null || l == before) { Log($"kindrooms: house {h} did not load"); continue; }
                if (special && ClinicRooms.SpecialtyOf(l.Seed) != spec && ++tries < 40) { h--; continue; }
                int found = 0;
                bool entered = false;
                foreach (var r in l.Rooms)
                {
                    if (wanted != null && !wanted.Contains(r.Type.ToString()) && !wanted.Contains(r.Post.ToString())) continue;
                    found++;
                    int corner = 0;
                    foreach (var from in ThemedScenarios.CornersOf(l, r))
                    {
                        if (corner >= 3) break;
                        var to = r.Center + Vector3.up * 0.7f;
                        LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to);
                        yield return new WaitForSeconds(0.6f);
                        if (!entered) { entered = true; yield return new WaitForSeconds(4.5f); } // (the entry banner over the first shot: HudOverlays.ShowEntryBanner)
                        // (stood on a piece of furniture, or out of the room: not this room's picture)
                        if (Me.transform.position.y > LevelLayout.FloorY(r.Floor) + 0.4f || l.RoomAt(Me.transform.position + Vector3.up * 0.3f) != r) continue;
                        yield return Shot($"h{h}_seed{l.Seed}_{r.Type}{(r.Post == RoomPost.None ? "" : $"_{r.Post}")}_{r.Id}_{r.Area:0}m_c{corner}");
                        corner++;
                        shots++;
                    }
                }
                // (KINDS=Plates: the plates by the rooms' doors, every eighth, and the first of each kind of damage, mark and name, seen from two metres and from down the corridor)
                var plates = RoomPlates.Of(l);
                var kinds = new HashSet<string>();
                for (int i = 0; wanted != null && wanted.Contains("Plates") && i < plates.Count; i++)
                {
                    var told = $"{plates[i].Wear}{(plates[i].Mark == PlateMark.None ? "" : $"_{plates[i].Mark}")}{(plates[i].Person == 0 ? "" : plates[i].Card ? "_card" : "_name")}";
                    if (!kinds.Add(told) && i % 8 != 3) continue;
                    foreach (float far in new[] { 2f, 4.5f })
                    {
                        var p = plates[i];
                        var aside = Vector3.Cross(Vector3.up, p.Facing) * (far - 1.2f);
                        var stand = p.Position + p.Facing * 1.2f + aside;
                        stand.y = LevelLayout.FloorY(p.Floor);
                        if (l.RoomAt(stand + Vector3.up * 0.3f) is not { } at || !RoomPlates.Public(at)) continue;
                        LookAtFrom(new Pose(stand, Quaternion.LookRotation(Flat(p.Position - stand))), p.Position);
                        yield return new WaitForSeconds(entered ? 1.6f : 6f); // (a plate's letters appear within a second)
                        entered = true;
                        yield return Shot($"h{h}_seed{l.Seed}_Plate_{p.Number}_{p.Title}_{told}_{(p.Over ? "over" : "beside")}_{far:0}m");
                        shots++;
                    }
                }
                // (KINDS=Signs: up to six hanging signs from three metres before them, two floor numbers)
                if (wanted != null && wanted.Contains("Signs") && Wayfinding.Of(l) is { } ways)
                {
                    var spots = new List<(string name, Vector3 at, Vector3 facing, float far)>();
                    int step = Mathf.Max(1, ways.Posts.Count / 6);
                    for (int i = 0; i < ways.Posts.Count && spots.Count < 6; i += step) spots.Add(($"WaySign_{i}", ways.Posts[i].Position + Vector3.down * 0.3f, ways.Posts[i].Facing, 2.4f));
                    for (int i = 0; i < ways.Plates.Count && i < 2; i++) spots.Add(($"FloorSign_{ways.Plates[i].Number}", ways.Plates[i].Position, ways.Plates[i].Facing, 1.3f));
                    foreach (var (name, at, facing, far) in spots)
                    {
                        var stand = at + facing * far;
                        stand.y = LevelLayout.FloorY(LevelLayout.FloorOf(at.y));
                        LookAtFrom(new Pose(stand, Quaternion.LookRotation(Flat(-facing))), at);
                        yield return new WaitForSeconds(entered ? 1.6f : 6f);
                        entered = true;
                        yield return Shot($"h{h}_seed{l.Seed}_{HospitalProfile.SignsOf(l.Seed)}_{name}");
                        shots++;
                    }
                }
                // (KINDS=Entrance: the main door from the street, straight on and from either side)
                if (wanted != null && wanted.Contains("Entrance") && l.Doorways.Find(d => d.Street == StreetDoor.Main) is { Street: StreetDoor.Main } main)
                {
                    var way = Flat(main.Position - l.Lobby.Center);
                    var axis = main.Rotation * Vector3.forward;
                    var outward = Vector3.Dot(axis, way) < 0f ? -axis : axis;
                    foreach (float aside in new[] { 0f, -7f, 7f })
                    {
                        var stand = main.Position + outward * 9f + Vector3.Cross(Vector3.up, outward) * aside;
                        stand.y = l.GroundY + 0.15f; // (over a lawn, solid 10 cm up)
                        LookAtFrom(new Pose(stand, Quaternion.LookRotation(Flat(main.Position - stand))), main.Position + Vector3.up * 2f);
                        yield return new WaitForSeconds(entered ? 1.6f : 6f);
                        entered = true;
                        yield return Shot($"h{h}_seed{l.Seed}_Entrance_{aside:0}");
                        shots++;
                    }
                }
                Log($"kindrooms: house {h} (seed {l.Seed}): {found} rooms of {only}");
            }
            Log($"kindrooms: {shots} shots");
        }
    }
}
