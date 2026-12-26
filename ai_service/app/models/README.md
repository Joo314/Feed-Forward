# Model files

| File | What it does | Source | License |
|---|---|---|---|
| `face_detection_yunet_2023mar.onnx` | Face detector (YuNet) | OpenCV Zoo, `huggingface.co/opencv/face_detection_yunet` | MIT (Shiqi Yu) |
| `blaze_face_short_range.tflite` | Face detector (BlazeFace) | Google MediaPipe model storage | Apache 2.0 according to secondary sources; confirm on Google's model card before release |
| `hand_landmarker.task` | Hand detector (MediaPipe Hands) | Google MediaPipe model storage | Apache 2.0 according to secondary sources; confirm on Google's model card before release |
| `proof_detector.onnx` | Our detector: hand, package, face (YOLO26s, 960 px, NMS inside) | Trained by us (`training/train.py`, run detector_v1), exported by `training/export_onnx.py` | Ultralytics YOLO26 is AGPL-3.0: our trained weights fall under it; check before any closed release |
| `proof_brand.onnx` | "Is this a Feed Forward box?" (brand_v2, on detector_v1 layers) | Trained by us (`training/train_brand.py`), exported by `training/export_onnx.py` | Same as above |
| `proof_config.json` | Every limit of the photo decision, each chosen on validation | Written by `training/export_onnx.py` | - |
| `model_versions.json` | Version, training period, metrics and SHA-256 of every component (`GET /models`, FR-31). Change a model file only together with a new version here: the service refuses to start otherwise | Written by hand from the evaluation results | - |

SHA-256:
- `face_detection_yunet_2023mar.onnx` 8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4
- `blaze_face_short_range.tflite` b4578f35940bf5a1a655214a1cce5cab13eba73c1297cd78e1a04c2380b0152f
- `hand_landmarker.task` fbc2a30080c3c557093b5ddfc334698132eb341044ccee322ccf8bcf3607cde1
- `proof_detector.onnx` 08685e13d0adfc518482135610fbf8c33d3f1b8dd728d1d532c6826690645f6f
- `proof_brand.onnx` 1af8e4c8137ca4044c34818fe8212f8c9d6a54d1f1d5e4de76881ec9d01bb222
