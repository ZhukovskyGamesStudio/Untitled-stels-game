using Stealth.Level;
using Stealth.Player;
using System.Collections;
using System.Linq;
using UnityEngine;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): BasementScenario.
    /// </summary>
    public sealed class BasementScenarios : DevScenarioSet
    {
        internal BasementScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "basement" (2026-12-12): the apartment block over its technical basement, where the conspiracy theorist
        /// lives — the street a floor up (the street door from outside, the yard), the basement (its corridor, the hatches,
        /// the lift's sealed shaft), the lift on the street's floor; then his room: the hatch upstairs with its two locks,
        /// a boarded door, a note, the room inside with the clothes and the hatch from below.
        /// </summary>
        internal IEnumerator BasementScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(6f);
            LevelLayout l = null;
            foreach (var kind in new[] { HouseKind.Apartments, HouseKind.Office })
            {
                var before = ActiveLevel.Layout;
                GameManager.Instance.StartConspiracyHouseServer(kind);
                float t0 = Time.realtimeSinceStartup;
                while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before || ActiveLevel.Layout.Kind != kind) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return new WaitForSeconds(8f);
                // (the new house brought its own robots)
                Me.Cheats.RequestCheat(Cheat.KillRobots, true);
                Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
                yield return new WaitForSeconds(1f);
                l = ActiveLevel.Layout;
                Log($"basement: {kind}: objective {l.Objective}, ground {l.Ground}, floors {l.Floors}, lifts {l.Lifts.Count}, sealed room {l.SealedRoom}, entry {l.EntryRoom} f{l.Plan.Rooms[l.EntryRoom].Floor}, exit {l.ExitRoom} f{l.Plan.Rooms[l.ExitRoom].Floor}");
                if (kind == HouseKind.Apartments) { yield return Apartments(l); yield return Theorist(l); }
                if (l.Objective == ObjectiveKind.Conspiracy) { yield return Sealed(l); break; }
            }
        }

        /// <summary>The conspiracy theorist's flat (TheoristFlat): its door from the landing, his rooms' walls, a pile of folders; the map in the hand.</summary>
        IEnumerator Theorist(LevelLayout l)
        {
            var papers = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("TheoristPaper_")).ToList();
            var folders = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("SecretFolder_")).ToList();
            int threads = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name.StartsWith("TheoristThread_"));
            Log($"basement: theorist's flat {l.MapFlat}, map room {l.MapRoom}: {papers.Count} papers, {threads} threads, {folders.Count} folders");
            if (l.MapFlat < 0) yield break;
            var mine = l.Rooms.Where(r => r.Flat == l.MapFlat).Select(r => r.Id).ToHashSet();
            var door = l.Doorways.FirstOrDefault(d => mine.Contains(d.RoomA) != mine.Contains(d.RoomB));
            var outside = l.Plan.Rooms[mine.Contains(door.RoomA) ? door.RoomB : door.RoomA];
            LookFrom(Toward(At(outside), door.Position, 1.6f), door.Position + Vector3.up * 1.3f);
            yield return Settle();
            yield return Shot("theorist_door");
            int k = 0;
            foreach (var id in mine)
            {
                var room = l.Plan.Rooms[id];
                var wall = papers.Where(p => l.Plan.RoomAt(p.position)?.Id == id).OrderBy(p => p.name).FirstOrDefault();
                if (wall == null || k >= 3) continue;
                var into = wall.forward; // (a paper's face is its −Z: this looks into the wall)
                LookFrom(Flat(wall.position) - into * 2.2f + Vector3.up * LevelLayout.FloorY(room.Floor), wall.position);
                yield return Settle();
                yield return Shot($"theorist_{room.Type}_{k++}");
            }
            var pile = folders.FirstOrDefault();
            if (pile != null)
            {
                LookFrom(Flat(pile.position) + new Vector3(0.9f, LevelLayout.FloorY(LevelLayout.FloorOf(pile.position.y + 0.1f)), 0.6f), pile.position);
                yield return Settle();
                yield return Shot("theorist_folders");
            }
            // a map found here in the hand (it keeps this house: RouteSheet.Stamp)
            var level = GameManager.Instance.Level;
            Me.Inventory.GiveToHandServer(Items.ItemCatalog.ShelterMap, RouteSheet.Stamp(level.Index, level.Lane));
            LookFrom(At(l.Plan.Rooms[l.MapRoom]), At(l.Plan.Rooms[l.MapRoom]) + Vector3.forward * 3f + Vector3.down * 1.2f);
            yield return Settle();
            yield return Shot("held_map");
        }

        IEnumerator Apartments(LevelLayout l)
        {
            var mid = new Vector3(l.SizeX / 2f, l.GroundY, l.SizeZ / 2f);
            // the street door from outside, then the house from the far yard
            var door = l.Doorways.FirstOrDefault(d => d.Exterior && d.Kind == EdgeType.Door && d.Floor == l.Ground);
            var fwd = door.Rotation * Vector3.forward;
            var outside = door.Position + fwd * 5f;
            if (l.IsInside(outside + Vector3.up)) outside = door.Position - fwd * 5f;
            var away = Flat(outside - door.Position).normalized;
            LookFrom(outside, door.Position + Vector3.up * 1.4f);
            yield return Settle();
            Log($"basement: street door at {door.Position}, standing at {Me.transform.position} (inside {l.IsInside(Me.transform.position + Vector3.up)}, grounded {Me.Motor.Grounded})");
            yield return Shot("street_door");
            LookFrom(door.Position + away * 16f + Vector3.up * 0.2f, mid + Vector3.up * 3f);
            yield return Settle();
            Log($"basement: from the yard at {Me.transform.position}, grounded {Me.Motor.Grounded}");
            yield return Shot("yard");
            // the lobby and the lift on the street's floor
            var lobby = l.Lobby;
            LookFrom(At(lobby), door.Position + Vector3.up * 1.4f);
            yield return Settle();
            yield return Shot("lobby");
            var liftDoors = l.Doorways.Where(d => d.Kind == EdgeType.Lift).ToList();
            Log($"basement: lift doorways on floors {string.Join(",", liftDoors.Select(d => d.Floor))}");
            var groundLift = liftDoors.FirstOrDefault(d => d.Floor == l.Ground);
            if (groundLift.Kind == EdgeType.Lift)
            {
                LookFrom(LandingBefore(l, groundLift, 2.2f), groundLift.Position + Vector3.up * 1.2f);
                yield return Settle();
                yield return Shot("lift_ground");
            }
            // the basement: its corridor, the shaft of the lift sealed, the entry hatch, the exit hatch
            var corridor = l.Rooms.First(r => r.Floor == 0 && r.Type == RoomType.Corridor);
            var c = At(corridor);
            LookFrom(new Vector3(corridor.Bounds.xMin + 0.8f, 0f, c.z), new Vector3(corridor.Bounds.xMax, 1.2f, c.z));
            yield return Settle();
            yield return Shot("basement_corridor");
            if (l.Lifts.Count > 0)
            {
                var w = l.Lifts[0].Area;
                var at = new Vector3(w.center.x, 0f, w.yMin - 1.4f);
                LookFrom(at, new Vector3(w.center.x, 1.2f, w.yMin));
                yield return Settle();
                yield return Shot("basement_lift_shaft");
            }
            var entry = l.Plan.Rooms[l.EntryRoom];
            LookFrom(Toward(At(entry), l.HatchPosition, 2.6f), l.HatchPosition);
            yield return Settle();
            yield return Shot("entry_hatch");
            var exit = l.Plan.Rooms[l.ExitRoom];
            LookFrom(Toward(At(exit), l.ExitHatchPosition, 2.6f), l.ExitHatchPosition);
            yield return Settle();
            yield return Shot("exit_hatch");
            // up the stairs from the basement
            var hall = l.Rooms.FirstOrDefault(r => r.Floor == 0 && r.Type == RoomType.Hall);
            if (hall != null)
            {
                LookFrom(new Vector3(hall.Center.x, 0f, hall.Bounds.yMin + 0.6f), new Vector3(hall.Center.x, 3f, hall.Bounds.yMax));
                yield return Settle();
                yield return Shot("basement_stairs");
            }
        }

        IEnumerator Sealed(LevelLayout l)
        {
            var room = l.Plan.Rooms[l.SealedRoom];
            var hatch = l.SealedHatch;
            Log($"basement: sealed room {room.Id} {room.Type} floor {room.Floor}, hatch {hatch}, boarded {l.BoardedDoors.Count}, notes {l.SealedNotes.Count}, loot {l.SealedLoot.Count}, clothes {l.SealedClothes}");
            // the hatch in the room above, its two locks on the lid
            var above = l.Plan.RoomAt(hatch + Vector3.up * 0.3f);
            var from = above != null ? Toward(At(above), hatch, 2.4f) : hatch + Vector3.forward * 2.4f;
            LookFrom(from, hatch + Vector3.up * 0.5f);
            yield return Settle();
            yield return Shot("sealed_hatch");
            // the locks' keypads (FittingsBuilder: on the lid by its free edge, facing away from the hinge)
            var turn = Quaternion.Euler(0f, l.SealedHatchYaw, 0f);
            var locks = hatch + turn * new Vector3(0f, 0f, Basement.ShaftHalf - 0.1f);
            var before = hatch + turn * Vector3.forward * (Basement.ShaftHalf + ConspiracyRoom.TypeAt);
            Log($"basement: the lid's locks at {locks}, their pads face {turn * Vector3.forward}; in front of them room {l.Plan.RoomAt(before + Vector3.up * 0.3f)?.Id} (the hatch's {above?.Id})");
            LookFrom(before + Vector3.up * 1.5f, locks);
            yield return Settle();
            yield return Shot("lock_pads");
            // a boarded door from the side the team comes from
            foreach (int i in l.BoardedDoors.Take(1))
            {
                var d = l.AutoDoors[i]; // (BoardedDoors holds door indices: AutoDoors)
                var across = d.rotation * Vector3.forward;
                var side = d.position + across * 2.2f;
                if (l.Plan.RoomAt(side + Vector3.up * 0.3f)?.Id == l.SealedRoom) side = d.position - across * 2.2f;
                Log($"basement: boarded door {i} at {d.position}, looked at from room {l.Plan.RoomAt(side + Vector3.up * 0.3f)?.Type}");
                LookFrom(side, d.position + Vector3.up * 1.1f);
                yield return Settle();
                yield return Shot("boarded_door");
            }
            // a note (a true one), close
            foreach (var n in l.SealedNotes.Where(n => n.Prop >= 0).Take(1))
            {
                var p = n.Note;
                var stand = l.Plan.RoomAt(p + Vector3.up * 0.3f) is PlanRoom nr ? Toward(At(nr), p, 1.3f) : p + Vector3.forward;
                LookFrom(stand, p);
                yield return Settle();
                yield return Shot("note");
            }
            // inside: the clothes on the wall, the hatch overhead
            var clothes = new Vector3(l.SealedClothes.x, l.SealedClothes.y, l.SealedClothes.z);
            LookFrom(Toward(At(room), clothes, 2.2f), clothes + Vector3.up * 1.2f);
            yield return Settle();
            yield return Shot("sealed_inside");
            LookFrom(clothes + Quaternion.Euler(0f, l.SealedClothes.w, 0f) * Vector3.forward * 1.7f, clothes + Vector3.up * 1.1f);
            yield return Settle();
            yield return Shot("clothes");
        }

        IEnumerator Settle()
        {
            yield return new WaitForSeconds(1.2f);
            Log($"basement:   me at {Me.transform.position}: downed {Me.Downed} by {Me.DownedBy}, traumas {Me.Traumas}, invulnerable {Me.Invulnerable}, inside {ActiveLevel.Layout.IsInside(Me.transform.position + Vector3.up)}");
        }

        /// <summary>A room's middle on its floor.</summary>
        static Vector3 At(PlanRoom r) => new(r.Center.x, LevelLayout.FloorY(r.Floor), r.Center.z);

        /// <summary>A point <paramref name="dist"/> from <paramref name="target"/> towards <paramref name="from"/> (on <paramref name="from"/>'s floor).</summary>
        static Vector3 Toward(Vector3 from, Vector3 target, float dist)
        {
            var d = Flat(from - target);
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            var p = target + d.normalized * Mathf.Min(dist, Mathf.Max(0.8f, d.magnitude));
            p.y = from.y;
            return p;
        }

        /// <summary>On the landing in front of a lift doorway.</summary>
        static Vector3 LandingBefore(LevelLayout l, Doorway d, float dist)
        {
            var f = d.Rotation * Vector3.forward;
            var p = d.Position + f * dist;
            var room = l.Plan.RoomAt(p + Vector3.up * 0.3f);
            if (room == null || room.Type != RoomType.Corridor) p = d.Position - f * dist;
            return p;
        }
    }
}
