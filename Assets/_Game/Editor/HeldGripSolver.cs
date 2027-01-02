using System.Collections.Generic;
using System.Linq;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Makes the grip of a thing (<see cref="HeldGrip"/>) on a rigged human, the way a person takes a thing:
    /// <list type="number">
    /// <item>the thing is put into the hand — a handle into the tunnel of a closing fist, a flat thing onto the palm
    /// (<see cref="GripKind"/>) — and the fingers close on it together, as a fist does, until they lie on the thing's own
    /// surface (its meshes are the colliders): a thin handle ends in a whole fist without gaps, a jar in an open grasp;
    /// the thumb closes over the fingers of a fist or onto the thing;</item>
    /// <item>the arm is found for it: the wrist where a hand holding such a thing is (<see cref="HoldRules.Of"/>), the hand
    /// turned the way that costs the arm and the thing least together (<see cref="HoldRules.Cost"/>): the thing tilts a
    /// little with the hand rather than the wrist being bent to show it just so.</item>
    /// </list>
    /// </summary>
    public static class HeldGripSolver
    {
        // the fingers' bulk: the radius of each phalanx from the knuckle out, metres (thumb, index, middle, ring, little)
        static readonly float[][] Radius =
        {
            new[] { 0.0125f, 0.0110f, 0.0098f }, new[] { 0.0097f, 0.0089f, 0.0080f }, new[] { 0.0099f, 0.0091f, 0.0082f },
            new[] { 0.0094f, 0.0085f, 0.0076f }, new[] { 0.0085f, 0.0075f, 0.0068f },
        };
        // a whole fist: every finger's three joints, degrees from the straight finger (the photos: tips tucked into the palm)
        static readonly float[] Fist = { 84f, 100f, 62f };
        // … and how far each finger leans to the middle one as the fist closes: none — the model's finger hinges converge
        // by themselves (humanlib/arm.py), and leant together besides the fingertips lay a centimetre inside each other
        static readonly float[] Together = { 0f, 0f, 0f, 0f, 0f };
        static readonly float[] ThumbMost = { 46f, 50f, 66f };
        const float PalmSkin = 0.013f, LastBone = 0.9f;
        /// <summary>How deep skin may lie in other skin or in the held thing and still be flesh pressed in (the user's rule), metres.</summary>
        const float Give = 0.002f;
        /// <summary>A board is taken by its near edge this far from its right corner, metres (of its box as the anchor turns it: up to a centimetre more on the board itself), the fingers under it slanted so far from straight across the edge, degrees.</summary>
        const float FromCorner = 0.054f, BoardSlant = 34.5f;
        /// <summary>A thumb this near to its place on a flat thing lies on it, metres.</summary>
        const float ThumbThere = 0.004f;
        /// <summary>How far past the middle of the palm, along a thing that points ahead, the thumb's pad lies on it, metres.</summary>
        const float ThumbAhead = 0.022f;

        public static GripKind KindOf(int shape, Vector3 size)
        {
            var pose = ItemCatalog.HeldPoseOf(shape);
            string id = ItemCatalog.Shapes[shape].Id;
            float least = Mathf.Min(size.x, Mathf.Min(size.y, size.z)), most = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float between = size.x + size.y + size.z - least - most;
            // a small flat narrow thing is pinched (the user's photos of a key), not clenched in a fist
            if (id is "key" or "cagekey" || (least < 0.012f && between < 0.05f && most < 0.16f)) return GripKind.Pinch;
            if (!pose.Compact) return GripKind.Wrap;
            if (id is "coffee" or "espresso" or "cans" or "tomatoes" or "canister" or "battery" or "flashlight") return GripKind.Wrap;
            float thin = Mathf.Min(size.x, Mathf.Min(size.y, size.z)), wide = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            return thin < 0.045f && wide > 0.16f ? GripKind.Plate : GripKind.Palm;
        }

        /// <param name="thing">The thing, placed in the anchor the way it should show (PlayerHand.HeldLocal): moved to where the hand holds it.</param>
        /// <param name="rest">The fifteen finger bones' local turns in the model's rest pose (the loose hand).</param>
        /// <param name="force">The way to take it, whatever its shape says (a thing that is not an item: the open map).</param>
        /// <param name="sizeOf">Its size in its own frame, when it is not the shape's model.</param>
        public static HeldGrip Solve(HumanRig rig, Transform anchor, Transform eyes, Transform thing, int shape, Quaternion[] rest, System.Text.StringBuilder log = null,
                                     GripKind? force = null, Vector3? sizeOf = null)
        {
            var modelSize = sizeOf ?? PlayerHand.ModelBounds(shape).size;
            var animator = rig.Animator;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
            float upperLen = (animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position - shoulder).magnitude;
            float foreLen = (hand.position - animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position).magnitude;
            var bones = Enumerable.Range(0, HeldGrip.FingerBones).Select(i => animator.GetBoneTransform(HeldGrip.Bone(i))).ToArray();
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = rest[i];
            var shown = thing.rotation;                             // how the thing should show
            float scale = hand.lossyScale.y;

            // ---- the hand's own axes in its bone's frame: wrist to knuckles, little to index (the thumb's side), out of the palm
            Vector3 Local(Vector3 world) => hand.InverseTransformDirection(world).normalized;
            var fingers0 = Local(bones[6].position - hand.position);
            var thumbSide0 = Local(bones[3].position - bones[12].position);
            var palm0 = Vector3.Cross(fingers0, thumbSide0).normalized;
            if (Vector3.Dot(palm0, Local(bones[1].position - bones[3].position)) < 0f) palm0 = -palm0;     // (the thumb lies on the palm's side)
            thumbSide0 = Vector3.Cross(palm0, fingers0);
            // the hand worked on in a still place: its axes there
            hand.SetPositionAndRotation(anchor.position, anchor.rotation);
            var F = hand.TransformDirection(fingers0);
            var T = hand.TransformDirection(thumbSide0);
            var P = hand.TransformDirection(palm0);
            float palmLen = (bones[6].position - hand.position).magnitude;
            float palmUp = PalmSkin;                                // the palm's skin over the bones' plane

            // each finger: its hinge (its three joints bend about one line), its bones' directions and lengths at rest
            var hinge = new Vector3[5];
            var along = new Vector3[bones.Length];
            var length = new float[bones.Length];
            var restWorld = bones.Select(b => b.rotation).ToArray();
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++)
                {
                    int i = f * 3 + j;
                    var to = j < 2 ? bones[i + 1].position - bones[i].position : bones[i].position - bones[i - 1].position;
                    along[i] = bones[i].InverseTransformDirection(to).normalized;
                    length[i] = to.magnitude * (j < 2 ? 1f : LastBone);
                }
                var dir = (bones[f * 3 + 1].position - bones[f * 3].position).normalized;
                hinge[f] = Vector3.Cross(dir, P).normalized;       // (turning about it brings the finger towards the palm's side)
            }
            // how much each finger is curled already in the loose rest hand (its fist is counted from straight)
            var curled = new float[5, 3];
            for (int f = 1; f < 5; f++)
            {
                var before = F;
                for (int j = 0; j < 3; j++)
                {
                    int i = f * 3 + j;
                    var d = bones[i].TransformDirection(along[i]);
                    curled[f, j] = Vector3.SignedAngle(before, d, hinge[f]);
                    before = d;
                }
            }

            Vector3 End(int i) => bones[i].position + bones[i].TransformDirection(along[i]) * length[i];

            // The fingers' REAL bulk: the skin's own vertices, each kept in the frame of the finger bone it follows (a
            // finger as a capsule of a guessed radius was thinner than its skin — the pads lie well off the bones' line —
            // and fingers closed "onto" a jar ended a centimetre inside the glass).
            var skinOf = new List<Vector3>[bones.Length];
            var fitted = new float[bones.Length];                   // each bone's skin: how far it is from the bone's line (its middle value)
            for (int i = 0; i < bones.Length; i++) skinOf[i] = new List<Vector3>();
            var palmSkin = new List<Vector3>();                     // the hand bone's own skin, in the hand's frame
            if (rig.Skin is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                var sm = skinned.sharedMesh;
                var verts = sm.vertices;
                var weights = sm.boneWeights;
                var binds = sm.bindposes;
                var skinBones = skinned.bones;
                var slot = new int[skinBones.Length];
                for (int k = 0; k < skinBones.Length; k++) slot[k] = System.Array.IndexOf(bones, skinBones[k]);
                for (int v = 0; v < verts.Length; v++)
                {
                    int k = weights[v].boneIndex0;
                    if (skinBones[k] == hand && weights[v].weight0 >= 0.5f) palmSkin.Add(binds[k].MultiplyPoint(verts[v]));
                    if (slot[k] < 0 || weights[v].weight0 < 0.5f) continue;
                    skinOf[slot[k]].Add(binds[k].MultiplyPoint(verts[v]));
                }
            }
            for (int i = 0; i < bones.Length; i++)
            {
                var offs = skinOf[i].Select(lp => OffLine(bones[i].localToWorldMatrix.MultiplyPoint(lp), bones[i].position, End(i))).OrderBy(x => x).ToList();
                fitted[i] = offs.Count > 0 ? Mathf.Clamp(offs[offs.Count / 2], 0.005f, 0.016f) : Radius[i / 3][i % 3];
            }

            // a finger at a share of the fist (0: straight and open … 1: the whole fist), the joints one after another
            void Close(int f, float s)
            {
                for (int j = 0; j < 3; j++) bones[f * 3 + j].localRotation = rest[f * 3 + j];
                bones[f * 3].rotation = Quaternion.AngleAxis(Together[f] * s, P) * bones[f * 3].rotation;
                for (int j = 0; j < 3; j++)
                {
                    float want = Fist[j] * s - (j == 0 ? 8f * (1f - s) : 0f);          // (open: the knuckle a little back)
                    bones[f * 3 + j].rotation = Quaternion.AngleAxis(want - curled[f, j], hinge[f]) * bones[f * 3 + j].rotation;
                }
            }

            // ---- the thing's surface: its own meshes
            var colliders = new List<MeshCollider>();
            foreach (var mf in thing.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var c = mf.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                colliders.Add(c);
            }
            Physics.SyncTransforms();
            bool hitBehind = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;                     // (a bone already inside the thing must be found in it)

            bool Surface(Vector3 from, Vector3 way, out Vector3 at)
            {
                at = default;
                float best = float.MaxValue;
                var ray = new Ray(from, way.normalized);
                foreach (var c in colliders)
                    if (c.Raycast(ray, out var hit, 1f) && hit.distance < best) { best = hit.distance; at = hit.point; }
                return best < float.MaxValue;
            }

            // Whether a finger's skin (its bones from `from` out) is in the thing: from the bone's line out to every vertex of
            // its skin, does the way cross the thing's surface (from either side: a bone already inside the thing counts)?
            // `flesh` < 1: the skin may press a millimetre and a half into what it holds, as a closing hand's does.
            bool Hits(int finger, int from = 0, float flesh = 1f, int upTo = 3)
            {
                float press = flesh < 1f ? Give * 0.75f : 0f;
                for (int j = from; j < upTo; j++)
                {
                    int i = finger * 3 + j;
                    var a0 = bones[i].position;
                    var b0 = End(i);
                    var m = bones[i].localToWorldMatrix;
                    var list = skinOf[i];
                    if (list.Count == 0)
                    {
                        foreach (var c in colliders)
                            if (CapsuleMeets(c, a0, b0, Radius[finger][j] * flesh)) return true;
                        continue;
                    }
                    for (int n = 0; n < list.Count; n += 2)
                    {
                        var w = m.MultiplyPoint(list[n]);
                        var ab = b0 - a0;
                        float t = Mathf.Clamp01(Vector3.Dot(w - a0, ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
                        var on = a0 + ab * t;
                        var d = w - on;
                        float len = d.magnitude - press;
                        if (len <= 0.0005f) continue;
                        var ray = new Ray(on, d);
                        foreach (var c in colliders)
                            if (c.Raycast(ray, out _, len)) return true;
                    }
                }
                return false;
            }

            // how deep one finger's skin is in another finger (its bones as lines as thick as their own skin), metres
            float InFingers(int finger, bool fingersOnly = false, int but = -1)
            {
                float worst = 0f;
                for (int j = 0; j < 3; j++)
                {
                    int i = finger * 3 + j;
                    var m = bones[i].localToWorldMatrix;
                    foreach (var lp in skinOf[i])
                    {
                        var w = m.MultiplyPoint(lp);
                        for (int k = 0; k < bones.Length; k++)
                        {
                            if (k / 3 == finger || k / 3 == but || (fingersOnly && (k / 3 == 0 || (k % 3 == 0 && j == 0)))) continue;   // (not the thumb; not two roots, which share a web)
                            worst = Mathf.Max(worst, fitted[k] * 0.9f - OffLine(w, bones[k].position, End(k)));
                        }
                    }
                }
                return worst;
            }

            // Whether the thing is in the palm: from the bones' plane out to every vertex of the hand's own skin on the palm's
            // side (the ball of the thumb, the heel, the web and the roots of the fingers), does the way cross the thing's
            // surface? A thing lies ON this skin, pressed a little into it. (Five capsules standing for the palm's pads
            // missed the roots of the fingers: a jar rested a centimetre inside them.)
            bool PalmHits(float flesh = 0.72f)
            {
                float press = flesh < 1f ? Give : 0f;
                var m = hand.localToWorldMatrix;
                for (int n = 0; n < palmSkin.Count; n++)
                {
                    var w = m.MultiplyPoint(palmSkin[n]);
                    float up = Vector3.Dot(w - hand.position, P);
                    if (up <= 0.002f) continue;                     // (the back of the hand)
                    var on = w - P * up;
                    float len = up - press;
                    if (len <= 0.0005f) continue;
                    var ray = new Ray(on, P);
                    foreach (var c in colliders)
                        if (c.Raycast(ray, out _, len)) return true;
                }
                return false;
            }

            Bounds Box()
            {
                var b = new Bounds(thing.position, Vector3.zero);
                bool any = false;
                foreach (var r in thing.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
                return b;
            }

            // The thumb is LAID where it belongs — its tip on its place, its joints found for that — not closed towards
            // the hand joint by joint: closed so, it met the index finger's side first and ended tucked in between the
            // fingers, through them, or stood off a handle in the air.
            void Lay(Vector3 tip, Vector3 from)
            {
                var root = bones[0].position;
                float l0 = length[0], l1 = length[1], l2 = length[2];
                var last = tip + (from - tip).normalized * l2;                              // the thumb's last joint
                if ((last - root).magnitude > (l0 + l1) * 0.985f) last = root + (last - root).normalized * ((l0 + l1) * 0.985f);
                LimbIK.Solve(root, l0, l1, last, root + P * 0.06f + T * 0.03f, out var knuckle, out var reached);
                bones[0].rotation = Quaternion.FromToRotation(bones[0].TransformDirection(along[0]), knuckle - root) * bones[0].rotation;
                bones[1].rotation = Quaternion.FromToRotation(bones[1].TransformDirection(along[1]), reached - bones[1].position) * bones[1].rotation;
                bones[2].rotation = Quaternion.FromToRotation(bones[2].TransformDirection(along[2]), tip - bones[2].position) * bones[2].rotation;
            }

            bool thumbIn = false;                                   // the thumb lies in a thing that points ahead
            float thumbCut = 0f, thumbOff = 0f;                     // how deep the thumb is in a finger; how badly it lies on a flat thing (off its place, lifted, in a finger or in the thing), metres

            // A board in one hand: its near edge in the web of the thumb, the fingers flat under it, the thumb's pad down on its
            // face — clamped, not laid on the palm like a tray (the heel of the hand under it, the fingertips bent over its far
            // edge, the thumb beside it holding nothing). `edge`: how far behind `under` (both in the still hand's axes) its edge is.
            void Clamp(Vector3 underL, float edge)
            {
                for (int f = 1; f < 5; f++) Close(f, 0f);
                bool Lies() => PalmHits(0.8f) || Hits(1, 0, 0.85f, 1) || Hits(2, 0, 0.85f, 1) || Hits(3, 0, 0.85f, 1) || Hits(4, 0, 0.85f, 1);
                void Move(Vector3 by)
                {
                    thing.position += by;
                    Physics.SyncTransforms();
                }
                float web = 1.05f * palmLen, middle = Vector3.Dot(bones[6].position - hand.position, T), index = Vector3.Dot(bones[3].position - hand.position, T);
                Move(hand.position + F * (web + edge) + T * middle + P * 0.06f - thing.TransformPoint(underL));
                for (int n = 0; n < 70 && !Lies(); n++) Move(-P * 0.001f);          // let down onto the open fingers
                Move(P * 0.001f);
                for (; web > 0.8f * palmLen && !Lies(); web -= 0.001f) Move(-F * 0.001f);   // and into the web
                Move(F * 0.001f);
                web += 0.001f;

                // the thumb over its edge, as far onto its face as it gets; if it does not get over, the thing a little further out
                float best = float.MaxValue;
                var laid = new[] { rest[0], rest[1], rest[2] };
                var at = thing.position;
                for (int n = 0; n < 10 && best > ThumbThere; n++)
                {
                    foreach (float over in new[] { 0.03f, 0.024f, 0.018f, 0.012f })
                    {
                        if (!Surface(hand.position + F * (web + over) + T * index + P * 0.25f, -P, out var on)) continue;
                        for (int lift = 0; lift < 6; lift++)
                        {
                            for (int j = 0; j < 3; j++) bones[j].localRotation = rest[j];
                            var tip = on + P * (fitted[2] - Give * 0.5f + 0.0015f * lift);
                            Lay(tip, tip - F * 0.03f + T * 0.012f + P * 0.016f);
                            float cost = (End(2) - tip).magnitude + 0.0015f * lift + Mathf.Max(0f, InFingers(0) - Give) + (Hits(0, 0, 0.85f) ? 0.02f : 0f);
                            if (cost >= best) continue;
                            best = cost;
                            for (int j = 0; j < 3; j++) laid[j] = bones[j].localRotation;
                            at = thing.position;
                        }
                        if (best <= ThumbThere) break;
                    }
                    if (best <= ThumbThere) break;
                    Move(F * 0.002f);
                    web += 0.002f;
                }
                Move(at - thing.position);
                for (int j = 0; j < 3; j++) bones[j].localRotation = laid[j];
                thumbOff = best;
            }

            var pose = ItemCatalog.HeldPoseOf(shape);
            var kind = force ?? KindOf(shape, modelSize * thing.localScale.x);
            var share = new float[5];
            bool round = false;
            bool points = kind == GripKind.Wrap && ItemCatalog.PointsAhead(shape), onTop = points && ItemCatalog.ThumbOnTop(shape);
            var thumbOn = Vector3.zero;                             // where the thumb lies on a thing that points ahead, and out of its surface there
            var thumbOut = Vector3.zero;
            var turnAbout = P;                                      // what the thing may be turned about in the hand (its length; a flat thing's face)
            var pinchTip = Vector3.zero;

            if (kind == GripKind.Wrap)
            {
                // the thing's length (to its working end) and where it is taken, in its own frame; how thick it is there
                var box = Box();
                var axisW = pose.Compact ? anchor.up : anchor.rotation * (Quaternion.Euler(-pose.Pitch, 0f, 0f) * Vector3.forward);
                var gripW = pose.Compact ? box.center - anchor.up * (box.extents.y * 0.1f) : anchor.position;
                var axisL = thing.InverseTransformDirection(axisW).normalized;
                var gripL = thing.InverseTransformPoint(gripW);
                var faceL = thing.InverseTransformDirection(Vector3.ProjectOnPlane(-anchor.forward, axisW)).normalized;   // its side to the eyes
                var u = Vector3.Cross(axisW, Mathf.Abs(axisW.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var v = Vector3.Cross(axisW, u);
                float thin = float.MaxValue, thick = 0f;
                var middle = gripW;
                var sum = Vector3.zero;
                int found = 0;
                for (int n = 0; n < 12; n++)
                {
                    var d = u * Mathf.Cos(n * Mathf.PI / 6f) + v * Mathf.Sin(n * Mathf.PI / 6f);
                    if (!Surface(gripW + d * 0.4f, -d, out var at)) continue;
                    sum += at;
                    found++;
                }
                if (found > 0) middle = sum / found;                 // (the handle's own middle line there: a model's grip is not always on it)
                for (int n = 0; n < 12; n++)
                {
                    var d = u * Mathf.Cos(n * Mathf.PI / 6f) + v * Mathf.Sin(n * Mathf.PI / 6f);
                    if (!Surface(middle + d * 0.4f, -d, out var at)) continue;
                    float r = Vector3.Dot(at - middle, d);
                    thin = Mathf.Min(thin, r);
                    thick = Mathf.Max(thick, r);
                }
                if (thick <= 0f) thin = thick = 0.015f;
                round = thick / Mathf.Max(thin, 1e-3f) < 1.35f;
                gripL = thing.InverseTransformPoint(middle);

                // across the palm, slanted: from the heel of the hand to the index finger's root, the working end past the thumb
                // (a thing that points ahead — a flashlight, a finder — lies far more along the hand, as a sword's hilt does: held
                // square in the fist of an arm before the chest it could only point up)
                var axisH = (T + F * Mathf.Tan((points ? HeldGripRules.PointSlant : HeldGripRules.WrapSlant) * Mathf.Deg2Rad)).normalized;
                turnAbout = axisH;

                // the thing's side to the eyes looks out of the palm; its length along the slanted line
                {
                    var turn = Quaternion.FromToRotation(thing.TransformDirection(axisL), axisH) * thing.rotation;
                    var face = turn * faceL;
                    thing.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(face, Vector3.ProjectOnPlane(P, axisH), axisH), axisH) * turn;
                }
                // the thumb goes along the top of what points ahead, as on a flashlight's switch — the switch is turned under it, and
                // the thing taken so far along it that the pad reaches it; the finder's dial stays out of the palm, to the eyes
                var switchL = ItemCatalog.SwitchOf(shape);
                if (onTop)
                {
                    thumbOut = (Vector3.ProjectOnPlane(T, axisH).normalized * 0.85f + P * 0.5f).normalized;
                    if (switchL != Vector3.zero)
                    {
                        var out0 = Vector3.ProjectOnPlane(thing.TransformPoint(switchL) - thing.TransformPoint(gripL), axisH);
                        thing.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(out0, thumbOut, axisH), axisH) * thing.rotation;
                        float ahead = Vector3.Dot(thing.TransformPoint(switchL) - thing.TransformPoint(gripL), axisH);
                        gripL = thing.InverseTransformPoint(thing.TransformPoint(gripL) + axisH * (ahead - ThumbAhead));
                    }
                }
                float deep = round ? thick : thin;                  // (how far its surface is from its middle line towards the palm)
                float side = Vector3.Dot(bones[6].position - hand.position, T);

                void Put(float x, float off)
                {
                    thing.position += hand.position + F * x + T * side + P * off - thing.TransformPoint(gripL);
                    Physics.SyncTransforms();
                }

                // The tightest fist the thing leaves room for, and where in it the thing lies: every place in the fist's
                // tunnel is tried (from the palm out, from the heel of the hand to past the knuckles) and the fist is let
                // out until there is one where no finger is in the thing — the one nearest the palm. A thin handle ends
                // inside a whole fist; a jar, on the palm of a hand half open. (The thing put on the palm's middle first and
                // the fingers closed on it after left a thin handle outside the fingers: they closed on air.)
                // It lies in the palm along the crease under the fingers' roots, resting on the palm's bulk; then every
                // finger wraps round it joint by joint, from the knuckle out — each joint closes until that bone lies on
                // the thing (or is as far as a fist's goes), then the next. Round a thin handle the first two bones meet
                // nothing and the fingertips come down onto it: a whole fist, the handle inside; round a jar every bone
                // lies on the glass. (A pose of the whole finger at once that touches nothing does not wrap anything: it
                // either stops short of the thing or is through it.)
                {
                    for (int f = 1; f < 5; f++) Close(f, 0f);
                    float x = 0.80f * palmLen, off = deep + 0.002f;
                    for (int n = 0; n < 50; n++, off += 0.0015f)
                    {
                        Put(x, off);
                        // (on the palm and on the open fingers' first bones: a thick thing lies on both)
                        if (!PalmHits() && !Hits(1, 0, 0.85f, 1) && !Hits(2, 0, 0.85f, 1) && !Hits(3, 0, 0.85f, 1) && !Hits(4, 0, 0.85f, 1)) break;
                    }
                }
                if (thumbOut != Vector3.zero) thumbOn = thing.TransformPoint(gripL) + axisH * ThumbAhead;
                for (int f = 1; f < 5; f++)
                {
                    Close(f, 0f);
                    for (int n = 0; n < 12 && Hits(f, 0, 0.85f); n++)
                        bones[f * 3].rotation = Quaternion.AngleAxis(-2f, hinge[f]) * bones[f * 3].rotation;
                    float bent = 0f;
                    for (int j = 0; j < 3; j++)
                    {
                        for (float a = 0f; a < Fist[j]; a += 1.5f)
                        {
                            var keep = bones[f * 3 + j].rotation;
                            bones[f * 3 + j].rotation = Quaternion.AngleAxis(1.5f, hinge[f]) * keep;
                            if (Hits(f, j, 0.85f) || (j == 2 && TouchesPalm(f))) { bones[f * 3 + j].rotation = keep; break; }
                            bent += 1.5f;
                        }
                    }
                    share[f] = bent / (Fist[0] + Fist[1] + Fist[2]);
                    // (the fingers of a fist lie together)
                    bones[f * 3].rotation = Quaternion.AngleAxis(Together[f] * share[f], P) * bones[f * 3].rotation;
                }
            }
            else if (kind == GripKind.Pinch)
            {
                // Between the pads of the thumb and of the index finger, out before the hand (the photos of a key): the
                // index finger half closed, the others tucked into the palm; the thing's flat faces between the two pads,
                // its length ACROSS the finger — the working end past the thumb's side (up, in a hand at ease), whatever
                // hangs off its other end (a key's ring and tag) down before the tucked fingers, not into the fist.
                // It is taken by its own body: a key by its bow — the end of its Body part that its other parts hang on —
                // not by the tag (the user: «держит за бирку, а должен за сам ключ»).
                var box = Box();
                var size = modelSize;
                var thinL = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                var longL = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                var wideL = Vector3.Cross(thinL, longL);
                var axisW = pose.Compact ? thing.rotation * longL : anchor.rotation * (Quaternion.Euler(-pose.Pitch, 0f, 0f) * Vector3.forward);
                var gripL = thing.InverseTransformPoint(pose.Compact ? box.center : anchor.position);
                {
                    var parts = thing.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).ToArray();
                    var body = parts.FirstOrDefault(f => f.name == "Body");
                    var hangers = parts.Where(f => f != body).ToArray();
                    if (body != null && hangers.Length > 0)
                    {
                        Bounds In(MeshFilter f)
                        {
                            var mb = f.sharedMesh.bounds;
                            var o = new Bounds(thing.InverseTransformPoint(f.transform.TransformPoint(mb.center)), Vector3.zero);
                            for (int i = 0; i < 8; i++)
                                o.Encapsulate(thing.InverseTransformPoint(f.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents,
                                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))));
                            return o;
                        }
                        var bb = In(body);
                        float hung = hangers.Average(f => Vector3.Dot(In(f).center, longL)), mid = Vector3.Dot(bb.center, longL);
                        float halfLong = Mathf.Abs(Vector3.Dot(bb.extents, longL)), halfWide = Mathf.Abs(Vector3.Dot(bb.extents, wideL));
                        float end = hung < mid ? -1f : 1f;                 // (the body's end the rest hangs on: its bow)
                        gripL = bb.center + longL * (end * (halfLong - Mathf.Min(halfWide, halfLong)));
                    }
                }
                var have = Quaternion.LookRotation(axisW, Vector3.ProjectOnPlane(thing.rotation * thinL, axisW).normalized);
                var side = hinge[1] * Mathf.Sign(Vector3.Dot(hinge[1], T));                 // across the finger, towards the thumb's side
                float[] tucked = { 0f, 0.42f, 0.66f, 0.72f, 0.78f };          // (near one another's curl: curled far apart, the fingers cross)
                for (int f = 2; f < 5; f++)
                {
                    Close(f, tucked[f]);
                    share[f] = tucked[f];
                }
                // the index finger let out until what hangs off the thing is clear of the tucked fingers and of the palm
                for (float curl = tucked[1]; curl >= 0.1f; curl -= 0.04f)
                {
                    Close(1, curl);
                    share[1] = curl;
                    var tip = (End(5) - bones[5].position).normalized;
                    var on = Vector3.Lerp(bones[5].position, End(5), 0.55f);
                    var pad = Vector3.Cross(hinge[1], tip).normalized;                      // out of the finger's pad
                    thing.rotation = Quaternion.LookRotation(side, pad) * Quaternion.Inverse(have) * thing.rotation;
                    have = Quaternion.LookRotation(side, pad);
                    thing.position += on + pad * 0.05f - thing.TransformPoint(gripL);
                    Physics.SyncTransforms();
                    var g = thing.TransformPoint(gripL);
                    float half = 0.002f;
                    if (Surface(g + pad * 0.2f, -pad, out var near) && Surface(g - pad * 0.2f, pad, out var far)) half = Mathf.Abs(Vector3.Dot(near - far, pad)) * 0.5f;
                    thing.position += on + pad * (fitted[5] + half - Give * 0.5f) - thing.TransformPoint(gripL);
                    Physics.SyncTransforms();
                    pinchTip = thing.TransformPoint(gripL) + pad * (half + fitted[2] - Give * 0.5f);
                    if (!Hits(2, 0, 0.85f) && !Hits(3, 0, 0.85f) && !Hits(4, 0, 0.85f) && !PalmHits()) break;
                }
                turnAbout = side;
            }
            else
            {
                // a flat or a small thing: on the palm and the fingers from below, the palm against the face that looks away
                // from the eyes (its thinnest side, however it is tilted)
                var box = Box();
                var faceW = anchor.up;
                if (kind == GripKind.Plate)
                {
                    var size = modelSize;
                    var thinAxis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                    faceW = thing.rotation * thinAxis;
                    if (Vector3.Dot(faceW, anchor.up - anchor.forward * 0.5f) < 0f) faceW = -faceW;
                }
                // by its near right part, a small thing by its middle
                var right = Vector3.ProjectOnPlane(anchor.right, faceW).normalized;
                float half = Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z))));
                var under = box.center;
                // (a board: the hand takes its near edge, slanted, a palm's half and a bit from its right corner — nearer, the corner lay in the palm)
                var ahead = Vector3.Cross(right, faceW).normalized;                      // in its plane, away from its near edge
                if (Vector3.Dot(ahead, anchor.forward + anchor.up) < 0f) ahead = -ahead;
                if (kind == GripKind.Plate)
                {
                    float deep = Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(ahead.x), Mathf.Abs(ahead.y), Mathf.Abs(ahead.z))));
                    float over = deep * Mathf.Tan(BoardSlant * Mathf.Deg2Rad);          // (the slanted fingers cross the edge so much farther right)
                    under += right * (sizeOf != null ? Mathf.Max(0f, half - 0.09f) : (Mathf.Max(0f, half - FromCorner) - over));
                }
                if (sizeOf != null) under -= Vector3.ProjectOnPlane(anchor.up, faceW).normalized * 0.07f;      // (a sheet held up in both hands: a little below its middle)
                if (kind == GripKind.Plate)
                {
                    // its face where the hand takes it, from the surface itself (a tilted or a bowed sheet's is not its box's)
                    var u0 = Vector3.Cross(faceW, right).normalized;
                    if (Surface(under - faceW * 0.4f, faceW, out var h0) && Surface(under - right * 0.04f - faceW * 0.4f, faceW, out var h1)
                        && Surface(under + u0 * 0.04f - faceW * 0.4f, faceW, out var h2))
                    {
                        var n = Vector3.Cross(h1 - h0, h2 - h0).normalized;
                        if (n.sqrMagnitude > 0.5f) faceW = Vector3.Dot(n, faceW) < 0f ? -n : n;
                    }
                }
                if (!Surface(under - faceW * 0.4f, faceW, out var touch)) touch = under - faceW * box.extents.y;
                // the thing turned onto the still hand: its under face on the palm, its length across the fingers
                // where the fingers point under it (an open sheet, upright, is held by its side)
                var along0 = kind == GripKind.Plate && sizeOf == null ? Quaternion.AngleAxis(BoardSlant, Vector3.Cross(ahead, -right)) * ahead
                    : Vector3.ProjectOnPlane(-anchor.right * 0.55f + anchor.forward * 0.8f, faceW).normalized;
                var turn = Quaternion.LookRotation(F, P) * Quaternion.Inverse(Quaternion.LookRotation(along0, faceW));
                var touchL = thing.InverseTransformPoint(touch);
                thing.rotation = turn * thing.rotation;
                if (kind == GripKind.Plate)
                {
                    Physics.SyncTransforms();
                    var from = thing.TransformPoint(touchL);
                    float edge = 0f;
                    while (edge < 0.4f && Surface(from - F * (edge + 0.002f) - P * 0.3f, P, out _)) edge += 0.002f;
                    Clamp(touchL, edge);
                }
                else
                {
                    var palmAt = hand.position + F * (0.72f * palmLen) + T * Vector3.Dot(bones[6].position - hand.position, T) + P * 0.06f;
                    thing.position += palmAt - thing.TransformPoint(touchL);
                    Physics.SyncTransforms();
                    // let down onto the palm till it lies on it
                    for (int n = 0; n < 60 && !PalmHits(0.8f); n++)
                    {
                        thing.position -= P * 0.001f;
                        Physics.SyncTransforms();
                    }
                    thing.position += P * 0.001f;
                    Physics.SyncTransforms();
                }
                // (under a board the fingers lie a little apart: side by side their hinges, converging, crossed them)
                void Apart(int f)
                {
                    if (kind == GripKind.Plate) bones[f * 3].rotation = Quaternion.AngleAxis((2 - f) * 5f, P) * bones[f * 3].rotation;
                }
                for (int f = 1; f < 5; f++)
                {
                    // from wide open up to the thing; a finger that meets nothing stays loose
                    share[f] = 0.3f;
                    bool met = false;
                    Close(f, 0f);
                    Apart(f);
                    for (int n = 0; n < 10 && Hits(f); n++)
                        bones[f * 3].rotation = Quaternion.AngleAxis(-2f, hinge[f]) * bones[f * 3].rotation;
                    for (int j = 0; j < 3; j++)
                    {
                        // (no joint further than a fist's goes: closed on to a right angle each, the fingers wound up inside one another)
                        for (float a = 0f; a < Fist[j]; a += 1.5f)
                        {
                            var keep = bones[f * 3 + j].rotation;
                            bones[f * 3 + j].rotation = Quaternion.AngleAxis(1.5f, hinge[f]) * keep;
                            if (Hits(f, j, 0.85f)) { bones[f * 3 + j].rotation = keep; met = true; break; }
                        }
                    }
                    if (!met)
                    {
                        Close(f, 0.32f);
                        Apart(f);
                    }
                    share[f] = met ? 0.5f : 0.32f;
                }
            }

            bool TouchesPalm(int f)
            {
                // a fingertip tucked into the palm: under the palm's skin
                var tip = End(f * 3 + 2);
                float off = Vector3.Dot(tip - hand.position, P), fwd = Vector3.Dot(tip - hand.position, F);
                return off < palmUp + Radius[f][2] && fwd < 1.05f * palmLen;
            }

            // ---- The fingers of a closed hand lie side by side. Skin gives (Give: a couple of millimetres of one finger in
            // another is flesh pressed in); deeper, a finger is IN its neighbour — it is moved off it about the palm's
            // normal a little at a time (a turn about the palm's normal goes to the thumb's side: the index finger that way, the
            // others the other), and if that is not enough its last two joints are let out (the fingers' hinges
            // converge: bent far, the fingertips cross). Of the ring and the little finger only the little one: both moved the same
            // way, they stayed as deep in one another.
            // A finger's two outer joints let out a little — no farther than straight: past it, the finger bent backwards.
            void LetOut(int f)
            {
                Vector3 a = bones[f * 3].position, b = bones[f * 3 + 1].position, c = bones[f * 3 + 2].position;
                float middle = Mathf.Clamp(Vector3.SignedAngle(b - a, c - b, hinge[f]), 0f, 3f), last = Mathf.Clamp(Vector3.SignedAngle(c - b, End(f * 3 + 2) - c, hinge[f]), 0f, 2f);
                bones[f * 3 + 1].rotation = Quaternion.AngleAxis(-middle, hinge[f]) * bones[f * 3 + 1].rotation;
                bones[f * 3 + 2].rotation = Quaternion.AngleAxis(-last, hinge[f]) * bones[f * 3 + 2].rotation;
            }

            for (int pass = 0; pass < 14; pass++)
            {
                bool any = false;
                foreach (int f in new[] { 4, 1, 3, 2 })
                {
                    if (InFingers(f, true) < Give) continue;
                    any = true;
                    // (the middle finger stays: the one it is in goes)
                    int m = f == 3 && InFingers(3, true, 4) < Give ? 4 : f == 2 ? (InFingers(2, true, 1) < Give ? 1 : 3) : f;
                    if (pass < 6) bones[m * 3].rotation = Quaternion.AngleAxis(m == 1 ? 1.5f : -1.5f, P) * bones[m * 3].rotation;
                    else LetOut(f);
                }
                if (!any) break;
            }
            if (kind == GripKind.Plate) thumbCut = Mathf.Max(0f, InFingers(0));

            // ---- the thumb: over the fingers of a fist, or onto the thing (a flat one's is on it already)
            if (kind != GripKind.Plate)
            {
                bool fist = kind == GripKind.Wrap && share[1] > 0.72f && share[2] > 0.72f;
                // where it closes to: the middle phalanx of the index and middle fingers (a fist), else the thing's far side
                var box = Box();
                var target = fist ? Vector3.Lerp(bones[4].position, bones[7].position, 0.5f) + (End(4) - bones[4].position) * 0.5f
                                  : box.center + P * 0.03f - T * 0.01f;
                for (int j = 0; j < 3; j++) bones[j].localRotation = rest[j];

                // (the thumb's real skin: in the thing, or deeper than skin gives in a finger)
                bool ThumbHits(int from) => Hits(0, from, 0.85f) || InFingers(0) > Give;

                void Bend(int j, float degrees)
                {
                    var dir = bones[j].TransformDirection(along[j]);
                    var axis = Vector3.Cross(dir, (target - bones[j].position).normalized);
                    if (axis.sqrMagnitude > 1e-6f) bones[j].rotation = Quaternion.AngleAxis(degrees, axis.normalized) * bones[j].rotation;
                }

                Vector3 Back(int f, out Vector3 middleOf)
                {
                    var d = (bones[f * 3 + 2].position - bones[f * 3 + 1].position).normalized;
                    middleOf = (bones[f * 3 + 1].position + bones[f * 3 + 2].position) * 0.5f;
                    return -Vector3.Cross(hinge[f], d).normalized;                          // out of the back of that bone
                }

                if (thumbOut != Vector3.zero)
                {
                    // Along the top of what points ahead, its pad on the switch — or as near it as the thumb gets without being in
                    // the thing or in the index finger: a little back along it, a little round it either way, a little off it.
                    var thumbRest = new[] { bones[0].localRotation, bones[1].localRotation, bones[2].localRotation };
                    var laid = thumbRest;
                    float laidCost = float.MaxValue;
                    thumbOff = 0.1f;                                            // (until a place for it is found)
                    var pad = Surface(thumbOn + thumbOut * 0.15f, -thumbOut, out var top) ? top + thumbOut * (fitted[2] - Give * 0.5f) : thumbOn;
                    foreach (float back in new[] { 0f, 0.006f, 0.012f, 0.018f })
                        foreach (float about in new[] { 0f, 12f, -12f, 24f, -24f })
                            for (int n = 0; n < 7; n++)
                            {
                                var way = Quaternion.AngleAxis(about, turnAbout) * thumbOut;
                                if (!Surface(thumbOn - turnAbout * back + way * 0.15f, -way, out var on)) continue;
                                for (int j = 0; j < 3; j++) bones[j].localRotation = thumbRest[j];
                                var tip = on + way * (fitted[2] - Give * 0.5f + 0.0015f * n);
                                // (the last bone lies along the thing, its joint a little up off it)
                                Lay(tip, tip - turnAbout * 0.03f + way * 0.008f);
                                float cut = Mathf.Max(0f, InFingers(0) - Give) + (Hits(0, 0, 0.85f) ? 0.01f : 0f);
                                float cost = cut * 3f + (End(2) - tip).magnitude + back * 0.4f + Mathf.Abs(about) * 1e-4f + 0.0015f * n;
                                if (cost >= laidCost) continue;
                                laidCost = cost;
                                thumbCut = Mathf.Max(0f, InFingers(0));
                                thumbIn = Hits(0, 0, 0.85f);
                                thumbOff = (End(2) - pad).magnitude;    // (short of the switch, beside it or over it)
                                laid = new[] { bones[0].localRotation, bones[1].localRotation, bones[2].localRotation };
                            }
                    for (int j = 0; j < 3; j++) bones[j].localRotation = laid[j];
                }
                else if (kind == GripKind.Wrap && share[1] > 0.6f && share[2] > 0.6f)
                {
                    // A fist: the thumb over the curled fingers. Where exactly depends on what the fist holds — round a thin
                    // handle it reaches across the index finger onto the middle one (the photos of a bare fist), round a
                    // thicker one only onto the index finger, or it lies along the thing beside the index finger. Each
                    // place is tried, lifted off the fingers' backs a little at a time, and the first where the thumb's
                    // skin is neither in a finger nor in the thing is taken (their real skin is thicker than any one number:
                    // laid a fixed way off their bones, the thumb lay IN the index finger and in the handle).
                    var backIndex = Back(1, out var onIndex);
                    var backMiddle = Back(2, out var onMiddle);
                    var thumbRest = new[] { bones[0].localRotation, bones[1].localRotation, bones[2].localRotation };
                    var root0 = bones[0].position;
                    var places = new List<(Vector3 tip, Vector3 from, Vector3 lift)>
                    {
                        (onMiddle + backMiddle * (fitted[7] + fitted[2]), onIndex + backIndex * (fitted[4] + fitted[1]), (backIndex + backMiddle).normalized),
                        (onIndex + backIndex * (fitted[4] + fitted[2]), root0 + P * 0.05f + T * 0.03f, backIndex),
                        (bones[4].position + backIndex * (fitted[4] + fitted[2]) + T * 0.006f, root0 + P * 0.05f + T * 0.04f, (backIndex + T).normalized),
                    };
                    // … or along the thing, beside the index finger, its pad on the thing
                    var beside = bones[3].position + T * (fitted[3] + fitted[2] + 0.004f) + P * 0.03f;
                    if (Surface(beside + P * 0.1f, -P, out var onThing)) places.Add((onThing + P * fitted[2], root0 + P * 0.04f + T * 0.05f, (P + T).normalized));
                    float bestCut = float.MaxValue;
                    Quaternion[] bestThumb = null;
                    foreach (var (tip, from, lift) in places)
                    {
                        for (int n = 0; n < 9 && bestCut > Give * 0.5f; n++)
                        {
                            for (int j = 0; j < 3; j++) bones[j].localRotation = thumbRest[j];
                            var up = lift * (0.0015f * n);
                            Lay(tip + up, from + up);
                            float cut = Mathf.Max(InFingers(0), Hits(0, 0, 0.85f) ? 0.004f : 0f);
                            if (cut < bestCut)
                            {
                                bestCut = cut;
                                bestThumb = new[] { bones[0].localRotation, bones[1].localRotation, bones[2].localRotation };
                            }
                        }
                        if (bestCut <= Give * 0.5f) break;
                    }
                    for (int j = 0; j < 3; j++) bones[j].localRotation = bestThumb[j];
                    thumbCut = bestCut;
                }
                else if (kind == GripKind.Pinch)
                {
                    // its pad on the thing, pressing it onto the index finger's side
                    Lay(pinchTip, bones[0].position + P * 0.035f + T * 0.055f);
                }
                else if (kind == GripKind.Wrap)
                {
                    // an open grasp: on the thing, across from the fingers
                    var start = bones[0].position + P * 0.075f + T * 0.03f + F * 0.035f;
                    var to = box.center - start;
                    if (Surface(start, to, out var on))
                    {
                        var thumbRest = new[] { bones[0].localRotation, bones[1].localRotation, bones[2].localRotation };
                        for (int n = 0; n < 12; n++)
                        {
                            for (int j = 0; j < 3; j++) bones[j].localRotation = thumbRest[j];
                            var off = -to.normalized * (fitted[2] + 0.0015f * n);
                            Lay(on + off, start + off);
                            if (!Hits(0, 0, 0.85f) && InFingers(0) < Give) break;
                        }
                    }
                }
                else
                {
                    // onto the thing: out of the way first, then in joint by joint till it lies on something
                    Bend(0, -26f);
                    for (int n = 0; n < 12 && ThumbHits(0); n++) Bend(0, -2f);
                    for (int j = 0; j < 3; j++)
                    {
                        for (float a = 0f; a < ThumbMost[j] + (j == 0 ? 26f : 0f); a += 1f)
                        {
                            var keep = bones[j].rotation;
                            Bend(j, 1f);
                            if (ThumbHits(j)) { bones[j].rotation = keep; break; }
                            // (it has come as near its place as it gets: on past it, it would swing away)
                            if (Vector3.Angle(bones[j].TransformDirection(along[j]), target - bones[j].position) < 2f) break;
                        }
                    }
                }
            }

            var fingerTurns = bones.Select(b => b.localRotation).ToArray();
            // the thing in the hand
            var thingInHandTurn = Quaternion.Inverse(hand.rotation) * thing.rotation;
            var thingInHandAt = hand.InverseTransformPoint(thing.position);

            // ---- the arm: the wrist where a hand holding such a thing is, the hand turned the way that costs least (HoldRules)
            var wish = HoldRules.Of(kind, onTop, ItemCatalog.HasFace(shape));
            var wrist = eyes.TransformPoint(force != null ? HeldGripRules.WristFromEyes : wish.Wrist);
            log?.Append($"[reach {(wrist - shoulder).magnitude / (upperLen + foreLen):0.00} of the arm] ");
            var hanging = wrist + eyes.rotation * HeldGripRules.ElbowFromWrist.normalized * foreLen;
            // (in the thing's own frame: what it may be turned about in the hand)
            var spin = thing.InverseTransformDirection(turnAbout).normalized;
            // a round handle may sit in the fist turned any way about itself; a flat-sided one only a little off its face
            // … a flat thing lies on the palm turned a little either way in its own plane, a small thing any way
            bool anyWay = kind == GripKind.Wrap ? round : kind == GripKind.Palm;
            float Off(Quaternion turn)
            {
                float least = float.MaxValue;
                for (int n = 0; n < (anyWay ? 36 : 9); n++)
                    least = Mathf.Min(least, Quaternion.Angle(shown * Quaternion.AngleAxis(anyWay ? n * 10f : (n - 4) * 10f, spin), turn * thingInHandTurn));
                return least;
            }

            // the arm as the game has it behind a hand turned so (HumanRig.HandAt): its elbow
            Vector3 Elbow(Quaternion turn)
            {
                var hint = LimbIK.EaseWrist(hanging, wrist, turn * fingers0, foreLen, shoulder, Vector3.up, HeldGripRules.WristEase, HeldGripRules.ElbowRise);
                LimbIK.Solve(shoulder, upperLen, foreLen, wrist, hint, out var elbow, out _);
                return elbow;
            }

            // Every turn of the hand a wrist and a forearm have, from the straight one on: the one that costs the arm and the
            // thing least (HoldRules), then finer about it.
            LimbIK.Solve(shoulder, upperLen, foreLen, wrist, hanging, out var elbow0, out _);
            ArmRules.AtEase(shoulder, elbow0, wrist, out var easeFingers, out var easePalm);
            var best = Quaternion.identity;
            WristStrain bestStrain = default;
            float least = float.MaxValue, bestOff = 0f, bestOut = 0f;
            var at0 = (bend: 0f, side: -8f, twist: -7.5f);
            for (float step = 8f; step >= 2f; step *= 0.5f)
            {
                bool first = step == 8f;
                int bends = first ? 5 : 2, sides = first ? 3 : 2, twists = first ? 11 : 2;
                var from = at0;
                for (int i = -bends; i <= bends; i++)
                    for (int j = -sides; j <= sides; j++)
                        for (int k = -twists; k <= twists; k++)
                        {
                            var way = (bend: from.bend + i * step, side: from.side + j * step, twist: from.twist + k * step);
                            // (the thumb's side is palm × fingers: twisted about the forearm, tipped about the palm's normal, bent about the thumb's side)
                            var fore = Quaternion.AngleAxis(way.twist, easeFingers);
                            Vector3 palm = fore * easePalm, thumb = Vector3.Cross(palm, easeFingers);
                            var tipped = Quaternion.AngleAxis(way.side, Vector3.Cross(easeFingers, thumb));
                            var bent = Quaternion.AngleAxis(way.bend, Vector3.Cross(tipped * easeFingers, palm));
                            var turn = HeldGripRules.Turn(fingers0, palm0, bent * tipped * easeFingers, bent * palm);
                            var elbow = Elbow(turn);
                            var strain = ArmRules.Of(shoulder, elbow, wrist, turn * fingers0, turn * palm0);
                            float off = Off(turn), elbowOut = HoldRules.ElbowOut(shoulder, elbow, wrist, Vector3.up);
                            float cost = HoldRules.Cost(strain, elbowOut, off, wish);
                            if (cost >= least) continue;
                            (least, best, bestStrain, bestOff, bestOut, at0) = (cost, turn, strain, off, elbowOut, way);
                        }
            }

            hand.SetPositionAndRotation(wrist, best);
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = fingerTurns[i];
            thing.SetPositionAndRotation(hand.TransformPoint(thingInHandAt), best * thingInHandTurn);
            var made = new HeldGrip
            {
                Wrist = Quaternion.Inverse(anchor.rotation) * (wrist - anchor.position),
                WristTurn = Quaternion.Inverse(anchor.rotation) * best,
                Thing = anchor.InverseTransformPoint(thing.position),
                ThingTurn = Quaternion.Inverse(anchor.rotation) * thing.rotation,
                Fingers = fingerTurns,
                Kind = kind,
                Strain = bestStrain.Worst,
            };
            foreach (var c in colliders) Object.DestroyImmediate(c);
            Physics.queriesHitBackfaces = hitBehind;
            log?.Append($"{ItemCatalog.Shapes[shape].Id}: {kind}{(round ? " round" : "")}, fist {share[1]:0.00}/{share[2]:0.00}/{share[3]:0.00}/{share[4]:0.00}, wrist {bestStrain}, elbow out {bestOut:0}, thing off {bestOff:0}, cost {least:0.0}{(thumbCut > Give ? $", THUMB CUT {thumbCut * 1000f:0.0} mm" : "")}{(thumbOff > ThumbThere ? $", THUMB OFF {thumbOff * 1000f:0.0} mm" : "")}{(thumbIn ? ", THUMB IN THE THING" : "")}");
            return made;
        }

        /// <summary>How far a point is from a bone's line (from a to b).</summary>
        static float OffLine(Vector3 q, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
            return (q - (a + ab * t)).magnitude;
        }

        /// <summary>The least distance between two segments (sampled: fingers' phalanges).</summary>
        static float Near(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                var p = Vector3.Lerp(a0, a1, i / 8f);
                var ab = b1 - b0;
                float t = Mathf.Clamp01(Vector3.Dot(p - b0, ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
                best = Mathf.Min(best, (p - (b0 + ab * t)).magnitude);
            }
            return best;
        }

        /// <summary>Whether a phalanx — a capsule from a to b — meets a mesh: rays along it and across it at a few places.</summary>
        static bool CapsuleMeets(MeshCollider c, Vector3 a, Vector3 b, float r)
        {
            var axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-5f) return false;
            axis /= len;
            // along the bone, either way (a surface crossing the phalanx)
            if (c.Raycast(new Ray(a, axis), out _, len + r) || c.Raycast(new Ray(b + axis * r, -axis), out _, len + r)) return true;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(axis, u);
            for (int k = 0; k <= 4; k++)
            {
                var p = a + axis * (len * k / 4f);
                for (int n = 0; n < 8; n++)
                {
                    float ang = n * Mathf.PI / 4f;
                    var d = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                    // out from the bone's middle to its skin, and back in from the skin (either side of a thin wall)
                    if (c.Raycast(new Ray(p, d), out _, r) || c.Raycast(new Ray(p + d * r, -d), out _, r)) return true;
                }
            }
            return false;
        }
    }
}
