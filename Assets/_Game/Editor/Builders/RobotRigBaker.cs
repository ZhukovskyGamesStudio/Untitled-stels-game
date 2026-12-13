using System.Collections.Generic;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Bakes a robot model's rig into its prefab: a pivot above every moving part (<see cref="RobotAnimator"/>) and the
    /// hip and knee pivots of legs that walk (<see cref="ProceduralLegs"/>) — the mesh origins sit at the model origin.
    /// </summary>
    public static class RobotRigBaker
    {
        /// <summary>Inserts a pivot above every moving part (rotors, wheels, legs, heads).</summary>
        public static void Pivots(Transform root)
        {
            var parts = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (IsMovingPart(t.name) && !t.name.EndsWith(RobotAnimator.PivotSuffix) && (t.parent == null || !t.parent.name.EndsWith(RobotAnimator.PivotSuffix)))
                    parts.Add(t);
            foreach (var part in parts)
            {
                var r = part.GetComponent<Renderer>();
                if (r == null) continue;
                var b = r.bounds;
                var pivot = new GameObject(part.name + RobotAnimator.PivotSuffix).transform;
                pivot.SetParent(part.parent, true);
                // Legs swing from the hip; heads turn around the body's vertical axis; rotors and wheels spin in place.
                var axis = part.parent.position;
                pivot.position = part.name.StartsWith("AccentLeg") ? new Vector3(b.center.x, b.max.y, b.center.z)
                    : part.name.StartsWith("AccentHead") ? new Vector3(axis.x, b.center.y, axis.z)
                    : b.center;
                pivot.rotation = part.parent.rotation;
                part.SetParent(pivot, true);
            }
        }

        static bool IsMovingPart(string n) =>
            n.StartsWith("AccentRotor") || n.StartsWith("AccentWheel") || n.StartsWith("AccentDrill") || (n.StartsWith("AccentLeg") && !RobotAnimator.IsJointedLeg(n)) || n.StartsWith("AccentHead");

        /// <summary>
        /// For every AccentLeg{n}Upper / AccentLeg{n}Lower pair under <paramref name="model"/> inserts a
        /// hip pivot (with the thigh) and a knee pivot under it (with the shin) and fills <see cref="ProceduralLegs.Legs"/>. The knee is
        /// the top of the shin, the foot its bottom, the hip the end of the thigh away from the knee. The robot must stand
        /// at the origin, unrotated. Returns false if the model has no such legs.
        /// </summary>
        public static bool Legs(Transform root, Transform model, ProceduralLegs legs)
        {
            var list = new List<ProceduralLegs.Leg>();
            foreach (var upper in model.GetComponentsInChildren<Transform>(true))
            {
                if (!upper.name.StartsWith("AccentLeg") || !upper.name.EndsWith(ProceduralLegs.UpperSuffix)) continue;
                string baseName = upper.name.Substring(0, upper.name.Length - ProceduralLegs.UpperSuffix.Length);
                Transform lower = null;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == baseName + ProceduralLegs.LowerSuffix) lower = t;
                var ur = upper.GetComponent<Renderer>();
                var lr = lower != null ? lower.GetComponent<Renderer>() : null;
                if (ur == null || lr == null) continue;
                // Knee = top of the shin, foot = its bottom, hip = the end of the thigh away from the knee — from the
                // vertices, so slanted shins (the spider's) work as well as upright ones.
                var lv = WorldVertices(lower);
                var uv = WorldVertices(upper);
                // Which way the knee bends: from the bounds (the foot pushes a straight shin's middle forward — a biped's
                // knees bend forwards; a spider's raised knee is above its foot, away from the hip).
                var lbb = lr.bounds;
                var boundsKnee = new Vector3(lbb.center.x, lbb.max.y, lbb.center.z);
                var boundsFoot = new Vector3(lbb.center.x, lbb.min.y, lbb.center.z);
                var bend = boundsKnee - (FarEnd(ur.bounds, boundsKnee) + boundsFoot) / 2f;
                Vector3 knee, foot, hip;
                if (lv != null && uv != null)
                {
                    knee = Extreme(lv, Vector3.up);
                    foot = Extreme(lv, Vector3.down);
                    var centre = Vector3.zero;
                    foreach (var v in uv) centre += v;
                    centre /= uv.Length;
                    var away = centre - knee;
                    hip = away.sqrMagnitude > 1e-6f ? Extreme(uv, away.normalized) : FarEnd(ur.bounds, knee);
                }
                else
                {
                    var lb = lr.bounds;
                    knee = new Vector3(lb.center.x, lb.max.y, lb.center.z);
                    foot = new Vector3(lb.center.x, lb.min.y, lb.center.z);
                    hip = FarEnd(ur.bounds, knee);
                }

                var hipPivot = new GameObject(upper.name + RobotAnimator.PivotSuffix).transform;
                hipPivot.SetParent(upper.parent, false);
                hipPivot.position = hip;
                hipPivot.rotation = upper.parent.rotation;
                var kneePivot = new GameObject(lower.name + RobotAnimator.PivotSuffix).transform;
                kneePivot.SetParent(hipPivot, false);
                kneePivot.position = knee;
                kneePivot.rotation = hipPivot.rotation;
                upper.SetParent(hipPivot, true);
                lower.SetParent(kneePivot, true);

                list.Add(new ProceduralLegs.Leg
                {
                    Hip = hipPivot,
                    Knee = kneePivot,
                    RestFoot = root.InverseTransformPoint(foot),
                    FootInKnee = kneePivot.InverseTransformPoint(foot),
                    KneeHint = root.InverseTransformDirection(bend.sqrMagnitude > 1e-6f ? bend.normalized : Vector3.forward),
                    Upper = Vector3.Distance(hip, knee),
                    Lower = Vector3.Distance(knee, foot),
                });
            }
            // Gait: alternate along each side and between the sides (left front with right back…).
            list.Sort((a, b) => a.RestFoot.z.CompareTo(b.RestFoot.z));
            int left = 0, right = 0;
            foreach (var leg in list)
                leg.Group = leg.RestFoot.x < 0f ? left++ % 2 : (right++ + 1) % 2;
            legs.Legs = list.ToArray();
            return list.Count > 0;
        }

        static Vector3[] WorldVertices(Transform part)
        {
            var mf = part.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
            var verts = mf.sharedMesh.vertices;
            if (verts.Length == 0) return null;
            for (int i = 0; i < verts.Length; i++) verts[i] = part.TransformPoint(verts[i]);
            return verts;
        }

        /// <summary>The middle of the vertices furthest along <paramref name="dir"/> (within 2 cm of the furthest one).</summary>
        static Vector3 Extreme(Vector3[] verts, Vector3 dir)
        {
            float max = float.MinValue;
            foreach (var v in verts) max = Mathf.Max(max, Vector3.Dot(v, dir));
            var sum = Vector3.zero;
            int n = 0;
            foreach (var v in verts)
            {
                if (Vector3.Dot(v, dir) < max - 0.02f) continue;
                sum += v;
                n++;
            }
            return sum / n;
        }

        /// <summary>The middle of the face of <paramref name="b"/> along its longest side that is further from <paramref name="from"/>.</summary>
        static Vector3 FarEnd(Bounds b, Vector3 from)
        {
            var e = b.extents;
            var axis = e.x >= e.y && e.x >= e.z ? Vector3.right * e.x : e.y >= e.z ? Vector3.up * e.y : Vector3.forward * e.z;
            var a = b.center + axis;
            var c = b.center - axis;
            return (a - from).sqrMagnitude > (c - from).sqrMagnitude ? a : c;
        }
    }
}
