using Stealth.Audio;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The voice lines of a robot that talks its own talk (the renegade nurse) in place of the guards' «Intruder
    /// detected»: several takes for each moment (<see cref="RobotLine"/>, <see cref="RobotLineRules"/>), one picked at a
    /// time, never the same take twice in a row. Part of a <see cref="RobotSoundSet"/> (its <c>Lines</c>).
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Robot/Line Set", fileName = "RobotLines")]
    public class RobotLineSet : ScriptableObject
    {
        [Tooltip("It notices a patient.")]
        [SerializeField] internal AudioClip[] Spotted = new AudioClip[0];
        [Tooltip("It goes after one.")]
        [SerializeField] internal AudioClip[] Chase = new AudioClip[0];
        [Tooltip("It loses one.")]
        [SerializeField] internal AudioClip[] Lost = new AudioClip[0];
        [Tooltip("It has put one down.")]
        [SerializeField] internal AudioClip[] Downed = new AudioClip[0];
        [Tooltip("It takes a knocked-out player up to drag away.")]
        [SerializeField] internal AudioClip[] Dragging = new AudioClip[0];
        [Tooltip("It lets the body go (in a bed, mostly).")]
        [SerializeField] internal AudioClip[] Bedded = new AudioClip[0];
        [Tooltip("It turns on a servant robot.")]
        [SerializeField] internal AudioClip[] Foe = new AudioClip[0];
        [Tooltip("It murmurs to itself on a quiet round.")]
        [SerializeField] internal AudioClip[] Rounds = new AudioClip[0];

        [Tooltip("The pitch the lines play at (1: as recorded).")]
        [SerializeField] internal float Pitch = 1f;
        [Tooltip("Seconds between murmurs on a quiet round: a random pick between these two.")]
        [SerializeField] internal float MurmurMin = 18f, MurmurMax = 40f;
        [Tooltip("Seconds between its lines while it keeps chasing a patient or fighting a servant: a random pick between these two.")]
        [SerializeField] internal float TauntMin = 6f, TauntMax = 12f;

        /// <summary>A random wait before its next aside of this kind (<see cref="RobotLineRules.Aside"/>), seconds.</summary>
        internal float NextAside(RobotLine aside, float roll) => RobotLineRules.Heated(aside)
            ? Mathf.Lerp(TauntMin, TauntMax, roll)
            : Mathf.Lerp(MurmurMin, MurmurMax, roll);

        /// <summary>The takes of a line (empty for none).</summary>
        internal AudioClip[] Of(RobotLine line) => line switch
        {
            RobotLine.Spotted => Spotted,
            RobotLine.Chase => Chase,
            RobotLine.Lost => Lost,
            RobotLine.Downed => Downed,
            RobotLine.Dragging => Dragging,
            RobotLine.Bedded => Bedded,
            RobotLine.Foe => Foe,
            RobotLine.Rounds => Rounds,
            _ => null,
        };
    }
}
