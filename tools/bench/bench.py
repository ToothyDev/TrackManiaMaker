#!/usr/bin/env python3
"""Benchmarks builds of the command line against each other (issue #53).

  bench.py run <out.jsonl> --exe before=<path> [--exe after=<path>] [--types a,b] [--times 30,60] [--seeds 0-4] [--limit 120]
  bench.py table <out.jsonl> [<more.jsonl> ...]

`run` takes the builds in turn for every (type, time, seed), one process at a time, so a machine that gets slower or faster hits them alike.
Each line of the output: build, type, time, seed, wall and CPU seconds (process start included), peak memory (MB), the spec's SHA-256
(null: no track found) and whether it was stopped at the limit. A run already in the file is not repeated: a stopped benchmark goes on.
`table` prints the mean per type and time, builds side by side, and how many specs are byte-identical.
"""
import argparse, hashlib, json, os, signal, statistics, subprocess, sys, tempfile, threading, time

ALL = ["plain", "tech", "fullspeed", "dirt", "chaos", "amplified", "race/platform", "race/banked", "race/hills", "race/dirt",
       "speed/no-stunts", "speed/stunts", "speed/dirt", "obstacle/stunts", "obstacle/hazards", "obstacle/platform"]


def seeds_of(text):
    out = []
    for part in text.split(","):
        a, _, b = part.partition("-")
        out += range(int(a), int(b or a) + 1)
    return out


def run_one(exe, type_, seconds, seed, limit):
    with tempfile.TemporaryDirectory() as folder:
        spec = os.path.join(folder, "t.json")
        args = [exe, "generate", "--environment", "Stadium", "--seed", str(seed), "--time", str(seconds), "-o", spec]
        if type_ != "plain":
            args += ["--type", type_]
        start = time.perf_counter()
        process = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
        stopped = threading.Event()
        timer = threading.Timer(limit, lambda: (stopped.set(), process.send_signal(signal.SIGKILL)))
        timer.start()
        error = process.stderr.read().decode()
        _, status, usage = os.wait4(process.pid, 0)
        wall = time.perf_counter() - start
        timer.cancel()
        process.returncode = os.waitstatus_to_exitcode(status)
        sha = hashlib.sha256(open(spec, "rb").read()).hexdigest()[:16] if process.returncode == 0 else None
        if sha is None and not stopped.is_set() and "track found for seed" not in error:
            sys.exit(f"{' '.join(args)}\nfailed: {error[:2000]}")
        return dict(wall=round(wall, 3), cpu=round(usage.ru_utime + usage.ru_stime, 3), mb=usage.ru_maxrss // 1024, spec=sha, stopped=stopped.is_set())


def run(a):
    builds = [e.split("=", 1) for e in a.exe]
    done = set()
    if os.path.exists(a.out):
        done = {(r["build"], r["type"], r["time"], r["seed"]) for r in map(json.loads, open(a.out))}
    with open(a.out, "a") as out:
        for seed in seeds_of(a.seeds):
            for seconds in map(int, a.times.split(",")):
                for type_ in (ALL if a.types == "all" else a.types.split(",")):
                    for name, exe in builds if seed % 2 == 0 else reversed(builds):
                        if (name, type_, seconds, seed) in done:
                            continue
                        r = dict(build=name, type=type_, time=seconds, seed=seed, **run_one(exe, type_, seconds, seed, a.limit))
                        out.write(json.dumps(r) + "\n")
                        out.flush()


def table(a):
    rows = [json.loads(line) for f in a.files for line in open(f)]
    builds = list(dict.fromkeys(r["build"] for r in rows))
    by = {(r["build"], r["type"], r["time"], r["seed"]): r for r in rows}
    kinds = sorted({(r["type"], r["time"]) for r in rows}, key=lambda k: (k[1], ALL.index(k[0]) if k[0] in ALL else 99))
    print("| type | s | n | " + " | ".join(f"{b}: wall (max) / CPU / found" for b in builds) + (" | faster | CPU | same specs |" if len(builds) == 2 else " |"))
    print("|---" * (3 + len(builds) + (3 if len(builds) == 2 else 0)) + "|")
    totals = {b: [0, 0] for b in builds}
    for type_, seconds in kinds:
        seeds = sorted(s for s in {r["seed"] for r in rows} if all((b, type_, seconds, s) in by for b in builds))
        if not seeds:
            continue
        cells, means = [], []
        for b in builds:
            rs = [by[b, type_, seconds, s] for s in seeds]
            wall, cpu = statistics.mean(r["wall"] for r in rs), statistics.mean(r["cpu"] for r in rs)
            totals[b][0] += sum(r["wall"] for r in rs); totals[b][1] += sum(r["cpu"] for r in rs)
            means.append((wall, cpu))
            cells.append(f"{wall:.2f} ({max(r['wall'] for r in rs):.1f}) / {cpu:.1f} / {sum(r['spec'] is not None for r in rs)}")
        line = f"| {type_} | {seconds} | {len(seeds)} | " + " | ".join(cells)
        if len(builds) == 2:
            same = sum(by[builds[0], type_, seconds, s]["spec"] == by[builds[1], type_, seconds, s]["spec"] for s in seeds)
            line += f" | {means[0][0] / means[1][0]:.2f}x | {means[0][1] / means[1][1]:.2f}x | {same}/{len(seeds)}"
        print(line + " |")
    print("\nAll runs: " + "; ".join(f"{b} {w:.0f} s wall, {c:.0f} s CPU" for b, (w, c) in totals.items()))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(required=True)
    r = sub.add_parser("run"); r.set_defaults(go=run)
    r.add_argument("out"); r.add_argument("--exe", action="append", required=True); r.add_argument("--types", default="all")
    r.add_argument("--times", default="30,60"); r.add_argument("--seeds", default="0-4"); r.add_argument("--limit", type=float, default=120)
    t = sub.add_parser("table"); t.set_defaults(go=table); t.add_argument("files", nargs="+")
    args = p.parse_args()
    args.go(args)
