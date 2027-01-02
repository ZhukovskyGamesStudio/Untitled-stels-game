using UnityEngine;

namespace Stealth.Game
{
    /// <summary>What Linus's face says.</summary>
    public enum MuleMood : byte { Calm, Glad, Scared, Asleep }

    /// <summary>The shapes of his eyelids (Tools/Blender/linus/build.py, the mesh "Lids"), each 0…1.</summary>
    public readonly struct MuleLids
    {
        public readonly float Half, Shut, Smile, Wide;

        /// <param name="shut">How far the lids are shut: 0 open … 1 closed. Half way down they stand out round the ball (the shape "Half"): a straight line from open to shut would go through it.</param>
        /// <param name="smile">The lower lids raised, as far as the eyes are open.</param>
        /// <param name="wide">The eyes wide, as far as they are open.</param>
        public MuleLids(float shut, float smile, float wide)
        {
            shut = Mathf.Clamp01(shut);
            float open = 1f - shut;
            Half = 2f * Mathf.Min(shut, open);
            Shut = Mathf.Max(0f, 2f * shut - 1f);
            Smile = Mathf.Clamp01(smile) * open;
            Wide = Mathf.Clamp01(wide) * open;
        }
    }

    /// <summary>
    /// The life of Linus's face between his takes (pure: the time and the chance come in): he blinks, at times twice; his
    /// eyes go to whoever he looks at and otherwise wander, in quick jumps with a rest between; now and then an ear flicks;
    /// sat with a friend he shuts his eyes slowly and opens them again, as a cat that trusts you does; petted he half
    /// shuts them, scared they are wide and his ears lie back, asleep they stay shut.
    /// </summary>
    public sealed class MuleFace
    {
        /// <summary>A blink, and the slow one for a friend, seconds from open to open.</summary>
        public const float BlinkTime = 0.2f, SlowBlinkTime = 1.5f;
        /// <summary>An ear's flick, seconds there and back; how far it turns, degrees.</summary>
        public const float FlickTime = 0.28f, FlickTurn = 26f;
        /// <summary>Scared, his ears lie back this far, degrees.</summary>
        public const float EarsLaidBack = 30f;
        /// <summary>How far shut his eyes are while he is petted.</summary>
        public const float GladShut = 0.55f;
        /// <summary>How fast his eyes jump, degrees a second.</summary>
        const float EyeSpeed = 320f;
        /// <summary>How fast a mood comes over his face, shares a second.</summary>
        const float MoodSpeed = 5f;

        /// <summary>The lids now.</summary>
        public MuleLids Lids { get; private set; }
        /// <summary>Where his eyes are turned in his head, degrees: x to his right, y up.</summary>
        public Vector2 Eyes { get; private set; }
        /// <summary>His ears' flick, degrees: x the left one, y the right.</summary>
        public Vector2 Flick { get; private set; }
        /// <summary>How far both ears are laid back, degrees.</summary>
        public float EarsBack { get; private set; }

        readonly System.Random m_Random;
        float m_Shut, m_Smile, m_Wide;
        float m_Blink = float.MaxValue, m_BlinkLength = BlinkTime, m_ToBlink, m_ToSlowBlink, m_ToGlance, m_ToFlick, m_FlickAt = float.MaxValue;
        bool m_Again, m_FlicksRight;
        Vector2 m_Glance;

        public MuleFace(System.Random random, MuleSettings s)
        {
            m_Random = random;
            m_ToBlink = Between(s.BlinkEvery);
            m_ToSlowBlink = Between(s.SlowBlinkEvery);
            m_ToFlick = Between(s.FlickEvery);
        }

        /// <summary>Some time passes.</summary>
        /// <param name="look">Where whoever he looks at is from straight ahead of his head, degrees (x to his right, y up); null: no one in his sight.</param>
        /// <param name="friend">He sits with a player near: the slow blink is for them.</param>
        public void Step(float dt, MuleMood mood, Vector2? look, bool friend, MuleSettings s)
        {
            m_Shut = Mathf.MoveTowards(m_Shut, mood == MuleMood.Asleep ? 1f : mood == MuleMood.Glad ? GladShut : 0f, MoodSpeed * dt);
            m_Smile = Mathf.MoveTowards(m_Smile, mood == MuleMood.Glad ? 1f : 0f, MoodSpeed * dt);
            m_Wide = Mathf.MoveTowards(m_Wide, mood == MuleMood.Scared ? 1f : 0f, MoodSpeed * dt);
            EarsBack = EarsLaidBack * m_Wide;
            Lids = new MuleLids(Mathf.Max(m_Shut, Blinked(dt, mood, friend, s)), m_Smile, m_Wide);
            Eyes = Vector2.MoveTowards(Eyes, Aim(dt, mood, look, s), EyeSpeed * dt);
            Flick = Flicked(dt, mood, s);
        }

