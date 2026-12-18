"""The stand's report (human_diag.py's runs) and the comparison of runs. No score: every measure stands alone, with its
absolute value, its share of the surface it was measured on and the threshold it is held to.

Run:  python Tools/Blender/human_diag_summary.py <run folder>
          joins the run's people into run.json, summary.json, metrics.json, failures.json, summary.md
      python Tools/Blender/human_diag_summary.py compare before=<run> after=<run> [control=<run>]
          [repeats=<run>,<run>,… (5 or more builds of one and the same code)] [out=<file.md>]
      python Tools/Blender/human_diag_summary.py matrix g0w0=<run> g1w0=<run> g0w1=<run> g1w1=<run> [repeats=…] [out=…]
          the geometry's effect, the weights' and what the two do together, apart

A difference is called better or worse only past the spread of repeated builds (two standard deviations of a
difference); with no five repeats to know it by, the verdict is UNKNOWN.
"""
import json
import math
import os
import sys

# what each defect's metric is held to, and how it is read
METRICS = {
    "exposed_area_mm2": ("layers", 0.0, "area of the inner layer, covered at rest, with nothing over it within 60 mm or more than 1.5 mm out of it"),
    "stretched_area_mm2": ("deformation", 0.0, "area (rest) of the triangles with an edge over 1.6 (skin) / 1.35 (cloth) of its rest length"),
    "squeezed_area_mm2": ("deformation", 0.0, "area (rest) of the triangles with an edge under 0.45 of its rest length"),
    "collapsed_area_mm2": ("deformation", 0.0, "area (rest) of the triangles left with under 15 % of their rest area"),
    "inverted_area_mm2": ("deformation", 0.0, "area (rest) of the triangles facing away from where their bones turned them"),
    "intersection_length_mm": ("crossings", 0.0, "length of the cuts of one mesh by another, deeper than 0.5 mm, away from where they are joined at rest"),
    "self_intersection_length_mm": ("crossings", 0.0, "length of a mesh's cuts by itself, deeper than 0.5 mm, not there at rest"),
    "ankle_open_area_mm2": ("ankle", 0.0, "area round the shin between the hem and the shoe's top with neither (no leg's skin is modelled there)"),
    "ankle_shoe_out_mm2": ("ankle", 0.0, "area of the shoe's shaft standing more than 1.5 mm out of the trouser leg, where both are"),
}
T95 = {2: 12.706, 3: 4.303, 4: 3.182, 5: 2.776, 6: 2.571, 7: 2.447, 8: 2.365, 9: 2.306, 10: 2.262}
REPEATS = 5


# --------------------------------------------------------------------------- numbers of repeats

