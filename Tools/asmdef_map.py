#!/usr/bin/env python3
"""Type-level dependency map of Assets/_Game/Scripts, by folder (the would-be assemblies).

Regex-based, no Roslyn: strips comments and strings, collects declared type names per file,
then counts every identifier that names a type declared in another folder. Good enough to
find cycles between folders and the exact types behind them; verify single edges by eye.

Also classifies each file:
  unity  — declares a type deriving (transitively) from MonoBehaviour/ScriptableObject/...
  scene  — no such type, but touches the scene (GetComponent, Instantiate, Physics, Time, FindObject...)
  pure   — neither: candidate for an engine-free rules assembly (Vector3/Mathf/Color are fine)

Usage: python Tools/asmdef_map.py [--json Logs/asmdef_map.json] [--edges 12] [--module Level] [--layers] [--types] [--mixed]
  --layers  file-level: which pure files could form a Core assembly today and what blocks them
  --types   type-level: the same as if every non-Unity type had its own file (see Docs/AssemblyMap.md)
  --mixed   files where a type-level Core type shares the file with a non-Core one ([u]: a Unity object)
"""
import argparse
import collections
import json
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Game", "Scripts")

UNITY_BASES = {
    "MonoBehaviour", "ScriptableObject", "StateMachineBehaviour", "UIBehaviour", "Graphic",
    "MaskableGraphic", "Selectable", "PropertyAttribute", "NetworkBehaviour", "Behaviour",
    "Component", "Object", "BaseMeshEffect", "LayoutGroup", "PlayableBehaviour",
}
SCENE_API = re.compile(
    r"\b(GetComponent\w*|AddComponent|Instantiate|Destroy\w*|FindObject\w*|FindAnyObject\w*|FindFirstObject\w*|"
    r"Physics\w*\.|Time\.|GameObject|Transform\b|Rigidbody\w*|Collider\b|NavMesh\w*|Resources\.|"
    r"Camera\.main|Application\.|Input\w*\.|Coroutine|StartCoroutine|AudioSource|Renderer\b|Animator\b)"
)
# What Core code must not call (CoreBoundaryTests holds the same list): it acts on the scene, the frame or the app.
# Holding a GameObject or a Transform as data (a prefab field of a settings group) is fine.
CORE_BAN = re.compile(
    r"\b(GetComponent\w*|AddComponent|Instantiate|Destroy\w*|FindObject\w*|FindAnyObject\w*|FindFirstObject\w*|"
    r"Physics\w*\.|NavMesh\w*|Resources\.|Camera\.main|Input\.|StartCoroutine|Time\.|Application\.)"
)
CORE_ALLOW = {"Game/Loc.cs"}   # the string tables load from Resources
DECL = re.compile(
    r"\b(?:class|struct|interface|enum|record(?:\s+struct|\s+class)?)\s+([A-Za-z_]\w*)(\s*<[^>{]*>)?([^{;]*)"
)
DELEGATE = re.compile(r"\bdelegate\s+[\w<>\[\],.?\s]+?\s([A-Za-z_]\w*)\s*[<(]")
IDENT = re.compile(r"(\.)?\s*\b([A-Za-z_]\w*)\b")


def strip_code(src):
    """Remove comments, char and string literals (keeping code inside interpolations roughly)."""
    out = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        if src.startswith("//", i):
            j = src.find("\n", i)
            i = n if j < 0 else j
        elif src.startswith("/*", i):
            j = src.find("*/", i + 2)
            i = n if j < 0 else j + 2
        elif c == '"' or (c in "@$" and i + 1 < n and src[i + 1] in '"@$'):
            # string literal of any flavour: @"..", $"..", $@"..", @$"..", """raw"""
            j = i
            verbatim = False
            while j < n and src[j] in "@$":
                verbatim |= src[j] == "@"
                j += 1
            if src.startswith('"""', j):
                k = src.find('"""', j + 3)
                i = n if k < 0 else k + 3
                out.append('""')
                continue
            j += 1
            while j < n:
                if verbatim and src[j] == '"' and j + 1 < n and src[j + 1] == '"':
                    j += 2
                elif not verbatim and src[j] == "\\":
                    j += 2
                elif src[j] == '"':
                    break
                elif src[j] == "\n" and not verbatim:
                    break
                else:
                    j += 1
            i = j + 1
            out.append('""')
        elif c == "'":
            j = i + 1
            while j < n and src[j] != "'":
                j += 2 if src[j] == "\\" else 1
            i = j + 1
            out.append("' '")
        else:
            out.append(c)
            i += 1
    return "".join(out)


