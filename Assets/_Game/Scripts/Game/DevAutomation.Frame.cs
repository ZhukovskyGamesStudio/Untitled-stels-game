using System.Collections;
using System.Linq;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "frame" (2026-12-01, a frame capture with RenderDoc: Tools/renderdoc_frame.py): stands in the bench's
        /// first room (the biggest of the ground floor, lamps on) looking at its far corner and holds still for two minutes,
        /// after "frame: ready" — the capture tool takes its frame then. Rendering only.
        /// </summary>
        IEnumerator FrameScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.RequestCheat(Cheat.Invulnerable, true);
            Me.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(10f); // (the entry banner, the house's pictures taken at load)
            var l = ActiveLevel.Layout;
            var room = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log("frame: no room"); yield break; }
            var b = room.Bounds;
            LookFrom(room.Center, new Vector3(b.xMax - 0.5f, room.Center.y + 1.2f, b.yMax - 0.5f));
            yield return new WaitForSeconds(4f);
            yield return Shot("frame"); // (the picture, to compare two builds or settings pixel by pixel)
            Log($"frame: ready — room {room.Id} {room.Type}, {Screen.width}x{Screen.height}");
            yield return new WaitForSeconds(120f);
        }
    }
}
