using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>What a big texture array made in play costs (Stealth.Level.ShapeLibrary): by hand, with a graphics device.</summary>
    public class ShapeArrayTimings
    {
        static void Wait()
        {
            using var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4);
            b.SetData(new uint[1]);
            AsyncGPUReadback.Request(b).WaitForCompletion();
        }

        [Test, Explicit("a measurement"), Category("Report")]
        public void HowLongAnArrayTakesToMake([Values(64, 112)] int depth, [Values(1024, 2048)] int side)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            int mips = side == 2048 ? 12 : 11;
            foreach (var (name, flags, apply) in new[]
            {
                ("warm", TextureCreationFlags.MipChain, true),
                ("as it was", TextureCreationFlags.MipChain, true),
                ("no upload at birth", TextureCreationFlags.MipChain | TextureCreationFlags.DontUploadUponCreate, true),
                ("nor pixels cleared", TextureCreationFlags.MipChain | TextureCreationFlags.DontUploadUponCreate | TextureCreationFlags.DontInitializePixels, true),
                ("never applied", TextureCreationFlags.MipChain | TextureCreationFlags.DontUploadUponCreate | TextureCreationFlags.DontInitializePixels, false),
            })
            {
                Wait();
                var clock = Stopwatch.StartNew();
                var array = new Texture2DArray(side, side, depth, GraphicsFormat.RGBA_BC7_UNorm, flags, mips);
                double made = clock.Elapsed.TotalMilliseconds;
                if (apply) array.Apply(false, true);
                double applied = clock.Elapsed.TotalMilliseconds;
                Wait();
                double there = clock.Elapsed.TotalMilliseconds;
                var second = new Texture2DArray(side, side, 1, GraphicsFormat.RGBA_BC7_UNorm, flags, mips);
                if (apply) second.Apply(false, true);
                Wait();
                clock.Restart();
                for (int k = 0; k < depth; k++)
                    for (int m = 0; m < mips; m++) Graphics.CopyTexture(second, 0, m, array, k, m);
                double asked = clock.Elapsed.TotalMilliseconds;
                Wait();
                TestContext.WriteLine($"{side} x {depth} {name}: made {made:0} ms, applied {applied:0}, on the card {there:0}; its slices copied: asked {asked:0}, done {clock.Elapsed.TotalMilliseconds:0} (readable {array.isReadable})");
                Object.DestroyImmediate(array);
                Object.DestroyImmediate(second);
            }
        }
    }
}
