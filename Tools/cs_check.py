"""Does the game's C# compile, without Unity: python Tools/cs_check.py [assembly…] (Stealth.Core, Stealth.Game, Stealth.Editor…; none: all).
Takes the compiler's settings of Unity's last compile (Library/Bee), puts today's files of each assembly's folder into them and compiles the
assemblies, each after those it needs, into a temporary folder. The project is only read, so several may run at once. Prints the errors; 1 if there are any."""
import glob
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading

os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
G = "Assets/_Game"
FOLDERS = {"Stealth.Core": f"{G}/Scripts/Core", "Stealth.Game": f"{G}/Scripts", "Stealth.UI": f"{G}/Scripts/UI", "Stealth.Net": f"{G}/Scripts/Net", "Stealth.Dev": f"{G}/Scripts/Dev",
           "Stealth.Editor": f"{G}/Editor", **{f"Stealth.Tests.{t}": f"{G}/Tests/{t}" for t in ("Core", "Game", "UI", "Net", "Project")}}
bee = os.path.dirname(max(glob.glob("Library/Bee/artifacts/*E.dag/Stealth.Core.rsp"), key=os.path.getmtime)).replace("\\", "/")
editor = re.search(r'"([^"]*/Editor/Data)/', open(f"{bee}/Stealth.Core.rsp", encoding="utf-8").read()).group(1)
dotnet = next(p for p in glob.glob(f"{editor}/**/dotnet.exe", recursive=True))
csc = next(p for p in glob.glob(f"{editor}/**/csc.dll", recursive=True) if "bincore" in p.replace("\\", "/"))
want, out = sys.argv[1:] or list(FOLDERS), tempfile.mkdtemp(prefix="cs_check_")
text = {n: open(f"{bee}/{n}.rsp", encoding="utf-8").read() for n in FOLDERS}
needs = {n: [m for m in FOLDERS if m != n and f"/{m}.ref.dll" in text[n]] for n in FOLDERS}
todo = set(want) | {m for w in want for m in needs[w]}
done = {n: threading.Event() for n in todo}
failed = set()


def compile_one(name):
    for m in needs[name]:
        done[m].wait()
    if failed & set(needs[name]):
        failed.add(name)
        done[name].set()
        return
    with room:
        deeper = [f + "/" for n, f in FOLDERS.items() if n != name and f.startswith(FOLDERS[name] + "/")]
        files = [p.replace("\\", "/") for p in glob.glob(FOLDERS[name] + "/**/*.cs", recursive=True)]
        files = [p for p in files if not any(p.startswith(d) for d in deeper)]
        keep = [x for x in text[name].splitlines() if not re.match(r'"?Assets/', x) and not x.startswith(("-out:", "-refout:", "-analyzer", "/analyzer"))]
        keep = [re.sub(re.escape(bee) + r"/(Stealth\.[\w.]+)\.ref\.dll", lambda m: f"{out}/{m[1]}.dll".replace("\\", "/"), x) for x in keep]
        mine = f"{out}/{name}.rsp"
        open(mine, "w", encoding="utf-8").write("\n".join([*keep, f'-out:"{out}/{name}.dll"', *(f'"{p}"' for p in files)]))
        run = subprocess.run([dotnet, "exec", csc, "/nostdlib", "/noconfig", "@" + mine], capture_output=True, text=True, encoding="utf-8", errors="replace")
    errors = list(dict.fromkeys(x for x in run.stdout.splitlines() if ": error " in x or x.startswith("error ")))
    if run.returncode:
        failed.add(name)
    print("\n".join([f"{name} " + ("OK" if not run.returncode else f"{len(errors)} errors"), *errors]), flush=True)
    done[name].set()


room = threading.Semaphore(3)
threads = [threading.Thread(target=compile_one, args=(n,)) for n in todo]
for t in threads:
    t.start()
for t in threads:
    t.join()
shutil.rmtree(out, ignore_errors=True)
sys.exit(bool(failed))
