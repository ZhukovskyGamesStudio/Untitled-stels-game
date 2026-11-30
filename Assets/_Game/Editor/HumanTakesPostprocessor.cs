using UnityEditor;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The people's takes without the shapes (Art/Models/Humans/human_*.fbx): Blender's FBX bakes every shape key's
    /// value into every take, and the Animator then set every shape of the character editor to full each frame, over
    /// the player's look (HumanRig.ApplyLook) — every slider at both its ends, every face alike. The shapes are the
    /// look's alone.
    /// </summary>
    public class HumanTakesPostprocessor : AssetPostprocessor
    {
        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!assetPath.Replace('\\', '/').Contains("/Models/Humans/human_")) return;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                if (binding.propertyName.StartsWith("blendShape."))
                    AnimationUtility.SetEditorCurve(clip, binding, null);
        }
    }
}
