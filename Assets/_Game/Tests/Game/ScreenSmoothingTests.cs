using System.IO;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Smoothing of the picture: the player's choice (<see cref="SmoothingRules"/>), what must not flicker by itself, printed pictures.</summary>
    public class ScreenSmoothingTests
    {
        [Test]
        public void TheChoiceTurnsIntoWhatTheCameraAndTheFinalPassDo()
        {
            Assert.AreEqual(CameraSmoothing.None, SmoothingRules.Camera(Smoothing.Off, true));
            Assert.IsFalse(SmoothingRules.FinalPass(Smoothing.Off, true));
            Assert.AreEqual(CameraSmoothing.None, SmoothingRules.Camera(Smoothing.Fxaa, true));
            Assert.IsTrue(SmoothingRules.FinalPass(Smoothing.Fxaa, true));
            Assert.AreEqual(CameraSmoothing.Smaa, SmoothingRules.Camera(Smoothing.Smaa, true));
            Assert.IsTrue(SmoothingRules.FinalPass(Smoothing.Smaa, true));
            Assert.AreEqual(CameraSmoothing.Temporal, SmoothingRules.Camera(Smoothing.Taa, true));
            Assert.IsFalse(SmoothingRules.FinalPass(Smoothing.Taa, true), "temporal alone: nothing over the finished picture");
            Assert.AreEqual(CameraSmoothing.Temporal, SmoothingRules.Camera(Smoothing.TaaFxaa, true));
            Assert.IsTrue(SmoothingRules.FinalPass(Smoothing.TaaFxaa, true));
        }

        /// <summary>
        /// The scene's profile draws the first frames with the film curve the style puts on later: a new
        /// curve is a new final pass for the driver to make, and only the still boot screen may hide that (2027-01-01).
        /// </summary>
        [Test]
        public void TheFirstFramesAreDrawnWithTheStylesFilmCurve()
        {
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/_Game/Data/PostProcess.asset");
            Assert.IsTrue(profile.TryGet<UnityEngine.Rendering.Universal.Tonemapping>(out var tone), "no tonemapping in the scene's profile");
            StringAssert.AreEqualIgnoringCase(Tuning.Styles.Default.Grade.Tonemap.ToString(), tone.mode.value.ToString(), "the scene's profile and the default style: different film curves");
        }

        /// <summary>
        /// DLSS and FSR 2 (2026-12-04) run in place of URP's TAA: the camera stays temporal (they need its sub-pixel shake),
        /// nothing is drawn over their picture, and a choice this machine cannot run (DLSS without an RTX card) runs as TAA.
        /// </summary>
        [Test]
        public void AnUpscalerReplacesTheTemporalFilterAndFallsBackToItWhereItCannotRun()
        {
            foreach (var choice in new[] { Smoothing.DlssQuality, Smoothing.DlssBalanced, Smoothing.Dlaa, Smoothing.Fsr2Quality })
            {
                Assert.AreNotEqual(UpscalerKind.None, SmoothingRules.Upscaler(choice), $"{choice}");
                Assert.IsNotNull(SmoothingRules.UpscalerMode(choice), $"{choice}");
                Assert.AreEqual(CameraSmoothing.Temporal, SmoothingRules.Camera(choice, true), $"{choice}");
                Assert.IsFalse(SmoothingRules.FinalPass(choice, true), $"{choice}: nothing over the upscaled picture");
                Assert.IsTrue(SmoothingRules.TextBeforePost(choice), $"{choice}: world text drawn at the upscaler's size, not after it");
                Assert.AreEqual(choice, SmoothingRules.Effective(choice, true, true), $"{choice}");
                Assert.AreEqual(Smoothing.Taa, SmoothingRules.Effective(choice, false, false), $"{choice}: not on this machine");
            }
            foreach (var choice in new[] { Smoothing.Off, Smoothing.Fxaa, Smoothing.Smaa, Smoothing.Taa, Smoothing.TaaFxaa })
            {
                Assert.AreEqual(UpscalerKind.None, SmoothingRules.Upscaler(choice), $"{choice}");
                Assert.AreEqual(choice, SmoothingRules.Effective(choice, false, false), $"{choice}");
                Assert.IsFalse(SmoothingRules.TextBeforePost(choice), $"{choice}: world text after post-processing, untouched by it");
            }
            Assert.AreEqual(Smoothing.Fsr2Quality, SmoothingRules.Effective(Smoothing.Fsr2Quality, false, true), "FSR 2 runs on any card");
            Assert.AreEqual(Smoothing.Taa, SmoothingRules.Effective(Smoothing.Dlaa, false, true));
        }

        [Test]
        public void TheMenuSkipsTheUpscalersThisMachineHasNot()
        {
            var seen = SmoothingRules.Choices(dlss: false, fsr2: true);
            Assert.IsFalse(seen.Contains(Smoothing.DlssQuality) || seen.Contains(Smoothing.DlssBalanced) || seen.Contains(Smoothing.Dlaa));
            Assert.IsTrue(seen.Contains(Smoothing.Fsr2Quality));
            CollectionAssert.AreEqual(new[] { Smoothing.Off, Smoothing.Fxaa, Smoothing.Smaa, Smoothing.Taa, Smoothing.TaaFxaa }, SmoothingRules.Choices(false, false), "no upscaler: the five of URP, in order");
        }

        /// <summary>
        /// Depth priming (2026-12-04, scenario "gpu": ~0.8 ms of the card's ~7.5 ms at 1440p): the colour pass shades only the
        /// pixels the depth-normals prepass left in front, so it never shades a pixel twice. Every opaque shader of the game
        /// must then have a depth pass (Stealth/Surface, Skin, Hair, Shade, URP's own); a see-through material leaves the
        /// prepass, which priming does not touch (it is drawn after it).
        /// </summary>
        [Test]
        public void TheRendererPrimesDepth()
        {
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            Assert.IsNotNull(data);
            Assert.AreEqual(UnityEngine.Rendering.Universal.DepthPrimingMode.Forced, data.depthPrimingMode);
            foreach (var name in new[] { "Stealth/Surface", "Stealth/Lit", "Stealth/Skin", "Stealth/Hair", "Stealth/Shade", "Hidden/Stealth/BoneTint" })
            {
                var shader = Shader.Find(name);
                if (shader == null) continue;
                bool depth = false;
                for (int i = 0; i < shader.passCount; i++)
                    depth |= shader.FindPassTagValue(i, new UnityEngine.Rendering.ShaderTagId("LightMode")).name is "DepthNormals" or "DepthNormalsOnly";
                Assert.IsTrue(depth, $"{name}: no depth-normals pass — with depth priming it would not be drawn");
            }
        }

        /// <summary>What moves tells the temporal filter where it was: a person's hair had no motion pass and smeared behind every turning head.</summary>
        [Test]
        public void WhatAPersonIsMadeOfWritesItsMotion()
        {
            // (the tags compared, not their names: Unity gives the name of a pass it knows itself in a spelling of its own)
            var motion = new UnityEngine.Rendering.ShaderTagId("MotionVectors");
            foreach (var name in new[] { "Stealth/Lit", "Stealth/Skin", "Stealth/Hair", "Stealth/Shade" })
            {
                var shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                var modes = Enumerable.Range(0, shader.passCount).Select(i => shader.FindPassTagValue(i, new UnityEngine.Rendering.ShaderTagId("LightMode"))).ToArray();
                Assert.IsTrue(modes.Contains(motion), $"{name}: no motion vectors pass, only {string.Join(", ", modes.Select(m => m.name))}");
            }
        }

        /// <summary>
        /// The temporal filter is ours (URP's with a disocclusion test): a drawer sliding over a wall of its own colour
        /// left a trail of itself, which URP's colour-only rejection keeps. The renderer must carry both the swapped
        /// shader and the pass that keeps last frame's depth for it.
        /// </summary>
        [Test]
        public void TheTemporalFilterDropsWhatAMoverUncovered()
        {
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            Assert.IsNotNull(data);
            Assert.IsNotNull(data.postProcessData, "no post-process data: no post-processing at all");
            Assert.AreEqual("Hidden/Stealth/TemporalAA", data.postProcessData.shaders.temporalAntialiasingPS?.name);
            Assert.IsTrue(data.postProcessData.shaders.temporalAntialiasingPS.isSupported, "the Stealth TAA shader does not compile");
            Assert.IsTrue(System.Linq.Enumerable.Any(data.rendererFeatures, f => f is TaaDisocclusionFeature && f.isActive),
                "no TaaDisocclusionFeature: the filter has no last frame's depth and tests nothing");
            Assert.Greater(new SmoothingSettings().Disocclusion, 0f);
        }

        [Test]
        public void AStyleThatDrawsItsLinesAfterTheBlendFallsBackToTheOldPair()
        {
            foreach (var choice in new[] { Smoothing.Taa, Smoothing.TaaFxaa })
            {
                Assert.AreEqual(CameraSmoothing.Smaa, SmoothingRules.Camera(choice, false), $"{choice}");
                Assert.IsTrue(SmoothingRules.FinalPass(choice, false), $"{choice}: the ink lines are drawn after the camera's own smoothing");
            }
        }

        [Test]
        public void TheListHoldsEveryModeAndASavedNumberIsAlwaysAMode()
        {
            var seen = SmoothingRules.Choices();
            Assert.AreEqual(SmoothingRules.Count, seen.Count, "every mode listed once");
            Assert.AreEqual(SmoothingRules.Count, new System.Collections.Generic.HashSet<Smoothing>(seen).Count);
            Assert.AreEqual(System.Enum.GetValues(typeof(Smoothing)).Length, SmoothingRules.Count);
            Assert.AreEqual(SmoothingRules.Default, SmoothingRules.Clamp(-3));
            Assert.AreEqual(SmoothingRules.Default, SmoothingRules.Clamp(99));
            Assert.AreEqual(Smoothing.Smaa, SmoothingRules.Clamp((int)Smoothing.Smaa));
            foreach (Smoothing mode in System.Enum.GetValues(typeof(Smoothing)))
                Assert.AreNotEqual(SmoothingRules.Key(mode), Loc.T(SmoothingRules.Key(mode)), $"{mode}: no name in the tables");
        }

        /// <summary>
        /// URP's blue-noise ambient occlusion takes another noise texture and another offset every frame of a player
        /// (it expects a temporal filter after it; in the editor with tests the noise stands still, so it cannot be
        /// seen there): dark corners crawled while the player stood still.
        /// </summary>
        [Test]
        public void AmbientOcclusionDoesNotChangeItsNoiseEveryFrame()
        {
            string text = File.ReadAllText("Assets/Settings/PC_Renderer.asset");
            int at = text.IndexOf("m_Name: ScreenSpaceAmbientOcclusion", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, "the renderer has no ambient occlusion feature");
            int method = text.IndexOf("AOMethod:", at, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(method, 0);
            Assert.AreEqual("1", text.Substring(method + "AOMethod:".Length, 3).Trim(), "0 is blue noise (a new pattern every frame), 1 the interleaved gradient (steady)");
        }

        [Test]
        public void PrintedPicturesAreReadFromAnAngleAndFromAfar()
        {
            // (the folders and the number of AssetBuilder.SharpPrints: the tests do not see the editor's assembly)
            foreach (string folder in new[] { "Assets/_Game/Art/Textures/Covers", "Assets/_Game/Art/Textures/Screens" })
                foreach (string file in Directory.GetFiles(folder, "*.png"))
                {
                    string path = file.Replace('\\', '/');
                    if (AssetImporter.GetAtPath(path) is not TextureImporter imp || imp.textureType != TextureImporterType.Default) continue;
                    Assert.IsTrue(imp.mipmapEnabled, path);
                    Assert.AreEqual(FilterMode.Trilinear, imp.filterMode, $"{path}: the detail level snaps as the player walks");
                    Assert.GreaterOrEqual(imp.anisoLevel, 8, $"{path}: a tilted label breaks up");
                    Assert.AreEqual(TextureImporterCompression.CompressedHQ, imp.textureCompression, $"{path}: small letters turn to blotches");
                    Assert.AreEqual(TextureImporterNPOTScale.None, imp.npotScale, $"{path}: stretched to a power of two, every letter resampled");
                    Assert.AreEqual(-0.5f, imp.mipMapBias, 1e-4f, $"{path}: read at the plain detail level, small letters are a smudge from two metres");
                    Assert.AreEqual(TextureImporterMipFilter.KaiserFilter, imp.mipmapFilter, $"{path}: the box filter greys thin strokes out of the reduced levels");
                }
        }

        [Test]
        public void MovingThingsOfOurOwnShadersTellTheTemporalFilterWhereTheyWere()
        {
            foreach (string shader in new[] { "Surface", "Shade" })
            {
                string text = File.ReadAllText($"Assets/_Game/Art/Shaders/{shader}.shader");
                StringAssert.Contains("\"LightMode\" = \"MotionVectors\"", text, $"{shader}: a drawer or a door of this material smears as it moves");
            }
        }
    }
}
