# Evaluation

Run from `ai_service/evaluation` with `..\.venv\Scripts\python`:

1. `simulate.py`: ranking simulation (synthetic data), writes `simulation_results.json`
2. `photo_dataset.py`: selects and downloads COCO val2017 photos (needs the COCO 2017 annotations in `coco/annotations`)
3. `photo_extract.py original rotated dark`: raw evidence for every photo
4. `photo_train.py`: trains the decision model on the calibration part
5. `photo_report.py` and `photo_curve.py`: results on the unseen test part

`coco/` holds other people's photos: use it for testing only and do not publish it.
