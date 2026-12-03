# A frame of the game captured with RenderDoc and taken apart: where the GPU time of one frame goes (2026-12-01).
#
# Runs inside RenderDoc's own Python (qrenderdoc --python), started by Tools/renderdoc_frame.sh:
#   1. starts the development player under RenderDoc with the autopilot scenario "frame" (DevAutomation.Frame.cs);
#   2. when the player's log says "frame: ready", triggers one capture and closes the player;
#   3. replays the capture: the GPU time of every draw and dispatch (GPU counters), summed by the render pass markers they
#      sit under (URP's passes: shadows, opaques, post-processing...), and the longest single events.
# Settings come from the environment: RD_EXE, RD_ARGS, RD_LOG (the player's log), RD_CAP (capture file template),
# RD_OUT (the report).
import os
import sys
import time
import traceback

import renderdoc as rd

out_path = os.environ.get("RD_OUT", "rd_frame.txt")
lines = []


def say(s):
    lines.append(s)
    with open(out_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def capture():
    exe = os.environ["RD_EXE"]
    args = os.environ.get("RD_ARGS", "")
    log = os.environ["RD_LOG"]
    cap = os.environ["RD_CAP"]
    if os.path.exists(log):
        os.remove(log)
    opts = rd.CaptureOptions()
    opts.allowVSync = False
    res = rd.ExecuteAndInject(exe, os.path.dirname(exe), args, [], cap, opts, False)
    if res.result != rd.ResultCode.Succeeded:
        say(f"inject failed: {res.result}")
        return None
    tc = rd.CreateTargetControl("", res.ident, "usg-frame", True)
    if tc is None:
        say("no target control")
        return None
    say(f"injected: {tc.GetTarget()} pid {tc.GetPID()} api {tc.GetAPI()}")
    t0 = time.time()
    ready = False
    while time.time() - t0 < 900:
        tc.ReceiveMessage(None)
        try:
            if os.path.exists(log) and "frame: ready" in open(log, encoding="utf-8", errors="ignore").read():
                ready = True
                break
        except OSError:
            pass
        time.sleep(1)
    if not ready:
        say("the player never said 'frame: ready'")
        tc.Shutdown()
        return None
    for _ in range(3):
        tc.ReceiveMessage(None)
        time.sleep(1)
    tc.TriggerCapture(1)
    path = None
    t0 = time.time()
    while time.time() - t0 < 120 and path is None:
        msg = tc.ReceiveMessage(None)
        if msg.type == rd.TargetControlMessageType.NewCapture:
            path = msg.newCapture.path
        time.sleep(0.2)
    pid = tc.GetPID()
    tc.Shutdown()
    try:
        os.system(f"taskkill /PID {pid} /F >NUL 2>&1")
    except Exception:
        pass
    say(f"capture: {path}")
    return path


def walk(actions, path, out):
    for a in actions:
        name = a.GetName(controller.GetStructuredFile()) if hasattr(a, "GetName") else a.customName
        here = path + [name] if a.children else path
        out.append((a, path, name))
        if a.children:
            walk(a.children, here, out)


def analyse(path):
    global controller
    capf = rd.OpenCaptureFile()
    if capf.OpenFile(path, "", None) != rd.ResultCode.Succeeded:
        say("cannot open capture")
        return
    result, controller = capf.OpenCapture(rd.ReplayOptions(), None)
    if result != rd.ResultCode.Succeeded:
        say(f"cannot replay: {result}")
        return
    all_actions = []
    walk(controller.GetRootActions(), [], all_actions)
    counters = controller.EnumerateCounters()
    durations = {}
    if rd.GPUCounter.EventGPUDuration in counters:
        for r in controller.FetchCounters([rd.GPUCounter.EventGPUDuration]):
            durations[r.eventId] = r.value.d
    else:
        say("no GPU duration counter")
    draw_flags = rd.ActionFlags.Drawcall | rd.ActionFlags.Dispatch | rd.ActionFlags.Clear | rd.ActionFlags.Copy | rd.ActionFlags.Resolve
    by_pass = {}
    events = []
    total = 0.0
    draws = 0
    for a, parents, name in all_actions:
        if a.children or not (a.flags & draw_flags):
            continue
        d = durations.get(a.eventId, 0.0) * 1000.0  # ms
        total += d
        if a.flags & rd.ActionFlags.Drawcall:
            draws += 1
        key = " / ".join(parents[-2:]) if parents else "(no marker)"
        t, n, tris = by_pass.get(key, (0.0, 0, 0))
        by_pass[key] = (t + d, n + 1, tris + (a.numIndices // 3 if a.flags & rd.ActionFlags.Drawcall else 0) * max(1, a.numInstances))
        events.append((d, a.eventId, key, name, a.numIndices // 3 * max(1, a.numInstances)))
    say(f"frame: {total:.2f} ms GPU over {len(events)} events, {draws} draws")
    say("")
    say("marker depth sample: " + " | ".join(" / ".join(pp) for _, pp, _ in all_actions[100:104]))
    say("by pass (ms, events, triangles):")
    for key, (t, n, tris) in sorted(by_pass.items(), key=lambda kv: -kv[1][0])[:45]:
        say(f"  {t:7.3f} ms  {n:6d}  {tris:10d}  {key}")
    say("")
    say("longest events:")
    for d, eid, key, name, tris in sorted(events, reverse=True)[:40]:
        say(f"  {d:7.3f} ms  #{eid:<7d} {tris:9d} tris  {key} :: {name}")
    # RD_DUMP=1: the additional lights' shadow map saved before and after the shadow cache's pass (and the cache itself)
    if os.environ.get("RD_DUMP"):
        dump(all_actions)
    controller.Shutdown()
    capf.Shutdown()


def dump(all_actions):
    outdir = os.path.dirname(out_path)
    names = {r.resourceId: r.name for r in controller.GetResources()}
    marks = [(a, p) for a, p, n in all_actions if any("shadow cache" in x.lower() for x in p) and not a.children]
    if not marks:
        seen = []
        for a, pth, nm in all_actions:
            for x in pth:
                if x not in seen: seen.append(x)
        say("dump: no shadow cache pass in the capture; markers: " + " | ".join(seen[:80]))
        return
    first, last = marks[0][0], marks[-1][0]
    say(f"dump: shadow cache pass events {first.eventId}..{last.eventId}")
    def save(eid, tag):
        controller.SetFrameEvent(eid, True)
        for tex in controller.GetTextures():
            nm = names.get(tex.resourceId, "")
            if "AdditionalLightsShadowmap" in nm or "ShadowCacheAtlas" in nm:
                ts = rd.TextureSave()
                ts.resourceId = tex.resourceId
                ts.destType = rd.FileType.PNG
                ts.comp.blackPoint = 0.0
                ts.comp.whitePoint = 1.0
                fn = os.path.join(outdir, f"{tag}_{'cache' if 'Cache' in nm else 'atlas'}.png")
                controller.SaveTexture(ts, fn)
                say(f"dump: {nm} {tex.width}x{tex.height} -> {fn}")
    save(first.eventId - 1, "before")
    save(last.eventId, "after")


try:
    p = os.environ.get("RD_RDC") or capture()
    if p:
        analyse(p)
except Exception:
    say(traceback.format_exc())
finally:
    os._exit(0)
