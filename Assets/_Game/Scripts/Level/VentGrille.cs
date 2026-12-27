using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The grille over a crawl way (on the prefabs Level/VentFrame and HighVentFrame): every vent starts shut by its grille
    /// — hold E to work it loose (<see cref="InteractionSettings.VentGrilleTime"/>), then it leans against the wall beside the
    /// hole and the way is open, for the whole team. <see cref="Interactable.Index"/> is the vent's doorway (index in
    /// <see cref="LevelLayout.Doorways"/>); the server keeps which grilles are off (<see cref="Game.GameManager.UseServer"/>),
    /// every peer shows it.
    /// </summary>
    public class VentGrille : StateInteractable
    {
        [Tooltip("The grille in the hole (with its collider: nobody crawls through it).")]
        [SerializeField] internal GameObject Mounted;
        [Tooltip("The same grille taken off, leaning against the wall beside the hole.")]
        [SerializeField] internal GameObject Removed;
        [Tooltip("The middle of the hole (where the hands go).")]
        [SerializeField] internal Transform Hole;


        public override UseKind Kind => UseKind.VentGrille;
        public override float HoldTime => Configs.Tuning.Player.Interaction.VentGrilleTime;
        public override Vector3 Point => Hole != null ? Hole.position : transform.position + Vector3.up * 0.9f;
        public override float AimRadius => 0.6f;
        public override float Reach => 1.6f;

        public bool Open => Index >= 0 && World.IsOpened(Key);

        /// <summary>The grille is off, as it is shown now.</summary>
        internal bool Off => m_Shown == 1;

        /// <summary>The part is the grille itself, in its hole or leaning by it: it goes from one place to the other (the frame stays).</summary>
        internal bool Moves(Transform part) => (Mounted != null && part.IsChildOf(Mounted.transform)) || (Removed != null && part.IsChildOf(Removed.transform));

        int m_Shown = -1;

        public override string Prompt(PlayerController player, out bool available)
        {
            // screwed on: only a screwdriver in hand works it loose (the server checks it too)
            var inv = player.GetComponent<PlayerInventory>();
            available = !Open && inv != null && inv.Backpack.Holds(Items.ItemCatalog.Screwdriver);
            return Loc.T(Open || available ? "use.vent_grille" : "use.vent_grille_shut");
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Waits?.Stop();
        }

        WhileMoving m_Waits;

        protected override int Key => OpenKeys.Crawl(Index);

        protected override void Follow() => Shown();

        /// <summary>Shows it on or off; true — not yet: the house it rests in is still being built.</summary>
        bool Shown()
        {
            int open = Open ? 1 : 0;
            if (open == m_Shown) return false;
            // (the house still building: no furniture to rest against yet — and the last house's opened keys may linger
            // a moment; a grille shut again decides its rest anew when it next comes off)
            if (open == 1 && !ActiveLevel.Ready)
            {
                (m_Waits ??= new WhileMoving(this, Shown)).Wake();
                return true;
            }
            if (open == 0) m_Placed = false;
            if (m_Shown == 0 && open == 1) Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.GrilleOff : null, Point, 0.8f, Audio.Sfx.Group.Items);
            m_Shown = open;
            if (Mounted != null) Mounted.SetActive(open == 0);
            if (open == 1) PlaceRemoved();
            if (Removed != null) Removed.SetActive(open == 1 && m_HasRest);
            return false;
        }

        bool m_Placed, m_HasRest = true;

        /// <summary>
        /// Where the taken-off grille rests, decided when it comes off in a built house (every peer the same: the house is the same):
        /// the first of <see cref="RestPoses"/> that touches no furniture — leaning beside the hole, on the other side,
        /// flat on the floor before the hole or beside it — or nowhere (it is not shown). As built it leaned through a
        /// filing cabinet standing by the wall (play of P46, 2026-12-05).
        /// </summary>
        void PlaceRemoved()
        {
            if (m_Placed || Removed == null) return;
            m_Placed = true;
            var t = Removed.transform;
            if (!LocalBox(t, out var box)) return;
            var built = t.localRotation;
            foreach (var (at, rotation) in RestPoses(t.localPosition, built))
            {
                var position = at;
                if (rotation != built)
                {
                    // lying flat: its lowest corner just over the floor (the frame stands on the floor)
                    float low = float.PositiveInfinity;
                    for (int k = 0; k < 8; k++)
                        low = Mathf.Min(low, (rotation * (box.center + Vector3.Scale(box.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)))).y);
                    position.y = 0.005f - low;
                }
                var world = transform.TransformPoint(position);
                var turn = transform.rotation * rotation;
                // something to stand on under its foot (a high vent's desk may not be there), and no furniture in the way
                if (!Physics.Raycast(world + Vector3.up * 0.05f, Vector3.down, 0.15f, LevelMetrics.SolidAndCeilingMask, QueryTriggerInteraction.Ignore)) continue;
                if (Blocked(world + turn * box.center, Vector3.Max(box.extents - Vector3.one * Slack, Vector3.one * 0.005f), turn)) continue;
                t.SetLocalPositionAndRotation(position, rotation);
                return;
            }
            m_HasRest = false;
        }

        /// <summary>What may touch the grille's box without blocking it, metres (its top rests on the wall, its foot on the floor).</summary>
        const float Slack = 0.02f;

        /// <summary>
        /// The places the grille may rest, in the frame's space (pure), first choice first: as built (<paramref name="lean"/>:
        /// leaning against the wall beside the hole), the same on the hole's other side, lying flat on the floor before the
        /// hole, then flat beside it on either side. A high vent's grille leans on the desk under it (as built): its other
        /// side has no desk, so it is not tried there.
        /// </summary>
        public static List<(Vector3 position, Quaternion rotation)> RestPoses(Vector3 asBuilt, Quaternion lean)
        {
            var flat = Quaternion.Euler(90f, 0f, 0f); // (its height out along the floor, the louvres up)
            const float floor = 0f; // (lifted onto the floor by the caller: its lowest corner)
            var poses = new List<(Vector3, Quaternion)> { (asBuilt, lean) };
            if (asBuilt.y < 0.05f) poses.Add((new Vector3(-asBuilt.x, asBuilt.y, asBuilt.z), lean));
            poses.Add((new Vector3(0f, floor, asBuilt.z), flat));
            poses.Add((new Vector3(asBuilt.x, floor, asBuilt.z), flat));
            poses.Add((new Vector3(-asBuilt.x, floor, asBuilt.z), flat));
            return poses;
        }

        /// <summary>The grille's meshes' box in its own space.</summary>
        static bool LocalBox(Transform t, out Bounds box)
        {
            box = default;
            bool any = false;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var m = t.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
            }
            return any;
        }

        static readonly Collider[] s_Hits = new Collider[16];

        /// <summary>Whether furniture stands in the box (walls, slabs and doors — <see cref="SoundBlocker"/> — the frame itself, people, robots and loose things do not count).</summary>
        bool Blocked(Vector3 center, Vector3 half, Quaternion turn)
        {
            int n = Physics.OverlapBoxNonAlloc(center, half, s_Hits, turn, LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (s_Hits[i].transform.IsChildOf(transform) || s_Hits[i].GetComponentInParent<SoundBlocker>() != null) continue;
                return true;
            }
            return false;
        }
    }
}
