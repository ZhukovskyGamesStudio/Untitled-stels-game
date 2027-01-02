using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Game
{
    /// <summary>
    /// Applies the player's choice of smoothing and vertical sync (<see cref="GameSettings"/>, rules —
    /// <see cref="SmoothingRules"/>) to every game camera right before it renders: whichever camera is on — the menu's, the
    /// player's own — follows the setting at once, with nothing to wire in the prefabs. Picture only.
    /// </summary>
    public static class ScreenSmoothing
    {
        static readonly int FinalPassOffId = Shader.PropertyToID("_FxaaOff"), ShapesOffId = Shader.PropertyToID("_ShapesOff");
        internal static readonly int HairDitherId = Shader.PropertyToID("_HairDither");

        /// <summary>How far the level at which a hair's edge is cut spreads from pixel to pixel, where the frames are blended (Hair.shader).</summary>
        internal const float HairSpread = 0.5f;

        static int s_Sync = -1;
        static RenderObjects s_WorldText;
        static ScriptableRendererFeature s_Fxaa;
        static bool s_Looked;

        /// <summary>The pass that draws world-space text after post-processing (the renderer's "WorldText" feature); finds the FXAA pass too.</summary>
        static RenderObjects WorldText()
        {
            if (s_Looked) return s_WorldText;
            s_Looked = true;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                foreach (var data in asset.rendererDataList)
                {
                    if (data == null) continue;
                    foreach (var f in data.rendererFeatures)
                    {
                        if (f is RenderObjects objects && f.name == "WorldText") s_WorldText = objects;
                        if (f != null && f.name == "ScreenFxaa") s_Fxaa = f;
                    }
                }
            return s_WorldText;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            s_Sync = -1;
            s_Looked = false;
            s_WorldText = null;
            s_Fxaa = null;
            RenderPipelineManager.beginContextRendering -= Apply;
            RenderPipelineManager.beginContextRendering += Apply;
            RenderPipelineManager.beginCameraRendering -= SoftenHair;
            RenderPipelineManager.beginCameraRendering += SoftenHair;
        }

        /// <summary>
        /// The edges of hair are cut at a level of its own in every pixel, every frame another, where the temporal filter or an
        /// upscaler blends the frames: together they are a soft edge. A camera with nothing to blend its frames would show the grain.
        /// </summary>
        static void SoftenHair(ScriptableRenderContext context, Camera cam)
        {
            bool blended = Application.isPlaying && cam.cameraType == CameraType.Game && cam.targetTexture == null
                           && cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                           && data.antialiasing == AntialiasingMode.TemporalAntiAliasing;
            Shader.SetGlobalVector(HairDitherId, blended ? new Vector4(HairSpread, Time.frameCount % 64, 0f, 0f) : Vector4.zero);
        }

        /// <summary>
        /// The player's texture size and what is streamed, on a change only: every texture's top levels skipped (how many is
        /// returned: the models' baked maps are packed from the same level). Also by <see cref="Boot"/> before the game's
        /// textures load: they come at that size at once.
        /// </summary>
        internal static int ApplyTextures()
        {
            int skip = TextureSizeRules.Skip(GameSettings.TextureSize);
            if (QualitySettings.globalTextureMipmapLimit != skip) QualitySettings.globalTextureMipmapLimit = skip;
            // only the detail levels the cameras need on the card (P12), within a budget that follows the texture size
            var picture = Tuning.Player.Picture;
            bool stream = picture.Streaming && !DevFlags.NoStreaming;
            if (QualitySettings.streamingMipmapsActive != stream) QualitySettings.streamingMipmapsActive = stream;
            // (levels the cameras no longer need are let go at once: else Unity keeps all it loaded until the budget runs out —
            // a hospital at Full held 805 MB of streamed textures while its views wanted 147)
            if (Texture.streamingTextureDiscardUnusedMips != stream) Texture.streamingTextureDiscardUnusedMips = stream;
            float budget = TextureSizeRules.Budget(GameSettings.TextureSize, picture.StreamingBudget);
            if (stream)
            {
                if (!Mathf.Approximately(QualitySettings.streamingMipmapsMemoryBudget, budget)) QualitySettings.streamingMipmapsMemoryBudget = budget;
                if (QualitySettings.streamingMipmapsMaxLevelReduction != picture.StreamingReduction) QualitySettings.streamingMipmapsMaxLevelReduction = picture.StreamingReduction;
                if (!QualitySettings.streamingMipmapsAddAllCameras) QualitySettings.streamingMipmapsAddAllCameras = true;
            }
            return skip;
        }

        /// <summary>The top levels left out of the models' maps: as many as of every texture, or a measurement's own number.</summary>
        static int ShapeSkip(int skip) => DevFlags.ShapeSkip >= 0 ? DevFlags.ShapeSkip : skip;

        /// <summary>The textures at the player's size and the room for the models' maps (<see cref="ShapeLibrary.Reserve"/>), before any of them comes (Boot).</summary>
        public static void PrepareTextures() => ShapeLibrary.Reserve(ShapeSkip(ApplyTextures()));

        /// <summary>The models' own baked maps: on or off (a measurement), at the textures' size, and the ones the frame shows.</summary>
        static void ApplyShapes()
        {
            Shader.SetGlobalFloat(ShapesOffId, DevFlags.OldTextures ? 1f : 0f);
            ShapeLibrary.Detail = !DevFlags.OldTextures;
            ShapeLibrary.Skip = ShapeSkip(ApplyTextures());
            ShapeLibrary.Tick(); // (loaded into their slots, the others' slots freed)
        }

        static void Apply(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!Application.isPlaying) return;
            if (!Boot.Tuned) return; // (the scene's first frames: neither the numbers nor the player's settings are in)
            GameSettings.EnsureLoaded();
            if (Boot.Root != null) ApplyShapes(); // (the models' maps are in the content: nothing to set before it)
            const bool fits = true; // (no screen filter any more — the storybook's outlines and pixels went with it, 2026-11-30)
            // (an upscaler this machine has not runs as TAA; the one it has is switched on in URP before the cameras render)
            var choice = SmoothingRules.Effective(GameSettings.Smoothing, Upscalers.Has(UpscalerKind.Dlss), Upscalers.Has(UpscalerKind.Fsr2));
            if (Upscalers.Apply(choice)) return; // (the pipeline is made anew for the next frame: this one is drawn as it was)
            var mode = SmoothingRules.Camera(choice, fits);
            bool final = SmoothingRules.FinalPass(choice, fits);
            Shader.SetGlobalFloat(FinalPassOffId, final ? 0f : 1f);
            // (not chosen, the FXAA pass is switched off: with _FxaaOff alone it still copied the whole screen through every
            // frame — under TAA, almost always. Only in the player: in the editor the switch would be saved into the renderer asset)
            WorldText();
            if (s_Fxaa != null && !Application.isEditor && !DevFlags.PinnedPicture && !DevFlags.PinnedPasses && s_Fxaa.isActive != final) s_Fxaa.SetActive(final);
            var tuning = Tuning.Player.Picture;
            // Text drawn after post-processing would be drawn with the frame's sub-pixel shake and nothing to blend it
            // away: under the temporal filter its pass gets the camera's own projection, without the shake. Under an
            // upscaler it is drawn before post-processing instead (SmoothingRules.TextBeforePost) — with the shake, which
            // the upscaler blends away like the rest of the frame.
            var text = WorldText();
            // (or whenever the pipeline upscales, whoever switched it on: a measurement pins the upscaler itself)
            bool textEarly = SmoothingRules.TextBeforePost(choice)
                             || GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.scalingMode == ScalingMode.Upscaling;
            if (text != null)
            {
                text.settings.cameraSettings.overrideCamera = false;
                var at = textEarly ? RenderPassEvent.BeforeRenderingPostProcessing : RenderPassEvent.AfterRenderingPostProcessing + 1;
                // (the pass takes its event when the feature is created; only in the player — in the editor it would be saved into the asset)
                if (!Application.isEditor && text.settings.Event != at)
                {
                    text.settings.Event = at;
                    text.Create();
                }
                if (textEarly) text = null; // (no steady projection below)
            }
            foreach (var cam in cameras)
            {
                if (DevFlags.PinnedPicture) break; // (a measurement set the camera itself)
                if (cam == null || cam.cameraType != CameraType.Game) continue;
                // a camera drawing into a texture (terminal feeds, the map, the menu's stage) keeps its own resolution: else
                // URP lets the upscaler set it, and with no post-processing to upscale, the picture is stretched and soft
                if (cam.targetTexture != null) { if (!cam.allowDynamicResolution) cam.allowDynamicResolution = true; continue; }
                // (and one that drew into a texture for a moment — a measurement's capture — gives the upscaler back its resolution:
                // the flag also switches TAA off)
                if (cam.allowDynamicResolution) cam.allowDynamicResolution = false;
                if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType != CameraRenderType.Base) continue;
                var wanted = mode switch
                {
                    CameraSmoothing.Temporal => AntialiasingMode.TemporalAntiAliasing,
                    CameraSmoothing.Smaa => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    _ => AntialiasingMode.None,
                };
                if (data.antialiasing != wanted) data.antialiasing = wanted;
                if (mode == CameraSmoothing.Smaa) data.antialiasingQuality = AntialiasingQuality.High;
                if (mode != CameraSmoothing.Temporal) continue;
                if (text != null)
                {
                    var steady = text.settings.cameraSettings;
                    steady.overrideCamera = true;
                    steady.restoreCamera = true;
                    steady.offset = Vector4.zero;
                    steady.cameraFieldOfView = cam.fieldOfView;
                }
                ref var taa = ref data.taaSettings;
                taa.quality = (TemporalAAQuality)tuning.Quality;
                taa.baseBlendFactor = tuning.History;
                taa.varianceClampScale = tuning.Clamp;
                taa.contrastAdaptiveSharpening = tuning.Sharpen;
                taa.mipBias = tuning.MipBias;
            }

            // (not before the content is in: it is taken in by a slice of each frame, and waiting for the screen gives it fewer)
            if (Boot.Root == null) return;
            // an autopilot's window runs as fast as it can, whatever the player chose
            int sync = GameSettings.VSync && !DevFlags.SkipPicking ? 1 : 0;
            if (sync == s_Sync) return;
            s_Sync = sync;
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = sync == 1 ? -1 : SmoothingRules.UnsyncedRate;
        }
    }
}