def module_of(rel):
    """The domain folder: Level for Level/X.cs and for Core/Level/X.cs (Core is a layer, not a domain)."""
    parts = rel.replace("\\", "/").split("/")
    if parts[0] == "Core" and len(parts) > 2:
        parts = parts[1:]
    return parts[0] if len(parts) > 1 else "(root)"


def scan():
    files = {}
    for dirpath, _, names in os.walk(ROOT):
        for name in names:
            if name.endswith(".cs"):
                path = os.path.join(dirpath, name)
                rel = os.path.relpath(path, ROOT).replace("\\", "/")
                with open(path, encoding="utf-8-sig") as f:
                    files[rel] = strip_code(f.read())
    decl = collections.defaultdict(set)          # type -> {module}
    decl_files = collections.defaultdict(set)    # type -> {file}
    bases = collections.defaultdict(set)         # type -> {base names}
    file_types = collections.defaultdict(list)
    nested = {}                                  # nested type -> outer type (only qualified uses count)
    bodies = collections.defaultdict(list)       # top-level type -> [(file, code of declaration + body)]
    for rel, code in files.items():
        mod = module_of(rel)
        spans = []                               # (start, end, name) of type bodies in this file
        for m in DECL.finditer(code):
            b = code.find("{", m.end())
            semi = code.find(";", m.end())
            if b < 0 or (0 <= semi < b):
                continue
            depth, j = 0, b
            while j < len(code):
                depth += {"{": 1, "}": -1}.get(code[j], 0)
                if depth == 0:
                    break
                j += 1
            spans.append((b, j, m.group(1)))
        for m in DECL.finditer(code):
            name, tail = m.group(1), m.group(3)
            outer = [s for s in spans if s[0] < m.start() < s[1]]
            if outer:
                nested[name] = max(outer, key=lambda s: s[0])[2]
                file_types[rel].append(name)
                continue
            decl[name].add(mod)
            own = [sp for sp in spans if sp[2] == name and sp[0] > m.start()]
            end = min(own, key=lambda sp: sp[0])[1] if own else code.find(";", m.end())
            bodies[name].append((rel, code[m.start():end + 1]))
            decl_files[name].add(rel)
            file_types[rel].append(name)
            if ":" in tail:
                for b in re.findall(r"\b([A-Za-z_]\w*)\b", tail.split(":", 1)[1].split("where")[0]):
                    bases[name].add(b)
        for m in DELEGATE.finditer(code):
            decl[m.group(1)].add(mod)
            decl_files[m.group(1)].add(rel)
            file_types[rel].append(m.group(1))
    # transitive "is a Unity object"
    unity = set()
    changed = True
    while changed:
        changed = False
        for t, bs in bases.items():
            if t not in unity and (bs & UNITY_BASES or bs & unity):
                unity.add(t)
                changed = True
    return files, decl, decl_files, file_types, unity, nested, bodies


def classify(rel, code, file_types, unity):
    if any(t in unity for t in file_types[rel]):
        return "unity"
    if SCENE_API.search(code):
        return "scene"
    return "pure"


TYPE_PRECEDERS = {
    "new", "is", "as", "out", "ref", "in", "params", "typeof", "return", "case", "static", "readonly", "public",
    "private", "protected", "internal", "const", "sealed", "override", "virtual", "abstract", "partial", "this",
    "using", "where", "default", "sizeof", "nameof", "throw", "await", "yield", "else", "extern", "unsafe",
    "volatile", "event", "implicit", "explicit", "operator", "fixed", "stackalloc", "when", "not", "and", "or",
    "global", "required", "scoped", "async", "new",
}
TOKEN = re.compile(r"[A-Za-z_]\w*|\S")


