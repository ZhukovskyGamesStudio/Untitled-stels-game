using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The ceiling panels as rectangles for the picture (Stealth/Surface, SurfaceLighting.hlsl): the lamps nearest to the
    /// camera, each its light's position and its two diffusers, in a shader array — a surface that a panel lamp lights
    /// finds it there and draws the highlight the shape of the panels. Also hands the shader its table (Resources/Lighting/LtcGgx).
    /// Ticked by <see cref="LightBudget"/> and cleared when its house goes; the picture only (robots read
    /// <see cref="LightSource"/>). The lighting itself is switched by the shader's _StealthBrdf / _StealthArea, which the
    /// style sets (StyleGrade.PanelLamps, VisualStyles).
    /// </summary>
    public static class PanelLights
    {
        /// <summary>How many lamps the shader holds (STEALTH_MAX_PANELS).</summary>
        public const int Max = 16;
        /// <summary>How many vectors a lamp takes in the array.</summary>
        public const int Stride = 5;
        /// <summary>
        /// The ceiling_lamp model's diffuser (Tools/Blender/generate_models.py; PanelLightsTests holds them to the prefab):
        /// half of its width (x) and depth (z), its face under the fixture's origin; the two panels' middles, along z.
        /// </summary>
        public const float HalfWidth = 0.58f, HalfDepth = 0.28f, FaceDrop = 0.08f, PanelOffset = 0.32f;

        static readonly int PanelsId = Shader.PropertyToID("_StealthPanels"), CountId = Shader.PropertyToID("_StealthPanelCount"),
            LtcId = Shader.PropertyToID("_StealthLtc");
        static readonly Vector4[] s_Data = new Vector4[Max * Stride];
        static readonly System.Collections.Generic.List<(float distance, RoomLight lamp, Vector3 at)> s_Near = new();
        /// <summary>
        /// Of the house's lamps, in <see cref="RoomLight.All"/>'s order, those that may be drawn as panels (<see cref="s_Lit"/>)
        /// and the grids' burning fixtures (<see cref="s_Fixtures"/>), listed again only when a lamp changed
        /// (<see cref="RoomLight.StateVersion"/>): five hundred lamps a hospital were walked five times a second for the few
        /// that are drawn. What the list keeps is checked again at every tick; the order kept, the sorts come out the same.
        /// </summary>
        static readonly System.Collections.Generic.List<RoomLight> s_Lit = new(), s_Fixtures = new();
        static int s_ListedAt;
        static bool s_Listed;

        /// <summary>The lists of lamps that may take a place, as the lamps stand now (only when one of them changed).</summary>
        static void ListLamps()
        {
            if (s_Listed && s_ListedAt == RoomLight.StateVersion) return;
            s_Listed = true;
            s_ListedAt = RoomLight.StateVersion;
            s_Lit.Clear();
            s_Fixtures.Clear();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Lamp == null || lamp.Panels == null) continue;
                if (lamp.Lamp.cullingMask != 0 && lamp.Panels.Length == 2) s_Lit.Add(lamp);
                if (lamp.IsPanel && !lamp.Dead && lamp.Panels.Length > 0 && lamp.Output.maxColorComponent > 1e-4f) s_Fixtures.Add(lamp);
            }
        }
        static Texture2D s_Ltc;
        static bool s_Bound;

        /// <summary>Writes the nearest panel lamps that are drawn to the shader (a few times a second: lamps do not move).</summary>
        public static void Tick(Vector3 eye)
        {
            if (!s_Bound)
            {
                s_Bound = true;
                s_Ltc = Resources.Load<Texture2D>("Lighting/LtcGgx");
                if (s_Ltc != null) Shader.SetGlobalTexture(LtcId, s_Ltc);
            }
            // (the one light path: every fixture's light and highlight comes from the fixtures' list — LampFixtures)
            if (LampBake.OnePathNow)
            {
                Shader.SetGlobalFloat(CountId, 0f);
                Shader.SetGlobalFloat(RectCountId, 0f);
                Shader.SetGlobalFloat(RectKeysId, 0f);
                Rects = RectKeys = 0;
                return;
            }
            ListLamps();
            s_Near.Clear();
            foreach (var lamp in s_Lit)
            {
                // (a lamp the light budget hides has no culling mask and never reaches the shader's loop: it would only
                // take a place. A lamp that is switched off is kept — when it comes on, its highlight is a rectangle from
                // the first frame, not a round one until the next tick)
                if (lamp == null || lamp.Lamp == null || lamp.Lamp.cullingMask == 0 || lamp.Panels == null || lamp.Panels.Length != 2) continue;
                var at = lamp.Lamp.transform.position;
                s_Near.Add(((at - eye).sqrMagnitude, lamp, at));
            }
            s_Near.Sort((a, b) => a.distance.CompareTo(b.distance));
            int n = Mathf.Min(s_Near.Count, Max);
            for (int k = 0; k < n; k++) Pack(s_Data, k, s_Near[k].lamp.transform.localToWorldMatrix, s_Near[k].at);
            Shader.SetGlobalVectorArray(PanelsId, s_Data);
            Shader.SetGlobalFloat(CountId, s_Ltc != null ? n : 0);
            TickRects(eye);
        }

        /// <summary>How many fixtures of a ceiling grid the shader holds (STEALTH_MAX_RECTS), and how many of them may be lights of their own.</summary>
        public const int MaxRects = 32, MaxKeys = 8;
        /// <summary>How far from the eye a grid's fixture still has its highlight.</summary>
        public const float RectReach = 22f;
        static readonly int RectsId = Shader.PropertyToID("_StealthRects"), RectCountId = Shader.PropertyToID("_StealthRectCount"),
            RectKeysId = Shader.PropertyToID("_StealthRectKeys");
        static readonly Vector4[] s_Rects = new Vector4[MaxRects * Stride];
        static readonly System.Collections.Generic.List<(float distance, RoomLight lamp)> s_Keys = new(), s_Carried = new();
        static readonly System.Collections.Generic.Dictionary<int, PlanRoom> s_Rooms = new();
        static LevelLayout s_RoomsOf;

        /// <summary>
        /// The burning fixtures of the ceiling grids nearest to the eye, as rectangles: every one of them reflects in the
        /// floor and the furniture of its own room, not only the one or two that are lights of their own (a carried
        /// panel gave the room its light and no highlight at all: polished floors lay dead under a lit ceiling). The
        /// lights of their own first (the shader finds them by their light and gives their highlight the light's shadow).
        /// </summary>
        static void TickRects(Vector3 eye)
        {
            var layout = ActiveLevel.Layout;
            if (layout != s_RoomsOf)
            {
                s_RoomsOf = layout;
                s_Rooms.Clear();
                if (layout != null) foreach (var r in layout.Rooms) s_Rooms[r.Id] = r;
            }
            s_Keys.Clear();
            s_Carried.Clear();
            foreach (var lamp in s_Fixtures)
            {
                if (lamp == null || !lamp.IsPanel || lamp.Dead || lamp.Lamp == null || lamp.Panels == null || lamp.Panels.Length == 0 || lamp.Panels[0] == null) continue;
                if (lamp.Output.maxColorComponent <= 1e-4f) continue;
                // (this storey's: one hanging over the slab above, or under the floor, would only take a place)
                var at = lamp.transform.position;
                float up = at.y - eye.y;
                if (up < -0.5f || up > 3.2f) continue;
                float d = (at - eye).sqrMagnitude;
                if (d > RectReach * RectReach) continue;
                bool key = !lamp.CarriedNow && lamp.Lamp.enabled;
                // (dev, -perfoff carried: the carried fixtures have no highlight — their walk was 0.8 of a garage frame's 11.6 ms and
                // 1.8 of a hospital's 18, changing few pixels in those two views, 2026-12-17: for the user to judge in play)
                if (!key && Stealth.Game.DevFlags.NoCarriedRects) continue;
                (key ? s_Keys : s_Carried).Add((d, lamp));
            }
            s_Keys.Sort((a, b) => a.distance.CompareTo(b.distance));
            s_Carried.Sort((a, b) => a.distance.CompareTo(b.distance));
            // (a light of its own past the eighth keeps its round highlight: it is the far one)
            int keys = Mathf.Min(s_Keys.Count, MaxKeys), n = 0;
            for (int k = 0; k < keys; k++) Write(n++, s_Keys[k].lamp, true);
            for (int k = 0; k < s_Carried.Count && n < MaxRects; k++) Write(n++, s_Carried[k].lamp, false);
            Group(s_Rects, keys, n); // (the nearest are chosen first: the same fixtures, one room's beside one another)
            Shader.SetGlobalVectorArray(RectsId, s_Rects);
            Shader.SetGlobalFloat(RectCountId, s_Ltc != null ? n : 0);
            Shader.SetGlobalFloat(RectKeysId, s_Ltc != null ? keys : 0);
            Rects = n;
            RectKeys = keys;
        }

        /// <summary>How many fixtures of the grids the shader was last given, and how many of them as lights of their own (development: the scenario "grid" logs them).</summary>
        public static int Rects { get; private set; }
        public static int RectKeys { get; private set; }
        /// <summary>Fixture k as last given (development).</summary>
        public static string Describe(int k) => k < 0 || k >= Rects ? "-" : $"face {(Vector3)s_Rects[k * Stride]} reach {s_Rects[k * Stride].w:0.0} half {s_Rects[k * Stride + 1].x:0.00} x {s_Rects[k * Stride + 2].z:0.00} lightY {s_Rects[k * Stride + 1].w:0.00} light {s_Rects[k * Stride + 3]} room {s_Rects[k * Stride + 4]}";

        static void Write(int k, RoomLight lamp, bool key)
        {
            var box = lamp.Panels[0].bounds;
            for (int i = 1; i < lamp.Panels.Length; i++) if (lamp.Panels[i] != null) box.Encapsulate(lamp.Panels[i].bounds);
            var light = lamp.Lamp;
            // what the light would be drawn with: the lamp's steady light (no flicker or alarm pulse: the list is written
            // a few times a second) under the look's scale — a Light's own intensity is the game's number or the shown
            // one, by whether it is drawn
            float gain = LightSource.VisualScale * (LightSource.LampPool > 0f ? LightMath.PoolGain(LightSource.LampPool) : 1f);
            var colour = lamp.Output * gain;
            var bounds = new Rect(box.center.x - 50f, box.center.z - 50f, 100f, 100f);
            if (s_Rooms.TryGetValue(lamp.Room, out var room))
            {
                // (the part of the room the fixture hangs over: a room that is not a rectangle has a box with other rooms in it)
                bounds = room.Bounds;
                var at = new Vector2(box.center.x, box.center.z);
                if (room.Area < bounds.width * bounds.height * 0.97f)
                    foreach (var c in room.Rects)
                    {
                        var part = Rect.MinMaxRect(c.xMin * HousePlan.Res, c.yMin * HousePlan.Res, c.xMax * HousePlan.Res, c.yMax * HousePlan.Res);
                        if (part.Contains(at)) { bounds = part; break; }
                    }
            }
            PackRect(s_Rects, k, new Vector3(box.center.x, box.min.y, box.center.z), box.extents.x, box.extents.z, light.range,
                key ? light.transform.position.y : box.min.y, colour, bounds);
        }

        /// <summary>
        /// Fixture k of the grids' array: the middle of its face (w: its light's reach), half of it along x (w: the height
        /// its light hangs at) and along z — wound to face down —, its light (linear, as a lamp of that intensity), and its
        /// room's rectangle (x, z from – to; a hand over the walls' axes: the room's own wall faces have their highlight,
        /// the next room's floor has none).
        /// </summary>
        public static void PackRect(Vector4[] into, int k, Vector3 face, float halfX, float halfZ, float range, float lightY, Color light, Rect room)
        {
            const float over = 0.1f;
            into[k * Stride] = new Vector4(face.x, face.y, face.z, range);
            into[k * Stride + 1] = new Vector4(halfX, 0f, 0f, lightY);
            into[k * Stride + 2] = new Vector4(0f, 0f, halfZ, 0f);
            into[k * Stride + 3] = new Vector4(light.r, light.g, light.b, 0f);
            into[k * Stride + 4] = new Vector4(room.xMin - over, room.yMin - over, room.xMax + over, room.yMax + over);
        }

        /// <summary>
        /// Puts the fixtures from <paramref name="first"/> to <paramref name="count"/> with the same room's rectangle side by
        /// side — the rooms by their first fixture, a room's fixtures in the order they had — and writes into the light's w of
        /// each room's first one how many they are (the others': 0): the shader steps over a room its surface is not in (pure).
        /// </summary>
        public static void Group(Vector4[] data, int first, int count)
        {
            for (int at = first; at < count;)
            {
                var room = data[at * Stride + 4];
                int end = at + 1;
                for (int k = end; k < count; k++)
                {
                    if (!data[k * Stride + 4].Equals(room)) continue;
                    // (the fixture moves up to its room's, the ones between a place down: their order stays)
                    for (int j = 0; j < Stride; j++) s_Moved[j] = data[k * Stride + j];
                    System.Array.Copy(data, end * Stride, data, (end + 1) * Stride, (k - end) * Stride);
                    System.Array.Copy(s_Moved, 0, data, end * Stride, Stride);
                    end++;
                }
                for (int k = at; k < end; k++) data[k * Stride + 3].w = k == at ? end - at : 0f;
                at = end;
            }
        }

        static readonly Vector4[] s_Moved = new Vector4[Stride];

        /// <summary>No lamps (the house is gone): a picture made later — another house, an editor tool — finds none of this one's.</summary>
        public static void Clear()
        {
            s_Near.Clear();
            Shader.SetGlobalFloat(CountId, 0f);
            Shader.SetGlobalFloat(RectCountId, 0f);
            Shader.SetGlobalFloat(RectKeysId, 0f);
            s_RoomsOf = null;
            s_Rooms.Clear();
            s_Lit.Clear();
            s_Fixtures.Clear();
            s_Listed = false;
        }

        /// <summary>
        /// Lamp k of the array: its light's position (w 1), the two panels' middles (w: the facing's x, y), half of a
        /// panel's width (w: the facing's z) and of its depth — in the world, wound so that the rectangles face where
        /// the light goes (down from the fixture), however the fixture is turned or mirrored.
        /// </summary>
        public static void Pack(Vector4[] into, int k, Matrix4x4 fixture, Vector3 light)
        {
            Vector3 facing = -fixture.MultiplyVector(Vector3.up).normalized;
            Vector3 hx = fixture.MultiplyVector(new Vector3(HalfWidth, 0f, 0f));
            Vector3 hy = fixture.MultiplyVector(new Vector3(0f, 0f, HalfDepth));
            if (Vector3.Dot(Vector3.Cross(hx, hy), facing) < 0f) hx = -hx;
            Vector3 a = fixture.MultiplyPoint3x4(new Vector3(0f, -FaceDrop, -PanelOffset));
            Vector3 b = fixture.MultiplyPoint3x4(new Vector3(0f, -FaceDrop, PanelOffset));
            into[k * Stride] = new Vector4(light.x, light.y, light.z, 1f);
            into[k * Stride + 1] = new Vector4(a.x, a.y, a.z, facing.x);
            into[k * Stride + 2] = new Vector4(b.x, b.y, b.z, facing.y);
            into[k * Stride + 3] = new Vector4(hx.x, hx.y, hx.z, facing.z);
            into[k * Stride + 4] = new Vector4(hy.x, hy.y, hy.z, 0f);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Ltc = default;
            s_RoomsOf = default;
            Rects = RectKeys = default;
            s_Bound = default;
            s_Lit.Clear();
            s_Fixtures.Clear();
            s_ListedAt = default;
            s_Listed = default;
        }
    }
}
