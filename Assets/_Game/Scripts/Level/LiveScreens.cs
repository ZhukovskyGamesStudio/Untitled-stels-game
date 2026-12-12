using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The screens of the built house: their pictures fitted to each screen's face (<see cref="ScreenFaces"/>, again whenever
    /// a style swaps the furniture's models), the static and the "no signal" box each at a place of its own (a property
    /// block per screen — which also keeps them out of the merged furniture). The snow jumps a dozen times a second on the
    /// screens in view (<see cref="Snow"/>: the user wants the TVs alive, 2026-12-04); the "no signal" boxes stand still
    /// (<see cref="Drift"/>: moving across every room they drew the eye as if something were going on there). Picture only,
    /// on every peer.
    /// </summary>
    public static class LiveScreens
    {
        /// <summary>How many times the noise texture repeats over a screen, how often it jumps and how often a "no signal" box moves, seconds.</summary>
        public const float Tiling = 3f, Interval = 0.08f, DriftEvery = 4f;

        static readonly List<(Renderer r, ScreenLook look)> s_Screens = new();
        static readonly int StId = Shader.PropertyToID("_BaseMap_ST");
        static MaterialPropertyBlock s_Block;
        static float s_Next, s_NextDrift;
        static int s_Step, s_DriftStep;

        static LiveScreens() => Hook();

        /// <summary>The screens fit their pictures again whenever the style's geometry changes — for the process (a new Play hooks it again).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            VisualStyles.GeometryChanged.Unlisten(Fit);
            VisualStyles.GeometryChanged.Listen(Fit, Scope.App);
        }

        /// <summary>Screens that move: static and "no signal".</summary>
        public static int Count
        {
            get
            {
                int n = 0;
                foreach (var (_, look) in s_Screens) if (Moves(look)) n++;
                return n;
            }
        }

        static bool Moves(ScreenLook look) => look is ScreenLook.Static or ScreenLook.NoSignal;

        public static void Clear()
        {
            s_Screens.Clear();
            s_Displays.Clear();
        }

        /// <summary>What this screen shows, if it is one of the house's.</summary>
        public static bool TryGet(Renderer r, out ScreenLook look)
        {
            foreach (var s in s_Screens)
                if (s.r == r) { look = s.look; return true; }
            look = default;
            return false;
        }

        public static void Add(Renderer r, ScreenLook look)
        {
            if (r == null) return;
            s_Screens.Add((r, look));
            Fit(r);
            if (look == ScreenLook.Static) Set(r, look, ScreenLooks.Jump(s_Screens.Count));
            else if (look == ScreenLook.NoSignal) Set(r, look, ScreenLooks.Drift(s_Screens.Count));
        }

        static readonly List<(Renderer r, PictureSheet picture)> s_Displays = new();

        /// <summary>A small display showing its picture (<see cref="ScreenLooks.DisplayOf"/>).</summary>
        public static void AddDisplay(Renderer r, int picture) => AddPicture(r, new PictureSheet
        {
            Cols = ScreenLooks.DisplayCols, Rows = ScreenLooks.DisplayRows, Cell = picture, Rest = ScreenLooks.PlainDisplay, MinSide = ScreenFaces.DisplaySide, Lying = true,
        });

        /// <summary>A part showing its own picture of a sheet (<see cref="PropPictures"/>): fitted again whenever the models change.</summary>
        public static void AddPicture(Renderer r, PictureSheet picture)
        {
            if (r == null) return;
            s_Displays.Add((r, picture));
            Fit(r, picture);
        }

        /// <summary>The screens' models were swapped: their pictures are fitted to the new faces.</summary>
        static void Fit()
        {
            foreach (var (r, _) in s_Screens) Fit(r);
            s_Displays.RemoveAll(d => d.r == null);
            foreach (var (r, picture) in s_Displays) Fit(r, picture);
        }

        static void Fit(Renderer r, PictureSheet picture)
        {
            if (r == null || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) return;
            var fitted = ScreenFaces.Of(mf.sharedMesh, picture);
            if (fitted != mf.sharedMesh) mf.sharedMesh = fitted;
        }

        static void Fit(Renderer r)
        {
            if (r == null || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) return;
            var fitted = ScreenFaces.Of(mf.sharedMesh);
            if (fitted != mf.sharedMesh) mf.sharedMesh = fitted;
        }

        /// <summary>The static screens' snow jumps (user, 2026-12-04: a frozen snow read as a broken picture).</summary>
        public static readonly bool Snow = true;

        /// <summary>The "no signal" boxes drift (off: decor that moves across a room draws the eye where nothing is).</summary>
        public static readonly bool Drift = false;

        /// <summary>One frame (called by the level's light budget, which runs wherever a house stands).</summary>
        public static void Tick(float time)
        {
            if (!(Snow || Drift) || s_Screens.Count == 0) return;
            bool snow = Snow && !(time >= s_Next - Interval && time < s_Next), drift = Drift && !(time >= s_NextDrift - DriftEvery && time < s_NextDrift);
            if (!snow && !drift) return;
            if (snow) { s_Next = time + Interval; s_Step++; }
            if (drift) { s_NextDrift = time + DriftEvery; s_DriftStep++; }
            for (int i = s_Screens.Count - 1; i >= 0; i--)
            {
                var (r, look) = s_Screens[i];
                if (r == null) { s_Screens.RemoveAt(i); continue; }
                if (snow && look == ScreenLook.Static && r.isVisible) Set(r, look, ScreenLooks.Jump(s_Step * 7 + i));
                else if (drift && look == ScreenLook.NoSignal) Set(r, look, ScreenLooks.Drift(s_DriftStep * 5 + i));
            }
        }

        static void Set(Renderer r, ScreenLook look, Vector2 at)
        {
            s_Block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(s_Block);
            float tiling = look == ScreenLook.Static ? Tiling : 1f;
            s_Block.SetVector(StId, new Vector4(tiling, tiling, at.x, at.y));
            r.SetPropertyBlock(s_Block);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Screens.Clear();
            s_Block = default;
            s_Next = default;
            s_NextDrift = default;
            s_Step = default;
            s_DriftStep = default;
            s_Displays.Clear();
        }
    }
}
