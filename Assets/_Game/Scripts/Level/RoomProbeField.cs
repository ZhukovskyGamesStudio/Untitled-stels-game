using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Keeps the rooms' reflection probes (<see cref="RoomProbe"/>, rules — <see cref="RoomProbes"/>) up to date: one
    /// picture at a time, near the camera, when a room's lamps changed; and their strength with the lamps every tick.
    /// Every peer, rendering only; ticked by <see cref="LightBudget"/>.
    /// </summary>
    public sealed class RoomProbeField
    {
        /// <summary>How strong the style shows the rooms' reflections (StyleGrade.Probes; 0 = none, the probes are off).</summary>
        public static float Strength
        {
            get => s_Strength;
            set
            {
                s_Strength = value;
                Shader.SetGlobalFloat(GlassFullId, value > 0f ? 1f / value : 1f); // (glass mirrors the whole of the picture: Glass.hlsl)
            }
        }
        static float s_Strength; // survives Play: no, ResetStatics puts it back through Strength
        static readonly int GlassFullId = Shader.PropertyToID("_GlassFull");

        readonly List<RoomProbes.State> m_States = new();
        readonly Dictionary<int, float> m_Lamps = new();
        RoomProbe m_Taking;
        // the house's pictures taken once, right after it is built (Prime): the order, how far it got, when it may start
        readonly List<RoomProbe> m_Queue = new();
        int m_Primed = int.MaxValue; // (nothing to take until a house is built: Restart)
        float m_PrimeAt;
        int m_PausedAt = -1, m_Taken, m_Dark;
        int m_Faces;       // the views drawn of the picture being taken (NoteFace)
        float m_BegunAt;   // when it was begun

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // the lamps' state the sums were taken at (RoomLight.StateVersion): taken again only when a lamp changed — every
        // lamp of the house was walked at every tick, burning as it did
        int m_SummedAt;
        bool m_Summed;

        /// <summary>The room whose picture is being taken (−1: none).</summary>
        public int TakingRoom => m_Taking != null ? m_Taking.Room : -1;

        void SumLamps()
        {
            if (m_Summed && m_SummedAt == RoomLight.StateVersion) return;
            m_Summed = true;
            m_SummedAt = RoomLight.StateVersion;
            m_Lamps.Clear();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Room < 0) continue;
                m_Lamps.TryGetValue(lamp.Room, out float sum);
                m_Lamps[lamp.Room] = sum + Luma(lamp.Output);
            }
        }

        /// <summary>A new house: its rooms' pictures are taken anew from <see cref="RoomProbes.PrimeAfter"/> on (<see cref="Prime"/>).</summary>
        public void Restart()
        {
            m_Queue.Clear();
            m_Primed = -1;
            PicturesShare = 0f;
            m_PrimeAt = Time.time + RoomProbes.PrimeAfter;
            m_Taking = null;
            s_TakenFor = null;
            m_PausedAt = -1;
            m_Taken = m_Dark = 0;
            RoomCulling.Paused = false;
        }

        /// <summary>The house is going (its LightBudget off): the culling must not stay paused.</summary>
        public void Stop()
        {
            if (m_Primed != int.MaxValue) RoomCulling.Paused = false;
            m_Primed = int.MaxValue;
            m_Taking = null;
        }

        /// <summary>
        /// Right after a house is built, every room's picture (a dark one's too: its glass mirrors the dark room, not the lit
        /// one next door), one probe a frame or two, all of its faces at once,
        /// nearest the camera first — while the team is still on its way up (about 2 s for a big house). Before, a probe
        /// was taken only on coming within <see cref="RoomProbes.Reach"/>, a face a frame, and running into new rooms or onto
        /// a new floor set off a chain of them.
        /// Returns whether it is still at it (the usual ticking waits).
        /// </summary>
        public bool Prime(float now, Vector3 camera)
        {
            if (m_Primed == int.MaxValue || now < m_PrimeAt) return false;
            var all = RoomProbe.All;
            if (Strength <= 0f || Stealth.Game.DevFlags.NoRoomProbes || all.Count == 0)
            {
                if (m_PausedAt >= 0) { RoomCulling.Paused = false; m_PausedAt = -1; } // (the style switched mid-way: the culling back on)
                s_TakenFor = ActiveLevel.Layout?.Seed;
                return false; // (a style without them: nothing to take)
            }
            // the house dressed in its style and merged first (VisualStyles goes on for many frames after the build:
            // a picture of the bare shell would stay until its lamps change), then every room drawn for the probes' cameras
            // — and its bounce solved, before the first of them: the solve runs off the main thread, and the rooms taken before
            // it came kept a picture without it. No picture is taken the usual way meanwhile (it would be such a one); a house
            // that is not ready in RoomProbes.ReadyWithin goes on as it is
            // (and not while the shaders read the bunker's light: the rooms would be taken without theirs)
            if (RoomLightView.Below != null && m_PausedAt < 0) return true;
            bool ready = PropBatches.Complete && (m_PausedAt >= 0 || m_Primed >= 0 || ActiveLevel.Layout == null || RoomGIField.LightReady(ActiveLevel.Layout.Seed));
            if (!ready && now < m_PrimeAt + RoomProbes.ReadyWithin) return true;
            if (m_PausedAt < 0 && !FrameBudget.Covered)
            {
                // (all six views of a room in one frame are 25–45 ms, and every room drawn meanwhile: only behind a loading
                // screen; on the drive a view a frame, the car waiting for them: PicturesReady)
                return TakeSpread(now, camera);
            }
            if (m_PausedAt < 0)
            {
                RoomCulling.Paused = true;
                m_PausedAt = Time.frameCount;
                return true;
            }
            if (Time.frameCount < m_PausedAt + 2) return true; // (the culling's next look draws them all)
            if (m_Primed < 0) Queue(camera);
            if (m_Taking != null && m_Taking.Busy) return true;
            // (a finished picture is shown near the camera only, as Tick keeps them — the atlas)
            if (m_Taking != null) m_Taking.Show(RoomProbes.Shown(RoomProbes.Away(m_Taking.Box, camera)));
            m_Taking = null;
            SumLamps();
            while (m_Primed < m_Queue.Count)
            {
                var p = m_Queue[m_Primed++];
                if (p == null) continue;
                m_Lamps.TryGetValue(p.Room, out float lamps);
                if (lamps <= 0.001f) m_Dark++;
                m_Taking = p; // (before it is taken: whose lamps light it, LightBudget.BeforeCamera)
                p.Take(lamps, now, atOnce: true);
                p.Strengthen(Strength);
                m_Taken++;
                return true;
            }
            Finish(now);
            return false;
        }

        /// <summary>Whether every room of this house has had its picture taken (or the style has none): the car arrives then (GameManager.ReportWhenLit).</summary>
        public static bool PicturesReady(int seed) => s_TakenFor == seed;
        static int? s_TakenFor;

        /// <summary>The share of the house's pictures taken so far, 0..1 (the drive's progress).</summary>
        public static float PicturesShare { get; private set; }

        /// <summary>A view of the picture being taken is drawn now (LightBudget.BeforeCamera).</summary>
        public void NoteFace() => m_Faces++;

        /// <summary>The house's probes in the order they are taken: nearest the camera first — from outside the house (the drive), nearest the hatch the team comes up by.</summary>
        void Queue(Vector3 camera)
        {
            var layout = ActiveLevel.Layout;
            var from = layout != null && (camera.y < LevelLayout.Underground || !layout.IsInside(camera)) ? layout.HatchPosition : camera;
            m_Queue.Clear();
            m_Queue.AddRange(RoomProbe.All);
            m_Queue.Sort((a, b) => a.Box.SqrDistance(from).CompareTo(b.Box.SqrDistance(from)));
            m_Primed = 0;
            m_Taking = null;
        }

        /// <summary>
        /// The same with the game going on: a view a frame, one room after another without a pause between (the engine blurs a
        /// picture over some frames after its last view, and the next room is begun meanwhile). What the picture sees is drawn
        /// for its camera alone (<see cref="RoomCulling.Lend"/>), not for the player's. Returns whether it is still at it.
        /// </summary>
        bool TakeSpread(float now, Vector3 camera)
        {
            if (m_Primed < 0) Queue(camera);
            while (m_Primed < m_Queue.Count && m_Queue[m_Primed] == null) m_Primed++;
            bool last = m_Primed >= m_Queue.Count;
            if (m_Taking != null)
            {
                if (!RoomProbes.NextMayStart(m_Faces, m_Taking.Busy, last, now - m_BegunAt)) return true;
                m_Taking = null;
                ShowNear(camera);
            }
            if (last)
            {
                Finish(now);
                return false;
            }
            var p = m_Queue[m_Primed];
            m_Primed++;
            PicturesShare = (float)m_Primed / m_Queue.Count;
            SumLamps();
            m_Lamps.TryGetValue(p.Room, out float lamps);
            if (lamps <= 0.001f) m_Dark++;
            m_Taking = p;
            m_Faces = 0;
            m_BegunAt = now;
            p.Take(lamps, now);
            p.Strengthen(Strength);
            m_Taken++;
            return true;
        }

        void Finish(float now)
        {
            m_Primed = int.MaxValue;
            RoomCulling.Paused = false;
            s_TakenFor = ActiveLevel.Layout?.Seed;
            Debug.Log($"[Probes] {m_Taken} rooms' pictures taken at load ({m_Dark} of dark rooms), {now - m_PrimeAt:0.0} s");
        }

        /// <summary>
        /// The pictures shown: the near rooms' that are drawn. Every probe the camera's frustum touches takes room in the
        /// pipeline's atlas, which grows — one long frame each time — and holds 64. At every tick, and in the frame a room
        /// comes into view (its steel would be black until the next tick).
        /// </summary>
        public void ShowNear(Vector3 camera)
        {
            bool any = Strength > 0f && !Stealth.Game.DevFlags.NoRoomProbes;
            foreach (var p in RoomProbe.All)
                p.Show(any && p.Taken && RoomCulling.Shows(p.Room) && RoomProbes.Shown(RoomProbes.Away(p.Box, camera), p.Shown));
        }

        public void Tick(float now, Vector3 camera)
        {
            var all = RoomProbe.All;
            if (Strength <= 0f || Stealth.Game.DevFlags.NoRoomProbes)
            {
                foreach (var p in all) p.Show(false);
                return;
            }
            ShowNear(camera);
            SumLamps();
            m_States.Clear();
            foreach (var p in all)
            {
                m_Lamps.TryGetValue(p.Room, out float lamps);
                bool taken = p.Taken;
                float distance = Mathf.Sqrt(p.Box.SqrDistance(camera));
                if (taken)
                {
                    p.Strengthen(Strength * RoomProbes.Share(lamps, p.LampsThen));
                }
                m_States.Add(new RoomProbes.State
                {
                    Distance = distance,
                    Taken = taken,
                    Stale = taken && RoomProbes.Stale(lamps, p.LampsThen),
                    Age = now - p.TakenAt,
                });
            }
            if (m_Primed != int.MaxValue) return; // (the whole house is being taken: Prime chooses)
            if (m_Taking != null && m_Taking.Busy) RoomCulling.Watch(m_Taking.Room, now); // (drawn until its last face is taken)
            if (m_Taking != null && m_Taking.Busy) { if (Debug.isDebugBuild) FrameEvents.Add("probe face"); return; }
            m_Taking = null;
            // (outside the house no new pictures: its rooms' reflections are not seen from the street, and a picture
            // there was a 50–70 ms frame — 2026-12-01, a playtest's long frames outside)
            var layout = ActiveLevel.Layout;
            if (layout != null && !layout.IsInside(camera)) return;
            int next = RoomProbes.Next(m_States);
            if (next < 0) return;
            // (a room the camera does not see is not drawn, for the probe neither: its things are put back first, or the
            // picture is of bare walls until its lamps change again — the rooms over and under the eye, 2026-12-17)
            RoomCulling.Watch(all[next].Room, now);
            if (!RoomCulling.Shows(all[next].Room)) return;
            m_Taking = all[next];
            m_Lamps.TryGetValue(m_Taking.Room, out float burning);
            m_Taking.Take(burning, now);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Strength = default;
            s_TakenFor = null;
            PicturesShare = 0f;
        }
    }
}
