using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A lamp's shade lit from inside (Art/Shaders/Shade.shader): tells the shade where its bulb is, so its glow falls off
    /// from it instead of being one flat colour. On the lamp prefabs; a picture only (the lamp's light is its Light).
    /// The property block also keeps the shade out of the furniture merge: it draws itself, where it stands.
    /// </summary>
    public class ShadeGlow : MonoBehaviour
    {
        static readonly int AtId = Shader.PropertyToID("_InnerAt"), SpanId = Shader.PropertyToID("_InnerSpan"), EmissionId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("The shade: the parts that glow by the bulb.")]
        [SerializeField] internal Renderer[] Shades = new Renderer[0];
        [Tooltip("The bulb or the diffuser: where the light comes from.")]
        [SerializeField] internal Renderer[] Bulbs = new Renderer[0];
        [Tooltip("What the shade's open top sends up, as a share of what its lamp's cone sends down: 0 — closed (a desk lamp's metal cone); ~0.5–0.6 — a cloth drum or empire shade (an open-top shade is a 'general diffuse' luminaire: about as much light up as down). Lights the ceiling over the lamp in the room's bounce solve (RoomFillField); robots do not count it.")]
        [Range(0f, 2f)] [SerializeField] internal float UpShare;

        MaterialPropertyBlock m_Block;
        bool m_Lit = true, m_Switched;

        /// <summary>The bulb in it goes on or off: without it the shade is plain cloth, lit by the room alone.</summary>
        public void Switch(bool on)
        {
            m_Lit = on;
            m_Switched = true;
            Apply();
        }

        void OnEnable()
        {
            VisualStyles.GeometryChanged.Listen(Apply);
            Apply();
        }

        void OnDisable() => VisualStyles.GeometryChanged.Unlisten(Apply);

        void Start() => Apply(); // (the level builder may have moved the lamp after it was made)

        /// <summary>The nearest and the farthest a box comes to a point (pure): 0 for the nearest when the point is inside.</summary>
        public static (float near, float far) Reach(Bounds box, Vector3 point)
        {
            float near = Mathf.Sqrt(box.SqrDistance(point));
            var c = box.center - point;
            var e = box.extents;
            float far = new Vector3(Mathf.Abs(c.x) + e.x, Mathf.Abs(c.y) + e.y, Mathf.Abs(c.z) + e.z).magnitude;
            return (near, far);
        }

        /// <summary>Works out where the bulb is and hands it to the shade (again when the style changes the models).</summary>
        public void Apply()
        {
            if (Bulbs == null || Bulbs.Length == 0 || Shades == null) return;
            var at = Vector3.zero;
            int n = 0;
            foreach (var b in Bulbs)
                if (b != null) { at += b.bounds.center; n++; }
            if (n == 0) return;
            at /= n;
            m_Block ??= new MaterialPropertyBlock();
            foreach (var shade in Shades)
            {
                if (shade == null) continue;
                // (in the shade's own space: its box in the world grows when the lamp is turned, and two lamps alike
                // glowed differently by the way they faced)
                var t = shade.transform;
                var (near, far) = Reach(shade.localBounds, t.InverseTransformPoint(at));
                var s = t.lossyScale;
                float scale = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                near *= scale;
                far *= scale;
                shade.GetPropertyBlock(m_Block);
                m_Block.SetVector(AtId, new Vector4(at.x, at.y, at.z, near));
                m_Block.SetFloat(SpanId, Mathf.Max(far - near, 0.01f));
                // (a block cannot forget one value: once switched, the glow is written there both ways)
                if (m_Switched && shade.sharedMaterial != null) m_Block.SetColor(EmissionId, m_Lit ? shade.sharedMaterial.GetColor(EmissionId) : Color.black);
                shade.SetPropertyBlock(m_Block);
            }
        }
    }
}
