"""Face in three bands on val/test: retake (face_rule.json), review (current service face score >= 0.70,
app/photo.py Limits.review), accept. Needs face_second_look_scores.json and service_face_*.json.

    python training/face_bands.py      -> runs/detector_v1/face_bands.json
"""
import json
import os
V1="D:/ACU/مشروع التخرج/datasets/runs/detector_v1/"
R="D:/ACU/مشروع التخرج/datasets/runs/"+os.environ.get("DETECTOR","detector_v1")+"/"
S={};[S.update(json.load(open(V1+f"service_face_{k}.json"))) for k in range(3)]
F=json.load(open(R+"face_second_look_scores.json"))
RULE=json.load(open(R+"face_rule.json"))["rule"]
isf=lambda c:any(s>=RULE["high"] or(s>=RULE["low"] and q>=RULE["confirm"]) for s,q in c)
out={}
for sp in("val","test"):
    rows=[(r["face"],isf(r["c"]),max(S.get(r["img"],[0]) or[0])>=.70) for r in F[sp]]
    P=sum(r[0] for r in rows);N=len(rows)-P
    out[sp]={"faces":P,"no_face":N,"retake":sum(f and a for f,a,s in rows),"caught_retake_or_review":sum(f and(a or s) for f,a,s in rows),
             "missed":sum(f and not(a or s) for f,a,s in rows),"no_face_retake":sum((not f) and a for f,a,s in rows),"no_face_review":sum((not f) and s and not a for f,a,s in rows)}
print(out);json.dump(out,open(R+"face_bands.json","w"),indent=1)
