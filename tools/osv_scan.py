"""Query public package coordinates only. No local paths, code or binaries."""
import csv,json,urllib.request
from pathlib import Path
queries=[]
names=[]
for row in csv.DictReader(open("reports/source_and_license_lock.csv")):
    if len(row["revision"])==40 and row["component"]!="ClearLink":
        names.append(row["component"])
        queries.append({"commit":row["revision"]})
for c in json.loads(Path("reports/android.cdx.json").read_text())["components"]:
    names.append(c["purl"])
    queries.append({"package":{"ecosystem":"Maven","name":c["group"]+":"+c["name"]},"version":c["version"]})
req=urllib.request.Request("https://api.osv.dev/v1/querybatch",json.dumps({"queries":queries}).encode(),
                           {"Content-Type":"application/json"})
with urllib.request.urlopen(req,timeout=20) as r:
    results=json.load(r)["results"]
if len(results)!=len(queries): raise ValueError("incomplete batch")
Path("reports/osv.json").write_text(json.dumps(dict(zip(names,results)),indent=2)+"\n")
print("records",len(results),"with matches",sum(bool(r.get("vulns")) for r in results))