        /// <summary>How far a blink going on has shut his eyes (none by itself in his sleep or under a hand).</summary>
        float Blinked(float dt, MuleMood mood, bool friend, MuleSettings s)
        {
            if (m_Blink < m_BlinkLength)
            {
                m_Blink += dt;
                if (m_Blink >= m_BlinkLength && m_Again)
                {
                    m_Again = false;
                    m_Blink = 0f;
                }
                return BlinkShut(m_Blink / m_BlinkLength);
            }
            if (mood is MuleMood.Asleep or MuleMood.Glad) return 0f;
            m_ToBlink -= dt;
            if (friend && mood == MuleMood.Calm) m_ToSlowBlink -= dt;
            bool slow = m_ToSlowBlink <= 0f;
            if (!slow && m_ToBlink > 0f) return 0f;
            m_Blink = 0f;
            m_BlinkLength = slow ? SlowBlinkTime : BlinkTime;
            m_Again = !slow && m_Random.NextDouble() < 0.2;
            m_ToBlink = Between(s.BlinkEvery);
            if (slow) m_ToSlowBlink = Between(s.SlowBlinkEvery);
            return 0f;
        }

        /// <summary>How far shut the lids are at a share of a blink: down quickly, shut for a moment, up slower.</summary>
        public static float BlinkShut(float u) =>
            u <= 0f || u >= 1f ? 0f : u < 0.3f ? Mathf.SmoothStep(0f, 1f, u / 0.3f) : u < 0.45f ? 1f : Mathf.SmoothStep(1f, 0f, (u - 0.45f) / 0.55f);

        /// <summary>Where his eyes go: to whoever he looks at, a little to one side and another; to no one, about.</summary>
        Vector2 Aim(float dt, MuleMood mood, Vector2? look, MuleSettings s)
        {
            if (mood is MuleMood.Asleep or MuleMood.Glad) return Vector2.zero;
            m_ToGlance -= dt;
            if (m_ToGlance <= 0f)
            {
                m_ToGlance = Between(s.GlanceEvery);
                m_Glance = new Vector2(2f * (float)m_Random.NextDouble() - 1f, 2f * (float)m_Random.NextDouble() - 1f);
            }
            var at = look is Vector2 l ? l + m_Glance * 1.5f : Vector2.Scale(m_Glance, s.EyeTurn) * 0.7f;
            return new Vector2(Mathf.Clamp(at.x, -s.EyeTurn.x, s.EyeTurn.x), Mathf.Clamp(at.y, -s.EyeTurn.y, s.EyeTurn.y));
        }

        /// <summary>One ear or the other flicks now and then (in his sleep too).</summary>
        Vector2 Flicked(float dt, MuleMood mood, MuleSettings s)
        {
            if (m_FlickAt < FlickTime) m_FlickAt += dt;
            else if (mood is MuleMood.Calm or MuleMood.Asleep && (m_ToFlick -= dt) <= 0f)
            {
                m_ToFlick = Between(s.FlickEvery);
                m_FlickAt = 0f;
                m_FlicksRight = m_Random.NextDouble() < 0.5;
            }
            float u = Mathf.Clamp01(m_FlickAt / FlickTime);
            float turn = FlickTurn * (u < 0.3f ? Mathf.SmoothStep(0f, 1f, u / 0.3f) : Mathf.SmoothStep(1f, 0f, (u - 0.3f) / 0.7f));
            return m_FlicksRight ? new Vector2(0f, turn) : new Vector2(turn, 0f);
        }

        float Between(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)m_Random.NextDouble());

        /// <summary>His mood for what he does (pure): asleep curled up, glad under a hand, scared as he bolts from an alarm.</summary>
        public static MuleMood MoodOf(BotMode mode, BotMotion motion, bool petted) =>
            motion == BotMotion.Curled ? MuleMood.Asleep : petted ? MuleMood.Glad : mode == BotMode.Hiding ? MuleMood.Scared : MuleMood.Calm;
    }
}
