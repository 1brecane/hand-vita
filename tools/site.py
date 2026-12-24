#!/usr/bin/env python3
"""Shows the calls and tests just before the null check that leads to a throw. usage: site.py <symbol part> <return address, last 6+ hex digits>"""
import subprocess, sys, re
so = "work/play/game/GameAssembly.so"
sym, ret = sys.argv[1], int(sys.argv[2], 16)
nm = subprocess.run(f"nm -S {so} | grep -F '{sym}' | grep -i ' t '", shell=True, capture_output=True, text=True).stdout.split("\n")[0].split()
a, n = int(nm[0], 16), int(nm[1], 16)
ret = (a & ~0xffffff) | (ret & 0xffffff)
d = subprocess.run(["objdump", "-dC", "--no-show-raw-insn", f"--start-address={a}", f"--stop-address={a+n}", so], capture_output=True, text=True).stdout.split("\n")
L = [l for l in d if re.match(r"\s+[0-9a-f]+:", l)]
ad = [int(l.split(":")[0], 16) for l in L]
i = ad.index(ret) if ret in ad else len(ad)
t = ad[i - 1]
print(f"== {nm[-1]} throw at {t:x}")
# the block that throws may begin a little earlier
starts = [x for x in ad if t - 24 <= x <= t]
for k, l in enumerate(L):
    m = re.search(r"\sj\w+\s+([0-9a-f]+)", l)
    if m and int(m[1], 16) in starts:
        print("\n".join(x[:150] for x in L[max(0, k - int(sys.argv[3]) if len(sys.argv) > 3 else k - 14):k + 1])); print("   --")
