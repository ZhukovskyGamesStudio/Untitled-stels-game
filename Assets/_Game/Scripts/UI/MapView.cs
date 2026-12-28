using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A map of one floor (prefab UI/HUD: the map of a map terminal, <see cref="Level.TerminalKind.Map"/>; the HUD has no
    /// map of its own). Draws the floor (<see cref="MapSketch"/> over an <see cref="ExplorationMap"/>: the whole building
    /// when <see cref="WholeHouse"/>, else what the team has seen) with pooled rectangles, and on top: you, teammates,
    /// pings, Linus once called and marked robots — and in the whole-house view every robot and device, the lasers, the ways in and out, the
    /// storage room and the other terminals. Everything is pre-built in the prefab; this only places, sizes and colours it.
    /// </summary>
    public class MapView : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static ExplorationMap Exploration => Run.Exploration;
        static PingBoard Pings => Run.Pings;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static StorageBot Linus => StorageBot.Active;

        [Tooltip("Turns with the view and keeps the player in the centre (minimap); otherwise north-up, the whole floor.")]
        [SerializeField] internal bool FollowPlayer = true;
        [Tooltip("Pixels per metre (minimap); the big map fits the floor.")]
        [SerializeField] internal float Scale = 4.5f;
        [SerializeField] internal RectTransform Viewport;
        [Tooltip("Rotates with the view (minimap); its child Content holds the map in metres.")]
        [SerializeField] internal RectTransform Pivot;
        [SerializeField] internal RectTransform Content;
        [Tooltip("The floor's plan: walls, doors, rooms and furniture as one graphic, redrawn only when the plan changes.")]
        [SerializeField] internal MapPlan Plan;
        [SerializeField] internal RectTransform IconLayer;
        [SerializeField] internal MapIconView IconPrefab;
        [SerializeField] internal Text Caption;
        [Tooltip("The picture of each robot / device kind (indexed by RobotKind): the map terminal tells them apart.")]
        [SerializeField] internal Sprite[] KindIcons;
        [Tooltip("The marks on the stairs: a flight going up from the shown floor, one arriving from the floor below.")]
        [SerializeField] internal Sprite StairsUp, StairsDown;

        // A plan drawn as a blueprint: rooms a lighter blue, walls in white lines, doors amber, stairs yellow, furniture faint.
        static readonly Color[] PartColors =
        {
            UiPalette.BlueprintFloor.A(0.95f), // Floor
            UiPalette.Etch.A(0.95f),         // Wall
            UiPalette.Amber.A(0.9f),         // Door
            UiPalette.MarkOrange.A(0.8f),    // Vent
            UiPalette.MarkYellow.A(0.8f),    // Stairs
            UiPalette.Glow.A(0.22f),         // Prop
            UiPalette.MarkBlue,              // Hatch (the way in: blue)
            UiPalette.Glow.A(0.55f),         // Railing (the edge of a gallery)
            UiPalette.Glow.A(0.12f),         // Void (an atrium seen from above)
            UiPalette.MarkGreen.A(0.3f),     // Ground (the yard outside, seen up close in the gas)
            UiPalette.MarkGreen,             // ExitHatch (the way out: green, like its marker in the HUD)
            UiPalette.MarkYellow.A(0.28f),   // ZoneYellow (a yellow room: guards, traps)
            UiPalette.Alert.A(0.38f),        // ZoneRed (a red room: the worst of the house)
        };
        static readonly Color Marked = UiPalette.Alert;

        readonly List<MapRect> m_Rects = new();
        readonly List<(Vector2 at, bool up)> m_Stairs = new();
        UiPool<MapIconView> m_Icons;
        readonly LabelCache m_Caption = new();
        int m_DrawnVersion = -1, m_DrawnFloor = -1, m_DrawnSeed;
        float m_NextDraw;
        float m_Fit = 1f;
        Vector2 m_Extent; // the shown floor's size in metres (labels keep inside it)
        readonly Dictionary<Vector2, (int side, int row)> m_LabelAt = new(); // where the fixed marks' labels went on the drawn floor
        int m_LabelLoc = -1;
        readonly List<Rect> m_Walls = new(); // the drawn floor's walls and doors in map pixels (a label of a fixed mark keeps off them)

        /// <summary>The floor shown; -1 = the player's floor (the big map can browse others).</summary>
        public int ViewFloor { get; set; } = -1;

        /// <summary>The map terminal's view: the whole building, not only what was seen, and everything in it.</summary>
        public bool WholeHouse { get; set; }

        /// <summary>The upgraded minimap (in the hand): the devices by their pictures, the locked doors and the crates, searched or not.</summary>
        public bool Upgraded { get; set; }

        static ExplorationMap s_Full;
        static readonly Unity.Profiling.ProfilerMarker s_FullMark = new("Map.Full"), s_SketchMark = new("Map.Sketch"), s_InkMark = new("Map.Ink"), s_IconsMark = new("Map.Icons");

        /// <summary>Every tile of this house seen: what a map terminal shows (built once per house on this peer, for the views of all its floors).</summary>
        static ExplorationMap FullMap(LevelLayout layout)
        {
            if (s_Full != null && s_Full.Layout == layout) return s_Full;
            using var mark = s_FullMark.Auto();
            s_Full = new ExplorationMap(layout);
            s_Full.RevealAll();
            return s_Full;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Full = null;

        // the icons' fills (outlined pictures and marks in colours that read on the blueprint's dark blue)
        static readonly Color RobotColor = UiPalette.AlertText, DeviceColor = UiPalette.MarkOrange, HackedColor = UiPalette.EtchFaint.A(0.7f),
            LaserColor = UiPalette.MarkPink, TerminalColor = UiPalette.MarkBlue, StorageColor = UiPalette.MarkYellow,
            DoorColor = UiPalette.Amber, EntryColor = UiPalette.MarkBlue, ExitColor = UiPalette.MarkGreen;

        void Awake()
        {
            m_Icons = new UiPool<MapIconView>(IconPrefab, IconLayer);
        }

        public void Refresh(IRunView gm, PlayerController me)
        {
            var map = Exploration;
            if (map == null) return;
            if (WholeHouse) map = FullMap(map.Layout);
            int myFloor = Mathf.Clamp(LevelLayout.FloorOf(me.transform.position.y), 0, map.Floors - 1);
            int floor = ViewFloor < 0 ? myFloor : Mathf.Clamp(ViewFloor, 0, map.Floors - 1);
            var size = Viewport.rect.size;
            float scale = Scale;
            var layout = map.Layout;
            m_Extent = new Vector2(layout.SizeX, layout.SizeZ);
            if (!FollowPlayer)
            {
                // The whole floor fits the view.
                var extent = new Vector2(layout.SizeX, layout.SizeZ);
                scale = Mathf.Min(size.x / extent.x, size.y / extent.y) * 0.92f;
            }
            if (!Mathf.Approximately(scale, m_Fit)) { m_Fit = scale; m_DrawnVersion = -1; }

            // Redraw the map itself when something new was seen (a few times a second at most).
            if ((map.Version != m_DrawnVersion || floor != m_DrawnFloor || map.Seed != m_DrawnSeed) && Time.unscaledTime >= m_NextDraw)
            {
                m_NextDraw = Time.unscaledTime + 0.25f;
                m_DrawnVersion = map.Version;
                m_DrawnFloor = floor;
                m_DrawnSeed = map.Seed;
                Draw(map, floor, scale);
                MapSketch.StairMarks(map, floor, m_Stairs);
            }

            // Place the content: around the player (turning with the view) or the floor centred.
            var me2 = Flat(me.transform.position);
            float yaw = me.transform.eulerAngles.y;
            float turn = 0f; // north up on every peer: the team reads the same map (the minimap follows the player, it does not turn)
            Pivot.localRotation = Quaternion.Euler(0f, 0f, turn);
            var centre = FollowPlayer ? me2 : new Vector2(layout.SizeX, layout.SizeZ) / 2f;
            Content.anchoredPosition = -centre * scale;

            using var mark = s_IconsMark.Auto();
            m_Icons.Begin();
            float radius = Mathf.Min(size.x, size.y) / 2f - 9f;
            float now = Time.time;
            // Pings and marked robots under the players.
            foreach (var p in Pings.Active)
            {
                if (p.Kind == PingKind.Thing)
                {
                    Icon(Flat(p.Position), LevelLayout.FloorOf(p.Position.y), floor, me2, scale, radius, turn, UiPalette.MarkYellow, null, IconShape.Diamond, 1f, 0f);
                    continue;
                }
                if (p.Kind is not (PingKind.Here or PingKind.Help)) continue;
                var color = PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.Owner));
                float pulse = 1f + 0.25f * Mathf.Sin(p.Age(now) * 8f);
                Icon(Flat(p.Position), LevelLayout.FloorOf(p.Position.y), floor, me2, scale, radius, turn, color, null, IconShape.Diamond, pulse, 0f);
            }
            // Linus called (his mark in the world: HudCallouts)
            if (Linus is StorageBot linus && StorageBotRules.Marked(linus.Mode, Pings.LinusCalled(out _)))
                Icon(Flat(linus.transform.position), LevelLayout.FloorOf(linus.transform.position.y), floor, me2, scale, radius, turn, UiPalette.MarkGreen,
                    FollowPlayer ? null : Loc.T("name.raccoon"), IconShape.Diamond, 1f + 0.25f * Mathf.Sin(now * 8f), 0f);
            // which way each staircase goes, in ink on its highlighter square (the minimap keeps only those in its circle)
            foreach (var (at, up) in m_Stairs)
                if (!FollowPlayer || (at - me2).magnitude * scale <= radius)
                    Icon(at, floor, floor, me2, scale, radius, turn, UiPalette.Etch, null, IconShape.Glyph, 0.8f, 0f, up ? StairsUp : StairsDown, still: true);
            if (WholeHouse) HouseIcons(layout, floor, me2, scale, radius, turn);
            else if (Upgraded) UpgradedIcons(gm, layout, floor, me2, scale, radius, turn);
            foreach (var d in Detector.Marked)
            {
                if (!d.IsMarked || WholeHouse) continue;
                Icon(Flat(d.Position), LevelLayout.FloorOf(d.transform.position.y), floor, me2, scale, radius, turn, Marked,
                    FollowPlayer ? null : d.DisplayName, IconShape.Dot, 1f + 0.2f * Mathf.Sin(now * 10f), 0f);
            }
            foreach (var p in PlayerController.All)
            {
                if (p == me) continue;
                var color = p.Downed ? UiPalette.AlertText : UiPalette.EtchOf(PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.ClientId)));
                Icon(Flat(p.transform.position), LevelLayout.FloorOf(p.transform.position.y), floor, me2, scale, radius, turn, color,
                    FollowPlayer ? null : p.Nick, p.Downed ? IconShape.Dot : IconShape.Arrow, 1f, p.transform.eulerAngles.y);
            }
            Icon(me2, myFloor, floor, me2, scale, radius, turn, UiPalette.Etch, null, IconShape.Arrow, 1.15f, yaw);
            m_Icons.End();

            if (Caption != null)
            {
                // as a resident says it: the street's floor is 1, the apartment block's basement −1
                int ground = layout.Ground, number = LevelLayout.FloorNumber(floor, ground), top = map.Floors - ground;
                int share = FollowPlayer || WholeHouse ? 0 : Mathf.RoundToInt(map.RevealedShare(floor) * 100f);
                int mode = FollowPlayer ? 0 : WholeHouse ? 1 : 2;
                string text = !m_Caption.Track(number * 4L + mode, ((long)top << 32) | (uint)share) ? m_Caption.Text // (made again only on a change)
                    : m_Caption.Keep(FollowPlayer ? Loc.F("map.floor_short", number) : WholeHouse ? Loc.F("map.floor_whole", number, top) : Loc.F("map.floor", number, top, share));
                if (Caption.text != text) Caption.text = text;
            }
        }

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        /// <summary>
        /// The map terminal's icons on the shown floor: the ways in and out (the street doors, the entry shaft, the exit
        /// hatch), the storage room, the other terminals, the lasers, every robot and device (grey once hacked).
        /// </summary>
        void HouseIcons(LevelLayout l, int floor, Vector2 me, float scale, float radius, float turn)
        {
            if (l == null) return;
            foreach (var d in l.Doorways)
                if (d.Exterior && LevelLayout.FloorOf(d.Position.y) == floor)
                    Icon(Flat(d.Position), floor, floor, me, scale, radius, turn, DoorColor, null, IconShape.Diamond, 0.7f, 0f);
            if (floor == 0)
            {
                Icon(Flat(l.HatchPosition), 0, 0, me, scale, radius, turn, EntryColor, Loc.T("map.entry"), IconShape.Diamond, 1f, 0f, still: true);
                Icon(Flat(l.ExitHatchPosition), 0, 0, me, scale, radius, turn, ExitColor, Loc.T("map.exit"), IconShape.Diamond, 1.1f, 0f, still: true);
            }
            if (l.StorageRoom >= 0 && l.StorageRoom < l.Rooms.Count && l.Rooms[l.StorageRoom].Floor == floor)
                Icon(Flat(l.Rooms[l.StorageRoom].Center), floor, floor, me, scale, radius, turn, StorageColor, Loc.T("map.storage"), IconShape.Diamond, 1f, 0f, still: true);
            foreach (var t in SecurityTerminal.All)
            {
                if (t.Index < 0 || LevelLayout.FloorOf(t.transform.position.y) != floor) continue;
                Icon(Flat(t.transform.position), floor, floor, me, scale, radius, turn, t.Spent ? HackedColor : TerminalColor, null, IconShape.Diamond, 0.75f, 0f);
            }
            foreach (var g in l.LaserSpots)
                if (l.Doorways[g.Doorway].Floor == floor)
                    Icon(Flat(l.Doorways[g.Doorway].Position), floor, floor, me, scale, radius, turn, LaserColor, null, IconShape.Dot, 0.7f, 0f);
            foreach (var d in Detector.All)
            {
                if (LevelLayout.FloorOf(d.transform.position.y) != floor) continue;
                var color = d.IsHacked ? HackedColor : d is RobotController ? RobotColor : DeviceColor;
                if (d.IsMarked && !d.IsHacked) color = Marked;
                var glyph = KindIcons != null && (int)d.Kind < KindIcons.Length ? KindIcons[(int)d.Kind] : null;
                // a device stays where it is mounted (a camera's lens swings with its turn: the icon would wander with it)
                var at = d is RobotController ? d.Position : d.transform.position;
                Icon(Flat(at), floor, floor, me, scale, radius, turn, color, null, glyph != null ? IconShape.Glyph : IconShape.Dot,
                    d is RobotController ? 1f : 0.8f, 0f, glyph);
            }
        }

        /// <summary>
        /// The upgraded minimap's icons near the player on their floor: every device by its picture (grey once off), the
        /// locked doors (red), the crates (grey once searched, gold before).
        /// </summary>
        void UpgradedIcons(IRunView gm, LevelLayout l, int floor, Vector2 me, float scale, float radius, float turn)
        {
            if (l == null) return;
            bool Near(Vector2 at) => (at - me).magnitude * scale <= radius;
            foreach (var d in Detector.All)
            {
                if (d is RobotController || LevelLayout.FloorOf(d.transform.position.y) != floor) continue;
                var at = Flat(d.transform.position);
                if (!Near(at)) continue;
                var glyph = KindIcons != null && (int)d.Kind < KindIcons.Length ? KindIcons[(int)d.Kind] : null;
                var color = d.IsHacked ? HackedColor : d.IsMarked ? Marked : DeviceColor;
                Icon(at, floor, floor, me, scale, radius, turn, color, null, glyph != null ? IconShape.Glyph : IconShape.Dot, 0.8f, 0f, glyph);
            }
            foreach (var door in AutoDoor.All)
            {
                if (door == null || !door.Locked || LevelLayout.FloorOf(door.transform.position.y) != floor) continue;
                var at = Flat(door.transform.position);
                if (Near(at)) Icon(at, floor, floor, me, scale, radius, turn, LockedColor, null, IconShape.Diamond, 0.75f, 0f);
            }
            foreach (int prop in l.Crates)
            {
                if (prop < 0 || prop >= l.Props.Count) continue;
                var p = l.Props[prop].Position;
                if (LevelLayout.FloorOf(p.y) != floor) continue;
                var at = Flat(p);
                if (!Near(at)) continue;
                bool searched = World.IsOpened(OpenKeys.Crate(prop));
                Icon(at, floor, floor, me, scale, radius, turn, searched ? HackedColor : StorageColor, null, IconShape.Dot, searched ? 0.6f : 0.8f, 0f);
            }
        }

        static readonly Color LockedColor = UiPalette.AlertText;

        void Draw(ExplorationMap map, int floor, float scale)
        {
            using (s_SketchMark.Auto()) MapSketch.Build(map, floor, ActiveLevel.Shell?.Props, m_Rects);
            using var mark = s_InkMark.Auto();
            InkOf(m_Rects, scale, m_Walls);
            m_LabelAt.Clear();
            Plan.Show(m_Rects, scale, PartColors);
        }

        enum IconShape { Arrow, Dot, Diamond, Glyph }

        void Icon(Vector2 at, int itsFloor, int floor, Vector2 me, float scale, float radius, float turn, Color color, string label,
            IconShape shape, float size, float yaw, Sprite glyph = null, bool still = false)
        {
            if (shape == IconShape.Glyph && glyph == null) shape = IconShape.Dot;
            var pos = at;
            if (FollowPlayer)
            {
                // Off the minimap: kept on its edge, pointing the way.
                var d = (at - me) * scale;
                if (d.magnitude > radius) pos = me + d.normalized * (radius / scale);
            }
            var icon = m_Icons.Next();
            icon.Rect.anchoredPosition = pos * scale;
            icon.Rect.localRotation = Quaternion.Euler(0f, 0f, -turn); // labels stay upright
            icon.Rect.localScale = Vector3.one * size;
            if (itsFloor != floor) color.a *= 0.4f; // on another floor
            Ui.Show(icon.Arrow, shape == IconShape.Arrow);
            Ui.Show(icon.Dot, shape == IconShape.Dot);
            Ui.Show(icon.Diamond, shape == IconShape.Diamond);
            if (icon.Glyph != null)
            {
                Ui.Show(icon.Glyph, shape == IconShape.Glyph);
                if (shape == IconShape.Glyph && icon.Glyph.sprite != glyph) icon.Glyph.sprite = glyph;
            }
            Image image = shape switch { IconShape.Arrow => icon.Arrow, IconShape.Dot => icon.Dot, IconShape.Glyph => icon.Glyph, _ => icon.Diamond };
            image.color = color;
            if (shape == IconShape.Arrow) image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn - yaw);
            string text = label == null ? null : itsFloor == floor ? label : $"{label} {(itsFloor > floor ? "↑" : "↓")}";
            Ui.Show(icon.Label, text != null);
            if (text != null) Ui.Set(icon.Label, text, UiPalette.Etch.A(Mathf.Max(0.6f, color.a))); // labels in white: a dark fill colour does not read as text
            if (text == null) return;
            // a label by the building's edge leans inwards (a corner's "way out" was cut by the outer wall); the label of a
            // mark that stands still also keeps off the walls' ink (the wall under a hatch's mark ran through its words) —
            // a moving mark's label stays under it: it would jump from side to side as its robot walks
            PlaceLabel(icon, FollowPlayer ? (0, -1) : still ? StillPlace(icon, pos, scale, size) : LabelPlace(pos * scale, m_Extent * scale, icon.Label.preferredWidth * size / 2f, size));
        }

        /// <summary>The place of a fixed mark's label: looked for once for the floor as drawn and the words as they are.</summary>
        (int side, int row) StillPlace(MapIconView icon, Vector2 pos, float scale, float size)
        {
            if (m_LabelLoc != Loc.Version) { m_LabelLoc = Loc.Version; m_LabelAt.Clear(); }
            if (!m_LabelAt.TryGetValue(pos, out var place))
                m_LabelAt[pos] = place = LabelPlace(pos * scale, m_Extent * scale, icon.Label.preferredWidth * size / 2f, size, m_Walls);
            return place;
        }

        /// <summary>Puts an icon's label where <see cref="LabelPlace"/> said (the editor's picture of the map does the same).</summary>
        public static void PlaceLabel(MapIconView icon, (int side, int row) place)
        {
            var rt = icon.Label.rectTransform;
            float half = rt.sizeDelta.x / 2f;
            // (±2: the words centred half a word aside, as LabelBox has them)
            bool aside = place.side is 2 or -2;
            float x = aside ? System.Math.Sign(place.side) * icon.Label.preferredWidth / 4f : place.side * (place.row == 0 ? half + LabelGap : half - LabelLean);
            rt.anchoredPosition = new Vector2(x, place.row * LabelDrop);
            icon.Label.alignment = aside || place.side == 0 ? TextAnchor.MiddleCenter : place.side > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        }

        // a label about its icon, in the icon's units: its distance under (or over) the icon; how far a label level with
        // the icon starts from it; how far back a leaning label starts; half its line's height
        const float LabelDrop = 14f, LabelGap = 10f, LabelLean = 4f, LabelHalfHeight = 6.5f;

        /// <summary>
        /// The places a label tries, the best first: under its icon, over it, level with it to a side, leaning to a side
        /// under and over — then a line further off (a hatch in a shaft's closet has walls on every side of it).
        /// </summary>
        static readonly (int side, int row)[] LabelPlaces =
        {
            (0, -1), (0, 1), (1, 0), (-1, 0), (1, -1), (-1, -1), (1, 1), (-1, 1),
            (0, -2), (0, 2), (1, -2), (-1, -2), (1, 2), (-1, 2), (0, -3), (0, 3), (1, -3), (-1, -3), (1, 3), (-1, 3),
            (2, -1), (-2, -1), (2, 1), (-2, 1), // (a hatch off the middle of a small room: the words fit only half a word aside)
        };

        /// <summary>The words' box for a place (map pixels): <paramref name="at"/> the icon, <paramref name="size"/> its scale.</summary>
        public static Rect LabelBox(Vector2 at, (int side, int row) place, float halfWidth, float size = 1f)
        {
            float start = place.side == 0 ? -halfWidth
                : place.side is 2 or -2 ? (place.side > 0 ? -0.5f : -1.5f) * halfWidth
                : place.row == 0 ? (place.side > 0 ? LabelGap * size : -LabelGap * size - 2f * halfWidth)
                : place.side > 0 ? -LabelLean * size : LabelLean * size - 2f * halfWidth;
            return new Rect(at.x + start, at.y + place.row * LabelDrop * size - LabelHalfHeight * size, 2f * halfWidth, 2f * LabelHalfHeight * size);
        }

        /// <summary>
        /// Where an icon's label goes (both in map pixels, the floor from 0 to <paramref name="extent"/>): side 0 centred
        /// on the icon, 1 starting at it to the right, -1 ending at it to the left, ±2 centred half a word to the right or the
        /// left of it; row -1 under the icon, 1 over it,
        /// 0 level with it, ±2 and ±3 a line or two further off. The first of <see cref="LabelPlaces"/> that lies inside the floor drawn and on no wall's ink
        /// (<paramref name="walls"/>, map pixels; none given: only the edge counts); none is free — the one that covers least.
        /// </summary>
        public static (int side, int row) LabelPlace(Vector2 at, Vector2 extent, float halfWidth, float size = 1f, IReadOnlyList<Rect> walls = null)
        {
            const float Pad = 14f;      // (the outer wall's ink and a little air)
            const float InkWeight = 3f; // (words across a wall are worse than words past the house's edge: there is paper there)
            var inside = Rect.MinMaxRect(Pad, Pad, extent.x - Pad, extent.y - Pad);
            var best = LabelPlaces[0];
            float least = float.MaxValue;
            foreach (var place in LabelPlaces)
            {
                var box = LabelBox(at, place, halfWidth, size);
                float cost = box.width * box.height - Shared(box, inside);
                if (walls != null)
                    for (int i = 0; i < walls.Count && cost < least; i++) cost += InkWeight * Shared(box, walls[i]);
                if (cost >= least) continue;
                best = place;
                least = cost;
                if (cost <= 0.01f) break;
            }
            return best;
        }

        static float Shared(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>
        /// The ink a label keeps off, in map pixels: the walls and the doors of a sketch (a turned one — a diagonal, an
        /// arc's piece — by the box round it), each with a little air.
        /// </summary>
        public static void InkOf(IReadOnlyList<MapRect> sketch, float scale, List<Rect> walls)
        {
            const float Air = 1.5f;
            walls.Clear();
            foreach (var r in sketch)
            {
                if (r.Part is not (MapPart.Wall or MapPart.Door)) continue;
                var min = r.Area.min * scale;
                var size = Vector2.Max(r.Area.size * scale, Vector2.one * 1.5f);
                float x0 = min.x, x1 = min.x, y0 = min.y, y1 = min.y;
                if (Mathf.Approximately(r.Angle, 0f)) { x1 += size.x; y1 += size.y; }
                else
                {
                    var turn = Quaternion.Euler(0f, 0f, r.Angle);
                    foreach (var corner in new[] { new Vector2(size.x, 0f), new Vector2(0f, size.y), size })
                    {
                        Vector2 p = min + (Vector2)(turn * corner);
                        x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                    }
                }
                walls.Add(Rect.MinMaxRect(x0 - Air, y0 - Air, x1 + Air, y1 + Air));
            }
        }
    }
}
