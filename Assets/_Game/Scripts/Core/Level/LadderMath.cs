using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The ladder's rules (pure, tested): when a body gets on, how it moves, when it gets off.</summary>
    public static class LadderMath
    {
        /// <summary>
        /// In the shaft: at the ladder (<see cref="InZone"/>) or over its hole in the floor (not the rim around it), so a lid
        /// closing would come down on the body.
        /// </summary>
        public static bool InShaft(Vector3 feet, Vector3 column, Vector3 shaft, float shaftHalf, float bottom, float top) =>
            InZone(feet, column, shaft, shaftHalf, bottom, top) ||
            Mathf.Abs(feet.y - shaft.y) < 0.45f && Mathf.Max(Mathf.Abs(feet.x - shaft.x), Mathf.Abs(feet.z - shaft.z)) < shaftHalf;

        /// <summary>
        /// Two players pass through each other when either is at a ladder: on it, in its shaft or at its hole's rim. The
        /// ladder holds every climber on one column, and a body on it or one resting over the hole blocked the next one in
        /// (play of 2026-12-06); everywhere else players stay solid to each other.
        /// </summary>
        public static bool PassThrough(bool aAtLadder, bool bAtLadder) => aAtLadder || bAtLadder;

        /// <summary>How far from the rungs' column a body takes hold, metres.</summary>
        public const float Reach = 0.5f;
        /// <summary>From the column a climber is held on to the rungs, metres (the basement's and the exit passage's ladders alike).</summary>
        public const float ColumnToRungs = 0.4f;
        /// <summary>
        /// The rungs start this far under where a climber's feet stand at the ladder's foot, metres (the models: the first
        /// rung 0.3 m over the walkway, the foot of the climb 5 cm over it — Tools/Blender/sewer.py, Basement.ClimbPath).
        /// </summary>
        public const float RungZeroUnder = 0.05f;
        /// <summary>Climbing speed, metres a second (8 m of shaft in about 3 s).</summary>
        public const float Speed = 2.6f;

        /// <summary>
        /// At the ladder: within reach of the rungs' column, or anywhere in the shaft's well (1.5 m square: the rungs are an
        /// arm away from every spot in it — a body that fell in by a corner used to miss the 0.5 m round the column and drop
        /// to the bottom), between the ladder's ends.
        /// </summary>
        public static bool InZone(Vector3 feet, Vector3 column, Vector3 shaft, float shaftHalf, float bottom, float top)
        {
            if (feet.y <= bottom - 0.3f || feet.y >= top + 0.3f) return false;
            if (new Vector2(feet.x - column.x, feet.z - column.z).magnitude < Reach) return true;
            return Mathf.Max(Mathf.Abs(feet.x - shaft.x), Mathf.Abs(feet.z - shaft.z)) < shaftHalf;
        }

        /// <summary>A body caught in the air this far over the ladder's foot fell in from above (lower: it jumped at the ladder from the floor), metres.</summary>
        public const float FellFrom = 1.5f;

        /// <summary>
        /// Gets on: at the ladder and walking at it (any keys: <paramref name="wish"/> is the walk asked for, flat) down in
        /// the shaft, or in the air there (fell in, jumped at it). Up on the lobby's floor walking past never takes hold
        /// (it used to grab and put the walker at the top's exit, again and again): from above see <see cref="GetsOnFromAbove"/>.
        /// </summary>
        public static bool GetsOn(bool inZone, Vector3 wish, Vector3 ladderFacing, bool grounded, float y, float top)
        {
            if (!inZone || y >= top - 0.5f) return false;
            if (!grounded) return true;
            wish.y = 0f;
            return wish.sqrMagnitude > 0.01f && Vector3.Dot(wish.normalized, ladderFacing) > 0.3f;
        }

        /// <summary>
        /// W's way on the ladder (1 up, −1 down): where the player looks — up the shaft, W climbs; down it, W goes down
        /// (S always the other way). Looking about level changes nothing: it stays <paramref name="was"/> (on getting on:
        /// up from below, down from above). <paramref name="pitch"/>: the look's pitch, degrees, positive down.
        /// </summary>
        public static float LookWay(float pitch, float was) => pitch < -LevelLook ? 1f : pitch > LevelLook ? -1f : was;

        /// <summary>A look within this of level says nothing of up or down, degrees.</summary>
        public const float LevelLook = 8f;

        /// <summary>How far round the hole's edge a body on the floor still counts as at it (its rim), metres.</summary>
        public const float HoleRim = 0.4f;

        /// <summary>A body at <paramref name="feet"/> stands at the shaft's hole: over it or on its rim, at the floor's height.</summary>
        public static bool AtHole(Vector3 feet, Vector3 shaft, float shaftHalf) =>
            Mathf.Abs(feet.y - shaft.y) < 0.45f && Mathf.Max(Mathf.Abs(feet.x - shaft.x), Mathf.Abs(feet.z - shaft.z)) < shaftHalf + HoleRim;

        /// <summary>
        /// Gets on from above: the feet are out over the open hole itself (the body would fall): the ladder holds it there.
        /// Nothing reaches for a body beside the hole — standing at its edge, walking along it or towards it does nothing
        /// (it used to take hold from the rim and carry the body to the rungs: the shaft sucked passers-by in).
        /// </summary>
        public static bool GetsOnFromAbove(Vector3 feet, Vector3 shaft, float shaftHalf, bool lidOpen)
        {
            if (!lidOpen || Mathf.Abs(feet.y - shaft.y) >= 0.45f) return false;
            return Mathf.Max(Mathf.Abs(feet.x - shaft.x), Mathf.Abs(feet.z - shaft.z)) < shaftHalf - OverHole;
        }

        /// <summary>How far in from the hole's edge the feet are over the hole (a body's middle past the edge by this), metres.</summary>
        public const float OverHole = 0.08f;

        /// <summary>The climb of one frame: up or down with W/S, drawn to the column.</summary>
        public static Vector3 Step(Vector3 feet, Vector3 column, float forward, float dt)
        {
            var pull = new Vector3(column.x - feet.x, 0f, column.z - feet.z) * Mathf.Min(1f, dt * 3f); // (gently: the body is not snatched to the rungs)
            return pull + Vector3.up * (Mathf.Clamp(forward, -1f, 1f) * Speed * dt);
        }


        /// <summary>Off at the top: high enough and the lid open (it steps onto the floor).</summary>
        public static bool OffAtTop(float y, float top, bool lidOpen) => lidOpen && y >= top - 0.35f;

        /// <summary>How high over the lobby's floor the feet rise before stepping off the top, metres (over the rim and the lid's frame).</summary>
        public const float OverRim = 0.25f;
        /// <summary>How fast one steps off the top of the ladder onto the floor, metres a second.</summary>
        public const float StepOffSpeed = 1.8f;

        /// <summary>
        /// Climbing out at the top, one frame: straight up until the feet are <see cref="OverRim"/> over the floor, never
        /// across (it used to carry the climber sideways onto a spot beside the shaft). Zero once up: the climber stands on
        /// the top of the ladder and steps off it himself (<see cref="StepOff"/>).
        /// </summary>
        public static Vector3 ClimbOut(Vector3 feet, float floorY, float dt)
        {
            float rise = floorY + OverRim - feet.y;
            return rise > 0.005f ? Vector3.up * Mathf.Min(rise, Speed * dt) : Vector3.zero;
        }

        /// <summary>
        /// Standing on the top of the ladder, one frame: the walk the player asks for (flat, at a step's pace), the height held.
        /// A ladder with floor on one side only (a fire ladder up a facade: <paramref name="floor"/>, unit, towards it; zero:
        /// floor all round the hole) steps off only that way — sideways or back is open air a storey or more up.
        /// </summary>
        public static Vector3 StepOff(Vector3 wish, float dt, Vector3 floor = default)
        {
            wish.y = 0f;
            if (floor != Vector3.zero) wish = floor * Mathf.Max(0f, Vector3.Dot(wish, floor));
            return Vector3.ClampMagnitude(wish, 1f) * (StepOffSpeed * dt);
        }

        /// <summary>
        /// Standing on the top of the ladder: keep standing there (anywhere over the hole: half a metre from the rungs
        /// it used to let go — short of the floor on every side, so a step towards a wall dropped the climber back in), off
        /// onto the floor (the body is over the floor beside the hole: walk on), or let go back into the shaft (Jump: the
        /// ladder catches the fall).
        /// </summary>
        public enum TopState { Standing, OnFloor, LetGo }

        public static TopState AtTop(Vector3 feet, Vector3 shaft, float shaftHalf, bool jump)
        {
            float off = Mathf.Max(Mathf.Abs(feet.x - shaft.x), Mathf.Abs(feet.z - shaft.z));
            if (off > shaftHalf + 0.05f) return TopState.OnFloor;
            return jump ? TopState.LetGo : TopState.Standing;
        }

        /// <summary>Off at the bottom: going down and standing on the floor.</summary>
        public static bool OffAtBottom(float forward, bool grounded, float y, float bottom) => forward < -0.1f && grounded && y < bottom + 0.3f;
    }
}
