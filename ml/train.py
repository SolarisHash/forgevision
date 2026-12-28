"""Fit normal patch prototypes, calibrate on separate images, export one CPU graph."""
import argparse
import hashlib
from pathlib import Path

import numpy as np
import onnx
import onnxruntime as ort
from PIL import Image
import torch
from torch import nn
import torch.nn.functional as F
from torchvision.models import resnet18, ResNet18_Weights


def load(path):
    with Image.open(path) as image:
        if image.size != (700, 700):
            raise ValueError(f"Unexpected image size: {path}")
        return torch.from_numpy(np.array(image.convert("RGB")))


class Detector(nn.Module):
    def __init__(self):
        super().__init__()
        net = resnet18(weights=ResNet18_Weights.IMAGENET1K_V1)
        self.shallow = nn.Sequential(*list(net.children())[:6])
        self.deep = net.layer3
        self.register_buffer("mean", torch.tensor([.485, .456, .406]).view(1, 3, 1, 1))
        self.register_buffer("std", torch.tensor([.229, .224, .225]).view(1, 3, 1, 1))
        axis = torch.linspace(-1, 1, 40)
        radius = (axis[:, None] ** 2 + axis[None, :] ** 2).sqrt()
        self.register_buffer("radius", radius.view(1, 1, 40, 40))
        self.register_buffer("centers", torch.empty(1024, 385))
        self.register_buffer("threshold", torch.ones(1))

    def patches(self, rgb):
        x = rgb.permute(0, 3, 1, 2).float() / 255
        x = F.interpolate(x, size=(320, 320), mode="bilinear", align_corners=False)
        a = self.shallow((x - self.mean) / self.std)
        b = self.deep(a)
        a = F.normalize(F.avg_pool2d(a, 3, 1, 1))
        b = F.normalize(F.avg_pool2d(b, 3, 1, 1))
        b = F.interpolate(b, size=(40, 40), mode="bilinear", align_corners=False)
        z = torch.cat((a, b, self.radius.expand(a.shape[0], -1, -1, -1)), dim=1)
        return z.flatten(2).transpose(1, 2)

    def forward(self, rgb):
        z = self.patches(rgb)
        distances = z.square().sum(-1, keepdim=True) + self.centers.square().sum(-1)
        distances = distances - 2 * (z @ self.centers.T)
        values = distances.amin(-1).clamp_min(0) / self.threshold
        return values.topk(4).values.mean(1), values.reshape(-1, 40, 40)


def fit_centers(z, count=1024):
    # Lloyd updates in small blocks keep peak memory bounded on CPU.
    centers = z[torch.randperm(len(z))[:count]].clone()
    for _ in range(10):
        sums = torch.zeros_like(centers)
        sizes = torch.zeros(count)
        bias = centers.square().sum(1)
        for block in z.split(2048):
            group = (bias - 2 * (block @ centers.T)).argmin(1)
            sums.index_add_(0, group, block)
            sizes += torch.bincount(group, minlength=count)
        used = sizes > 0
        centers[used] = sums[used] / sizes[used, None]
    return centers


@torch.no_grad()
def train(root, output):
    torch.manual_seed(606)
    torch.set_num_threads(4)
    paths = [root / "train" / "good" / f"{i:03}.png" for i in range(220)]
    if len({hashlib.sha256(p.read_bytes()).digest() for p in paths}) != 220:
        raise ValueError("Duplicate training or validation files")
    training = [p for i, p in enumerate(paths) if i % 5 != 4]
    validation = paths[4::5]
    model = Detector().eval()
    print("Extracting 176 normal images", flush=True)
    features = []
    for i in range(0, len(training), 4):
        batch = torch.stack([load(p) for p in training[i:i+4]])
        z = model.patches(batch)
        features.append(z[:, torch.randperm(1600)[:384]].reshape(-1, 385))
    print("Fitting 1,024 prototypes", flush=True)
    model.centers.copy_(fit_centers(torch.cat(features)))
    scores = torch.cat([model(load(p)[None])[0] for p in validation])
    model.threshold.copy_(torch.quantile(scores, .95).view(1))
    print("Validation threshold", model.threshold.item(), "signals", int((scores > model.threshold).sum()), "/44")
    output.parent.mkdir(exist_ok=True, parents=True)
    temp = output.with_suffix(".tmp.onnx")
    example = load(validation[0])[None]
    torch.onnx.export(model, example, str(temp), opset_version=17, dynamo=False,
                      input_names=["rgb"], output_names=["score", "heatmap"])
    graph = onnx.load(temp)
    onnx.helper.set_model_props(graph, {
        "forgevision": "metal-nut-v1", "threshold": str(model.threshold.item()),
        "training": "MVTec AD metal_nut, Bergmann et al. 2019, CC BY-NC-SA 4.0, non-commercial",
        "backbone": "torchvision ResNet18 IMAGENET1K_V1, frozen through layer3"
    })
    onnx.checker.check_model(graph)
    onnx.save(graph, temp)
    options = ort.SessionOptions()
    options.intra_op_num_threads = 2
    session = ort.InferenceSession(str(temp), options, providers=["CPUExecutionProvider"])
    for path in validation:
        x = load(path)[None]
        actual = session.run(None, {"rgb": x.numpy()})
        for result, expected in zip(actual, model(x), strict=True):
            np.testing.assert_allclose(result, expected.numpy(), atol=2e-5, rtol=2e-5)
    del session
    temp.replace(output)
    print("Verified score and heatmap on 44 images:", output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--output", type=Path, default=Path("data/metal-nut-v1.onnx"))
    args = parser.parse_args()
    train(args.root, args.output)
