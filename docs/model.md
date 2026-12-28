# Metal nut anomaly detector • 0.6.0

## Use and provenance

This is an offline, non-commercial research prototype for centered metal nuts under the lighting and framing of [MVTec AD](https://www.mvtec.com/research-teaching/datasets/mvtec-ad). P. Bergmann, M. Fauser, D. Sattlegger and C. Steger, CVPR 2019. Dataset license [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/). See [the original benchmark](vision.md) for the exact mirror revision. Use separately authorized data and weights before commercial deployment. No images or trained weights are tracked by Git.

The [TorchVision ResNet-18 IMAGENET1K_V1 weights](https://download.pytorch.org/models/resnet18-f37072fd.pth) are frozen through layer 3. Only the normal patch reference and alarm threshold were fitted locally. The .NET client uses Microsoft.ML.OnnxRuntime 1.23.2 (MIT) on CPU. The model supplied privately for this run has SHA-256 `b44ed8ec32ca1d7007856bbc5bc4f4102c88518dc4aa29d4dc2cc12a0d04543a`. Only open trusted models.

## Method and split

- The 220 normal training images are numbered 000–219. Every fifth file starting at 004 goes to validation (44), leaving 176 to fit the reference. All 335 PNG files including test have distinct SHA-256 digests. Physical lot IDs are unavailable. Image separation does not prove separation by physical part.
- PyTorch uses seed 606 and a 320 × 320 bilinear resize with ImageNet normalization. Pooled layer 2 and 3 features plus radial position yield 385 values per patch. Ten Lloyd iterations fit 1,024 centroids from 67,584 sampled patches.
- The raw score averages the four largest squared distances to the nearest centroid. The 95th percentile of validation scores (0.50722635) normalizes the output. Three of 44 validation images exceeded it. The threshold was fixed before test evaluation.
- ONNX opset 17 takes RGB uint8 named `rgb`, shape [1,700,700,3]. Outputs are float32 `score` [1] and `heatmap` [1,40,40]. The metadata key `forgevision` must equal `metal-nut-v1`. A score above 1 signals an anomaly. Its strongest patch is highlighted. The model does not name defects. Localization against masks has not been evaluated.
- Both methods share the framing checks. Unusable inputs request manual review. Synthetic examples are outside the training distribution. The detector has no authority over the conveyor or stored lots.

## Comparison

Same 115 held-out test images, .NET 10.0.405 Release on Linux x64, Intel Xeon Platinum 8573C. One sequential pass per method including decode and annotated PNG encoding. File reads, session construction and WPF rendering are excluded. ONNX uses two intra-op threads. Wall times vary by machine and load.

| Outcome | OpenCV | ONNX |
| --- | ---: | ---: |
| Bent detected | 2/25 | 25/25 |
| Color detected | 8/22 | 22/22 |
| Flip detected | 11/23 | 23/23 |
| Scratch detected | 1/23 | 23/23 |
| Defects missed | 71/93 | 0/93 |
| False rejects | 1/22 | 2/22 |
| Manual reviews | 0/115 | 0/115 |
| Median latency | 19.62 ms | 65.56 ms |
| Nearest-rank p95 | 35.57 ms | 114.91 ms |

Normal images 012 and 016 exceeded the ONNX limit. No threshold adjustment was made after evaluation. The small test set and single acquisition domain limit generalization. Validate independently on new parts, lots and lighting before making deployment decisions.

All 44 validation scores and maps passed PyTorch vs ONNX Runtime checks at absolute and relative tolerances of 0.00002. On all 115 test images, Python/Pillow and C#/OpenCvSharp decoding led to identical decisions and maximum absolute score difference below 0.000000053.

## Reproduce with Windows Git Bash

Place the separately obtained dataset at `data/metal_nut` with train/good and test subfolders. The first run downloads the pretrained backbone. Use Python 3.12 x64. Keep the output path separate from any existing model you want to retain.

```bash
py -3.12 -m venv .venv
source .venv/Scripts/activate
python -m pip install torch==2.8.0 torchvision==0.23.0 --index-url https://download.pytorch.org/whl/cpu
python -m pip install -r ml/requirements.txt
python ml/train.py data/metal_nut --output data/retrained.onnx
dotnet build ForgeVision.slnx -c Release
bench=tools/ForgeVision.Benchmark/bin/Release/net10.0/ForgeVision.Benchmark.dll
dotnet "$bench" data/metal_nut/test > data/cv.csv
dotnet "$bench" data/metal_nut/test data/retrained.onnx > data/ai.csv
python tools/vision_report.py data/cv.csv
python tools/vision_report.py data/ai.csv
python ml/verify.py data/metal_nut data/retrained.onnx data/ai.csv
FORGEVISION_MODEL="$(cygpath -w "$PWD/data/retrained.onnx")" dotnet test tests/ForgeVision.Vision.Tests -c Release
```

The two model-dependent tests skip when FORGEVISION_MODEL is unset. Retraining on different platforms can produce different centroids. Use the same model file for cross-runtime comparisons. The pinned PyTorch exporter uses the legacy TorchScript path and may print a deprecation warning.
