using UnityEngine;

namespace Stealth.Player
{
    /// <summary>How the player wants edges smoothed (pause → Settings). Saved by number: append only.</summary>
    public enum Smoothing
    {
        /// <summary>Nothing: every edge as the renderer drew it.</summary>
        Off,
        /// <summary>Only the pass over the finished picture.</summary>
        Fxaa,
        /// <summary>The camera's SMAA and the pass over the finished picture (what the game had before temporal smoothing).</summary>
        Smaa,
        /// <summary>Temporal: every frame is drawn a fraction of a pixel aside and blended with the frames before it.</summary>
        Taa,
        /// <summary>Temporal, and the pass over the finished picture on top.</summary>
        TaaFxaa,
        /// <summary>NVIDIA DLSS at its quality mode (~0.67 of the screen's resolution, upscaled): in place of TAA, RTX cards only.</summary>
        DlssQuality,
        /// <summary>NVIDIA DLSS at its balanced mode (~0.58 of the resolution): more frames, softer.</summary>
        DlssBalanced,
        /// <summary>NVIDIA DLAA: DLSS at the screen's own resolution — the sharpest smoothing, and dearer than TAA.</summary>
        Dlaa,
        /// <summary>AMD FSR 2 at its quality mode (~0.67 of the resolution, upscaled): in place of TAA, any card.</summary>
        Fsr2Quality,
    }


    /// <summary>What the camera itself does about edges.</summary>
    public enum CameraSmoothing { None, Smaa, Temporal }

    /// <summary>The temporal upscaler a smoothing choice runs in place of URP's TAA.</summary>
    public enum UpscalerKind { None, Dlss, Fsr2 }

    /// <summary>Tuning of the temporal smoothing (PlayerConfig.Picture).</summary>
    [System.Serializable]
    public class SmoothingSettings
    {
        [Range(0, 4), Tooltip("Quality of the temporal filter: 0 very low … 3 high (9 samples, variance clamp, bicubic history), 4 very high (and filtering of the centre sample).")]
        public int Quality = 4;
        [Range(0.5f, 0.98f), Tooltip("How much of the picture is the frames before (the rest is the new frame): more is smoother and steadier, and ghosts more behind what moves.")]
        public float History = 0.9f;
        [Range(0.1f, 3f), Tooltip("How far the new frame's neighbours may stretch the range the old frames are clamped to: less — less ghosting and more flicker, more — steadier and blurrier.")]
        public float Clamp = 0.9f;
        [Range(0f, 1f), Tooltip("Sharpening after the temporal filter (it softens the picture a little): 0 = none.")]
        public float Sharpen = 0.35f;
        [Range(-1f, 0f), Tooltip("Textures are read this many detail levels sharper under the temporal filter (it averages the extra detail back): 0 = as without it. Lower shimmers more.")]
        public float MipBias = 0f;
        [Range(0f, 1f), Tooltip("Where a surface was hidden behind something nearer a frame ago (the wall behind a drawer that slid away), the temporal filter drops that much of its old frames (Game.TaaDisocclusionFeature): 1 — all, no ghost of the mover; 0 — off, as URP's own filter")]
        public float Disocclusion = 1f;
        [Range(0.005f, 0.2f), Tooltip("How much nearer than the surface last frame's depth must be to count as hidden, as a share of its distance: more keeps old frames under fast camera moves, less catches movers close to what is behind them")]
        public float DisocclusionMargin = 0.03f;
        [Range(0f, 0.3f), Tooltip("The same margin's part in metres, added to the share")]
        public float DisocclusionMetres = 0.03f;

        [Header("Mipmap streaming (P12)")]
        [Tooltip("Textures keep on the card only the detail levels the cameras need (a surface across the room: its small levels). Off: every level of every texture, as before")]
        public bool Streaming = true;
        [Min(128), Tooltip("Megabytes every texture may take on the card at texture size Full (halved for Half, quartered for Quarter); over it, the farthest lose detail first")]
        public int StreamingBudget = 2048;
        [Range(0, 6), Tooltip("Under the budget's pressure, at most this many detail levels dropped from a texture")]
        public int StreamingReduction = 2;

        [Header("Shadow cache (P31)")]
        [Tooltip("The room lamps' shadows of walls and furniture are drawn once and kept (Level.ShadowCache); each frame only what moves is drawn. Off: every lamp draws everything every frame")]
        public bool ShadowCache = true;
    }

    /// <summary>
    /// Which smoothing runs for the player's choice (pure). The temporal filter blends the frames inside post-processing,
    /// before the style's screen filter: a style whose filter draws lines from the frame's depth (ink outlines, hatching)
    /// or turns the picture into blocks would get those lines and blocks trembling with the camera's sub-pixel shake —
    /// such a style falls back to SMAA and the final pass.
    /// </summary>
    public static class SmoothingRules
    {
        public const Smoothing Default = Smoothing.Taa;

