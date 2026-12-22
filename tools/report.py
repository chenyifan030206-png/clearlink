"""Generate evidence crosswalk and local artifact hashes from the repository root."""
import csv,hashlib,json,re
from pathlib import Path
out=Path("reports")
def write(name,obj):
    (out/name).write_text(json.dumps(obj,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

files=[]
for filename,signature in [("ClearLink.exe","unsigned MinGW x64"),("ClearLink-arm64.apk","Android debug v2")]:
    p=Path("dist")/filename
    files.append(dict(file=p.name,bytes=p.stat().st_size,sha256=digest(p),signature=signature))
write("build_manifest.json",dict(version="0.3-lab",base="8d1b7b55c3caf01d517f06f9ea9e53764692acd5",
    local_build=dict(android="5428d3c1be91d3c6805611ccedce6b0c357d1a46",windows="22b288b4fff13312f528398b1888b116a55b9d87"),artifacts=files,
    sample_sha256=digest(Path("apps/android/src/main/res/raw/pattern.mp4")),
    baseline_ci_commit="74166a7e285e6a22cb6169ab8f0e99764fc703f9",
    baseline_ci="https://github.com/chenyifan030206-png/clearlink/actions/runs/50430490115",
    baseline_ci_artifacts={"msvc":17284689381,"android_debug":17284644721}))
with (out/"resources.csv").open("w",newline="") as f:
    w=csv.writer(f)
    w.writerow(["artifact","bytes","idle_cpu","private_ws","pss","evidence"])
    for a in files:
        w.writerow([a["file"],a["bytes"],"null","null","null","STATIC"])
directions=["Android-Windows","Windows-Android","Windows-Windows","Android-Android"]
with (out/"capability_matrix.csv").open("w",newline="") as f:
    w=csv.writer(f)
    w.writerow(["controller_host","capability","identity","production_signature","real_device","status"])
    for direction in directions:
        for cap in "view tap scroll text navigation multitouch audio clipboard files switch_display".split():
            w.writerow([direction,cap,"NOT_RUN","BLOCKED","NOT_RUN","NOT_RUN"])
with (out/"latency.csv").open("w",newline="") as f:
    w=csv.writer(f)
    w.writerow(["controller_host","scenario","events","p50_ms","p95_ms","p99_ms","status"])
    for direction in directions:
        for scenario in ("720p30","1080p60"):
            w.writerow([direction,scenario,"null","null","null","null","NOT_RUN"])
evidence={
"N-01":"connections.csv","N-02":"rerun.txt","N-04":"ci_connections.csv","N-06":"connections.csv",
"P-01":"rerun.txt","P-05":"mf.txt","P-07":"sanitizers.txt","P-08":"apk.txt",
"S-01":"rerun.txt","S-05":"sanitizers.txt","S-06":"files.txt",
"M-01":"steps.csv","M-02":"steps.csv","M-04":"rerun.txt","M-06":"files.txt",
"U-01":"../docs/R0.md","U-02":"source_and_license_lock.csv","U-03":"capability_matrix.csv","U-04":"resources.csv"}
rows=[]
for line in Path("docs/V03.md").read_text(encoding="utf8").splitlines():
    if not re.match(r"^\| [NPSMU]-\d\d /",line): continue
    _,label,requirement,acceptance,_=line.split("|")
    key=label.strip().split()[0]
    status="PARTIAL" if key in evidence else "BLOCKED" if key=="N-05" else "NOT_RUN"
    rows.append([key,status,evidence.get(key,""),requirement.strip(),acceptance.strip()])
assert len(set(r[0] for r in rows))==33
with (out/"r0_findings.csv").open("w",newline="",encoding="utf8") as f:
    w=csv.writer(f)
    w.writerow(["id","status","partial_evidence","requirement","remaining_acceptance"])
    w.writerows(rows)
write("status.json",dict(gates={f"G{i}":"PARTIAL" for i in range(6)},G6="NOT_RUN",
    real_device_directions_passed=0,production_control_enabled=False,release="BLOCKED",
    assisted="BLOCKED",assisted_reason="BLOCKED_OPTIONAL",ci="PASS",limitations="BLOCKERS.md"))
