using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// Everything a hospital is to have, decided from its seed before any geometry (Docs/ProgramFirstGenerator.md, stage 1):
    /// its size and character, its departments with their rooms, the floor of each, the order from the entrance, the danger and
    /// the rooms the level names. Made by <see cref="HospitalBrief.Of"/>; the building is to be built round it.
    /// </summary>
    public sealed class HouseBrief
    {
        public int Seed { get; internal set; }
        public HospitalSize Size { get; internal set; }
        public HospitalProfile Profile { get; internal set; }
        public int Floors { get; internal set; }
        /// <summary>A light court rises through the floors (the massing places it).</summary>
        public bool Court { get; internal set; }
        /// <summary>In the order from the entrance (<see cref="BriefDepartment.Order"/>).</summary>
        public List<BriefDepartment> Departments { get; } = new();

        /// <summary>The rooms' floor area, m² (the corridors, stairs and walls not counted).</summary>
        public float RoomArea
        {
            get
            {
                float a = 0f;
                foreach (var d in Departments) a += d.Area;
                return a;
            }
        }

        /// <summary>The rooms' floor area on one floor, m².</summary>
        public float RoomAreaOn(int floor)
        {
            float a = 0f;
            foreach (var d in Departments) if (d.Floor == floor) a += d.Area;
            return a;
        }

        /// <summary>The department and the room the level names for <paramref name="claim"/>, the first if several; null none.</summary>
        public (BriefDepartment department, BriefRoom room)? Claimed(BriefClaim claim)
        {
            foreach (var d in Departments)
                foreach (var r in d.Rooms)
                    if (r.Claim == claim) return (d, r);
            return null;
        }

        /// <summary>Every room the level names for <paramref name="claim"/>, with its department.</summary>
        public IEnumerable<(BriefDepartment department, BriefRoom room)> AllClaimed(BriefClaim claim)
        {
            foreach (var d in Departments)
                foreach (var r in d.Rooms)
                    if (r.Claim == claim) yield return (d, r);
        }

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder($"hospital {Seed}: {Size} {Profile?.Character}, {Floors} floors, rooms {RoomArea:0} m²{(Court ? ", a court" : "")}\n");
            foreach (var d in Departments) sb.Append("  ").Append(d).Append('\n');
            return sb.ToString();
        }
    }
}