def references(code, known_types):
    """Identifiers that look like type uses. Skipped: member access on a known type or a lowercase
    expression (PropKind.Cage, x.Storage), and declared names (string Storage, RoomType Storage)."""
    refs = collections.Counter()
    code = re.sub(r"\benum\s+\w+\s*(:\s*\w+\s*)?\{[^}]*\}", " ", code)   # enum member names are not uses
    toks = TOKEN.findall(code)
    for i, t in enumerate(toks):
        if not (t[0].isalpha() or t[0] == "_"):
            continue
        p = toks[i - 1] if i else ""
        nxt = toks[i + 1:i + 3]
        if nxt[:1] == ["="] and nxt[1:2] not in (["="], [">"]):
            continue                                 # assignment target: a, Name = 1 / { Name = x } / Name = y;
        if p in (">", "]", "?") and nxt[:1] != ["."]:
            continue                                 # declared name after a generic/array/nullable type: List<X> Name
        if nxt[:1] == ["("] and p != "new":
            continue                                 # a method call that shares a type's name: Car(c, rng)
        if p == ".":
            pp = toks[i - 2] if i > 1 else ""
            if not pp[:1].isupper() or pp in known_types:
                continue
        elif p[:1].isalpha() or p[:1] == "_":
            if p not in TYPE_PRECEDERS:
                continue
        refs[t] += 1
    return refs


def tarjan(nodes, edges):
    index, low, stack, on, out = {}, {}, [], set(), []
    counter = [0]

    def strong(v):
        index[v] = low[v] = counter[0]
        counter[0] += 1
        stack.append(v)
        on.add(v)
        for w in edges.get(v, ()):
            if w not in index:
                strong(w)
                low[v] = min(low[v], low[w])
            elif w in on:
                low[v] = min(low[v], index[w])
        if low[v] == index[v]:
            comp = []
            while True:
                w = stack.pop()
                on.discard(w)
                comp.append(w)
                if w == v:
                    break
            out.append(sorted(comp))

    sys.setrecursionlimit(10000)
    for v in nodes:
        if v not in index:
            strong(v)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--json", help="write the full map here")
    ap.add_argument("--edges", type=int, default=10, help="types listed per edge")
    ap.add_argument("--module", help="only print edges from this module")
    ap.add_argument("--types", action="store_true", help="Core by type: as if every non-Unity type had its own file")
    ap.add_argument("--layers", action="store_true", help="what keeps pure files from an engine-free Core assembly")
    ap.add_argument("--mixed", action="store_true", help="files where a type-level Core type shares the file with a non-Core one")
    ap.add_argument("--core-files", metavar="OUT", help="write the files a Core assembly can take today (file-level fixpoint)")
    args = ap.parse_args()

    files, decl, decl_files, file_types, unity, nested, bodies = scan()
    kind = {rel: classify(rel, code, file_types, unity) for rel, code in files.items()}
    ambiguous = {t: sorted(m) for t, m in decl.items() if len(m) > 1}

    # edge[(a,b)][type] -> set of files in a using type declared in b
    edge = collections.defaultdict(lambda: collections.defaultdict(set))
    pure_violations = collections.defaultdict(set)   # pure file -> {unity/scene types it uses}
    type_kind = {}
    for t, fs in decl_files.items():
        ks = {kind[f] for f in fs}
        type_kind[t] = "unity" if t in unity else ("scene" if "scene" in ks and "pure" not in ks else
                                                     "pure" if ks == {"pure"} else "mixed")
    uses = {}                                        # file -> {type declared in another file}
    for rel, code in files.items():
        a = module_of(rel)
        own = set(file_types[rel])
        refs = references(code, decl)
        uses[rel] = {t for t in refs if t in decl and t not in own}
        # nested types count only as Outer.Inner (the outer name is already counted above)
        for inner, outer in nested.items():
            if outer in decl and re.search(rf"\b{outer}\s*\.\s*{inner}\b", code):
                for b in decl[outer]:
                    if b != a and outer not in own:
                        edge[(a, b)][f"{outer}.{inner}"].add(rel)
        for ident in refs:
            if ident in own or ident not in decl:
                continue
            for b in decl[ident]:
                if b != a:
                    edge[(a, b)][ident].add(rel)
            if kind[rel] == "pure" and ident in unity:
                pure_violations[rel].add(ident)

    modules = sorted({module_of(r) for r in files})
    graph = collections.defaultdict(set)
    for (a, b) in edge:
        graph[a].add(b)
    sccs = [c for c in tarjan(modules, graph) if len(c) > 1]

    # ---- report
    print("# Files by kind per module (unity / scene / pure)")
    for m in modules:
        c = collections.Counter(kind[r] for r in files if module_of(r) == m)
        print(f"  {m:10s} {c['unity']:4d} {c['scene']:4d} {c['pure']:4d}")
    print("\n# Module matrix: distinct types used (row uses column)")
    print("            " + " ".join(f"{m[:6]:>6s}" for m in modules))
    for a in modules:
        print(f"  {a:10s}" + " ".join(f"{len(edge.get((a, b), {})) or '.':>6}" for b in modules))
    print("\n# Strongly connected groups (cycles):")
    for c in sccs:
        print("  " + " <-> ".join(c))
    print("\n# Edges, most-used types first (type[kind] xFiles)")
    for (a, b), types in sorted(edge.items(), key=lambda kv: (-len(kv[1]))):
        if args.module and a != args.module:
            continue
        items = sorted(types.items(), key=lambda kv: -len(kv[1]))
        shown = ", ".join(f"{t}[{type_kind.get(t, '?')[0]}]x{len(fs)}" for t, fs in items[: args.edges])
        more = f" (+{len(items) - args.edges})" if len(items) > args.edges else ""
        print(f"  {a} -> {b}: {len(items)} types, {len({f for fs in types.values() for f in fs})} files: {shown}{more}")
    if ambiguous:
        print("\n# Type names declared in several modules (partial or duplicate):")
        for t, ms in sorted(ambiguous.items()):
            print(f"  {t}: {', '.join(ms)}")
    print(f"\n# Pure files that name Unity-object types: {len(pure_violations)}")

    if args.types or args.mixed or args.core_files:
        cores = report_types(decl, bodies, unity, nested, quiet=not args.types)
        if args.mixed:
            report_mixed(file_types, decl_files, cores, unity)
        if args.core_files:
            write_core_files(args.core_files, files, file_types, decl_files, uses, cores["scene APIs allowed"])
    if args.layers:
        report_layers(files, kind, uses, type_kind, decl_files)

    if args.json:
        os.makedirs(os.path.dirname(os.path.abspath(args.json)), exist_ok=True)
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump({
                "files": {r: {"module": module_of(r), "kind": kind[r], "types": file_types[r]} for r in sorted(files)},
                "types": {t: {"modules": sorted(decl[t]), "files": sorted(decl_files[t]), "kind": type_kind[t]}
                          for t in sorted(decl)},
                "edges": {f"{a}->{b}": {t: sorted(fs) for t, fs in types.items()} for (a, b), types in edge.items()},
                "cycles": sccs,
                "pure_violations": {r: sorted(v) for r, v in pure_violations.items()},
            }, f, indent=1, ensure_ascii=False)
        print(f"wrote {args.json}")


