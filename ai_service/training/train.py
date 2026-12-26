"""Train the hand / package / face detector (Ultralytics YOLO) on the RTX 4050.

    python training/train.py <datasets folder> [--model yolo26s.pt] [--epochs 60] [--imgsz 960] [--fraction 1.0]

Round 2 fine-tunes the round-1 detector on the round-2 train list (same val/test):
    python training/train.py <datasets> --init runs/detector_v1/weights/best.pt --data yolo_r2 \
        --name detector_v2 --epochs 20 --lr0 0.002 --batch 3 --workers 2 --vram-cap 0.92

Weights are downloaded into <datasets>/weights and runs are written to <datasets>/runs,
so nothing lands outside the project folder.
"""
import argparse
import sys
from pathlib import Path


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--model", default="yolo26s.pt")
    ap.add_argument("--epochs", type=int, default=60)
    ap.add_argument("--imgsz", type=int, default=960)     # small faces need a large input
    ap.add_argument("--batch", type=float, default=0.8)   # share of GPU memory to use
    ap.add_argument("--fraction", type=float, default=1.0)
    ap.add_argument("--name", default="detector")
    ap.add_argument("--resume", action="store_true")      # continue <runs>/<name>/weights/last.pt
    ap.add_argument("--workers", type=int)                # data-loader processes (resume only)
    ap.add_argument("--vram-cap", type=float)             # share of GPU memory PyTorch may hold
    ap.add_argument("--init")                             # start from these weights (path under <datasets>)
    ap.add_argument("--data", default="yolo")             # folder under <datasets> with data.yaml
    ap.add_argument("--lr0", type=float)                  # first learning rate (lower when fine-tuning)
    a = ap.parse_args(argv)
    from ultralytics import YOLO

    root = Path(a.root)
    if a.resume:                                          # same epochs, optimizer, LR schedule and EMA
        extra = {"batch": int(a.batch)} if a.batch >= 1 else {}  # images per batch; gradients still accumulate to 64
        if a.workers is not None:
            extra["workers"] = a.workers                          # fewer loader processes when RAM is short
        model = YOLO(str(root / "runs" / a.name / "weights" / "last.pt"))
        cap(model, a.vram_cap)
        model.train(resume=True, **extra)
        return 0
    (root / "weights").mkdir(exist_ok=True)
    model = YOLO(str(root / a.init) if a.init else str(root / "weights" / a.model))
    cap(model, a.vram_cap)
    batch = int(a.batch) if a.batch >= 1 else a.batch     # >= 1 means images per batch
    # optimizer "auto" ignores lr0, so a fine-tune names MuSGD (what "auto" picked in round 1, at 0.01)
    extra = {"lr0": a.lr0, "optimizer": "MuSGD", "warmup_epochs": 1} if a.lr0 else {}
    model.train(
        data=str(root / a.data / "data.yaml"), epochs=a.epochs, imgsz=a.imgsz, batch=batch,
        fraction=a.fraction, patience=15, cos_lr=True, close_mosaic=min(10, max(2, a.epochs // 4)), seed=2027,
        deterministic=True, workers=a.workers or 4, project=str(root / "runs"), name=a.name, exist_ok=True,
        plots=True, **extra)
    return 0


def cap(model, vram_cap):
    """Windows lets CUDA spill past the card into system RAM, which makes training ~10x slower.
    A cap makes PyTorch free its cached blocks and reuse them instead of growing past the card."""
    if not vram_cap:
        return
    import torch
    torch.cuda.set_per_process_memory_fraction(vram_cap)
    steps = [0]

    def _trim(trainer):                                   # hand fragmented cache back every 500 steps
        steps[0] += 1
        if steps[0] % 500 == 0:
            torch.cuda.empty_cache()
    model.add_callback("on_train_batch_end", _trim)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
