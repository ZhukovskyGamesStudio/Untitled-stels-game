using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>Mix of the game's sound: volumes per group, hearing distances, footsteps, music changes.</summary>
    [Serializable]
    public class AudioMix
    {
        [Header("Volumes (0..1)")]
        public float Music = 0.35f;
        [Tooltip("Music in the houses and the sewer (off = only the menu plays music).")]
        public bool LevelMusic = true;
        [Tooltip("Office hum inside, gas wind outside.")]
        public float Ambience = 0.22f;
        [Tooltip("The alarm's siren (on what raised it) and its speakers, up close: they are in the world now, heard from where they are.")]
        public float Alarm = 0.45f;
        [Tooltip("The player's own steps (and own breath and cough) against a teammate's: you know you are walking, the steps you must hear are the others' (Tools/Audio/mix_report.py: at 0.8 your walk hid a guard's steps 6 m off).")]
        public float OwnSteps = 0.55f;
        public float Ui = 0.5f;
        public float Footsteps = 0.6f;
        [Tooltip("Robot beeps, turret shots, radio.")]
        public float Robots = 0.8f;
        [Tooltip("Pickup, drop, sell.")]
        public float Items = 0.6f;
        [Tooltip("Looping sounds of robots and lasers.")]
        public float Loops = 0.3f;

        [Header("Distances (m)")]
        [Tooltip("Full volume closer than this.")]
        public float MinDistance = 1.5f;
        [Tooltip("Silent further than this (one-shots).")]
        public float MaxDistance = 24f;
        [Tooltip("Silent further than this (robot motors, laser hum).")]
        public float LoopMaxDistance = 11f;
        [Tooltip("Silent further than this (the alarm's siren and speakers).")]
        public float AlarmMaxDistance = 30f;
        [Tooltip("Share of a sound that gets through one floor slab (robots upstairs / downstairs are muffled, not loud).")]
        public float ThroughFloor = 0.12f;
        [Tooltip("Doors opening and shutting (robots work them all the time: not too loud).")]
        public float Doors = 0.35f;
        [Tooltip("On a ladder: a boot on a rung, of a footstep's volume.")]
        public float LadderFeet = 0.9f;
        [Tooltip("On a ladder: a hand closing on a rung, of a footstep's volume (soft: skin on steel).")]
        public float LadderHands = 0.5f;
        [Tooltip("On the way down a ladder the feet and hands are this much quieter (the body lowers itself onto them).")]
        public float LadderDown = 0.75f;

        [Header("Alarm and robots' lines")]
        [Tooltip("The siren under a robot's line: this share of its volume while the line lasts.")]
        [SerializeField] internal float AlarmUnderSpeech = 0.35f;
        [Tooltip("Seconds the siren takes to pass from one speaker to another nearer the player (one is heard at a time).")]
        public float SirenCrossfade = 0.6f;
        [Tooltip("Another speaker takes the siren over only when it is this many times louder where the player stands.")]
        [SerializeField] internal float SirenTakesOver = 1.2f;
        [Tooltip("A robot's line goes over another's only when it is this many times louder for the player.")]
        public float LineLouder = 1.5f;
        [Tooltip("Seconds in which no other robot repeats a phrase one has just said.")]
        public float LineRepeatGap = 2f;
        [Tooltip("Seconds a robot's line waits for its turn to speak (a little over a guard's line); later than that it is no news and is dropped.")]
        public float LineWait = 1.9f;

        [Header("Footsteps")]
        [Tooltip("Metres per step: the faster you go, the quicker the steps.")]
        public float StepLength = 1.25f;
        [Tooltip("Relative loudness of a crouched / walking / running step.")]
        [SerializeField] internal float CrouchStep = 0.3f, WalkStep = 0.65f, RunStep = 1f;
        [Tooltip("Steps in water and on the wet sewer floor (the squelch, StepSurface.Wet): this share of any other step's loudness.")]
        [SerializeField] internal float WetStep = 0.5f;
        [Tooltip("Steps on metal — the sewer's gratings, ducts, steel plates: this share of any other step's loudness (a boot on a grating rings out over everything).")]
        [SerializeField] internal float MetalStep = 0.5f;
        [Tooltip("Speed (m/s) above which steps count as running.")]
        [SerializeField] internal float RunSpeed = 5f;

        [Header("Music")]
        [Tooltip("Seconds to crossfade between tracks.")]
        public float Crossfade = 1.5f;
        [Tooltip("The exploring track is a quiet bed under the footsteps: its share of the music volume.")]
        public float ExploreMusic = 0.45f;
        [Tooltip("The chase music's share of Music: its kick and bass sit where the robots' steps are (Tools/Audio/mix_report.py, «alarm and a chase»), so it plays under them.")]
        public float ChaseMusic = 0.7f;
        [Tooltip("The soft interference deep in a thumper's field, as heard (the listener is turned down there: it never sounds past it).")]
        public float SmotherStatic = 0.05f;
        [Tooltip("The chase music keeps playing this long after the last chase / alarm.")]
        public float ChaseHold = 5f;
    }
}
