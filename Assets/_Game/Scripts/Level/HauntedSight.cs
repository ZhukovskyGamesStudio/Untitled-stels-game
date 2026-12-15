using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// The colour-mad eyes, the fifth after-effect of the nurse's sedative (Docs/ColourVisionDebuff.md), on the sleeper's own
    /// screen only: every frame before the cameras render it sets the shaders' <c>_Hallucinate</c> (how mad, 0..1, by
    /// <see cref="AilmentRules.Colours"/>) and <c>_HallucinateTime</c>. Stealth/Surface recolours walls, floors, ceilings and
    /// furniture by it (Haunted.hlsl); robots and other players are drawn once more over themselves by the renderer's passes
    /// "HauntRobots" and "HauntPeople" (Stealth/HauntedActors), which pick them by a rendering-layer bit this class gives their
    /// renderers — physics and sight never see it. The two passes run only while the eyes are mad (in the player: in the
    /// editor the switch would be saved into the renderer asset). Gameplay never changes: robots see and hear as before.
    /// </summary>
    public static class HauntedSight
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        /// <summary>The rendering layers that pick robots and devices, and people, for the passes (0–7 are the light layers).</summary>
        public const int RobotLayer = 8, PeopleLayer = 9;

        public static uint RobotMask => 1u << RobotLayer;
        public static uint PeopleMask => 1u << PeopleLayer;

        /// <summary>Seconds between two looks for robots and people who came since (reinforcements, a new piece of clothing).</summary>
        const double MarkEvery = 1.0;

        static readonly int HallucinateId = Shader.PropertyToID("_Hallucinate");
        static readonly int HallucinateTimeId = Shader.PropertyToID("_HallucinateTime");

        static readonly List<ScriptableRendererFeature> s_Passes = new();
        static readonly List<Renderer> s_Renderers = new();
        static bool s_Looked;
        static float s_Shown = -1f, s_Strength;
        static double s_MarkedAt = double.MinValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Passes.Clear();
            s_Renderers.Clear();
            s_Looked = false;
            s_Shown = -1f;
            s_Strength = 0f;
            s_MarkedAt = double.MinValue;
            RenderPipelineManager.beginContextRendering -= Apply;
            RenderPipelineManager.beginContextRendering += Apply;
            RenderPipelineManager.beginCameraRendering -= PerCamera;
            RenderPipelineManager.beginCameraRendering += PerCamera;
        }

        static void Apply(ScriptableRenderContext context, List<Camera> cameras)
        {
            float strength = 0f, time = 0f;
            var me = Application.isPlaying ? LocalPlayer : null;
            if (me != null)
            {
                var s = Tuning.Player.Ailments;
                double now = Session.ServerTime;
                strength = AilmentRules.Colours(now, me.ColoursUntil, s);
                time = (float)(now - (me.ColoursUntil - s.ColoursTime));
                if (strength > 0f && now - s_MarkedAt >= MarkEvery) { MarkActors(me); s_MarkedAt = now; }
            }
            if (strength <= 0f) s_MarkedAt = double.MinValue;
            s_Strength = strength;
            Shader.SetGlobalFloat(HallucinateTimeId, time);
            Show(strength);

            if (!Application.isPlaying || Application.isEditor || DevFlags.PinnedPasses) return;
            if (!s_Looked) Find();
            bool on = strength > 0f;
            foreach (var f in s_Passes)
                if (f.isActive != on) f.SetActive(on);
        }

        /// <summary>
        /// A room's reflection probe sees the true colours: one captured during the spell would keep the candy in its
        /// reflections until its lamps change again, long after the eyes are well (probes are taken only when lamps change).
        /// </summary>
        static void PerCamera(ScriptableRenderContext context, Camera camera)
        {
            if (s_Strength <= 0f && s_Shown == 0f) return;
            Show(camera != null && camera.cameraType == CameraType.Reflection ? 0f : s_Strength);
        }

        static void Show(float strength)
        {
            if (strength == s_Shown) return;
            Shader.SetGlobalFloat(HallucinateId, strength);
            s_Shown = strength;
        }

        /// <summary>Robots and devices get the robot bit, the other players the people bit (on every renderer; harmless once the passes are off).</summary>
        static void MarkActors(PlayerController me)
        {
            foreach (var d in Detector.All) Mark(d.gameObject, RobotMask);
            foreach (var p in PlayerController.All)
                if (p != me) Mark(p.gameObject, PeopleMask);
        }

        static void Mark(GameObject go, uint bit)
        {
            if (go == null) return;
            go.GetComponentsInChildren(true, s_Renderers);
            foreach (var r in s_Renderers)
                if (bit != PeopleMask || !CutOut(r)) r.renderingLayerMask |= bit;
            s_Renderers.Clear();
        }

        /// <summary>
        /// A renderer drawn cut out (hair cards, alpha-tested at queue 2450 and up): the override material cannot clip like
        /// its own shader, every card would be a solid quad — it keeps its true look.
        /// </summary>
        static bool CutOut(Renderer r)
        {
            var m = r.sharedMaterial;
            return m != null && m.renderQueue >= (int)RenderQueue.AlphaTest;
        }

        /// <summary>The RenderObjects features that draw these rendering layers (by their filter, not by name).</summary>
        static void Find()
        {
            s_Looked = true;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return;
            foreach (var data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                {
                    if (f is not RenderObjects objects) continue;
                    uint layers = objects.settings.filterSettings.RenderingLayerMask.value;
                    if (layers == RobotMask || layers == PeopleMask) s_Passes.Add(f);
                }
            }
        }
    }
}