def report_types(decl, bodies, unity, nested, quiet=False):
    """Type-level Core: every type that is not a Unity object, minus those that (transitively) name one.
    Shows the blockers: Unity types named directly by would-be Core types, and what stays out because of them."""
    uses, scene, size, where, cores = {}, set(), {}, {}, {}
    for t, parts in bodies.items():
        u = set()
        for rel, code in parts:
            u |= {x for x in references(code, decl) if x in decl and x != t}
            if SCENE_API.search(code):
                scene.add(t)
        uses[t] = u
        size[t] = sum(c.count("\n") + 1 for _, c in parts)
        where[t] = sorted({rel for rel, _ in parts})
    for variant, core0 in (("no scene APIs", {t for t in bodies if t not in unity and t not in scene}),
                           ("scene APIs allowed", {t for t in bodies if t not in unity})):
        core = set(core0)
        while True:
            bad = {t for t in core if uses[t] - core and any(x in bodies for x in uses[t] - core)}
            if not bad:
                break
            core -= bad
        cores[variant] = core
        if quiet:
            continue
        lines = sum(size[t] for t in core)
        total = sum(size.values())
        print(f"\n# Type-level Core ({variant}): {len(core)} of {len(bodies)} types, ~{lines} of {total} lines")
        out = core0 - core
        blockers = collections.defaultdict(set)
        for t in out:
            for x in uses[t] - core0:
                if x in bodies:
                    blockers[x].add(t)
        print(f"  {len(out)} candidate types fall out; direct blockers (outside type: candidates naming it):")
        for x, ts in sorted(blockers.items(), key=lambda kv: -len(kv[1]))[:45]:
            k = "unity" if x in unity else "scene"
            print(f"    {x}[{k}] {where[x][0]}: {len(ts)}  " + " ".join(sorted(ts)[:10]))
        if variant == "scene APIs allowed":
            by = collections.Counter(module_of(where[t][0]) for t in core)
            print("  Core by module: " + ", ".join(f"{m} {n}" for m, n in sorted(by.items())))
            print("  Fallen-out by module: " + ", ".join(f"{m} {n}" for m, n in
                  sorted(collections.Counter(module_of(where[t][0]) for t in out).items())))
    return cores


