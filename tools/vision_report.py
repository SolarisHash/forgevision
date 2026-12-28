"""Summarize ForgeVision benchmark rows for the MVTec AD metal nut test split."""
import csv
import math
import statistics
import sys
from collections import Counter

expected = {"bent": 25, "color": 22, "flip": 23, "good": 22, "scratch": 23}
with open(sys.argv[1], encoding="utf-8-sig", newline="") as stream:
    rows = list(csv.DictReader(stream))
if Counter(r["label"] for r in rows) != expected or len({(r["label"], r["file"]) for r in rows}) != 115:
    raise SystemExit("Expected the complete metal_nut/test split, one row per image.")
counts = Counter((r["label"], r["decision"]) for r in rows)
for label in expected:
    print(label, {key: counts[label, key] for key in ("Accept", "Reject", "Review")})
print("Missed defects:", sum(counts[label, "Accept"] for label in expected if label != "good"), "/ 93")
print("False rejects:", counts["good", "Reject"], "/ 22")
print("Manual review:", sum(r["decision"] == "Review" for r in rows), "/ 115")
times = sorted(float(r["ms"]) for r in rows)
print("Median / p95 (ms):", statistics.median(times), times[math.ceil(0.95 * len(times)) - 1])
