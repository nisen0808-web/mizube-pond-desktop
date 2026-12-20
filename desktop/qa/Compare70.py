"""Compare the live release binaries on a D3D11 adapter, without desktop attachment.
Run in desktop/ after compiling qa/SaverMemory57.cs. Give a path to the RC68 reference.
One short-lived process per run. Medians here are snapshots, not lifetime peaks.
"""
import json
from pathlib import Path
import re
import statistics
import subprocess
import sys

probe = Path("SaverMemory57.exe").resolve()
builds = {"68": Path(sys.argv[1]).resolve(), "70": Path("Mizube.exe").resolve()}
modes = ("native", "efficient", "both", "bc7")
records = []


def execute(tag, mode):
    args = [str(probe), str(builds[tag]), mode]
    out = subprocess.run(args, stdout=subprocess.PIPE, check=True).stdout.decode("utf8", "replace")
    if "version=3.1.0-rc." + tag + " mode=" + mode + " size=7680x2160 " not in out:
        raise RuntimeError(out)
    if mode in ("bc7", "both") and ("bc7=6 " not in out or (tag == "70" and "packed68=6" not in out)):
        raise RuntimeError("Requires six BC7 assets and compatible hardware\n" + out)
    return out


def field(text, key):
    match = re.search(r"\b" + key + r"=([0-9.]+)", text)
    return float(match.group(1)) if match else None


expected = {}
for m in modes + ("fallback",):
    pairs = []
    for v in builds:
        log = execute(v, m)
        lines = [line for line in log.splitlines() if line.startswith("frame ")]
        print("frames", m, v, *lines, sep="\n", flush=True)
        pairs.append(lines)
    if len(pairs[0]) != 12 or pairs[0] != pairs[1]:
        raise RuntimeError("Frame mismatch " + m)
    expected[m] = pairs[0]
    print("PASS identical 12 native-size frames " + m, flush=True)

for i in range(5):
    for m in modes[i%4:] + modes[:i%4]:
        for v in (("68","70") if i%2 == 0 else ("70","68")):
            log = execute(v, m)
            if [line for line in log.splitlines() if line.startswith("frame ")] != expected[m]:
                raise RuntimeError("Frame mismatch during timing: " + m)
            print("round", i+1, v, m, log.strip(), flush=True)
            values = {k: field(log,k) for k in ("prepareMs","handoffMs","localMiB","nonLocalMiB","dedicatedMiB","sharedMiB")}
            if values["prepareMs"] is None:
                raise RuntimeError(log)
            records.append((m, v, values))

for m in modes:
    for v in builds:
        group = [x for mode, tag, x in records if mode == m and tag == v]
        for k in group[0]:
            series = [x[k] for x in group if x[k] is not None]
            if series:
                print("SUMMARY", m, v, k, "n", len(series), "median", round(statistics.median(series),3), "samples", json.dumps(series))
