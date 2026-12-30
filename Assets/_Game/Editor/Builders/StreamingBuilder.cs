using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's streaming (see <see cref="AssetBuilder"/>).
    /// </summary>
    public static class StreamingBuilder
    {
        /// <summary>
        /// Folders whose textures never stream their mipmaps (P12): the models' baked maps are copied whole into the
        /// shape arrays (<c>Graphics.CopyTexture</c> needs every level on the card), the interface draws at its own size.
        /// </summary>
        static readonly string[] NotStreamed =
        {
            Root + "/Art/Textures/Shapes", Root + "/Art/Textures/ShapeNeutral", Root + "/Art/Sprites", Root + "/Art/Fonts",
            // the screens' pictures: put on through a property block, which streaming does not see (it would keep their smallest level)
            Root + "/Art/Textures/Screens",
            // the marks of use: their sheet lies in one mesh with the walls' paint, whose repeats set the level streaming picks — far too small for the sheet
            Root + "/Art/Textures/Traces",
        };

        /// <summary>
        /// Shared maps the surface shader reads by world metres, not by the mesh's UVs (Stealth/Surface: wear, relief):
        /// streaming would pick their level by the wrong density — blurred close up. Small: kept whole.
        /// </summary>
        static readonly string[] NotStreamedFiles = { "wear", "relief" };

        /// <summary>
        /// Mipmap streaming for the world's textures (P12, 2026-12-01): every mipmapped, not readable 2D texture under Art
        /// streams — the card holds only the levels the cameras need (a surface across the room keeps its small levels), up
        /// to the budget (Player → Picture: <see cref="Stealth.Player.SmoothingSettings"/>). Reimports only what changes.
        /// </summary>
        internal static void StreamTextures()
        {
            int changed = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Art" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                if (AssetImporter.GetAtPath(path) is not TextureImporter imp) continue;
                bool stream = imp.mipmapEnabled && !imp.isReadable && imp.textureShape == TextureImporterShape.Texture2D
                              && imp.textureType is TextureImporterType.Default or TextureImporterType.NormalMap
                              && !NotStreamed.Any(f => path.StartsWith(f + "/"))
                              && !(path.StartsWith(SurfacesBuilder.SurfaceTextures + "/") && NotStreamedFiles.Contains(System.IO.Path.GetFileNameWithoutExtension(path)));
                if (imp.streamingMipmaps == stream) continue;
                imp.streamingMipmaps = stream;
                imp.SaveAndReimport();
                changed++;
            }
            if (changed > 0) Debug.Log($"[Builder] mipmap streaming set on {changed} textures");
        }
    }
}
