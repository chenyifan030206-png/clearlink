"""Use Gradle debugRuntimeClasspath output and local Maven metadata."""
from pathlib import Path
import sys, re, csv, hashlib, json
import xml.etree.ElementTree as ET

cache = Path.home()/".gradle/caches/modules-2/files-2.1"
resolved = set()
for line in Path(sys.argv[1]).read_text(encoding="utf8").splitlines():
    if "(c)" in line or "FAILED" in line:
        continue
    match = re.search(r"--- ([\w.-]+):([\w.-]+)(?::([^ ]+))?(?: -> ([^ ]+))?",line)
    if not match:
        continue
    g,a,v,new = match.groups()
    if new or v:
        resolved.add((g,a,new or v))

components=[]
with open("reports/android_runtime.csv","w",newline="",encoding="utf8") as output:
    writer=csv.writer(output)
    writer.writerow(["group","module","version","POM_license","cached_artifact","sha256"])
    for g,a,v in sorted(resolved):
        d=cache/g/a/v
        pom=next(d.glob("*/*.pom"),None)
        license_name="REVIEW"
        if pom:
            node=ET.parse(pom).find(".//{*}licenses/{*}license/{*}name")
            if node is not None:
                license_name=node.text
        files=sorted([*d.glob("*/*.aar"),*d.glob("*/*.jar")])
        component=dict(type="library",group=g,name=a,version=v,purl=f"pkg:maven/{g}/{a}@{v}")
        components.append(component)
        for f in files or [pom]:
            digest=hashlib.sha256(f.read_bytes()).hexdigest() if f else None
            writer.writerow([g,a,v,license_name,f.name if f else None,digest])
Path("reports/android.cdx.json").write_text(json.dumps(dict(bomFormat="CycloneDX",specVersion="1.5",
    version=1,components=components),indent=2)+"\n")
print(len(components),"Gradle components including metadata")
