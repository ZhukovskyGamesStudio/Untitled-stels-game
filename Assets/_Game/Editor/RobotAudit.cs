using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static System.Net.WebUtility;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Every robot, device and trap the game has, read from what the game itself uses (the session's robot prefabs, their
    /// configs or definitions, the roster, the sound bank, the strings): a row each — name, what it does, how it sees and
    /// hears, a picture of its model, its steps, how dangerous it is, its faction, and whether it is made of parts
    /// (Docs/RobotComposition.md). Writes Logs/robots/index.html and audit.md with a picture a robot (&lt;Kind&gt;.png).
    /// Menu Stealth → Robot Audit, or double-click Tools/robot_audit.bat (TILE=320).
    /// </summary>
    public static class RobotAudit
    {
        const string SessionPath = "Assets/_Game/Prefabs/Network/Session.prefab";

        sealed class Row
        {
            public RobotKind? Kind;
            public string Id, NameEn, NameRu, Type, Pipeline, Does, Sees, Hears, Steps, Zone, Danger, Faction;
        }

        [MenuItem("Stealth/Robot Audit")]
        public static void Run()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "robots");
            Directory.CreateDirectory(dir);
            string env = System.Environment.GetEnvironmentVariable("TILE");
            int tile = string.IsNullOrEmpty(env) ? 320 : int.Parse(env);

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = AssetDatabase.LoadAssetAtPath<GameObject>(SessionPath).GetComponent<GameManager>();
            var bank = AssetDatabase.FindAssets("t:SoundBank").Select(g => AssetDatabase.LoadAssetAtPath<SoundBank>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
            var roster = GameConfig.Load().Level.Security.Roster;
            var stage = new Stage(tile);
            var rows = new List<Row>();
            // one row; a broken prefab is logged and the rest still go into the table
            void Add(string what, System.Func<GameObject> place, System.Func<GameObject, Row> describe)
            {
                GameObject go = null;
                try
                {
                    go = place();
                    var row = describe(go);
                    stage.Shoot(go, Path.Combine(dir, row.Id + ".png"));
                    rows.Add(row);
                }
                catch (System.Exception e) { Debug.LogError($"[RobotAudit] {what}: {e}"); }
                finally { if (go != null) Object.DestroyImmediate(go); }
            }
            try
            {
                foreach (var kind in RobotRoster.Kinds)
                {
                    var prefab = game.RobotPrefabs[(int)kind];
                    if (prefab == null) { Debug.LogWarning($"[RobotAudit] {kind}: no prefab"); continue; }
                    Add(kind.ToString(), () => AttackShots.PlaceRobotPrefab(prefab), go => Describe(kind, go, prefab, bank, roster));
                }
                if (game.LaserPrefab != null) Add("LaserGate", () => Object.Instantiate(game.LaserPrefab), Laser);
            }
            finally { stage.Dispose(); }
            File.WriteAllText(Path.Combine(dir, "index.html"), Html(rows), Encoding.UTF8);
            File.WriteAllText(Path.Combine(dir, "audit.md"), Markdown(rows), Encoding.UTF8);
            Debug.Log($"[RobotAudit] {rows.Count} rows → {dir}");
        }

        public static void Batch()
        {
            try { Run(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------------ rows

        static Row Describe(RobotKind kind, GameObject go, GameObject prefab, SoundBank bank, RosterSettings roster)
        {
            var d = go.GetComponent<Detector>();
            var row = new Row
            {
                Kind = kind,
                Id = kind.ToString(),
                NameEn = Loc.T(RobotInfo.NameKey(kind), Language.En),
                NameRu = Loc.T(RobotInfo.NameKey(kind), Language.Ru),
                Pipeline = MadeOfParts.Is(prefab) ? "parts" : "one prefab",
                Faction = d.Faction.ToString(),
                Zone = RobotRoster.ZoneOf(kind).ToString(),
            };
            string senses = Loc.Has(RobotInfo.Key(kind) + ".senses") ? Loc.T(RobotInfo.Key(kind) + ".senses", Language.En) : "";
            var legs = go.GetComponentInChildren<ProceduralLegs>(true);
            var takes = go.GetComponentInChildren<RobotTakes>(true);
            int legCount = legs != null ? legs.Legs.Length : takes != null ? takes.Legs.Length : 0;
            string appears = Appears(kind, roster);
            if (d is RobotController rc)
            {
                var s = rc.Senses;
                var t = rc.Traits;
                row.Type = "robot";
                row.Does = Join(Moves(t, legCount, rc.Tripod != null), Rounds(t), RoleOf(t.Role), t.MovesLoot ? "takes loot to the storage" : null,
                    t.CarriesPlayers ? "drags a knocked-out player away" : null,
                    t.CanAttack ? AttackOf(t.Attack) : "harmless", Alarms(d.Faction, s, t));
                row.Sees = Join(s.HasEyes ? $"eyes {s.ViewDistance:0.#} m, {s.ViewAngle:0}°" : "blind",
                    s.LidarRange > 0f ? $"floor lidar {s.LidarRange:0.#} m at {s.LidarHeight:0.##} m" : null);
                row.Hears = Join(s.HearingMultiplier > 0f ? $"hears ×{s.HearingMultiplier:0.#} a noise's radius (sure ×{s.HearingSpeed:0.##})" : "deaf",
                    s.SeismicRange > 0f ? $"feels steps through the floor {s.SeismicRange:0.#} m" : null);
                var family = rc.Sounds != null ? rc.Sounds.Steps : AudioRules.StepOf(kind);
                string how = legCount > 0 ? $"each foot ({legCount} legs)" : t.CanUseStairs && t.HoverHeight <= 0f ? "on a timer by its speed" : null;
                row.Steps = Join(how != null ? $"{how}: {StepClips(bank, family)}" : "no steps", Loops(go));
                row.Danger = Join(t.CanAttack ? $"{t.Attack} ({t.Windup:0.##} s windup, {t.AttackRange:0.#} m)" : "no attack", appears);
            }
            else
            {
                row.Type = RobotRoster.IsDevice(kind) ? "device" : "robot off the navmesh";
                (row.Does, row.Sees, row.Hears) = DeviceSenses(d);
                row.Steps = Join(legCount > 0 ? $"each foot ({legCount} legs): {StepClips(bank, AudioRules.StepOf(kind))}" : "no steps", Loops(go));
                row.Danger = Join(DeviceHarm(d), appears);
            }
            if (senses.Length > 0) row.Does += $" — <i>{HtmlEncode(senses)}</i>";
            return row;
        }

        static Row Laser(GameObject go)
        {
            var gate = go.GetComponent<LaserGate>();
            var p = gate.Profile;
            return new Row
            {
                Id = "LaserGate", NameEn = "Laser gate", NameRu = "Лазерные ворота", // loc-ok: a tool's table, not the game's text
                Type = "trap", Pipeline = "one prefab",
                Does = Join("beams across a doorway, on and off", p != null ? $"{p.OnTime:0.#} s on / {p.OffTime:0.#} s off" : null, "touching a beam is an alarm"),
                Sees = "its beams only", Hears = "deaf", Steps = Join("no steps", Loops(go)),
                Zone = "—", Danger = Join("no attack: an alarm", "the house's robots search that floor"),
                Faction = "—",
            };
        }

        static (string does, string sees, string hears) DeviceSenses(Detector d)
        {
            bool hasMic = d.ProfileBase is DeviceProfile dp && dp.Hearing > 0f;
            string mic = hasMic ? $"a microphone: {((DeviceProfile)d.ProfileBase).Hearing:0.##} of a talking player's radius (voice chat, not steps)" : "deaf";
            switch (d)
            {
                case SecurityCamera c:
                    var cp = c.Profile;
                    return ("hangs on a wall, sweeps the room, raises the alarm", cp != null ? $"camera {cp.ViewDistance:0.#} m, {cp.ViewAngle:0}°, sweeps {cp.SweepAngle:0}°" : "camera", mic);
                case SentryTurret tu:
                    var tp = tu.Profile;
                    return ("stands, sweeps, locks on and shoots", tp != null ? $"{tp.Range:0.#} m, {tp.ViewAngle:0}°, sweeps {tp.SweepAngle:0}°" : "eyes", mic);
                case SpiderBot sp:
                    return ("webs its room like a maze; when a strand is touched it runs over the walls to that player and leaps", "blind: feels its web", mic);
                case CeilingVacuum v:
                    var vp = v.Profile;
                    return ("rides the ceiling, sweeps the floor with a laser fan; any touch is an alarm", vp != null ? $"laser fan, {vp.HalfLength * 2f:0.#} m line" : "laser fan", mic);
                case LidarScanner l:
                    var lp = l.Profile;
                    return ("a floor pole spinning a laser line", lp != null ? $"beam {lp.Range:0.#} m at {lp.BeamHeight:0.##} m" : "beam", mic);
                case MotionSensor m:
                    var mp = m.Profile;
                    return ("hangs mid-ceiling; four heads turn to motion, a full meter scans 1.5 s: a player is an alarm, a robot all clear", mp != null ? $"motion {mp.Range:0.#} m, {mp.ViewDown:0}° down, faster than {mp.SpeedThreshold:0.##} m/s" : "motion", mic);
                case LiveFloor lf:
                    var fp = lf.Profile;
                    return ("a room's floor that goes on and off by a beat: standing on it while it is on is an alarm", fp != null ? $"touch, on {fp.Beat.On:0.#} s, off {fp.Beat.Off:0.#} s" : "touch", mic);
                case LureRelay r:
                    var rp = r.Profile;
                    return ("calls for help in a player's own recorded voice", "none",
                        Join(rp != null ? $"remembers the team's speech, calls within {rp.Earshot:0} m" : "remembers the team's speech", hasMic ? mic : null));
                default:
                    return (d.GetType().Name, "?", mic);
            }
        }

        static string DeviceHarm(Detector d) => d switch
        {
            SentryTurret => "shoots",
            SpiderBot => "leaps and cocoons",
            _ => "no attack: an alarm",
        };

        /// <summary>How it takes part in alarms, as RobotBrain.Act and Answers decide: the harmless, those with AlarmOnDetect (guards,
        /// gunners, the drone) and a robot out of charges raise one; other fighters radio for backup; a robot that only hears does not answer.</summary>
        static string Alarms(Faction faction, RobotSenses s, RobotTraits t)
        {
            if (faction != Faction.Servant) return "on its own: no alarms, answers none";
            bool senses = s.HasEyes || s.HearingMultiplier > 0f || s.SeismicRange > 0f || s.LidarRange > 0f;
            string raises = !senses ? "senses nobody: never reports"
                : !t.CanAttack || t.AlarmOnDetect || t.AttacksPerCharge > 0 ? "raises alarms" : "radios nearby robots for backup";
            return raises + (t.HeardOnly > 0f ? ", answers no alarms" : ", answers alarms");
        }

        static string Moves(RobotTraits t, int legs, bool tripod) =>
            (t.HoverHeight > 0f ? "flies" : tripod ? "props itself between the floor, the walls and the ceiling on three legs" : legs > 0 ? $"walks on {legs} legs" : "glides on its base (no walking legs)")
            + (t.CanUseStairs ? ", takes stairs" : ", keeps to its floor");

        static string Rounds(RobotTraits t) => t.HeardOnly > 0f ? $"stands still; moves {t.HeardOnly:0.#} s after each noise" : "walks its rounds";

        static string RoleOf(RobotRole role) => role switch
        {
            RobotRole.Warden => "shuts doors, relocks hacked locks, hangs padlocks",
            RobotRole.Repairman => "puts grilles back, climbs walls to high ones",
            RobotRole.Smoker => "puffs smoke clouds",
            RobotRole.Mopper => "leaves sticky goo puddles",
            RobotRole.Driller => "drills through doors and walls when chasing",
            RobotRole.Mimic => "sleeps as a crate until searched",
            RobotRole.Maniac => "stalks one player",
            _ => null,
        };

        static string AttackOf(AttackKind a) => a switch
        {
            AttackKind.Hit => "hits (the player goes down)",
            AttackKind.Net => "throws a net",
            AttackKind.Shoot => "shoots from afar",
            AttackKind.Sedate => "sedates",
            AttackKind.Pester => "talks loudly: a noise robots come to",
            AttackKind.Gas => "sprays laughing gas",
            AttackKind.Shriek => "shrieks: stuns everyone near",
            _ => a.ToString(),
        };

        /// <summary>From which house it appears (the Level config's roster), and the house types it prefers or keeps to.</summary>
        static string Appears(RobotKind kind, RosterSettings roster)
        {
            var parts = new List<string>();
            foreach (var e in roster.Robots.Concat(roster.Devices))
                if (e.Kind == kind) parts.Add($"from house {e.MinLevel + 1}, weight {e.Weight:0.#}");
            if (parts.Count == 0) parts.Add(kind == RobotKind.Camera ? "placed by the level (cameras)" : "not on the roster");
            foreach (var h in roster.ByHouse)
                if (h.Kind == kind) parts.Add(h.Only ? $"only in {h.House}" : $"×{h.Scale:0.#} in {h.House}");
            return string.Join(", ", parts);
        }

        static string StepClips(SoundBank bank, RobotStepSound family)
        {
            if (bank == null) return family.ToString();
            var clips = bank.RobotSteps(family);
            if (clips == null || clips.Length == 0) // AudioDirector.PlayStep falls back to the common step at the Walker volume
                return $"{family} (no takes) → common ×{AudioRules.StepVolume(RobotStepSound.Walker):0.##} — {(bank.RobotStep != null ? bank.RobotStep.name : "?")}";
            return $"{family} ×{AudioRules.StepVolume(family):0.##} — {string.Join(" ", clips.Where(c => c != null).Select(c => c.name))}";
        }

        /// <summary>What it hums or says while it is about: its loops (motor) and voice loops.</summary>
        static string Loops(GameObject go)
        {
            var parts = new List<string>();
            foreach (var l in go.GetComponentsInChildren<LoopSound>(true))
                if (l.Source != null && l.Source.clip != null) parts.Add($"loop {l.Source.clip.name}");
            foreach (var g in go.GetComponentsInChildren<GuardSounds>(true))
            {
                var clips = new[] { g.Patrolling, g.Chasing, g.Charging }.Where(c => c != null).Select(c => c.name).ToArray();
                if (clips.Length > 0) parts.Add("voice loops " + string.Join(" / ", clips));
            }
            return parts.Count > 0 ? string.Join("; ", parts) : null;
        }

        static string Join(params string[] parts) => string.Join("; ", parts.Where(p => !string.IsNullOrEmpty(p)));

        // ------------------------------------------------------------------ output

        static readonly Dictionary<string, string> ZoneColor = new()
        {
            ["Green"] = "#3c8d4f", ["Yellow"] = "#c79a1e", ["Red"] = "#b8402f", ["Dead"] = "#555",
        };

        static string Html(List<Row> rows)
        {
            var b = new StringBuilder();
            b.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Robot audit</title><style>")
             .Append("body{font:14px/1.4 system-ui,sans-serif;margin:24px;background:#f6f5f1;color:#222}")
             .Append("table{border-collapse:collapse;width:100%}th,td{border:1px solid #ccc;padding:6px 8px;vertical-align:top;text-align:left}")
             .Append("th{background:#e8e5dc;position:sticky;top:0}img{width:160px;display:block}td.zone{color:#fff;font-weight:600}")
             .Append("small{color:#666}</style></head><body>")
             .Append($"<h1>Robot audit</h1><p><small>{rows.Count} kinds · generated {System.DateTime.Now:yyyy-MM-dd HH:mm} by Stealth → Robot Audit</small></p>")
             .Append("<table><tr><th>Name</th><th>Picture</th><th>What it does</th><th>Sees</th><th>Hears</th><th>Steps and sounds</th><th>Danger zone</th><th>Danger</th><th>Faction</th><th>Pipeline</th></tr>");
            foreach (var r in rows)
            {
                string color = ZoneColor.TryGetValue(r.Zone, out var c) ? c : "#888";
                b.Append("<tr>")
                 .Append($"<td><b>{HtmlEncode(r.NameEn)}</b><br>{HtmlEncode(r.NameRu)}<br><small>{r.Id} · {r.Type}</small></td>")
                 .Append($"<td><img src=\"{r.Id}.png\" alt=\"{r.Id}\"></td>")
                 .Append($"<td>{r.Does}</td><td>{HtmlEncode(r.Sees)}</td><td>{HtmlEncode(r.Hears)}</td><td>{HtmlEncode(r.Steps)}</td>")
                 .Append($"<td class=\"zone\" style=\"background:{color}\">{r.Zone}</td><td>{HtmlEncode(r.Danger)}</td><td>{r.Faction}</td><td>{r.Pipeline}</td>")
                 .Append("</tr>");
            }
            return b.Append("</table></body></html>").ToString();
        }

        static string Markdown(List<Row> rows)
        {
            static string Cell(string s) => (s ?? "").Replace("<i>", "*").Replace("</i>", "*").Replace("|", "\\|");
            var b = new StringBuilder();
            b.AppendLine("# Robot audit").AppendLine()
             .AppendLine("| Name | Picture | What it does | Sees | Hears | Steps and sounds | Zone | Danger | Faction | Pipeline |")
             .AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var r in rows)
                b.AppendLine($"| **{Cell(r.NameEn)}** ({Cell(r.NameRu)}), {r.Id}, {r.Type} | ![{r.Id}]({r.Id}.png) | {Cell(System.Net.WebUtility.HtmlDecode(r.Does))} | {Cell(r.Sees)} | {Cell(r.Hears)} | {Cell(r.Steps)} | {r.Zone} | {Cell(r.Danger)} | {r.Faction} | {r.Pipeline} |");
            return b.ToString();
        }

        // ------------------------------------------------------------------ pictures

        /// <summary>A lit empty scene and a camera that frames one robot by its size from the front quarter.</summary>
        sealed class Stage : System.IDisposable
        {
            readonly Camera m_Camera;
            readonly RenderTexture m_Target;
            readonly Texture2D m_Picture;
            readonly int m_Tile;
            bool m_Warm;

            public Stage(int tile)
            {
                m_Tile = tile;
                foreach (var l in new[] { (1.2f, new Vector3(50f, 150f, 0f)), (0.6f, new Vector3(20f, -40f, 0f)), (0.5f, new Vector3(30f, 0f, 0f)) })
                {
                    var light = new GameObject("Light").AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = l.Item1;
                    light.shadows = LightShadows.None;
                    light.transform.rotation = Quaternion.Euler(l.Item2);
                }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
                m_Camera = new GameObject("Camera").AddComponent<Camera>();
                m_Camera.clearFlags = CameraClearFlags.SolidColor;
                m_Camera.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
                m_Camera.fieldOfView = 30f;
                m_Target = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
                m_Camera.targetTexture = m_Target;
                m_Picture = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            }

            public void Shoot(GameObject go, string path)
            {
                var styles = GameConfig.Load().Styles;
                SurfaceSheet.Dress(go, styles, styles.Default, null, true);
                foreach (var line in go.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                var bounds = new Bounds();
                bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r is LineRenderer || r is ParticleSystemRenderer || !r.enabled) continue;
                    if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                    any = true;
                }
                if (!any) bounds = new Bounds(go.transform.position + Vector3.up, Vector3.one);
                float back = bounds.extents.magnitude / Mathf.Tan(m_Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                m_Camera.transform.position = bounds.center + new Vector3(0.6f, 0.3f, 0.75f).normalized * back;
                m_Camera.transform.rotation = Quaternion.LookRotation(bounds.center - m_Camera.transform.position, Vector3.up);
                m_Camera.Render();
                if (!m_Warm) { m_Camera.Render(); m_Warm = true; } // (the first frame of a new material is drawn wrong)
                RenderTexture.active = m_Target;
                m_Picture.ReadPixels(new Rect(0, 0, m_Tile, m_Tile), 0, 0);
                m_Picture.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(path, m_Picture.EncodeToPNG());
            }

            public void Dispose()
            {
                m_Camera.targetTexture = null;
                Object.DestroyImmediate(m_Target);
                Object.DestroyImmediate(m_Picture);
            }
        }
    }
}