        /// <summary>
        /// What the camera does. An upscaler keeps the camera temporal: it needs the frames' sub-pixel shake, and URP runs it
        /// in place of its own TAA.
        /// </summary>
        public static CameraSmoothing Camera(Smoothing choice, bool temporalFits) => choice switch
        {
            Smoothing.Off or Smoothing.Fxaa => CameraSmoothing.None,
            Smoothing.Smaa => CameraSmoothing.Smaa,
            _ => temporalFits ? CameraSmoothing.Temporal : CameraSmoothing.Smaa,
        };

        /// <summary>The pass over the finished picture, after the style's filter (never over an upscaler's picture).</summary>
        public static bool FinalPass(Smoothing choice, bool temporalFits) => choice switch
        {
            Smoothing.Off => false,
            Smoothing.Taa => !temporalFits, // (the fallback is the old pair)
            _ when Upscaler(choice) != UpscalerKind.None => !temporalFits,
            _ => true,
        };

        /// <summary>
        /// World-space text (route panels, the stash board) is drawn before post-processing rather than after it. After it,
        /// an upscaler's picture is the screen's size while the depth that hides the text behind walls is still the smaller
        /// one it rendered at: the pass failed every frame ("RenderPass: dimensions … do not match"). Before it, the text is
        /// drawn at the upscaler's own size and upscaled with the rest.
        /// </summary>
        public static bool TextBeforePost(Smoothing choice) => Upscaler(choice) != UpscalerKind.None;

        /// <summary>The upscaler a choice runs (none for the ones URP's own camera smoothing does).</summary>
        public static UpscalerKind Upscaler(Smoothing choice) => choice switch
        {
            Smoothing.DlssQuality or Smoothing.DlssBalanced or Smoothing.Dlaa => UpscalerKind.Dlss,
            Smoothing.Fsr2Quality => UpscalerKind.Fsr2,
            _ => UpscalerKind.None,
        };

        /// <summary>The upscaler's quality mode for a choice, by the name of its enum value (DLSSQuality, FSR2Quality).</summary>
        public static string UpscalerMode(Smoothing choice) => choice switch
        {
            Smoothing.DlssQuality => "MaximumQuality",
            Smoothing.DlssBalanced => "Balanced",
            Smoothing.Dlaa => "DLAA",
            Smoothing.Fsr2Quality => "Quality",
            _ => null,
        };

        /// <summary>
        /// What actually runs: a choice whose upscaler this machine has not (DLSS without an RTX card, an editor) runs as TAA,
        /// the default.
        /// </summary>
        public static Smoothing Effective(Smoothing choice, bool dlss, bool fsr2) => Upscaler(choice) switch
        {
            UpscalerKind.Dlss when !dlss => Smoothing.Taa,
            UpscalerKind.Fsr2 when !fsr2 => Smoothing.Taa,
            _ => choice,
        };

        /// <summary>
        /// The choices of the menu's list, in order, without the upscalers this machine has not (a DLSS choice on a card
        /// without it would run as TAA — listed, it would look like a second TAA).
        /// </summary>
        public static System.Collections.Generic.List<Smoothing> Choices(bool dlss = true, bool fsr2 = true)
        {
            var list = new System.Collections.Generic.List<Smoothing>(Count);
            for (int i = 0; i < Count; i++)
                if (Effective((Smoothing)i, dlss, fsr2) == (Smoothing)i) list.Add((Smoothing)i);
            return list;
        }

        public static Smoothing Clamp(int saved) => saved >= 0 && saved < Count ? (Smoothing)saved : Default;

        public const int Count = 9;

        /// <summary>The choice's name in the tables of strings.</summary>
        public static string Key(Smoothing choice) => choice switch
        {
            Smoothing.Off => "menu.smoothing_off",
            Smoothing.Fxaa => "menu.smoothing_fxaa",
            Smoothing.Smaa => "menu.smoothing_smaa",
            Smoothing.Taa => "menu.smoothing_taa",
            Smoothing.DlssQuality => "menu.smoothing_dlss_quality",
            Smoothing.DlssBalanced => "menu.smoothing_dlss_balanced",
            Smoothing.Dlaa => "menu.smoothing_dlaa",
            Smoothing.Fsr2Quality => "menu.smoothing_fsr2_quality",
            _ => "menu.smoothing_taa_fxaa",
        };

        /// <summary>Frames a second with no vertical sync (the screen tears, the picture is not held back).</summary>
        public const int UnsyncedRate = 144;
    }
}
