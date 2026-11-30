using System;
using System.Globalization;
using System.Text;

namespace Stealth.Player
{
    /// <summary>
    /// How a player made their person in the character editor (main menu). There is one model for everyone (human.py
    /// "base", Tools/Blender/humanlib/morph.py): every parameter of its body and face is a slider — a pair of blend
    /// shapes —, and the four departments' people are presets of the sliders (<see cref="HumanRig.Preset"/>). Pure data;
    /// <see cref="HumanLookRules"/> turns it into the model's shape weights, height, hairstyle and hair colour. The default
    /// (not <see cref="Custom"/>) is the department's own person.
    /// </summary>
    [Serializable]
    public struct HumanLook : IEquatable<HumanLook>
    {
        /// <summary>The player made it in the editor; false — wear the department's preset.</summary>
        public bool Custom;
        /// <summary>A value per <see cref="HumanLookRules.Params"/>: -127 … 127 for -1 … 1 (the form: 0 … 127, a man … a woman).</summary>
        public sbyte[] Values;
        /// <summary>The hairstyle: 0 — the preset's, 1 … <see cref="HumanLookRules.HairStyles"/> — one of the styles.</summary>
        public byte Hair;
        /// <summary>The hair's colour: 0 — the preset's, 1 … <see cref="HumanLookRules.HairColours"/> — one of them.</summary>
        public byte HairTone;
        /// <summary>The brows: 0 — the preset's, 1 … <see cref="HumanLookRules.BrowStyles"/> — one of them.</summary>
        public byte Brow;
        /// <summary>The eyes' colour: 0 — the preset's, 1 … <see cref="HumanLookRules.EyeColours"/> — one of them.</summary>
        public byte EyeTone;

        public bool Equals(HumanLook o) => HumanLookRules.Save(this) == HumanLookRules.Save(o);
        public override bool Equals(object obj) => obj is HumanLook o && Equals(o);
        public override int GetHashCode() => HumanLookRules.Save(this).GetHashCode();
    }

    /// <summary>The character editor's rules (pure): the sliders, the saved and wire form, the model's shapes, height and hair.</summary>
    public static class HumanLookRules
    {
        /// <summary>
        /// Every slider, in the saved order: the form, the height, then every parameter of the base (morph.py PARAMS —
        /// the same names, the same order; HumanLookTests checks them against the model's sidecar). A parameter's shapes
        /// are "&lt;name&gt;+" and "&lt;name&gt;-"; the form's is "sex"; the height is the rig's scale.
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
        };

        /// <summary>The first of the paint sliders in <see cref="Params"/> (they run 0 … 1).</summary>
        public static readonly int FirstPaint = Array.IndexOf(Params, "stubble");

        public const int Sex = 0, Height = 1;

        /// <summary>The sliders the editor shows now (the rest the presets set; the editor gets more later): parameter indices.</summary>
        public static readonly int[] EditorSliders =
        {
            Sex, Height, Index("shoulders"), Index("waist"), Index("belly"), Index("face_w"), Index("face_len"), Index("jaw_w"),
            Index("chin_w"), Index("cheek"), Index("eye_size"), Index("nose_len"), Index("nose_w"), Index("lips"), Index("ear"),
            Index("stubble"), Index("freckles"), Index("lip_colour"), Index("eye_tilt"), Index("eye_open"), Index("lid"),
        };

        /// <summary>The text key of each editor slider (in <see cref="EditorSliders"/>' order).</summary>
        public static readonly string[] EditorKeys =
        {
            "look.p_sex", "look.p_height", "look.p_shoulders", "look.p_waist", "look.p_belly", "look.p_face_w", "look.p_face_len", "look.p_jaw_w",
            "look.p_chin_w", "look.p_cheek", "look.p_eye_size", "look.p_nose_len", "look.p_nose_w", "look.p_lips", "look.p_ear",
            "look.p_stubble", "look.p_freckles", "look.p_lip_colour", "look.p_eye_tilt", "look.p_eye_open", "look.p_lid",
        };

        /// <summary>Eye colours to choose from (sRGB): dark brown, brown, hazel, green, grey-blue, blue.</summary>
        public static readonly (float r, float g, float b)[] EyeColours =
        {
            (0.16f, 0.09f, 0.05f), (0.33f, 0.19f, 0.09f), (0.42f, 0.33f, 0.16f), (0.27f, 0.40f, 0.22f), (0.38f, 0.45f, 0.50f), (0.22f, 0.40f, 0.62f),
        };

        /// <summary>The text key of each eye colour choice: the preset's, then <see cref="EyeColours"/>.</summary>
        public static readonly string[] EyeToneKeys = { "look.eyes_own", "look.eyes_dark", "look.eyes_brown", "look.eyes_hazel", "look.eyes_green", "look.eyes_grey", "look.eyes_blue" };

        /// <summary>The brows to choose from: the four people's (human.py BROWS — baked masks A … D).</summary>
        public static readonly string[] BrowStyles = { "backend", "qa", "sysadmin", "designer" };

        /// <summary>The text key of each brow choice: the preset's, then <see cref="BrowStyles"/>.</summary>
        public static readonly string[] BrowKeys = { "look.brow_own", "look.brow_straight", "look.brow_round", "look.brow_heavy", "look.brow_angled" };

        /// <summary>The hairstyles to choose from: wardrobe items made for the base (human.py ITEMS, slot "hair").</summary>
        public static readonly string[] HairStyles = { "messy", "crop", "bob", "buzz", "bun" };

