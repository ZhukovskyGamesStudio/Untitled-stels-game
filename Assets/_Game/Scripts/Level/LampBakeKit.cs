using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The compute shaders the house's baked lamp shadows need (<see cref="LampBake"/>): the software ray tracer's own
    /// (Unity's UnifiedRayTracing; its pipeline resources are stripped from a player, so they are named here), the bake's
    /// kernel and its fill. Lies in Resources (Lighting/LampBakeKit, written by the builder: LightingBuilder) so that a
    /// player holds the shaders it names.
    /// </summary>
    public sealed class LampBakeKit : ScriptableObject
    {
        public const string ResourcePath = "Lighting/LampBakeKit";

        [Tooltip("UnifiedRayTracing/Common/GeometryPool/GeometryPoolKernels.compute")]
        [SerializeField] internal ComputeShader GeometryPoolKernels;
        [Tooltip("UnifiedRayTracing/Common/Utilities/CopyBuffer.compute")]
        [SerializeField] internal ComputeShader CopyBuffer;
        [Tooltip("UnifiedRayTracing/Compute/RadeonRays/kernels/copyPositions.compute")]
        [SerializeField] internal ComputeShader CopyPositions;
        [Tooltip("…/kernels/bit_histogram.compute")]
        [SerializeField] internal ComputeShader BitHistogram;
        [Tooltip("…/kernels/block_reduce_part.compute")]
        [SerializeField] internal ComputeShader BlockReducePart;
        [Tooltip("…/kernels/block_scan.compute")]
        [SerializeField] internal ComputeShader BlockScan;
        [Tooltip("…/kernels/build_hlbvh.compute")]
        [SerializeField] internal ComputeShader BuildHlbvh;
        [Tooltip("…/kernels/restructure_bvh.compute")]
        [SerializeField] internal ComputeShader RestructureBvh;
        [Tooltip("…/kernels/scatter.compute")]
        [SerializeField] internal ComputeShader Scatter;
        [Tooltip("Art/Shaders/LampBake.urtshader, its compute shader")]
        [SerializeField] internal ComputeShader Kernel;
        [Tooltip("Art/Shaders/LampBakeFill.compute")]
        [SerializeField] internal ComputeShader Fill;

        /// <summary>Every shader is there.</summary>
        public bool Whole => GeometryPoolKernels != null && CopyBuffer != null && CopyPositions != null && BitHistogram != null && BlockReducePart != null
            && BlockScan != null && BuildHlbvh != null && RestructureBvh != null && Scatter != null && Kernel != null && Fill != null;

        /// <summary>Where each shader lies in the project, in the fields' order (the builder and the editor's stand-in read them).</summary>
        public static readonly string[] Sources =
        {
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Common/GeometryPool/GeometryPoolKernels.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Common/Utilities/CopyBuffer.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/copyPositions.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/bit_histogram.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/block_reduce_part.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/block_scan.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/build_hlbvh.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/restructure_bvh.compute",
            "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/Compute/RadeonRays/kernels/scatter.compute",
            "Assets/_Game/Art/Shaders/LampBake.urtshader",
            "Assets/_Game/Art/Shaders/LampBakeFill.compute",
        };

        /// <summary>Sets the shaders in the order of <see cref="Sources"/>.</summary>
        public void Set(ComputeShader[] shaders)
        {
            GeometryPoolKernels = shaders[0];
            CopyBuffer = shaders[1];
            CopyPositions = shaders[2];
            BitHistogram = shaders[3];
            BlockReducePart = shaders[4];
            BlockScan = shaders[5];
            BuildHlbvh = shaders[6];
            RestructureBvh = shaders[7];
            Scatter = shaders[8];
            Kernel = shaders[9];
            Fill = shaders[10];
        }

        /// <summary>The kit: the asset; in the editor, where it is not built yet, the shaders straight from the project.</summary>
        public static LampBakeKit Load()
        {
            var kit = Resources.Load<LampBakeKit>(ResourcePath);
#if UNITY_EDITOR
            if (kit == null || !kit.Whole)
            {
                kit = CreateInstance<LampBakeKit>();
                kit.hideFlags = HideFlags.HideAndDontSave;
                var shaders = new ComputeShader[Sources.Length];
                for (int i = 0; i < shaders.Length; i++) shaders[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(Sources[i]);
                kit.Set(shaders);
            }
#endif
            return kit;
        }
    }
}