def spread(values):
    """Median, range, standard deviation and the 95 % interval's half width of repeated runs."""
    v = sorted(float(x) for x in values)
    n = len(v)
    mean = sum(v) / n
    sd = math.sqrt(sum((x - mean) ** 2 for x in v) / (n - 1)) if n > 1 else 0.0
    return dict(n=n, median=v[n // 2] if n % 2 else 0.5 * (v[n // 2 - 1] + v[n // 2]), min=v[0], max=v[-1], mean=round(mean, 4), sd=round(sd, 4),
                ci95=round(T95.get(n, 1.96) * sd / math.sqrt(n), 4) if n > 1 else None, enough=n >= REPEATS)


def status(metric, defects, cases, unknown):
    """FAIL: a defect. UNKNOWN: never measured, or the stand met places of this kind it could not tell (`unknown`: what →
    the most in one pose) — they may hide one. PASS: measured everywhere, nothing found."""
    if defects:
        return "FAIL"
    kind = METRICS[metric][0]
    blind = [k for k, v in unknown.items() if v and (k.startswith("ankle") if kind == "ankle" else kind == "layers" and not k.startswith("ankle"))]
    return "UNKNOWN" if not cases or blind else "PASS"


def verdict(before, after, noise):
    """`noise`: how far two builds of the same thing may differ (absolute), None — not measured."""
    if before == after:
        return "SAME"
    if noise is None:
        return "UNKNOWN (noise not measured)"
    if abs(after - before) <= noise:
        return "WITHIN NOISE"
    return "BETTER" if after < before else "WORSE"


# --------------------------------------------------------------------------- a run's files

def read(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def write(path, data, **kw):
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, **kw)


def people(run):
    folder = os.path.join(run, "people")
    return [read(os.path.join(folder, n)) for n in sorted(os.listdir(folder)) if n.endswith(".json")]


def table(head, rows):
    return "\n".join(["| " + " | ".join(head) + " |", "|" + "---|" * len(head)] + ["| " + " | ".join(str(c) for c in r) + " |" for r in rows])


def num(v, d=0):
    return "—" if v is None else f"{v:,.{d}f}".replace(",", " ")


def join(run):
    who = people(run)
    failures = []
    for p in who:
        failures += p["failures"]
    order = list(METRICS)
    failures.sort(key=lambda f: (order.index(f["metric"]) if f["metric"] in order else 99, -f["value"]))
    write(os.path.join(run, "failures.json"), failures, indent=1)
    write(os.path.join(run, "run.json"), dict(who[0]["run"], people={p["who"]: p["person"] for p in who}), indent=1)
    tables = {}                                                        # (by kind: each has its own columns)
    for p in who:
        for r in p["rows"]:
            t = tables.setdefault(r["kind"], dict(columns=[], rows=[]))
            t["columns"] += [k for k in r if k not in t["columns"]]
            t["rows"].append(r)
    for t in tables.values():
        t["rows"] = [[r.get(k) for k in t["columns"]] for r in t["rows"]]
    write(os.path.join(run, "metrics.json"), tables)
    summary = dict(run=who[0]["run"]["id"], people={})
    for p in who:
        s = summary["people"][p["who"]] = dict(outfit=p["person"]["outfit"], poses=p["person"]["poses"], metrics={}, unknown=p["unknown"], weights=p["weights"],
                                              topology={k: v["hard"] for k, v in p["audit"].items()}, reweight=p.get("reweight"), rebuild=p["rebuild"], field_check=p["field_check"])
        for m, (_, limit, how) in METRICS.items():
            mine = [f for f in p["failures"] if f["metric"] == m]
            tested = p["tested"].get(m, 0)
            s["metrics"][m] = dict(threshold=limit, how=how, defects=len(mine), worst=max((f["value"] for f in mine), default=0.0), cases=tested,
                                   status=status(m, len(mine), tested, p["unknown"]))
    write(os.path.join(run, "summary.json"), summary, indent=1)
    with open(os.path.join(run, "summary.md"), "w", encoding="utf-8") as f:
        f.write(markdown(who, failures, summary))
    print(f"SUMMARY {run}: {len(failures)} defects of {len(who)} people")
    for p in who:
        print(f"  {p['who']}: " + ", ".join(f"{m} {s['defects']} (worst {s['worst']:.0f})" for m, s in summary["people"][p["who"]]["metrics"].items()))


def line(f):
    c = f["centre_mm"]
    return (f["id"], f["preset"], f["part"], f"{f['region']} {f['side']}", f["kind"] + (", at its edge" if f["at_edge"] and f["kind"] != "opening" else ""), f["pose"], num(f["value"]), num(f["at_rest"]), num(f["share_percent"], 2), num(f["largest_cluster"]),
            num(f.get("max_depth_mm"), 1), f"{f['poses_hit']}/{f['poses_tested']}", "(" + ", ".join(f"{x:.0f}" for x in c) + ")" if c else "—", ", ".join(f["dominant_bones"][:3]))


def cut_of(cuts, part):
    mine = [c for stage in cuts.values() for k, c in stage.items() if k.split(":")[0] == part]
    return sum(c["cut"] for c in mine), max((c["lost_max"] for c in mine), default=0.0), sum(c["dominant_changed"] for c in mine)


HEAD = ("id", "preset", "what", "region", "kind", "worst pose", "value", "at rest", "% of its surface", "largest patch", "depth mm", "poses", "centre mm (x left, y back, z up)", "bones")


def markdown(who, failures, summary):
    r = who[0]["run"]
    out = [f"# Human quality run {r['id']}", "",
           f"Commit `{r['commit']}`{' + uncommitted changes' if r['dirty'] else ''}, Blender {r['blender']}, Unity {r['unity']}, stand `{r['stand']}`, seed {r['seed']}, weights: {r['weights']}. "
           f"Models: `{r['models']}`. Synthetic tests: {r['tests']}.", "",
           "Every number is measured; nothing here was judged by eye. Areas are of the rest shape, so they compare between poses. A defect is one place of one mesh "
           "(region, side, metric) over all poses; its value is the worst pose's.", "", "## By metric", ""]
    rows = []
    for m, (_, limit, how) in METRICS.items():
        for p in who:
            s = summary["people"][p["who"]]["metrics"][m]
            rows.append((m, p["who"], s["status"], s["defects"], num(s["worst"]), num(limit), s["cases"]))
    out += [table(("metric", "preset", "status", "defects", "worst", "threshold", "cases measured"), rows), "", "How each is measured:", ""]
    out += [f"- `{m}`: {how}." for m, (_, _, how) in METRICS.items()]
    out += ["", "## Not decided", "", "What the stand met and could not tell (never counted as a pass):", "",
            table(("preset", "what", "most in one pose"), [(p["who"], k, num(v, 1)) for p in who for k, v in p["unknown"].items()] or [("—", "—", "—")]), ""]
    for m in METRICS:
        mine = [f for f in failures if f["metric"] == m]
        if mine:
            out += [f"## Worst: {m}", "", table(HEAD, [line(f) for f in mine[:24]]), "" if len(mine) <= 24 else f"\n… and {len(mine) - 24} more in failures.json.\n"]
    out += ["## Weights at rest", "", table(("preset", "part", "vertices", "unweighted", "over 4", "sum off 1", "other side", "jumps > 0.5", "jumps > 0.8", "steep area %", "influences 1/2/3/4"),
            [(p["who"], n, w["vertices"], w["unweighted"], w["over_four"], w["off_one"], w["other_side"], w["jumps_over_0_5"], w["jumps_over_0_8"], w["steep_area_percent"],
              "/".join(str(w["influences"][k]) for k in "1234")) for p in who for n, w in p["weights"].items()]), ""]
    out += ["## The weights of the files against the rules of now", "", "The rules on the base's own geometry (what a rebuild ships); the cut: what keeping four bones a vertex took away.", "",
            table(("preset", "part", "vertices", "farthest", "changed > 0.05", "cut vertices", "most lost", "strongest bone changed"),
                  [(p["who"], n, x["vertices"], x["farthest"], x["changed_over_0_05"], *cut_of(p["rebuild"]["cuts"], n)) for p in who for n, x in p["rebuild"]["parts"].items()]), ""]
    out += ["## Topology at rest", "", table(("preset", "part", "non-manifold", "open edges", "zero area", "loose", "winding", "unweighted", "over 4", "open by construction"),
            [(p["who"], n, a["hard"]["non_manifold"], a["hard"]["open_edges"], a["hard"]["zero_area"], a["hard"]["loose"], a["hard"]["winding"], a["hard"]["unweighted"], a["hard"]["over_four"],
              a["open_why"] or "no") for p in who for n, a in p["audit"].items()]), ""]
    return "\n".join(out)


# --------------------------------------------------------------------------- runs against each other

def totals(run):
    """{(who, metric, part): (worst pose's value, its share %)} — by part, never summed over a person."""
    out = {}
    for p in people(run):
        for r in p["rows"]:
            for m in METRICS:
                if r.get(m) is not None:
                    k = (p["who"], m, r["part"])
                    if k not in out or r[m] > out[k][0]:
                        out[k] = (r[m], r.get(m.replace("_mm2", "_percent").replace("_length_mm", "_per_m2")), r["pose"])
    return out


def noise_of(runs):
    if not runs:
        return {}, None
    t = [totals(r) for r in runs]
    s = {k: spread([x.get(k, (0,))[0] for x in t]) for k in set().union(*t)}
    return {k: (2 * math.sqrt(2) * v["sd"] if v["enough"] else None) for k, v in s.items()}, s


def relative(a, b):
    return "—" if not a else f"{100 * (b - a) / a:+.0f} %"


def compare(before, after, control=None, repeats=()):
    a, b, c = totals(before), totals(after), totals(control) if control else {}
    noise, s = noise_of(repeats)
    rows = []
    for k in sorted(set(a) | set(b)):
        x, y = a.get(k, (0.0, None, "—")), b.get(k, (0.0, None, "—"))
        if not x[0] and not y[0]:
            continue
        z = c.get(k)
        rows.append((*k, num(x[0], 1), num(z[0], 1) if z else "—", num(y[0], 1), num(y[0] - x[0], 1), relative(x[0], y[0]), num(noise.get(k), 1), verdict(x[0], y[0], noise.get(k)), f"{x[2]} → {y[2]}"))
    return (f"# {os.path.basename(before)} → {os.path.basename(after)}\n\nThe worst pose's value of each metric and part. Repeats for the noise: {len(repeats)}"
            f"{'' if len(repeats) >= REPEATS else f' (under {REPEATS}: no verdict can be given)'}.\n\n"
            + table(("preset", "metric", "part", "before", "control", "after", "change", "relative", "noise ±", "verdict", "worst pose"), rows) + "\n")


def matrix(g0w0, g1w0, g0w1, g1w1, repeats=()):
    t = [totals(r) for r in (g0w0, g1w0, g0w1, g1w1)]
    noise, _ = noise_of(repeats)
    rows = []
    for k in sorted(set().union(*t)):
        a, g, w, both = (x.get(k, (0.0,))[0] for x in t)
        if max(a, g, w, both):
            n = noise.get(k)
            rows.append((*k, num(a, 1), num(g, 1), num(w, 1), num(both, 1), num(g - a, 1), num(w - a, 1), num(both - g - w + a, 1), verdict(a, g, n), verdict(a, w, n), verdict(a, both, n)))
    return ("# Geometry and weights apart\n\n" + table(("preset", "metric", "part", "G0W0", "G1W0", "G0W1", "G1W1", "geometry alone", "weights alone", "together beyond the sum",
                                                         "geometry", "weights", "both"), rows) + "\n")


if __name__ == "__main__":
    args = dict(a.split("=", 1) for a in sys.argv[1:] if "=" in a)
    plain = [a for a in sys.argv[1:] if "=" not in a]
    repeats = [r for r in args.get("repeats", "").split(",") if r]
    if plain[0] == "compare":
        text = compare(args["before"], args["after"], args.get("control"), repeats)
    elif plain[0] == "matrix":
        text = matrix(args["g0w0"], args["g1w0"], args["g0w1"], args["g1w1"], repeats)
    else:
        text = None
        join(plain[0])
    if text and "out" in args:
        with open(args["out"], "w", encoding="utf-8") as f:
            f.write(text)
    elif text:
        sys.stdout.reconfigure(encoding="utf-8")
        print(text)
