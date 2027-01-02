using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// The interface's one palette. The screens (the HUD, the backpack, the menus) are worn riveted steel: etched off-white
    /// text, amber for fuel and what to mind, a blueprint's cyan for the body, red for danger. Paper stays for paper things —
    /// the handwritten task note on the HUD, the stash board, the route sheet, notices in the world: off-white forms typed in
    /// ink, sticky notes, highlighter marks, a red rubber stamp, a blue ballpoint. Shared by the prefab builder and the
    /// presenters, so every screen uses the same few colours (UiLookTests keeps the text readable on steel and on paper).
    /// </summary>
    public static class UiPalette
    {
        static Color Hex(int rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        // ------------------------------------------------------------------ steel (the screens)
        /// <summary>The plates' own tone (their sprites carry it): what text on a plate is read against.</summary>
        public static readonly Color Steel = Hex(0x3A3C3E);
        /// <summary>A recessed well in a plate (a bar's track, a field, an empty slot): darker steel.</summary>
        public static readonly Color SteelDeep = Hex(0x1B1C1D);
        /// <summary>A seam, a divider between rows on a plate.</summary>
        public static readonly Color Seam = Hex(0x15161A, 0.8f);
        /// <summary>A plate's tint for the player's pick among plates (a camp stand's cards): the steel warmed towards amber.</summary>
        public static readonly Color PickedSteel = Hex(0xF2D49A);
        /// <summary>A plate's tint for what is not open yet: the steel dimmed.</summary>
        public static readonly Color ClosedSteel = Hex(0x8E8E8E);
        /// <summary>An unlit gauge segment's fill: a dark glass over the well (its rim keeps the gauge's colour).</summary>
        public static readonly Color SegmentOff = new(0f, 0f, 0f, 0.35f);
        /// <summary>Text etched on steel: warm off-white.</summary>
        public static readonly Color Etch = Hex(0xE8E2D2);
        /// <summary>Secondary text on steel: captions, numbers in a row.</summary>
        public static readonly Color EtchSoft = Hex(0xB9B3A4);
        /// <summary>Hints on steel, what cannot be used now.</summary>
        public static readonly Color EtchFaint = Hex(0x8C877C);
        /// <summary>Amber: the fuel, the timers' icons, what to mind (a tick, a selected tab, a healing cross).</summary>
        public static readonly Color Amber = Hex(0xF0B232);
        /// <summary>A lit screen's dark glass in the car (its report, the terminal's tube): nearly black, a little warm.</summary>
        public static readonly Color ScreenDark = Hex(0x0D0B08);
        /// <summary>Amber not lit through: a bar's empty part, a rule on a dark screen.</summary>
        public static readonly Color AmberDim = Hex(0x4A3510);
        /// <summary>The blueprint's lines: the body on the diagram, the gauges' segments.</summary>
        public static readonly Color Glow = Hex(0x66CFEF);
        /// <summary>The blueprint's dark blue under its lines.</summary>
        public static readonly Color Blueprint = Hex(0x0E2233);
        /// <summary>A room's floor on a blueprint map: a lighter blue than the sheet round it.</summary>
        public static readonly Color BlueprintFloor = Hex(0x1C3E58);
        /// <summary>Danger on steel: the awareness bar's lit segments, a trauma, an alarm.</summary>
        public static readonly Color Alert = Hex(0xD8402F);
        /// <summary>Alert as text on steel: <see cref="Alert"/> itself is for marks, bars and tints (too dark for letters).</summary>
        public static readonly Color AlertText = Hex(0xFF8A75);
        /// <summary>Green on steel: done, ready, a free slot taking a thing.</summary>
        public static readonly Color Ready = Hex(0x7BD86A);

        // ------------------------------------------------------------------ things in the grids, by their type (Items.ItemTypes)
        /// <summary>A thing's rim in a grid: plain loot is undyed cloth, what the hand uses blue, what is worn green, what is one of a kind amber.</summary>
        public static readonly Color ItemLoot = Hex(0x8C8474), ItemHand = Hex(0x4A84A8), ItemWorn = Hex(0x709252), ItemSpecial = Hex(0xCE8E34);
        /// <summary>A free cell while a thing is dragged over the grids.</summary>
        public static readonly Color FreeCell = Hex(0xB9B3A4, 0.09f);

        // ------------------------------------------------------------------ paper
        /// <summary>A sheet of the form: warm off-white.</summary>
        public static readonly Color Paper = Hex(0xF1EDE2);
        /// <summary>A field or a cell on the sheet, a shade darker.</summary>
        public static readonly Color PaperShade = Hex(0xE3DDCD);
        /// <summary>Paper in the world (the stash board, the tunnel notices, the tablet): dimmer, it is not lit by anything.</summary>
        public static readonly Color PaperDim = Hex(0xCFC8B6);
        /// <summary>The second and third copies of a form.</summary>
        public static readonly Color CarbonPink = Hex(0xF0CCD0), CarbonYellow = Hex(0xF2E6B0);
        /// <summary>The desk under the menu's papers.</summary>
        public static readonly Color Desk = Hex(0x2A2724), DeskDeep = Hex(0x1C1A18);
        /// <summary>A veil over the game behind a paper (pause, terminals).</summary>
        public static readonly Color Veil = new(0.07f, 0.065f, 0.06f, 0.72f);

        // ------------------------------------------------------------------ ink
        public static readonly Color Ink = Hex(0x23262B);
        /// <summary>Secondary text: captions, numbers in a row.</summary>
        public static readonly Color InkSoft = Hex(0x4C525A);
        /// <summary>Hints, done tasks, what cannot be used now.</summary>
        public static readonly Color InkFaint = Hex(0x80858C);
        /// <summary>The printed lines of a form.</summary>
        public static readonly Color Rule = Hex(0xAEBDCB);
        /// <summary>The red margin line.</summary>
        public static readonly Color Margin = Hex(0xD79B92);
        /// <summary>The rubber stamp: warnings, alarms, robots on the map.</summary>
        public static readonly Color Stamp = Hex(0xC03A2D);
        /// <summary>The ballpoint: handwriting on the notes, the player's own marks.</summary>
        public static readonly Color Pen = Hex(0x2B4896);
        /// <summary>Green ink: done, enough, ready.</summary>
        public static readonly Color Good = Hex(0x2F7D40);
        /// <summary>Orange ink: careful.</summary>
        public static readonly Color Warn = Hex(0x985210);

        // ------------------------------------------------------------------ sticky notes and highlighters
        public static readonly Color NoteYellow = Hex(0xF6DE79), NoteGreen = Hex(0xB7E09E), NotePink = Hex(0xF3B4C4),
            NoteBlue = Hex(0xACD4EC), NoteOrange = Hex(0xF4BF7C);
        public static readonly Color MarkYellow = Hex(0xF0E447), MarkGreen = Hex(0x8BD658), MarkPink = Hex(0xF08AB8),
            MarkBlue = Hex(0x7EC4EC), MarkOrange = Hex(0xF5A64A);

        // ------------------------------------------------------------------ over the world (no paper behind)
        /// <summary>Text and marks drawn straight over the 3D view: paper-coloured with an ink rim.</summary>
        public static readonly Color OnWorld = Hex(0xF1EDE2, 0.92f);
        public static readonly Color OnWorldDim = Hex(0xF1EDE2, 0.6f);
        /// <summary>The rim round text over the world.</summary>
        public static readonly Color Rim = new(0.08f, 0.08f, 0.09f, 0.85f);
        /// <summary>Danger over the world: a red that reads on dark and light scenes alike.</summary>
        public static readonly Color Danger = Hex(0xEE4636);
        /// <summary>Caution over the world (a robot wondering).</summary>
        public static readonly Color Caution = Hex(0xF5C842);
        /// <summary>The way out over the world (the exit hatch, its marker on the map).</summary>
        public static readonly Color Exit = Hex(0x7BD86A);

        /// <summary>The same colour with another alpha.</summary>
        public static Color A(this Color c, float a) => new(c.r, c.g, c.b, a);

        /// <summary>
        /// A player's colour as ink on paper: the team colours are bright (they are the clothes' accents) and wash out on
        /// a sheet, so a name is written in the same hue, darker.
        /// </summary>
        public static Color InkOf(Color team)
        {
            // as much of the hue as the paper allows: darkened towards the ink until it reads (a bright lime needs more)
            for (float t = 0.4f; t < 1f; t += 0.05f)
            {
                var c = Color.Lerp(team, Ink, t).A(1f);
                if (Contrast(c, Paper) >= 4.8f) return c;
            }
            return Ink;
        }

        /// <summary>
        /// A player's colour on steel: the team colour, lifted towards the etched white until it reads on the plate.
        /// </summary>
        public static Color EtchOf(Color team)
        {
            if (!s_Etched.TryGetValue(team, out var etched)) s_Etched[team] = etched = Lifted(team);
            return etched;
        }

        static readonly System.Collections.Generic.Dictionary<Color, Color> s_Etched = new(); // (the few team colours)

        static Color Lifted(Color team)
        {
            for (float t = 0f; t < 1f; t += 0.05f)
            {
                var c = Color.Lerp(team, Etch, t).A(1f);
                if (Contrast(c, Steel) >= 4.5f) return c;
            }
            return Etch;
        }

        /// <summary>
        /// The house clock's plate as the house grows aware (0..1): the tint over its steel sprite, from none through rust
        /// to a hot red — the plate stays dark enough that its etched text reads at any heat.
        /// </summary>
        public static Color HeatSteel(float heat)
        {
            heat = Mathf.Clamp01(heat);
            return Color.Lerp(Color.white, Hex(0xE07A6C), heat);
        }

        /// <summary>WCAG contrast ratio of two opaque colours (1..21): text wants 4.5 and more.</summary>
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        static float Luminance(Color c)
        {
            static float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        }
    }
}
