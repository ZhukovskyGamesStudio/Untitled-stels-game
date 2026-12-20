using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// One department of a hospital's brief (<see cref="HouseBrief"/>): its kind, its floor, its place in the order from the
    /// entrance, how dangerous it is and its rooms. A hospital may have two of a kind (two wards).
    /// </summary>
    public sealed class BriefDepartment
    {
        public HospitalUnit Unit { get; internal set; }
        public int Floor { get; internal set; }
        /// <summary>Its place from the entrance, over the whole house: 0 is the one the lobby opens into.</summary>
        public int Order { get; internal set; }
        /// <summary>Its zone; a core's own rooms are <see cref="CoreShare"/> of its area, the rest, where it meets the others, workshop.</summary>
        public DangerZone Danger { get; internal set; }
        /// <summary>The floor's core department (one on every upper floor): red when the house has zones; the main job and the robots' rooms are in the cores.</summary>
        public bool Core { get; internal set; }
        /// <summary>A core department: the share of its floor area that is red (its inner rooms), 0 for any other.</summary>
        public float CoreShare { get; internal set; }
        /// <summary>Its dead rooms (the renegades', <see cref="BriefRoom.Dead"/>), 0 none.</summary>
        public int DeadRooms
        {
            get
            {
                int n = 0;
                foreach (var r in Rooms) if (r.Dead) n++;
                return n;
            }
        }
        public List<BriefRoom> Rooms { get; } = new();

        /// <summary>The rooms' floor area, m² (the corridors not counted).</summary>
        public float Area
        {
            get
            {
                float a = 0f;
                foreach (var r in Rooms) a += r.Area;
                return a;
            }
        }

        public override string ToString() => $"{Unit} f{Floor} #{Order} {Danger}{(CoreShare > 0f ? $" core {CoreShare:0.00}" : "")}{(DeadRooms > 0 ? $" dead {DeadRooms}" : "")}: {Rooms.Count} rooms {Area:0} m²";
    }
}