def write_core_files(out, files, file_types, decl_files, uses, core):
    """Files whose every type is a Core type, minus those naming a type that lives (also) outside them (fixpoint)."""
    def tops(rel):
        return [t for t in dict.fromkeys(file_types[rel]) if rel in decl_files.get(t, ())]
    keep = {r for r in files if tops(r) and all(t in core for t in tops(r)) and not r.startswith("Net/")
            and (r.removeprefix("Core/") in CORE_ALLOW or not CORE_BAN.search(files[r]))}
    while True:
        bad = {r for r in keep if any(not decl_files[t] <= keep for t in uses[r])}
        if not bad:
            break
        keep -= bad
    lines = sum(files[r].count("\n") + 1 for r in keep)
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(sorted(keep)) + "\n")
    print(f"\n# Core files: {len(keep)} of {len(files)}, ~{lines} lines (code without comments) -> {out}")


def report_mixed(file_types, decl_files, cores, unity):
    """Files that must be split before Core can be an assembly: Core types next to non-Core ones."""
    for variant, core in cores.items():
        print(f"\n# Mixed files ({variant}): Core types | the rest")
        for rel in sorted(file_types):
            top = [t for t in dict.fromkeys(file_types[rel]) if rel in decl_files.get(t, ())]
            inn, out = [t for t in top if t in core], [t for t in top if t not in core]
            if inn and out:
                print(f"  {rel}: {' '.join(inn)} | {' '.join(t + '[u]' if t in unity else t for t in out)}")


def report_layers(files, kind, uses, type_kind, decl_files):
    _report_core(files, uses, type_kind, decl_files, {r for r in files if kind[r] == "pure"},
                 "pure files (no Unity objects, no scene APIs)")
    _report_core(files, uses, type_kind, decl_files, {r for r in files if kind[r] != "unity"},
                 "non-Unity-object files (scene APIs such as Resources or Time allowed)")


def _report_core(files, uses, type_kind, decl_files, core, title):
    """Core = every pure file. A pure file leaks when it names a type that is not pure (or lives in a
    non-pure file); leaking files drop out of Core, which can make their users leak too (fixpoint)."""
    def core_type(t):
        return all(f in core for f in decl_files[t])
    direct = collections.defaultdict(set)            # non-core type -> pure files naming it
    for r in sorted(core):
        for t in uses[r]:
            if not core_type(t):
                direct[t].add(r)
    print(f"\n# Layers: {len(core)} pure files of {len(files)}")
    print("  Non-pure types named by pure files (type[kind] declared-in: users):")
    for t, rs in sorted(direct.items(), key=lambda kv: -len(kv[1])):
        where = ",".join(sorted({module_of(f) + "/" + os.path.basename(f) for f in decl_files[t]}))
        print(f"    {t}[{type_kind[t][0]}] {where}: {len(rs)}  " + " ".join(os.path.basename(r) for r in sorted(rs)[:8]))
    clean = set(core)
    while True:
        bad = {r for r in clean if any(not all(f in clean for f in decl_files[t]) for t in uses[r])}
        if not bad:
            break
        clean -= bad
    print(f"  Clean Core today (fixpoint): {len(clean)} files; would leak transitively: {len(core) - len(clean)}")
    by_mod = collections.Counter(module_of(r) for r in clean)
    print("  Clean by module: " + ", ".join(f"{m} {n}" for m, n in sorted(by_mod.items())))


if __name__ == "__main__":
    main()
