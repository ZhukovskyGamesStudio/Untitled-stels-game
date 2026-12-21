using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A charging dock of the robots' charging room (prefab Props/ChargingDock): its glowing parts stay dim and still while it
    /// is free, and with a robot resting on it (on its own stand, <see cref="ChargingRooms.DockStandOff"/> in front — not
    /// one on the next dock) they pulse like charge flowing in — a wave running up again and again. Visual
    /// only, every peer (a resting robot is replicated: <see cref="RobotController.RestingShown"/>). Its glowing parts carry
    /// a property block, which keeps them out of the merged furniture.
    /// </summary>
    public class ChargingDock : MonoBehaviour
    {
        [Tooltip("The glowing parts (Eye*), found on start when empty.")]
        [SerializeField] internal Renderer[] Glow;
        [Tooltip("What it becomes when its room's overload terminal overflows (FX/ElectricFire), made on it then.")]
        [SerializeField] internal ElectricFire FirePrefab;

        // its room's overload terminal (−2: not looked up yet), what its dial says, and whether it burnt out while we watched
        int m_Terminal = -2, m_Level = ChargePower.Default;
        bool m_Dead, m_DeadKnown;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_Block;
        Color[] m_Base;
        float m_NextLook, m_Charge;
        bool m_Busy;

        // (in Awake: the block must be there before the house merges its furniture, or the glow is baked in and never moves)
        void Awake()
        {
            if (Glow == null || Glow.Length == 0)
            {
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Eye")) list.Add(r);
                Glow = list.ToArray();
            }
            m_Block = new MaterialPropertyBlock();
            m_Base = new Color[Glow.Length];
            for (int i = 0; i < Glow.Length; i++)
                m_Base[i] = Glow[i] != null && Glow[i].sharedMaterial != null && Glow[i].sharedMaterial.HasProperty(EmissionId)
                    ? Glow[i].sharedMaterial.GetColor(EmissionId) : Color.white;
            foreach (var g in Glow) MeshBatcher.KeepApart(g); // (its glow pulses: never merged)
        }

        /// <summary>The glow's strength (pure): dim and still while free, a rising pulse while a robot charges.</summary>
        public static float Strength(float time, bool charging) =>
            charging ? 0.55f + 0.9f * Mathf.Pow(Mathf.Repeat(time * 0.9f, 1f), 2f) : Idle;

        /// <summary>A free dock's glow, of its full strength.</summary>
        public const float Idle = 0.2f;

        /// <summary>How near its stand a resting robot counts as charging on this dock, metres (docks stand ≥ 1 m apart).</summary>
        const float OnStand = 0.4f;

        float m_Phase, m_ShownGlow = -1f;

        /// <summary>Reads its room's power dial from the house's state; the overflow seen happen sets it on fire (seen at load: just dead).</summary>
        void LookAtPower()
        {
            var layout = ActiveLevel.Layout;
            if (layout == null) return;
            if (m_Terminal == -2) m_Terminal = ChargePower.TerminalOf(layout, layout.RoomOfDock(new Pose(transform.position, transform.rotation)));
            if (m_Terminal < 0) return;
            m_Level = ChargePower.LevelOf(World.State.Opened, m_Terminal);
            bool dead = World.IsOpened(OpenKeys.Overload(m_Terminal));
            if (dead && !m_Dead && m_DeadKnown && FirePrefab != null)
            {
                var fire = Instantiate(FirePrefab, transform.position + Vector3.up * 0.5f, transform.rotation, transform);
                fire.Ignite(Tuning.Level.Security.Charging.OverflowFireTime, Mathf.RoundToInt(transform.position.x * 37f + transform.position.z * 91f));
                Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.StunBlast : null, transform.position + Vector3.up, 0.8f, Audio.Sfx.Group.Items);
            }
            m_Dead = dead;
            m_DeadKnown = true;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("ChargingDock.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Glow == null || m_Block == null) return;
            if (Time.time >= m_NextLook)
            {
                m_NextLook = Time.time + 0.5f;
                LookAtPower();
                m_Busy = false;
                var stand = transform.position + transform.forward * ChargingRooms.DockStandOff;
                foreach (var d in Detector.Around(stand + Vector3.up * 0.5f, OnStand))
                    if (d is RobotController r && r.RestingShown && FlatMath.SqrDistance(r.transform.position, stand) < OnStand * OnStand) { m_Busy = true; break; }
            }
            m_Charge = Mathf.MoveTowards(m_Charge, m_Busy ? 1f : 0f, Time.deltaTime * 2f);
            // its room's dial: dark at 0 % and dead once it burnt out, the charge's wave as fast as the power
            float rate = m_Dead ? 0f : ChargePower.Rate(m_Level);
            m_Phase += Time.deltaTime * Mathf.Max(0.25f, rate);
            float k = rate <= 0f ? 0f : Mathf.Lerp(Strength(m_Phase, false), Strength(m_Phase, true), m_Charge) * Mathf.Min(1.4f, 0.5f + 0.5f * rate);
            if (k == m_ShownGlow) return; // (a free dock burns evenly: nothing to write)
            m_ShownGlow = k;
            for (int i = 0; i < Glow.Length; i++)
            {
                if (Glow[i] == null) continue;
                Glow[i].GetPropertyBlock(m_Block);
                m_Block.SetColor(EmissionId, m_Base[i] * k);
                Glow[i].SetPropertyBlock(m_Block);
            }
        }
    }
}
