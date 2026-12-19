"""Classify same-process probe results without persisting addresses."""
import concurrent.futures
import re
import subprocess
import sys
import time

mode, probe = sys.argv[1:]
types = dict(enumerate(("unknown","host","srflx","prflx","relay")))
families = {1:"IPv4",2:"IPv6"}

def one(i):
    start = time.monotonic()
    try:
        proc = subprocess.run([probe], timeout=16, capture_output=True, text=True)
    except subprocess.TimeoutExpired:
        return f"{mode},{i},null,timeout,unknown,unknown,unknown"
    match = re.search(r"local=(\d+) remote=(\d+) family=(\d+)",proc.stdout)
    a,b,f = map(int,match.groups()) if match else (0,0,0)
    elapsed = round((time.monotonic()-start)*1000)
    result = "delivered" if proc.returncode==0 and match else f"exit_{proc.returncode}"
    return f"{mode},{i},{elapsed},{result},{types[a]},{types[b]},{families.get(f,'unknown')}"

with concurrent.futures.ThreadPoolExecutor(5 if mode=="blocked" else 1) as pool:
    for line in pool.map(one, range(1,31)):
        print(line, flush=True)
