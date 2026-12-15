using Stealth.Audio;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How a robot sounds: its motor, its voice loops and voice lines, its steps and its attack. One part of a
    /// <see cref="RobotDefinition"/>. An empty clip is silence where the robot plays it itself (motor, voice loops) and the
    /// common sound where the sound director picks one (steps, windup, strike).
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Robot/Sound Set", fileName = "RobotSounds")]
    public class RobotSoundSet : ScriptableObject
    {
        [Header("Motor")]
        [Tooltip("The motor's hum, looped on the robot; none for a robot whose voice says what it does.")]
        [SerializeField] internal AudioClip Motor;
        [SerializeField] internal float MotorPitch = 1f;
        [Tooltip("Above 0: the motor sounds only while the robot moves, full at this speed (m/s), quieter and slower below it, silent standing (the nurse's wheel). 0: it hums all the time.")]
        [SerializeField] internal float MotorFullSpeed;

        [Header("Voice loops (by what it is doing)")]
        [SerializeField] internal AudioClip Charging;
        [SerializeField] internal AudioClip Patrolling;
        [SerializeField] internal AudioClip Chasing;

        [Header("Voice lines")]
        [Tooltip("It says «Intruder detected», «Pursuing»… when it notices, chases, loses someone.")]
        [SerializeField] internal bool Speaks = true;
        [SerializeField] internal float VoicePitch = 1f;
        [Tooltip("Lines of its own in place of the guards' (the renegade nurse): several takes for each moment, and murmurs on its rounds. Empty: the guards' lines.")]
        [SerializeField] internal RobotLineSet Lines;

        [Header("Steps")]
        [Tooltip("Which family of step takes it plays (the sound bank's takes of that family and their loudness).")]
        [SerializeField] internal RobotStepSound Steps = RobotStepSound.Walker;

        [Header("Attack (empty: by the kind of attack its behaviour has)")]
        [Tooltip("Its own windup, played as it draws back for its own attack (the pitch rises with a shorter windup); a blow at a robot keeps the common sound.")]
        [SerializeField] internal AudioClip Windup;
        [Tooltip("Its own sound as its own attack lands; a blow at a robot keeps the common sound.")]
        [SerializeField] internal AudioClip Strike;
    }
}