        /// <summary>The text key of each hair choice: the preset's, then <see cref="HairStyles"/>.</summary>
        public static readonly string[] HairKeys = { "look.hair_own", "look.hair_messy", "look.hair_crop", "look.hair_bob", "look.hair_buzz", "look.hair_bun" };

        /// <summary>Hair colours to choose from (sRGB): black, dark brown, chestnut, light brown, ginger, blond, grey.</summary>
        public static readonly (float r, float g, float b)[] HairColours =
        {
            (0.07f, 0.06f, 0.06f), (0.20f, 0.13f, 0.09f), (0.36f, 0.20f, 0.11f), (0.50f, 0.36f, 0.24f), (0.62f, 0.28f, 0.12f), (0.80f, 0.66f, 0.42f), (0.62f, 0.62f, 0.62f),
        };

        /// <summary>The text key of each hair colour choice: the preset's, then <see cref="HairColours"/>.</summary>
        public static readonly string[] HairToneKeys =
        {
            "look.tone_own", "look.tone_black", "look.tone_dark", "look.tone_chestnut", "look.tone_light", "look.tone_ginger", "look.tone_blond", "look.tone_grey",
        };

        /// <summary>The tallest and the shortest the height slider makes a person: this share of the model's height.</summary>
        public const float HeightRange = 0.07f;

        public static int Index(string param) => Array.IndexOf(Params, param);

        /// <summary>A slider's range (the form runs 0 … 1, every other -1 … 1).</summary>
        public static (float min, float max) Range(int param) => param == Sex || param >= FirstPaint ? (0f, 1f) : (-1f, 1f);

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

        /// <summary>
        /// A blend shape's weight, 0 … 1, by its name: "sex" — the form; "&lt;param&gt;+" / "&lt;param&gt;-" — a
        /// slider's two ends. Unknown shapes stay at 0.
        /// </summary>
        public static float ShapeWeight(HumanLook look, string shape)
        {
            if (string.IsNullOrEmpty(shape)) return 0f;
            if (shape == "sex") return Math.Max(0f, Get(look, Sex));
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

        public static HumanLook NextHair(HumanLook look)
        {
            look.Hair = (byte)((look.Hair + 1) % (HairStyles.Length + 1));
            look.Custom = true;
            return look;
        }

        public static HumanLook NextBrow(HumanLook look)
        {
            look.Brow = (byte)((look.Brow + 1) % (BrowStyles.Length + 1));
            look.Custom = true;
            return look;
        }

        public static HumanLook NextEyeTone(HumanLook look)
        {
            look.EyeTone = (byte)((look.EyeTone + 1) % (EyeColours.Length + 1));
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
            look.HairTone = (byte)((look.HairTone + 1) % (HairColours.Length + 1));
            look.Custom = true;
            return look;
        }

        /// <summary>
        /// The saved and wire form: hex of flags, hair, hair colour, then a byte per parameter (fewer in an older save: the
        /// rest at 0). Anything unreadable is the department's preset.
        /// </summary>
        public static string Save(HumanLook look)
        {
            var sb = new StringBuilder(6 + 2 * Params.Length);
            sb.Append((look.Custom ? 1 : 0).ToString("x2")).Append(look.Hair.ToString("x2")).Append(look.HairTone.ToString("x2")).Append(look.Brow.ToString("x2")).Append(look.EyeTone.ToString("x2"));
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
                var look = new HumanLook
                {
                    Custom = At(0) != 0, Hair = (byte)Math.Min((int)At(1), HairStyles.Length), HairTone = (byte)Math.Min((int)At(2), HairColours.Length),
                    Brow = (byte)Math.Min((int)At(3), BrowStyles.Length), EyeTone = (byte)Math.Min((int)At(4), EyeColours.Length),
                };
                look.Values = new sbyte[Params.Length];
                for (int i = 0; i < Params.Length && 5 + i < saved.Length / 2; i++) look.Values[i] = (sbyte)At(5 + i);
                for (int i = 0; i < Params.Length; i++)
                    if (Range(i).min >= 0f && look.Values[i] < 0) look.Values[i] = 0;
                return look;
            }
            catch (FormatException) { return default; }
        }

        /// <summary>
        /// A random person (the editor's dice), by random numbers 0 … 1: a form, every slider round the middle more often
        /// than at its ends (a crowd, not a gallery of extremes), a hairstyle and a hair colour.
        /// </summary>
        public static HumanLook Random(Func<float> next)
        {
            var look = default(HumanLook);
            for (int i = 0; i < Params.Length; i++)
            {
                var (min, max) = Range(i);
                float t = i == Sex ? (next() < 0.5f ? 0f : 1f) : i >= FirstPaint ? next() * next() : (next() + next() + next()) / 3f;
                look = Set(look, i, min + (max - min) * t);
            }
            look.Hair = (byte)(1 + Math.Min(HairStyles.Length - 1, (int)(next() * HairStyles.Length)));
            look.HairTone = (byte)(1 + Math.Min(HairColours.Length - 1, (int)(next() * HairColours.Length)));
            look.Brow = (byte)(1 + Math.Min(BrowStyles.Length - 1, (int)(next() * BrowStyles.Length)));
            look.EyeTone = (byte)(1 + Math.Min(EyeColours.Length - 1, (int)(next() * EyeColours.Length)));
            return look;
        }
    }
}
