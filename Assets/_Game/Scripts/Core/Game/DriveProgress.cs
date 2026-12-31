using System;

namespace Stealth.Game
{
    /// <summary>What is being done for the next house on the drive, on this peer, in order.</summary>
    public enum DriveStage
    {
        /// <summary>The house is being laid out; a client also waits for the server, which builds first.</summary>
        Waiting,
        Building,
        Light,
        /// <summary>Its rooms' reflections are taken.</summary>
        Pictures,
        /// <summary>All is done here: the others are still at it.</summary>
        Peers,
        /// <summary>Everyone has the house: the car comes to its stop.</summary>
        Arriving,
    }

    /// <summary>
    /// How far the drive to the next house is, 0..1 (pure, unit tested): where the car stands on its way on the map of the car's
    /// screens. It follows what is done of the loading; the end comes with the real car's stop. It never goes back.
    /// </summary>
    public static class DriveProgress
    {
        /// <summary>The share of the way at each stage's beginning (play logs of December 2026: a hospital is built in 22 s, lit in 8, its reflections taken in 16).</summary>
        static readonly float[] s_From = { 0f, 0.4f, 0.55f, 0.7f, 0.9f, 0.95f };

        /// <summary>The seconds usually spent in a stage that cannot tell how much of it is done.</summary>
        const float WaitingUsual = 20f, LightUsual = 8f, PeersUsual = 10f;

        /// <summary>
        /// The share reached in a stage: <paramref name="done"/> of it done, or below 0 where all that is known are the
        /// <paramref name="seconds"/> in it. The server does not wait (<paramref name="server"/>): its building begins almost at once.
        /// </summary>
        public static float Reached(DriveStage stage, float done, float seconds, bool server)
        {
            if (stage == DriveStage.Arriving) return s_From[(int)stage];
            float from = s_From[(int)stage], to = s_From[(int)stage + 1];
            if (server && stage == DriveStage.Waiting) to = ServerBuilds;
            if (server && stage == DriveStage.Building) from = ServerBuilds;
            if (done < 0f) done = LoadingSteps.Creep(seconds, stage switch { DriveStage.Waiting => WaitingUsual, DriveStage.Peers => PeersUsual, _ => LightUsual });
            return from + (to - from) * Math.Clamp(done, 0f, 1f);
        }

        const float ServerBuilds = 0.03f;

        /// <summary>The share shown on the way to the stop: from the one shown when the stop became known, all of it at the stop.</summary>
        public static float Arriving(float shown, double knownAt, double now, double arriveAt)
        {
            double all = arriveAt - knownAt;
            float k = all <= 0.0 ? 1f : (float)Math.Clamp((now - knownAt) / all, 0.0, 1.0);
            return shown + (1f - shown) * k;
        }
    }
}
