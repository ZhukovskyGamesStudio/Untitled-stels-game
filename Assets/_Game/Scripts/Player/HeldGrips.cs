using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How the hand holds every thing (Data/HeldGrips): a grip a shape of the items' catalogue, made in the editor on the
    /// things' own models (Stealth → Bake Held Grips: Editor/HeldGripBaker, HeldGripSolver) — in the game they are only
    /// read. Bake again after a held model, a held pose (ItemCatalog.HeldPoseOf) or the hand's model changes.
    /// </summary>
    public class HeldGrips : ScriptableObject
    {
        [Tooltip("A grip a shape (ItemCatalog.Shapes); a shape without a model has an empty one")]
        [SerializeField] internal HeldGrip[] ByShape = new HeldGrip[0];

        [Tooltip("The shelter map held open in both hands: each hand's grip in the map's own frame (HeldMap), the left the right one mirrored")]
        [SerializeField] internal HeldGrip MapRight = new(), MapLeft = new();

        [Tooltip("The left hand typing on a keyboard held in the right")]
        [SerializeField] internal TypingHand Typing = new();

        /// <summary>A hand's grip of the open map; null when none was made (the map's own plain hands hold it).</summary>
        public HeldGrip Map(bool left)
        {
            var g = left ? MapLeft : MapRight;
            return g != null && g.Fingers != null && g.Fingers.Length == HeldGrip.FingerBones ? g : null;
        }

        /// <summary>The grip of a shape; null when none was made (the old fist at the anchor holds it).</summary>
        public HeldGrip Of(int shape)
        {
            if (ByShape == null || shape < 0 || shape >= ByShape.Length) return null;
            var g = ByShape[shape];
            return g != null && g.Fingers != null && g.Fingers.Length == HeldGrip.FingerBones ? g : null;
        }
    }
}
