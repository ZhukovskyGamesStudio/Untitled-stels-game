using Stealth.Level;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The electrical fire (<see cref="ElectricFire"/>, FX/ElectricFire): what an overflowed charging room's docks and its
    /// overload terminal burn with — sparks, flames, smoke and a small flickering light.
    /// </summary>
    public static class FireBuilder
    {
        /// <summary>A glowing particle material: particles' own colour, additive, the soft round sprite, an HDR tint (blooms).</summary>
        static Material GlowParticles(string name, Color tint)
        {
            var path = $"{MaterialsDir}/FX/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (mat == null)
            {
                EnsureFolder($"{MaterialsDir}/FX");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (shader != null) mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpritesDir}/SoftGlow.png"));
            mat.SetColor("_BaseColor", tint);
            Additive(mat);
            return mat;
        }

        /// <summary>The fire prefab (built once; the dock and the terminal point at it).</summary>
        internal static ElectricFire BuildElectricFire()
        {
            return Prefab($"{PrefabsDir}/FX/ElectricFire.prefab", () =>
            {
                var go = new GameObject("ElectricFire");
                var fire = go.AddComponent<ElectricFire>();

                // sparks: hot streaks thrown up and out, falling under gravity — emitted in bursts by ElectricFire only
                var sparksGo = Child(go.transform, "Sparks", Vector3.zero);
                var sparks = sparksGo.AddComponent<ParticleSystem>();
                sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sparks.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.62f, 0.2f));
                main.gravityModifier = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 240;
                var em = sparks.emission;
                em.rateOverTime = 0f;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 55f;
                shape.radius = 0.06f;
                shape.rotation = new Vector3(-90f, 0f, 0f); // (the cone opens upward)
                var fade = sparks.colorOverLifetime;
                fade.enabled = true;
                fade.color = new ParticleSystem.MinMaxGradient(Fade(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.35f, 0.05f)));
                var sr = sparksGo.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch;
                sr.velocityScale = 0.05f;
                sr.lengthScale = 1.5f;
                sr.sharedMaterial = GlowParticles("FireSpark", new Color(3.2f, 2.4f, 1.4f, 1f));
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.receiveShadows = false;
                fire.Sparks = sparks;

                // flames: short-lived orange tongues licking upward, shrinking and reddening
                var flamesGo = Child(go.transform, "Flames", Vector3.zero);
                var flames = flamesGo.AddComponent<ParticleSystem>();
                flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                main = flames.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.5f, 0.15f));
                main.gravityModifier = -0.15f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 80;
                em = flames.emission;
                em.rateOverTime = 30f;
                shape = flames.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.12f;
                fade = flames.colorOverLifetime;
                fade.enabled = true;
                fade.color = new ParticleSystem.MinMaxGradient(Fade(new Color(1f, 0.85f, 0.45f), new Color(0.9f, 0.2f, 0.05f)));
                var shrink = flames.sizeOverLifetime;
                shrink.enabled = true;
                shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));
                var lick = flames.noise;
                lick.enabled = true;
                lick.strength = 0.35f;
                lick.frequency = 1.6f;
                lick.scrollSpeed = 1.2f;
                var fr = flamesGo.GetComponent<ParticleSystemRenderer>();
                fr.renderMode = ParticleSystemRenderMode.Billboard;
                fr.sharedMaterial = GlowParticles("FireFlame", new Color(2.2f, 1.1f, 0.45f, 1f));
                fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fr.receiveShadows = false;
                fire.Flames = flames;

                // smoke: dark puffs rising over it (lit by the room, as the robots' smoke)
                var smokeGo = Child(go.transform, "Smoke", Vector3.up * 0.25f);
                var smoke = smokeGo.AddComponent<ParticleSystem>();
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                main = smoke.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.16f, 0.17f, 0.55f), new Color(0.26f, 0.26f, 0.27f, 0.45f));
                main.gravityModifier = -0.03f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 40;
                em = smoke.emission;
                em.rateOverTime = 5f;
                shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.15f;
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
                fade = smoke.colorOverLifetime;
                fade.enabled = true;
                var thin = new Gradient();
                thin.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                fade.color = new ParticleSystem.MinMaxGradient(thin);
                var sheet = smoke.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f / 4f);
                var smr = smokeGo.GetComponent<ParticleSystemRenderer>();
                smr.renderMode = ParticleSystemRenderMode.Billboard;
                smr.sortMode = ParticleSystemSortMode.Distance;
                smr.sharedMaterial = DangerBuilder.CloudMaterial("SmokeCloud");
                smr.SetActiveVertexStreams(DangerBuilder.CloudStreams);
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fire.Smoke = smoke;

                // its light: small, no shadows, off until it burns (not a LightSource: robots do not count it)
                var glow = Child(go.transform, "Glow", Vector3.up * 0.3f).AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(1f, 0.55f, 0.2f);
                glow.intensity = 1.6f;
                glow.range = 2.2f;
                glow.shadows = LightShadows.None;
                glow.enabled = false;
                fire.Glow = glow;
                return go;
            }).GetComponent<ElectricFire>();

            static Gradient Fade(Color from, Color to)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                return g;
            }
        }
    }
}
