using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The working lights of a piece of equipment: the strip under a lab bench's shelf, the lamp inside a glass-fronted
    /// fridge or a fume hood. Short spots without shadows that burn whatever the room's switch says (the equipment is
    /// plugged in, not wired to the ceiling): in a lit room they pick the work places out, in a dark one they are what
    /// shows it. A picture only — no <see cref="LightSource"/>: robots and the stealth meter do not count them. Lit only
    /// while the camera sees into their room and is near (<see cref="Tick"/>, from <see cref="LightBudget"/>): a hospital
    /// has hundreds, and the renderer takes a few hundred lights at most.
    /// </summary>
    public class EquipmentLight : MonoBehaviour
    {
        static readonly List<EquipmentLight> s_All = new();
        public static readonly Registry<EquipmentLight> All = new(s_All);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }

        /// <summary>Farther than this from the eye the lights are off (metres): a pool a hand wide is nothing at that distance.</summary>
        public const float Far = 22f;

        [Tooltip("The lights: short spots without shadows.")]
        public Light[] Lights = new Light[0];

        const int Unknown = int.MinValue;
        int m_Room = Unknown;
        Vector3 m_At; // (read with its room, once: furniture does not move — hundreds of pieces a hospital, five times a second)
        bool m_On = true;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>Whether a piece's lights burn for the eye (pure): its room is drawn, it is near, and they are not switched off for a comparison.</summary>
        public static bool Lit(bool roomShown, float distanceSq, bool off) => !off && roomShown && distanceSq < Far * Far;

        /// <summary>Switches every piece's lights by where the eye is (a few times a second).</summary>
        public static void Tick(Vector3 eye)
        {
            bool off = Stealth.Game.DevFlags.NoEquipmentLights;
            var plan = ActiveLevel.Layout?.Plan;
            for (int i = 0; i < All.Count; i++)
            {
                var e = All[i];
                if (e.m_Room == Unknown)
                {
                    e.m_At = e.transform.position;
                    e.m_Room = plan?.RoomAt(e.m_At + Vector3.up * 0.3f)?.Id ?? -1; // (furniture does not move)
                }
                bool on = Lit(RoomCulling.Shows(e.m_Room), (e.m_At - eye).sqrMagnitude, off);
                if (on == e.m_On) continue;
                e.m_On = on;
                foreach (var l in e.Lights) if (l != null) l.enabled = on;
            }
        }
    }
}
