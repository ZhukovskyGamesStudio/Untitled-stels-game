using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A little lamp that is part of a piece of furniture (the lamp on a bedside table, a banker's lamp, a pod's light
    /// strip) gives real light: a small pool under it, which robots see a player in like in any lamp's
    /// (<see cref="LightSource"/> on the light). The glowing part alone lit nothing — a lamp burning in a dark room that
    /// left the room dark. The light hangs over whatever glows now: a style may show its own model of the furniture.
    /// </summary>
    public class GlowLamp : MonoBehaviour
    {
        [Tooltip("The light: a spot shining down.")]
        [SerializeField] internal Light Lamp;
        [Tooltip("The parts that glow: the shade, the strip.")]
        [SerializeField] internal Renderer[] Bulbs = new Renderer[0];
        [Tooltip("How far over the top of the glowing part the light hangs, metres (right at it the light burns a white disc into the furniture).")]
        [SerializeField] internal float Lift = 0.5f;
        [Tooltip("The light the eye sees, in the shade itself (a table lamp). With it the lamp above is the game's only: robots count it, nothing draws it.")]
        [SerializeField] internal Light Picture;

        /// <summary>Whether it burns (a table's lamp can be switched off: <see cref="TableLamp"/>).</summary>
        public bool Lit { get; private set; } = true;

        /// <summary>Switches its lights: the one the eye sees and the one robots count together.</summary>
        public void Switch(bool on)
        {
            Lit = on;
            Apply();
        }

        void OnEnable()
        {
            VisualStyles.GeometryChanged.Listen(Apply);
            // The picture's light is in the shade, where the eye expects it; the game keeps the old one over the shade
            // (a cone from up there takes in whoever stands by the table — from inside the shade it would light knees only).
            if (Picture != null && Lamp != null)
            {
                Lamp.shadows = LightShadows.None; // (the light budget takes up lights with shadows only)
                Lamp.enabled = false;
                if (Lamp.TryGetComponent<LightSource>(out var source)) source.Undrawn = true;
            }
            ShadowLights.Meet(Picture);
            Apply();
        }

        void OnDisable() => VisualStyles.GeometryChanged.Unlisten(Apply);

        void Start() => Apply(); // (the level builder may have moved the furniture after it was made)

        /// <summary>Where the light hangs over what glows (pure).</summary>
        public static Vector3 Above(Bounds bulbs, float lift) => new(bulbs.center.x, bulbs.max.y + lift, bulbs.center.z);

        /// <summary>Hangs the light over what glows now; nothing glows (a style's model without the lamp) or it is switched off — no light.</summary>
        public void Apply()
        {
            if (Lamp == null) return;
            bool any = false;
            var box = new Bounds();
            if (Bulbs != null)
                foreach (var b in Bulbs)
                {
                    if (b == null || !b.enabled || !b.gameObject.activeInHierarchy) continue;
                    if (any) box.Encapsulate(b.bounds);
                    else box = b.bounds;
                    any = true;
                }
            bool burns = any && Lit;
            if (Lamp.gameObject.activeSelf != burns) Lamp.gameObject.SetActive(burns);
            if (Picture != null && Picture.gameObject.activeSelf != burns) Picture.gameObject.SetActive(burns);
            if (!any) return;
            if (Picture != null) Picture.transform.SetPositionAndRotation(box.center, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            Lamp.transform.SetPositionAndRotation(Above(box, Lift), Quaternion.LookRotation(Vector3.down, Vector3.forward));
        }
    }
}
