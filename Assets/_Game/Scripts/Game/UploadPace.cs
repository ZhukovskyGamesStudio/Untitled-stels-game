using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// How fast textures go up to the card (M4, Backlog P23): Unity's defaults (2 ms a frame through a 16 MB buffer) in play,
    /// more while the screen is black for loading — nothing is seen then, and the house's pictures arrive sooner.
    /// </summary>
    public static class UploadPace
    {
        const int PlaySlice = 2, PlayBuffer = 16;
        const int LoadingSlice = 12, LoadingBuffer = 64;
        static bool s_Loading;

        /// <summary>The loading screen is up (or not): sets the pace on a change only.</summary>
        public static void Set(bool loading)
        {
            if (loading == s_Loading) return;
            s_Loading = loading;
            QualitySettings.asyncUploadTimeSlice = loading ? LoadingSlice : PlaySlice;
            QualitySettings.asyncUploadBufferSize = loading ? LoadingBuffer : PlayBuffer;
        }
    }
}
