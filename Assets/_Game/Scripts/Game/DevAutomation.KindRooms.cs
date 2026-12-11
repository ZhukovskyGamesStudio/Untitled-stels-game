using System;
using System.Collections;
using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "kindrooms": one room type seen in several houses — a new house of a kind (`-housekind`, the hospital
        /// by default; `-specialty` for one kind of hospital) one after another (`-houses`, 4), and in each every room of the wanted types (`-kinds`, KINDS) shot
        /// from up to three of its corners, robots frozen. For a new room: does it read, and does it differ house to house.
        /// </summary>
        IEnumerator KindRoomsScenario()
        {
            DevFlags.FreezeRobots = true;
            Me.RequestCheat(Cheat.Invulnerable, true);
            Me.RequestCheat(Cheat.Invisible, true);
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
                if (special && Furnisher.SpecialtyOf(l.Seed) != spec && ++tries < 40) { h--; continue; }
                int found = 0;
                bool entered = false;
                foreach (var r in l.Rooms)
                {
                    if (wanted != null && !wanted.Contains(r.Type.ToString())) continue;
                    found++;
                    int corner = 0;
                    foreach (var from in CornersOf(l, r))
                    {
                        if (corner >= 3) break;
                        var to = r.Center + Vector3.up * 0.7f;
                        LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to);
                        yield return new WaitForSeconds(0.6f);
                        if (!entered) { entered = true; yield return new WaitForSeconds(4.5f); } // (the entry banner over the first shot: GameHUD.ShowEntryBanner)
                        // (stood on a piece of furniture, or out of the room: not this room's picture)
                        if (Me.transform.position.y > LevelLayout.FloorY(r.Floor) + 0.4f || l.RoomAt(Me.transform.position + Vector3.up * 0.3f) != r) continue;
                        yield return Shot($"h{h}_seed{l.Seed}_{r.Type}_{r.Id}_{r.Area:0}m_c{corner}");
                        corner++;
                        shots++;
                    }
                }
                Log($"kindrooms: house {h} (seed {l.Seed}): {found} rooms of {only}");
            }
            Log($"kindrooms: {shots} shots");
        }
    }
}
