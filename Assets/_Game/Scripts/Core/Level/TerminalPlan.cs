using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// The security terminals of a house: the control room it needs, the desks the consoles stand on (idle ones dark),
    /// the kiosks, the map terminals, and the booth's widened doorway.
    /// </summary>
    public static class TerminalPlan
    {
        /// <summary>A second map terminal stands at least this far from every other terminal, metres (else the house has one).</summary>
        public const float MapTerminalSpread = 6f;

        /// <summary>
        /// The robots' control room, where the camera and hacking terminals stand (<see cref="Place"/>): a house
        /// whose program could have one but drew none turns an office of a control room's size into it (the plan is laid
        /// out already — only the room's type, and so its furniture, changes). Not the lobby, the vault, the hidden room,
        /// the storage room nor the exit's room.
        /// </summary>
        internal static void EnsureControlRoom(LevelLayout l, BuildingSettings b)
        {
            bool wanted = false;
            foreach (var w in b.RoomWeights) wanted |= w.Room == RoomType.ControlRoom && w.Weight > 0;
            if (!wanted) return;
            foreach (var r in l.Rooms) if (r.Type == RoomType.ControlRoom) return;
            int exit = l.ExitRoom;
            PlanRoom best = null;
            foreach (var r in l.Rooms)
            {
                if (r.Type != RoomType.Office || r.ClaimedBut(BriefClaim.ControlRoom) || r.Levels != 1 || r.Area < 16f || r.Area > 60f) continue;
                if (r.Id == l.LobbyRoom || r.Id == l.VaultRoom || r.Id == l.HiddenRoom || r.Id == l.StorageRoom || r.Id == exit) continue;
                if (best == null || Mathf.Abs(r.Area - 32f) < Mathf.Abs(best.Area - 32f)) best = r;
            }
            if (best != null) best.Type = RoomType.ControlRoom;
        }

        /// <summary>No security: the control room's consoles are plain desks.</summary>
        internal static void IdleConsoles(LevelLayout l)
        {
            for (int i = 0; i < l.Props.Count; i++)
                if (l.Props[i].Kind == PropKind.Terminal && !l.Terminals.Exists(t => t.prop == i)) Idle(l, i);
        }

        /// <summary>
        /// A console with nothing to do is a desk like the others — or, where a desk's drawers would have no room (a console
        /// has none, so the furnisher kept no strip clear before it), a plain table of the same size.
        /// </summary>
        static void Idle(LevelLayout l, int prop)
        {
            var p = l.Props[prop];
            p.Kind = PropKind.Desk;
            l.Props[prop] = p;
            if (!PropOpening.OpeningClashes(l).Exists(c => c.prop == prop || c.other == prop)) return;
            p.Kind = PropKind.WorkTable;
            l.Props[prop] = p;
        }

        /// <summary>What a map terminal's kiosk may stand in place of when no desk is left (<see cref="LevelLayout.KioskTerminals"/>);
        /// in a lab, a tall cupboard too (<see cref="Place"/>).</summary>
        internal static readonly PropKind[] KioskSpots = { PropKind.Armchair, PropKind.Cabinet, PropKind.Credenza, PropKind.Wardrobe }; // (as deep as the kiosk's foot, 0.6 m: a bookshelf left it in the wall)

        internal static void Place(LevelLayout l, SecuritySettings s)
        {
            // the control room's consoles first (Furnisher puts them there); what is left of them becomes a plain desk
            var consoles = new List<int>();
            for (int i = 0; i < l.Props.Count; i++)
                if (l.Props[i].Kind == PropKind.Terminal && !l.Terminals.Exists(t => t.prop == i)
                    && l.Plan.RoomAt(l.Props[i].Position + Vector3.up * 0.3f)?.Id != l.LobbyRoom) consoles.Add(i); // like any terminal: not in the lobby
            var leftover = new List<int>();
            for (int i = 0; i < l.Props.Count; i++)
                if (l.Props[i].Kind == PropKind.Terminal && !l.Terminals.Exists(t => t.prop == i) && !consoles.Contains(i)) leftover.Add(i);
            var desks = new List<int>();
            for (int i = 0; i < l.Props.Count; i++)
                // (a hospital's plain desks are few: its nurses' workstations with their screens on a pole serve too — the
                // nurse station's, the lab's, the imaging room's: PropKind.AdvancedPc — not the ICU's: the console is an
                // office desk with a laptop, and the care unit keeps only its own pieces)
                if (l.Props[i].Kind is PropKind.Desk or PropKind.AdvancedPc && (l.Props[i].Position - l.HatchPosition).magnitude > HatchPlacer.HatchClear && !LampOn(l, i) && !l.IsClimbPiece(l.Props[i].Position)
                    && !(l.Props[i].Kind == PropKind.AdvancedPc && l.Plan.RoomAt(l.Props[i].Position + Vector3.up * 0.3f)?.Type == RoomType.IntensiveCare)) desks.Add(i);
            // (a doctor's desk, as big: only the camera terminal's last place in its zones, below)
            var doctors = new List<int>();
            for (int i = 0; i < l.Props.Count; i++)
                if (l.Props[i].Kind == PropKind.DoctorDesk && (l.Props[i].Position - l.HatchPosition).magnitude > HatchPlacer.HatchClear && !l.IsClimbPiece(l.Props[i].Position)) doctors.Add(i);
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.Terminals, 0));
            var want = new List<TerminalKind>();
            // the hacking terminal first: with a single console in the control room, it is the one there
            for (int i = 0; i < s.HackTerminals; i++) want.Add(TerminalKind.Hacking);
            for (int i = 0; i < (l.CameraSpots.Count > 0 ? s.CameraTerminals : 0); i++) want.Add(TerminalKind.Cameras);
            // the map terminals last (the picks before them stay as they were), spread over the house
            for (int i = 0; i < s.MapTerminals; i++) want.Add(TerminalKind.Map);
            List<int> spares = null;
            List<int> Spares()
            {
                if (spares != null) return spares;
                spares = new List<int>();
                for (int i = 0; i < l.Props.Count; i++)
                    // (a clinic lab's tall cupboard too: it stands where the lab's filing cabinet did — without it the labs of a
                    // dental clinic's core had no spot left and its charging rooms lost their terminal)
                    if ((System.Array.IndexOf(KioskSpots, l.Props[i].Kind) >= 0
                            || (l.Props[i].Kind == PropKind.LouvredCupboard && l.Plan.RoomAt(l.Props[i].Position + Vector3.up * 0.3f)?.Type == RoomType.Lab))
                        && (l.Props[i].Position - l.HatchPosition).magnitude > HatchPlacer.HatchClear
                        && !l.IsClimbPiece(l.Props[i].Position) && l.Plan.RoomAt(l.Props[i].Position + Vector3.up * 0.3f)?.Id != l.LobbyRoom) spares.Add(i);
                return spares;
            }
            foreach (var kind in want)
            {
                // only in the zones this kind may stand in (DangerZones), anywhere if none of them has a place left
                var zones = s.ZonesOf(kind);
                bool Allowed(int prop) => DangerZones.In(l, zones, l.Props[prop].Position);
                // (a map terminal is never a console of the control room: two of them would stand side by side there)
                int console = kind == TerminalKind.Map ? -1 : consoles.FindIndex(Allowed);
                if (console >= 0)
                {
                    l.Terminals.Add((consoles[console], kind));
                    consoles.RemoveAt(console);
                    continue;
                }
                // a desk in its zones; none there: a kiosk in its zones in place of a chair, a shelf… (a hospital has few plain
                // desks; not the camera terminal: a kiosk's screen shows no feeds, SecurityTerminal), only in a house with zones;
                // none either: a desk anywhere — or, in a house with no desk left (the apartment block), a map kiosk anywhere
                var pool = desks.FindAll(Allowed);
                bool kiosk = false, doctor = false;
                if (pool.Count == 0 && l.Zones != null && kind != TerminalKind.Cameras)
                {
                    pool = Spares().FindAll(Allowed);
                    kiosk = pool.Count > 0;
                }
                // the camera terminal with no desk in its zones: a doctor's desk there (a hospital's workshop zone is its
                // consulting rooms and wards: their desks are doctors')
                if (pool.Count == 0 && l.Zones != null && kind == TerminalKind.Cameras)
                {
                    pool = doctors.FindAll(Allowed);
                    doctor = pool.Count > 0;
                }
                if (pool.Count == 0)
                {
                    kiosk = desks.Count == 0 && kind == TerminalKind.Map;
                    pool = new List<int>(kiosk ? Spares() : desks);
                }
                if (pool.Count == 0) continue; // (nothing left for this kind)
                if (kiosk && pool.FindAll(d => StandRoom.InTheWay(l, d) < 0) is { Count: > 0 } roomy) pool = roomy;
                int pick = pool[rng.Next(pool.Count)];
                if (l.Terminals.Count > 0)
                {
                    // the desk furthest from the terminals placed so far
                    float best = -1f;
                    foreach (var d in pool)
                    {
                        float near = float.MaxValue;
                        foreach (var t in l.Terminals) near = Mathf.Min(near, (l.Props[d].Position - l.Props[t.prop].Position).sqrMagnitude);
                        if (near > best) { best = near; pick = d; }
                    }
                    // a house too small to spread two map terminals has one (the second stood at the next desk)
                    if (kind == TerminalKind.Map && best < MapTerminalSpread * MapTerminalSpread && l.Terminals.Exists(t => t.kind == TerminalKind.Map)) continue;
                }
                (kiosk ? spares : doctor ? doctors : desks).Remove(pick);
                var p = l.Props[pick];
                if (kiosk || p.Kind is PropKind.AdvancedPc or PropKind.DoctorDesk) ClearTop(l, p);
                p.Kind = PropKind.Terminal;
                l.Props[pick] = p;
                l.Terminals.Add((pick, kind));
                if (!kiosk) continue;
                l.KioskTerminals.Add(pick);
                StandRoom.SetAside(l, pick);
            }
            // a charging room's overload terminal: in its zones (the core), the desk or kiosk spot nearest the room but never
            // in a charging room (it works from afar: its screen shows the room) — none there, that room has none; a stand
            // always (one look for it, not the robots' console), with room to stand before it where there is such a spot
            var overZones = s.ZonesOf(TerminalKind.Overload);
            foreach (int room in l.ChargingRooms)
            {
                var at = l.Plan.Rooms[room].Center;
                int pick = -1;
                bool kiosk = false;
                float best = float.MaxValue;
                void Try(List<int> from, bool stand)
                {
                    foreach (int d in from)
                    {
                        var p = l.Props[d].Position;
                        if (!DangerZones.In(l, overZones, p) || l.IsChargingRoom(l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id ?? -1)) continue;
                        float far = new Vector2(p.x - at.x, p.z - at.z).magnitude + Mathf.Abs(p.y - at.y) * 2f;
                        if (far >= best) continue;
                        if (StandRoom.InTheWay(l, d) >= 0) far += Cramped;
                        if (far < best) { best = far; pick = d; kiosk = stand; }
                    }
                }
                Try(desks, false);
                Try(Spares(), true);
                if (pick < 0) continue;
                (kiosk ? spares : desks).Remove(pick);
                var t = l.Props[pick];
                ClearTop(l, t);
                t.Kind = PropKind.Terminal;
                l.Props[pick] = t;
                l.Terminals.Add((pick, TerminalKind.Overload));
                l.KioskTerminals.Add(pick);
                l.OverloadRooms[pick] = room;
                StandRoom.SetAside(l, pick);
            }
            consoles.AddRange(leftover);
            foreach (int i in consoles) Idle(l, i);
        }

        /// <summary>A stand with no room to stand before it counts so much farther off than it is, metres: only where there is no other.</summary>
        const float Cramped = 10000f;

        /// <summary>The loot on a piece that a terminal takes the place of goes with it: an advanced workstation's and a doctor's desk's lay on their own tops (a console's is higher and has its box there), and a stand has no top at all.</summary>
        internal static void ClearTop(LevelLayout l, in PropPlacement desk)
        {
            var top = PropFootprints.FootAt(desk.Kind, desk.Position, desk.RotationY);
            float floor = desk.Position.y;
            l.ItemSpots.RemoveAll(q => q.y > floor + 0.5f && q.y < floor + 1.5f && top.Contains(new Vector2(q.x, q.z)));
        }

        /// <summary>The shop's paint booth: its one door widened for a car (it is driven in), remembered for its big sliding door.</summary>
        internal static void WidenBoothDoorway(LevelLayout l)
        {
            int booth = -1;
            foreach (var r in l.Rooms) if (r.Type == RoomType.PaintBooth) booth = r.Id;
            if (booth < 0) return;
            for (int i = 0; i < l.Doorways.Count; i++)
            {
                var d = l.Doorways[i];
                if (d.Kind != EdgeType.Door || (d.RoomA != booth && d.RoomB != booth)) continue;
                if (HouseFeatures.WidenDoorway(l, i, VehicleDoorWidth)) l.BoothDoorway = i;
                return;
            }
        }

        /// <summary>A desk lamp stands on this desk (it would go through a terminal's monitors: such a desk stays a desk).</summary>
        public static bool LampOn(LevelLayout l, int desk)
        {
            var d = l.Props[desk].Position;
            foreach (var p in l.Props)
                if (p.Kind == PropKind.DeskLamp && p.Position.y > d.y + 0.4f && p.Position.y < d.y + 1.5f
                    && new Vector2(p.Position.x - d.x, p.Position.z - d.z).magnitude < 1.0f) return true;
            return false;
        }
    }
}
