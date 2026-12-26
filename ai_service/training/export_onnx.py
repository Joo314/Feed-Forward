"""Export the chosen models to ONNX for the service and write every chosen limit to one file.

  app/models/proof_detector.onnx  detector_v1 (hand / package / face), input 1x3x960x960 RGB 0..1,
                                  output 1x300x6 = x0, y0, x1, y1, score, class (NMS inside, scores >= 0.01)
  app/models/proof_brand.onnx     brand_v2 "is this our box?", input Nx3x224x224 RGB 0..1, output N
  app/models/proof_config.json    limits, each chosen on validation (see the files named in it)

    python training/export_onnx.py <datasets folder>
"""
import json
import shutil
import sys
from pathlib import Path

import torch

from train_brand import SIDE, Brand

APP = Path(__file__).resolve().parents[1] / "app" / "models"


def main() -> int:
    from ultralytics import YOLO
    root = Path(sys.argv[1])
    det, brand_run = root / "runs" / "detector_v1", root / "runs" / "brand_v2"
    load = lambda p: json.loads(p.read_text(encoding="utf-8"))  # noqa: E731

    onnx = YOLO(str(det / "weights" / "best.pt")).export(format="onnx", imgsz=960, simplify=True, nms=True, conf=0.01, iou=0.7)
    shutil.move(onnx, APP / "proof_detector.onnx")

    brand = Brand(det / "weights" / "best.pt")
    brand.load_state_dict(torch.load(brand_run / "brand.pt", weights_only=True))
    brand.eval()
    torch.onnx.export(brand, torch.zeros(1, 3, SIDE, SIDE), str(APP / "proof_brand.onnx"), input_names=["image"],
                      output_names=["ours"], dynamic_axes={"image": {0: "n"}, "ours": {0: "n"}}, opset_version=17,
                      dynamo=False)

    th = load(det / "thresholds.json")["classes"]
    cfg = {
        "detector": {"file": "proof_detector.onnx", "imgsz": 960, "classes": ["hand", "package", "face"],
                     "source": "datasets/runs/detector_v1/weights/best.pt"},
        "face": {**load(det / "face_rule.json")["rule"], "review_service_score": 0.70,
                 "chosen_in": "face_rule.json, face_bands.json"},
        "hand": {**load(det / "hand_rule.json")["rule"], "close_up_zooms": [1.5, 2.5], "top_boxes": 3,
                 "chosen_in": "hand_rule.json"},
        "package": {"min_score": th["package"]["threshold"], "chosen_in": "thresholds.json"},
        "brand": {"file": "proof_brand.onnx", "side": SIDE, "margin": 1.1, "pad": 114,
                  **{k: load(brand_run / "band_plain.json")[k] for k in ("accept_min", "sure_min")},
                  "chosen_in": "runs/brand_v2/band_plain.json"},
        "contact_max_gap": 0.10,
    }
    (APP / "proof_config.json").write_text(json.dumps(cfg, indent=2), encoding="utf-8")
    print(json.dumps(cfg, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
