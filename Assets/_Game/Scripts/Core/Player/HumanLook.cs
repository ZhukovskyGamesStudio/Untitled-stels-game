using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stealth.Player
{
    /// <summary>
    /// How a player made their person in the character editor (main menu). There is one model for everyone (human.py
    /// "base", Tools/Blender/humanlib/morph.py): every parameter of its body and face is a slider — a pair of blend
    /// shapes —, and the four departments' people are presets of the sliders (<see cref="HumanRig.Preset"/>). Pure data;
    /// <see cref="HumanLookRules"/> turns it into the model's shape weights, height, hairstyle, hair colour and outfit. The
    /// default (not <see cref="Custom"/>) is the slot's person (<see cref="PlayerLooks.DepartmentOf"/>) in their outfit.
    /// The class a player picks never shows here: it gives the main tool, nothing else.
    /// </summary>
    [Serializable]
    public struct HumanLook : IEquatable<HumanLook>
    {
        /// <summary>The player made it in the editor; false — wear the department's preset.</summary>
        public bool Custom;
        /// <summary>A value per <see cref="HumanLookRules.Params"/>: -127 … 127 for -1 … 1 (the two forms: 0 … 127, a man … a woman).</summary>
        public sbyte[] Values;
        /// <summary>The hairstyle: 0 — the preset's, 1 … <see cref="HumanLookRules.HairStyles"/> — one of the styles.</summary>
        public byte Hair;
        /// <summary>The hair's colour: 0 — the preset's, 1 … <see cref="HumanLookRules.HairColours"/> — one of them.</summary>
        public byte HairTone;
        /// <summary>The brows: 0 — the preset's, 1 … <see cref="HumanLookRules.BrowStyles"/> — one of them.</summary>
        public byte Brow;
        /// <summary>The eyes' colour: 0 — the preset's, 1 … <see cref="HumanLookRules.EyeColours"/> — one of them.</summary>
        public byte EyeTone;
        /// <summary>The template person the look is made on (its rig, preset and outfit): 0 — the slot's, 1 … 4 — a department's + 1.</summary>
        public byte Person;
        /// <summary>
        /// What is worn, a byte per <see cref="HumanLookRules.WearSlots"/>: 0 — the template person's own item, 1 … — one of
        /// <see cref="HumanLookRules.WearItems"/> of the slot (some are "nothing").
        /// </summary>
        public byte[] Wear;

        public bool Equals(HumanLook o) => HumanLookRules.Save(this) == HumanLookRules.Save(o);
        public override bool Equals(object obj) => obj is HumanLook o && Equals(o);
        public override int GetHashCode() => HumanLookRules.Save(this).GetHashCode();
    }

    /// <summary>The character editor's rules (pure): the sliders, the saved and wire form, the model's shapes, height and hair.</summary>
    public static class HumanLookRules
    {
        /// <summary>
        /// Every slider, in the saved order: the body's form, the height, then every parameter of the base (morph.py PARAMS —
        /// the same names, the same order; HumanLookTests checks them against the model's sidecar) and the face's form.
        /// A parameter's shapes are "&lt;name&gt;+" and "&lt;name&gt;-"; the forms' are "sex" and "sex_face" (a man … a woman, the
        /// body and the face apart); the height is the rig's scale. A save counts on the order: a new slider goes to the end.
        /// </summary>
        public static readonly string[] Params =
        {
            "sex", "height",
            "shoulders", "chest", "waist", "belly", "hips", "limbs", "neck", "soft",
            "skull_w", "face_w", "face_len", "jaw_w", "jaw_sq", "chin_w", "chin_fwd", "cheekbone", "cheek", "brow", "forehead",
            "eye_gap", "eye_size", "eye_open", "eye_tilt", "eye_deep", "eye_z", "lid",
            "nose_len", "nose_w", "nose_out", "nose_hump", "nose_up", "mouth_w", "lips", "smile", "folds", "ear",
            // the skin's paint (no shapes: Stealth/Skin lays baked masks by them), 0 … 1
            "stubble", "freckles", "lip_colour", "eye_shadow",
            // the face's form, 0 … 1
            "sex_face",
            // the skin's tone, the palest … the deepest (no shapes, and none of the model's: a colour over its skin, SkinTone)
            "skin",
        };

        /// <summary>The first of the paint sliders in <see cref="Params"/> (they run 0 … 1).</summary>
        public static readonly int FirstPaint = Array.IndexOf(Params, "stubble");

        public const int Sex = 0, Height = 1;

        /// <summary>The face's form in <see cref="Params"/> (0 a man's … 1 a woman's): a shape, and a skin of its own (Stealth/Skin).</summary>
        public static readonly int SexFace = Array.IndexOf(Params, "sex_face");

        /// <summary>The skin's tone in <see cref="Params"/> (see <see cref="SkinTone"/>).</summary>
        public static readonly int Skin = Array.IndexOf(Params, "skin");

        /// <summary>
        /// The tones of the skin slider from its one end to the other (sRGB): at, then the colour the skin's map is multiplied by —
        /// the map times the tone at 0 is light skin, about (196, 148, 124).
        /// </summary>
        static readonly (float at, float r, float g, float b)[] s_SkinTones =
        {
            (-1f, 1f, 0.89f, 0.80f), (-0.5f, 0.96f, 0.82f, 0.70f), (0f, 0.93f, 0.76f, 0.62f), (0.4f, 0.78f, 0.58f, 0.44f), (0.75f, 0.55f, 0.38f, 0.28f), (1f, 0.38f, 0.255f, 0.19f),
        };

        /// <summary>The colour the look's skin has (the slider between the tones).</summary>
        public static (float r, float g, float b) SkinTone(HumanLook look)
        {
            float v = Get(look, Skin);
            int i = 1;
            while (i < s_SkinTones.Length - 1 && v > s_SkinTones[i].at) i++;
            var (a, b) = (s_SkinTones[i - 1], s_SkinTones[i]);
            float t = Math.Clamp((v - a.at) / (b.at - a.at), 0f, 1f);
            return (a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);
        }

        /// <summary>The sliders the editor shows now (the rest the presets set; the editor gets more later): parameter indices.</summary>
        public static readonly int[] EditorSliders =
        {
            Sex, SexFace, Skin, Height, Index("shoulders"), Index("waist"), Index("belly"), Index("face_w"), Index("face_len"), Index("jaw_w"),
            Index("chin_w"), Index("cheek"), Index("eye_size"), Index("nose_len"), Index("nose_w"), Index("lips"), Index("ear"),
            Index("freckles"), Index("lip_colour"), Index("eye_tilt"), Index("eye_open"), Index("lid"),
        };

        /// <summary>The text key of each editor slider (in <see cref="EditorSliders"/>' order).</summary>
        public static readonly string[] EditorKeys =
        {
            "look.p_sex", "look.p_sex_face", "look.p_skin", "look.p_height", "look.p_shoulders", "look.p_waist", "look.p_belly", "look.p_face_w", "look.p_face_len", "look.p_jaw_w",
            "look.p_chin_w", "look.p_cheek", "look.p_eye_size", "look.p_nose_len", "look.p_nose_w", "look.p_lips", "look.p_ear",
            "look.p_freckles", "look.p_lip_colour", "look.p_eye_tilt", "look.p_eye_open", "look.p_lid",
        };

        /// <summary>Eye colours to choose from (sRGB): dark brown, brown, hazel, green, grey-blue, blue.</summary>
        public static readonly (float r, float g, float b)[] EyeColours =
        {
            (0.16f, 0.09f, 0.05f), (0.33f, 0.19f, 0.09f), (0.42f, 0.33f, 0.16f), (0.27f, 0.40f, 0.22f), (0.38f, 0.45f, 0.50f), (0.22f, 0.40f, 0.62f),
        };

        /// <summary>The text key of each eye colour (<see cref="EyeColours"/> order).</summary>
        public static readonly string[] EyeToneKeys = { "look.eyes_dark", "look.eyes_brown", "look.eyes_hazel", "look.eyes_green", "look.eyes_grey", "look.eyes_blue" };

        /// <summary>The brows to choose from: the four people's (human.py BROWS — baked masks A … D).</summary>
        public static readonly string[] BrowStyles = { "backend", "qa", "sysadmin", "designer" };

        /// <summary>The text key of each brow style (<see cref="BrowStyles"/> order).</summary>
        public static readonly string[] BrowKeys = { "look.brow_straight", "look.brow_round", "look.brow_heavy", "look.brow_angled" };

        /// <summary>
        /// The hairstyles to choose from: wardrobe items made for the base, of hair cards (human_pilot/cuts.py).
        /// A look saves the style's number: new ones go to the end.
        /// </summary>
        public static readonly string[] HairStyles =
        {
            "messy", "crop", "bob", "buzz", "bun",
            "coils", "sweep", "curtains", "veil", "rolls", "cornrows", "loops", "chopped", "ringlets", "dreads",
            "topknot", "feathered", "shag", "frontbun", "curls", "short_afro", "undercut", "close", "tousled", "wavy",
            "quiff", "antennae", "neatbun", "loose", "fade", "flames", "bouffant", "highbun", "mohawk", "ringed",
            "sidepart", "layered", "flipped", "pineapple", "halves", "afro", "long", "forelock", "ponytail",
        };

        /// <summary>The text key of each hairstyle (<see cref="HairStyles"/> order).</summary>
        public static readonly string[] HairKeys = Array.ConvertAll(HairStyles, s => "look.hair_" + s);

        /// <summary>Hair colours to choose from (sRGB): black, dark brown, chestnut, light brown, ginger, blond, grey.</summary>
        public static readonly (float r, float g, float b)[] HairColours =
        {
            (0.07f, 0.06f, 0.06f), (0.20f, 0.13f, 0.09f), (0.36f, 0.20f, 0.11f), (0.50f, 0.36f, 0.24f), (0.62f, 0.28f, 0.12f), (0.80f, 0.66f, 0.42f), (0.62f, 0.62f, 0.62f),
        };

        /// <summary>The text key of each hair colour (<see cref="HairColours"/> order).</summary>
        public static readonly string[] HairToneKeys =
        {
            "look.tone_black", "look.tone_dark", "look.tone_chestnut", "look.tone_light", "look.tone_ginger", "look.tone_blond", "look.tone_grey",
        };

        /// <summary>The slots of the outfit a player picks (WardrobeRules.Slots; hair has its own choice — <see cref="HairStyles"/>).</summary>
        public static readonly string[] WearSlots = { "top", "bottom", "feet", "head", "eyes", "beard" };

        /// <summary>
        /// The items to pick from in each of <see cref="WearSlots"/>: wardrobe items made for the base (human.py ITEMS); ""
        /// — nothing in the slot. Any of them goes with any other: the class does not choose clothes.
        /// </summary>
        public static readonly string[][] WearItems =
        {
            new[] { "hoodie", "shirt", "vest", "jumper", "parka", "tracksuit", "trench" },
            new[] { "jeans", "slacks", "cargo", "wide", "joggers", "flares" },
            new[] { "sneakers", "flats", "boots", "red_sneakers" },
            new[] { "", "headphones", "torch", "beret", "beanie", "cap" },
            new[] { "", "glasses" },
            new[] { "", "stubble", "beard" },
        };

        /// <summary>The beard's slot in <see cref="WearSlots"/>.</summary>
        public static readonly int Beard = Array.IndexOf(WearSlots, "beard");

        /// <summary>The text key of a slot's button ("Top: {0}").</summary>
        public static string WearSlotKey(int slot) => "look.w_" + WearSlots[slot];

        /// <summary>The text key of an item's name ("" — nothing).</summary>
        public static string WearItemKey(string item) => "look.i_" + (string.IsNullOrEmpty(item) ? "none" : item);

        /// <summary>The slot of <see cref="WearSlots"/> an item is picked in (-1: not one of them).</summary>
        public static int WearSlotOf(string item)
        {
            if (string.IsNullOrEmpty(item)) return -1;
            for (int s = 0; s < WearItems.Length; s++)
                if (Array.IndexOf(WearItems[s], item) >= 0) return s;
            return -1;
        }

        /// <summary>The department whose person a look is made on: its own template, else the slot's.</summary>
        public static Department PersonOf(HumanLook look, int slot) =>
            look.Person >= 1 && look.Person <= PlayerLooks.Slots ? (Department)(look.Person - 1) : PlayerLooks.DepartmentOf(slot);

        /// <summary>
        /// What the look wears in a slot of <see cref="WearSlots"/> ("" — nothing): its own pick, else the template person's
        /// own item of the slot (<paramref name="template"/> — that person's outfit, item names).
        /// </summary>
        public static string WornIn(HumanLook look, int slot, IReadOnlyList<string> template)
        {
            var items = WearItems[slot];
            int k = look.Wear != null && slot < look.Wear.Length ? look.Wear[slot] : 0;
            if (k >= 1 && k <= items.Length) return items[k - 1];
            if (template != null)
                foreach (var item in template)
                    if (!string.IsNullOrEmpty(item) && Array.IndexOf(items, item) >= 0) return item;
            return "";
        }

        /// <summary>
        /// The whole outfit the look wears, item names for HumanWardrobe.Dress: the pick of each of <see cref="WearSlots"/>,
        /// and whatever else the template person wears (the hair — the look's own hairstyle then goes over it).
        /// </summary>
        public static List<string> Outfit(HumanLook look, IReadOnlyList<string> template)
        {
            var outfit = new List<string>();
            if (template != null)
                foreach (var item in template)
                    if (!string.IsNullOrEmpty(item) && WearSlotOf(item) < 0) outfit.Add(item);
            for (int s = 0; s < WearSlots.Length; s++)
            {
                string item = WornIn(look, s, template);
                if (item.Length > 0) outfit.Add(item);
            }
            return outfit;
        }

        /// <summary>The look with every slot's pick written out (an untouched slot — the template person's item).</summary>
        public static HumanLook FillWear(HumanLook look, IReadOnlyList<string> template)
        {
            var wear = new byte[WearSlots.Length];
            for (int s = 0; s < wear.Length; s++) wear[s] = (byte)(Array.IndexOf(WearItems[s], WornIn(look, s, template)) + 1);
            look.Wear = wear;
            return look;
        }

        /// <summary>
        /// The next item of a slot (after the last — the first; the look is the player's own from then on), skipping what
        /// <paramref name="wearable"/> refuses (clothes not found yet, <see cref="ClothesUnlocks"/>).
        /// </summary>
        public static HumanLook NextWear(HumanLook look, int slot, IReadOnlyList<string> template, Func<string, bool> wearable = null)
        {
            look = FillWear(look, template);
            int n = WearItems[slot].Length;
            for (int k = 0; k < n; k++)
            {
                look.Wear[slot] = (byte)(look.Wear[slot] % n + 1);
                if (wearable == null || wearable(WearItems[slot][look.Wear[slot] - 1])) break;
            }
            look.Custom = true;
            return look;
        }

        /// <summary>The tallest and the shortest the height slider makes a person: this share of the model's height.</summary>
        public const float HeightRange = 0.07f;

        public static int Index(string param) => Array.IndexOf(Params, param);

        /// <summary>A slider's range (the forms and the paint run 0 … 1, every other -1 … 1).</summary>
        public static (float min, float max) Range(int param) => param == Sex || (param >= FirstPaint && param != Skin) ? (0f, 1f) : (-1f, 1f);

        public static float Get(HumanLook look, int param) =>
            look.Values != null && param >= 0 && param < look.Values.Length ? Math.Clamp(look.Values[param] / 127f, -1f, 1f) : 0f;

        /// <summary>The look with one slider moved (it is the player's own from then on).</summary>
        public static HumanLook Set(HumanLook look, int param, float value)
        {
            var (min, max) = Range(param);
            var values = new sbyte[Params.Length];
            if (look.Values != null) Array.Copy(look.Values, values, Math.Min(values.Length, look.Values.Length));
            values[param] = (sbyte)Math.Round(Math.Clamp(value, min, max) * 127f);
            look.Values = values;
            look.Custom = true;
            return look;
        }

        /// <summary>What the player wears: their own look, or the department's preset when they made none.</summary>
        public static HumanLook Resolve(HumanLook look, HumanLook preset)
        {
            if (!look.Custom) return preset;
            if (look.Brow == 0) look.Brow = preset.Brow;
            if (look.Hair == 0) look.Hair = preset.Hair;            // ("the preset's" hair: the department's person's)
            return look;
        }

        /// <summary>How the shapes begin that draw a hairstyle in under a thing on the head (human_pilot/under.py: STRAP).</summary>
        public const string Under = "under_";

        /// <summary>
        /// A blend shape's weight, 0 … 1, by its name: "sex", "sex_face" — the forms; "&lt;param&gt;+" / "&lt;param&gt;-" — a
        /// slider's two ends; "under_&lt;item&gt;" — a hairstyle drawn in under what is worn over it on the head
        /// (<paramref name="onHead"/>: the head torch's straps). Unknown shapes stay at 0.
        /// </summary>
        public static float ShapeWeight(HumanLook look, string shape, string onHead = null)
        {
            if (string.IsNullOrEmpty(shape)) return 0f;
            if (shape.StartsWith(Under, StringComparison.Ordinal)) return onHead != null && shape.Substring(Under.Length) == onHead ? 1f : 0f;
            if (shape == "sex") return Math.Max(0f, Get(look, Sex));
            if (shape == "sex_face") return Math.Max(0f, Get(look, SexFace));
            char end = shape[shape.Length - 1];
            if (end != '+' && end != '-') return 0f;
            int i = Index(shape.Substring(0, shape.Length - 1));
            if (i < 0) return 0f;
            float v = Get(look, i);
            return end == '+' ? Math.Max(0f, v) : Math.Max(0f, -v);
        }

        /// <summary>The rig's scale for the height slider.</summary>
        public static float HeightScale(HumanLook look) => 1f + HeightRange * Get(look, Height);

        /// <summary>The wardrobe item of the chosen hairstyle (null: the preset's).</summary>
        public static string HairItem(HumanLook look) => look.Hair >= 1 && look.Hair <= HairStyles.Length ? HairStyles[look.Hair - 1] : null;

        /// <summary>The chosen hair colour (false: the preset's).</summary>
        public static bool HairColour(HumanLook look, out (float r, float g, float b) colour)
        {
            bool chosen = look.HairTone >= 1 && look.HairTone <= HairColours.Length;
            colour = chosen ? HairColours[look.HairTone - 1] : default;
            return chosen;
        }

        /// <summary>The choice after <paramref name="now"/> of <paramref name="count"/> (1 … count, round; 0 — the first).</summary>
        static byte Next(byte now, int count) => (byte)(now % count + 1);

        /// <summary>The colour of <paramref name="colours"/> nearest to <paramref name="c"/>, 1-based (the editor writes a preset's colour out as a choice).</summary>
        public static byte Nearest((float r, float g, float b)[] colours, (float r, float g, float b) c)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < colours.Length; i++)
            {
                float dr = colours[i].r - c.r, dg = colours[i].g - c.g, db = colours[i].b - c.b, d = dr * dr + dg * dg + db * db;
                if (d < bestD) { bestD = d; best = i; }
            }
            return (byte)(best + 1);
        }

        /// <summary>The next hairstyle, or the one before (<paramref name="step"/> −1), round the list.</summary>
        public static HumanLook NextHair(HumanLook look, int step = 1)
        {
            int count = HairStyles.Length, now = look.Hair == 0 && step < 0 ? 1 : look.Hair;      // (from "the preset's" back: the last)
            look.Hair = (byte)((now - 1 + step + count) % count + 1);
            look.Custom = true;
            return look;
        }

        public static HumanLook NextBrow(HumanLook look)
        {
            look.Brow = Next(look.Brow, BrowStyles.Length);
            look.Custom = true;
            return look;
        }

        public static HumanLook NextEyeTone(HumanLook look)
        {
            look.EyeTone = Next(look.EyeTone, EyeColours.Length);
            look.Custom = true;
            return look;
        }

        /// <summary>The chosen eye colour (false: the preset's).</summary>
        public static bool EyeColour(HumanLook look, out (float r, float g, float b) colour)
        {
            bool chosen = look.EyeTone >= 1 && look.EyeTone <= EyeColours.Length;
            colour = chosen ? EyeColours[look.EyeTone - 1] : default;
            return chosen;
        }

        public static HumanLook NextHairTone(HumanLook look)
        {
            look.HairTone = Next(look.HairTone, HairColours.Length);
            look.Custom = true;
            return look;
        }

        /// <summary>The flags byte's bit: the save carries the template person and the outfit (an older save does not).</summary>
        const int Dressed = 2;

        /// <summary>
        /// The saved and wire form: hex of flags, hair, hair colour, brows, eyes, the template person, the count of outfit
        /// slots and a byte each, then a byte per parameter (fewer in an older save: the rest at 0, the
        /// face's form as the body's; a save made before the outfit has neither the person nor the outfit). Anything unreadable is the slot's person.
        /// </summary>
        public static string Save(HumanLook look)
        {
            var sb = new StringBuilder(2 * (7 + WearSlots.Length + Params.Length));
            sb.Append(((look.Custom ? 1 : 0) | Dressed).ToString("x2")).Append(look.Hair.ToString("x2")).Append(look.HairTone.ToString("x2")).Append(look.Brow.ToString("x2")).Append(look.EyeTone.ToString("x2"));
            sb.Append(look.Person.ToString("x2")).Append(WearSlots.Length.ToString("x2"));
            for (int s = 0; s < WearSlots.Length; s++)
                sb.Append((look.Wear != null && s < look.Wear.Length ? look.Wear[s] : (byte)0).ToString("x2"));
            for (int i = 0; i < Params.Length; i++)
                sb.Append(((byte)(look.Values != null && i < look.Values.Length ? look.Values[i] : 0)).ToString("x2"));
            return sb.ToString();
        }

        public static HumanLook Load(string saved)
        {
            if (string.IsNullOrEmpty(saved) || saved.Length < 10 || saved.Length % 2 != 0) return default;
            byte At(int i) => byte.Parse(saved.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            try
            {
                int flags = At(0), at = 5;
                var look = new HumanLook
                {
                    Custom = (flags & 1) != 0, Hair = (byte)Math.Min((int)At(1), HairStyles.Length), HairTone = (byte)Math.Min((int)At(2), HairColours.Length),
                    Brow = (byte)Math.Min((int)At(3), BrowStyles.Length), EyeTone = (byte)Math.Min((int)At(4), EyeColours.Length),
                };
                if ((flags & Dressed) != 0)
                {
                    look.Person = (byte)Math.Min((int)At(at++), PlayerLooks.Slots);
                    int worn = At(at++);
                    look.Wear = new byte[WearSlots.Length];
                    for (int s = 0; s < worn; s++, at++)
                        if (s < WearSlots.Length) look.Wear[s] = (byte)Math.Min((int)At(at), WearItems[s].Length);
                }
                look.Values = new sbyte[Params.Length];
                for (int i = 0; i < Params.Length && at + i < saved.Length / 2; i++) look.Values[i] = (sbyte)At(at + i);
                for (int i = 0; i < Params.Length; i++)
                    if (Range(i).min >= 0f && look.Values[i] < 0) look.Values[i] = 0;
                if (at + SexFace >= saved.Length / 2) look.Values[SexFace] = look.Values[Sex];       // (one form for both then)
                return look;
            }
            catch (FormatException) { return default; }
        }

        /// <summary>From here on the skin slider's tones are deep: the dice give them dark hair and eyes.</summary>
        const float DeepSkin = 0.45f;

        /// <summary>
        /// A random person (the editor's dice), by random numbers 0 … 1: a man or a woman, every slider round the middle more often
        /// than at its ends (a crowd, not a gallery of extremes), a hairstyle, a hair colour and an outfit. The face is one of the
        /// ready ones of that form (<see cref="HumanFaces"/>) with the rolled sliders laid over it by half; a woman has no beard and
        /// one of the women's brows. What needs no roll of its own takes a part of another's: the streams of those who roll people go on as they did.
        /// </summary>
        public static HumanLook Random(Func<float> next)
        {
            var look = default(HumanLook);
            for (int i = 0; i < Params.Length; i++)
            {
                if (i == SexFace || i == Skin) continue;                             // (the ready face brings its form; the tone is the eyes' roll's, below)
                var (min, max) = Range(i);
                float t = i == Sex ? (next() < 0.5f ? 0f : 1f) : i >= FirstPaint ? next() * next() : (next() + next() + next()) / 3f;
                look = Set(look, i, min + (max - min) * t);
            }
            bool woman = Get(look, Sex) >= 0.5f;
            float hair = next() * HairStyles.Length;
            look.Hair = (byte)(1 + Math.Min(HairStyles.Length - 1, (int)hair));
            var faces = HumanFaces.Of(woman);
            look = HumanFaces.Over(look, faces[Math.Min(faces.Count - 1, (int)((hair - (int)hair) * faces.Count))], 0.5f);
            look.HairTone = (byte)(1 + Math.Min(HairColours.Length - 1, (int)(next() * HairColours.Length)));
            look.Brow = HumanFaces.BrowOf(woman, next() < 0.5f ? 0 : 1);
            float eyes = next() * EyeColours.Length;
            look.EyeTone = (byte)(1 + Math.Min(EyeColours.Length - 1, (int)eyes));
            look = Set(look, Skin, 2f * (eyes - (int)eyes) - 1f);
            if (Get(look, Skin) > DeepSkin)                                        // (dark or grey hair and brown eyes with it, as people mostly have)
            {
                if (look.HairTone < HairColours.Length) look.HairTone = (byte)((look.HairTone - 1) % 2 + 1);
                look.EyeTone = (byte)((look.EyeTone - 1) % 2 + 1);
            }
            look.Wear = new byte[WearSlots.Length];
            for (int s = 0; s < WearSlots.Length; s++) look.Wear[s] = (byte)(1 + Math.Min(WearItems[s].Length - 1, (int)(next() * WearItems[s].Length)));
            if (woman) look.Wear[Beard] = 1;                                       // ("" — none)
            return look;
        }
    }
}
