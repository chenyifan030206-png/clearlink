"""Linux lab only. Output destination categories, never addresses or payloads."""
import collections
import ipaddress
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

def normalize(value):
    obj=ipaddress.ip_address(value)
    return getattr(obj,"ipv4_mapped",None) or obj

ifaces=json.loads(subprocess.check_output(["ip","-j","address"]))
local={normalize(item["local"]) for iface in ifaces for item in iface["addr_info"]}
def kind(ip):
    if ip.is_unspecified: return "unspecified"
    if ip.is_loopback: return "loopback"
    if ip in local: return "interface"
    return "other"

def run(trace):
    proc=subprocess.run(["strace","-f","-s","0","-e","trace=connect,sendto,sendmsg,sendmmsg",
                         "-o",str(trace),sys.argv[1]],capture_output=True,timeout=25)
    counts=collections.Counter()
    for line in trace.read_text().splitlines():
        if "AF_INET" not in line: continue
        values=re.findall(r'(?:inet_addr\(|inet_pton\(AF_INET6, )"([^"]+)"',line)
        if not values: counts["unparsed"]+=1
        for value in values:
            op="connect" if "connect(" in line else "send"
            counts[op+"_"+kind(normalize(value))]+=1
    return dict(exit_code=proc.returncode,**counts)

with tempfile.TemporaryDirectory() as d:
    for index in range(30):
        print(json.dumps(dict(trial=index+1,**run(Path(d)/"trace"))),flush=True)
