using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The lamps that are no ceiling lamps — a bedside lamp, a desk lamp, a shaft's light, an atrium's boosted lamp, a
    /// sensor's status light — leave the static shadows to the cache too (<see cref="ShadowCache"/>) while they stand still:
    /// each drew the whole merged house and the furniture at rest in its reach into its shadow map anew every frame. A lamp
    /// that moves after all (a robot's light, a camera's beam, a flashlight) draws its own shadows for good. Between its
    /// first move and the next look at it the cache notices the new matrices and draws its tile anew: the shadow is right
    /// in every frame. Asked by <see cref="LightBudget"/>, which owns the lamps' culling masks. Rendering only, every peer.
    /// </summary>
    public static class StillLamps
    {
        /// <summary>The name of a lamp's own caster (the ceiling lamp's prefab; here the same thing): never hidden, never cached.</summary>
        public const string AnchorName = "ShadowAnchor";

        /// <summary>How long a lamp stands still before it uses the cache.</summary>
        public const float SettleSeconds = 2f;

        /// <summary>What is known of one lamp: where it was last seen, since when, whether the cache has its static shadows.</summary>
        public struct Watch
        {
            public Vector3 At;
            public Quaternion Turn;
            public float Since;
            public bool Still;
            internal bool Seen, Restless;
        }

        /// <summary>
        /// One look at a lamp standing at <paramref name="at"/>, turned <paramref name="turn"/> (pure): whether the cache may
        /// have its static shadows now.
        /// </summary>
        public static bool Look(ref Watch w, Vector3 at, Quaternion turn, float now, bool enabled)
        {
            if (!w.Seen || !at.Equals(w.At) || !turn.Equals(w.Turn))
            {
                // (moved once the cache had it, it is a thing that moves: a tile drawn anew at every step costs more than it saves)
                if (w.Still) w.Restless = true;
                w.Seen = true;
                w.At = at;
                w.Turn = turn;
                w.Since = now;
                w.Still = false;
                return false;
            }
            if (!enabled || w.Restless) w.Still = false;
            else if (now - w.Since >= SettleSeconds) w.Still = true;
            return w.Still;
        }

        /// <summary>
        /// Gives a lamp a caster of its own, a copy of a ceiling lamp's: the pipeline gives a lamp no shadow map at all when
        /// nothing live stands in its reach — it would light through walls. A millimetre right at the light, nearer than
        /// its shadow map begins, so it shades nothing; its bounds reach half a metre round, into any cone.
        /// False: no house lamp to copy it from — the lamp keeps drawing its own shadows.
        /// </summary>
        public static bool Anchor(Light light)
        {
            if (light.transform.Find(AnchorName) != null) return true;
            GameObject from = null;
            foreach (var lamp in RoomLight.All)
                if ((from = CasterOf(lamp)) != null) break;
            if (from == null) return false;
            var speck = Object.Instantiate(from, light.transform, false);
            speck.name = AnchorName;
            speck.SetActive(true);
            var t = speck.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            var scale = light.transform.lossyScale;
            t.localScale = new Vector3(Size / Mathf.Max(Mathf.Abs(scale.x), 1e-3f), Size / Mathf.Max(Mathf.Abs(scale.y), 1e-3f), Size / Mathf.Max(Mathf.Abs(scale.z), 1e-3f));
            if (!speck.TryGetComponent<MeshRenderer>(out var r)) { Object.Destroy(speck); return false; }
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * Reach / Size));
            return true;
        }

        /// <summary>
        /// The caster a ceiling lamp hangs with, by its name: the big lamp's prefab has it too but does not name it in a field
        /// as the ceiling grid's fixtures do — a house without a ceiling grid (a workshop, a flat) had none to copy, and all
        /// its standing lamps drew the house themselves.
        /// </summary>
        internal static GameObject CasterOf(RoomLight lamp)
        {
            if (lamp == null) return null;
            if (lamp.ShadowAnchor != null) return lamp.ShadowAnchor;
            var own = lamp.transform.Find(AnchorName);
            return own != null ? own.gameObject : null;
        }

        const float Size = 0.001f, Reach = 0.5f;
    }
}
