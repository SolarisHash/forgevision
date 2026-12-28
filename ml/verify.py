"""Cross-check every C# benchmark score using an independent image decoder."""
import argparse
import csv
import hashlib
from pathlib import Path
import numpy as np
from PIL import Image
import onnxruntime as ort

parser = argparse.ArgumentParser()
parser.add_argument("root", type=Path)
parser.add_argument("model", type=Path)
parser.add_argument("results", type=Path)
args = parser.parse_args()
images = list((args.root / "train/good").glob("*.png"))
test = list((args.root / "test").glob("*/*.png"))
if len(images) != 220 or len(test) != 115 or len({hashlib.sha256(p.read_bytes()).digest() for p in images + test}) != 335:
    raise ValueError("Incomplete or duplicated dataset")
with args.results.open(encoding="utf-8-sig", newline="") as stream:
    rows = list(csv.DictReader(stream))
lookup = {(r["label"], r["file"]): r for r in rows}
if len(rows) != len(test) or len(lookup) != len(test):
    raise ValueError("Missing or repeated results")
options = ort.SessionOptions()
options.intra_op_num_threads = 2
session = ort.InferenceSession(str(args.model), options, providers=["CPUExecutionProvider"])
errors = []
for path in test:
    row = lookup[path.parent.name, path.name]
    with Image.open(path) as image:
        rgb = np.array(image.convert("RGB"))[None]
    score = float(session.run(["score"], {"rgb": rgb})[0][0])
    errors.append(abs(score - float(row["score"])))
    if not np.isclose(score, float(row["score"]), atol=2e-5, rtol=2e-5) or row["decision"] != ("Reject" if score > 1 else "Accept"):
        raise ValueError(f"Mismatch for {path}")
print("Verified", len(errors), "predictions. Maximum absolute difference:", max(errors))
