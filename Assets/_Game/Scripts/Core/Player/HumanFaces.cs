using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stealth.Player
{
    /// <summary>
    /// The ready faces of the character editor, men's and women's: each is what the face's sliders stand at, its brows and the
    /// hairstyle it goes with. "Man" and "Woman" make the person one in a click (<see cref="Make"/>), the arrows go through the
    /// faces of that form (<see cref="Step"/>), the sliders change any of them on; the dice begin with one (<see cref="HumanLookRules.Random"/>).
    /// Pure data and rules. Tools/Blender/human_pilot/faces.py draws them out of this file: a face stays one line of plain text.
    /// </summary>
    public static class HumanFaces
    {
        /// <summary>A ready face: the brow style, the hairstyle, a value per <see cref="Params"/>.</summary>
        public sealed class Face
        {
            public readonly string Name;
            public readonly byte Brow, Hair;
            internal readonly float[] Values = new float[Params.Length];

            internal Face(string name, string brow, string hair, string sliders)
            {
                Name = name;
                Brow = (byte)(Array.IndexOf(HumanLookRules.BrowStyles, brow) + 1);
                Hair = (byte)(Array.IndexOf(HumanLookRules.HairStyles, hair) + 1);
                foreach (var slider in sliders.Split(", ", StringSplitOptions.RemoveEmptyEntries))
                {
                    var two = slider.Split(' ');
                    Values[Array.IndexOf(Params, HumanLookRules.Index(two[0]))] = float.Parse(two[1], CultureInfo.InvariantCulture);
                }
            }
        }

        /// <summary>The sliders a face is made of (<see cref="HumanLookRules.Params"/>' indices): the skull … the ears, the lips' colour, the shadow round the eyes, the form.</summary>
        public static readonly int[] Params = FaceParams();

        static int[] FaceParams()
        {
            var all = new List<int>();
            for (int i = HumanLookRules.Index("skull_w"); i <= HumanLookRules.Index("ear"); i++) all.Add(i);
            all.Add(HumanLookRules.Index("lip_colour"));
            all.Add(HumanLookRules.Index("eye_shadow"));
            all.Add(HumanLookRules.SexFace);
            return all.ToArray();
        }

        static readonly Face[] s_Men =
        {
            new("plain", "backend", "crop", "lip_colour 0.3"),
            new("lean", "backend", "messy", "lip_colour 0.3, face_w -0.8, face_len 0.7, cheekbone 0.7, cheek -0.8, nose_len 0.6, nose_hump 0.9, nose_out 0.4, eye_deep 0.7, chin_fwd 0.4, eye_gap -0.4"),
            new("broad", "sysadmin", "buzz", "lip_colour 0.3, face_w 0.8, jaw_w 0.9, jaw_sq 0.8, chin_w 0.8, nose_w 0.8, brow 0.7, lips -0.3, eye_size -0.4, cheek 0.6, eye_gap 0.3"),
            new("young", "backend", "shag", "lip_colour 0.3, sex_face 0.35, face_len -0.5, cheek 0.6, brow -0.7, nose_len -0.5, nose_up 0.5, eye_size 0.5, jaw_sq -0.5, lips 0.4, folds -1, smile 0.4"),
            new("full", "sysadmin", "close", "lip_colour 0.3, nose_w 1, nose_out -0.4, nose_len -0.2, lips 1, mouth_w 0.6, cheekbone 0.6, brow -0.2, eye_size 0.3, chin_w 0.2"),
            new("level", "backend", "sidepart", "lip_colour 0.3, eye_tilt 0.5, eye_open -0.35, lid 0.6, eye_deep -0.6, nose_out -0.5, nose_w 0.35, face_w 0.5, cheekbone 0.6, brow -0.6, jaw_w -0.2"),
            new("old", "sysadmin", "buzz", "lip_colour 0.3, folds 1, lid 1, nose_len 0.8, nose_out 0.4, ear 0.9, cheek -0.7, face_len 0.3, eye_shadow 0.7, mouth_w 0.4, lips -0.8, smile -0.4, brow 0.4"),
        };

        static readonly Face[] s_Women =
        {
            new("oval", "qa", "long", "sex_face 1, lip_colour 0.55, eye_size 0.15, smile 0.3"),
            new("round", "qa", "bob", "sex_face 1, lip_colour 0.55, face_w 0.45, face_len -0.45, cheek 0.35, nose_w 0.35, nose_len -0.3, nose_up 0.3, lips 0.2, eye_size 0.3, eye_gap 0.2"),
            new("sharp", "designer", "sidepart", "sex_face 1, lip_colour 0.55, cheekbone 0.9, cheek -0.9, face_len 0.6, face_w -0.2, nose_out 0.6, nose_len 0.4, eye_tilt 0.6, lips -0.1, chin_fwd 0.5, eye_gap -0.3"),
            new("strong", "designer", "curls", "sex_face 1, lip_colour 0.55, jaw_w 0.8, jaw_sq 0.7, chin_w 0.5, nose_w 0.8, lips 0.8, mouth_w 0.6, eye_gap 0.4, cheekbone 0.5, face_w 0.2"),
            new("long", "qa", "bun", "sex_face 1, lip_colour 0.55, face_len 0.9, face_w -0.5, nose_len 0.8, nose_hump 0.9, nose_out 0.7, eye_deep 0.5, lips -0.4, lid 0.4, folds 0.8, mouth_w 0.2"),
            new("level", "designer", "veil", "sex_face 1, lip_colour 0.55, eye_tilt 0.6, eye_open -0.3, lid 0.6, eye_deep -0.6, nose_out -0.45, nose_w 0.45, face_w 0.5, cheekbone 0.5, lips 0.1"),
        };

        /// <summary>The ready faces of a form, in the arrows' order.</summary>
        public static IReadOnlyList<Face> Of(bool woman) => woman ? s_Women : s_Men;

        /// <summary>A man's ready face by its name.</summary>
        public static Face Man(string name) => Array.Find(s_Men, f => f.Name == name);

        /// <summary>One of the two brow styles of a form (0, 1), as <see cref="HumanLook.Brow"/>.</summary>
        public static byte BrowOf(bool woman, int which) => (byte)(1 + 2 * which + (woman ? 1 : 0));

        /// <summary>Whether the face is a woman's (its form's slider past the middle).</summary>
        public static bool IsWoman(HumanLook look) => HumanLookRules.Get(look, HumanLookRules.SexFace) >= 0.5f;

        /// <summary>The ready face of the look's own form nearest to its face (the one it was made from, however it was changed since).</summary>
        public static int Nearest(HumanLook look)
        {
            var faces = Of(IsWoman(look));
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < faces.Count; i++)
            {
                float far = 0f;
                for (int p = 0; p < Params.Length; p++)
                {
                    float d = HumanLookRules.Get(look, Params[p]) - faces[i].Values[p];
                    far += d * d;
                }
                if (far < least) { least = far; best = i; }
            }
            return best;
        }

        /// <summary>The look with this face: every slider of the face and the brows; the body, the hair, the colours and the clothes stay.</summary>
        public static HumanLook Put(HumanLook look, Face face)
        {
            look = Over(look, face, 0f);
            look.Brow = face.Brow;
            return look;
        }

        /// <summary>The look with this face's sliders and so much of its own over them (its brows stay).</summary>
        public static HumanLook Over(HumanLook look, Face face, float own)
        {
            for (int p = 0; p < Params.Length; p++)
                look = HumanLookRules.Set(look, Params[p], face.Values[p] + own * HumanLookRules.Get(look, Params[p]));
            return look;
        }

        /// <summary>The look with the next ready face of its form, or the one before (<paramref name="step"/> −1), round the list.</summary>
        public static HumanLook Step(HumanLook look, int step)
        {
            var faces = Of(IsWoman(look));
            return Put(look, faces[(Nearest(look) + step + faces.Count) % faces.Count]);
        }

        /// <summary>
        /// The person made a man or a woman: the body's form, and — when the face was the other one's — a ready face with its
        /// hairstyle, no beard on a woman. The build, the colours and the clothes stay; a face that is of the form already stays too.
        /// </summary>
        public static HumanLook Make(HumanLook look, bool woman)
        {
            if (IsWoman(look) != woman)
            {
                var faces = Of(woman);
                var face = faces[Nearest(look) % faces.Count];
                look = Put(look, face);
                look.Hair = face.Hair;
            }
            if (woman)
            {
                var wear = new byte[HumanLookRules.WearSlots.Length];             // (a look's copy shares its array)
                if (look.Wear != null) Array.Copy(look.Wear, wear, Math.Min(wear.Length, look.Wear.Length));
                wear[HumanLookRules.Beard] = 1;                                    // ("" — none)
                look.Wear = wear;
            }
            return HumanLookRules.Set(look, HumanLookRules.Sex, woman ? 1f : 0f);
        }
    }
}
