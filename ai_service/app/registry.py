"""Model versions served by this AI service (FR-31, Section 5.16).

GET /models lists one entry per component in the shape of the backend's ModelVersions table
(ModelType, Version, ArtifactUri, TrainingPeriod, Metrics). The backend copies a new entry into
ModelVersions and sets ActivatedAt; every answer of the service names the same version.
The entries live in models/model_versions.json; each artifact's SHA-256 is checked at start-up,
so a changed model file without a new version stops the service instead of being served silently.
"""
import hashlib
import json
from pathlib import Path

MODELS = Path(__file__).with_name("models")
REGISTRY = MODELS / "model_versions.json"
MODEL_TYPES = {"Forecast", "DeliveryRisk", "ProofCheck", "Ranking", "Optimization", "Chat"}


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def load(served: dict[str, str]) -> list[dict]:
    """served: ModelType -> version the code answers with. Raises on any mismatch."""
    entries = json.loads(REGISTRY.read_text(encoding="utf-8"))
    seen = {}
    for entry in entries:
        kind = entry["modelType"]
        if kind not in MODEL_TYPES:
            raise RuntimeError(f"unknown modelType {kind}")
        if kind in seen:
            raise RuntimeError(f"two entries for {kind}")
        seen[kind] = entry["version"]
        # column sizes of the backend's ModelVersions table
        if len(entry["version"]) > 20 or len(entry["trainingPeriod"]) > 50 or len(entry["artifactUri"]) > 500:
            raise RuntimeError(f"{kind}: a field is longer than its ModelVersions column")
        for name, digest in entry.get("artifacts", {}).items():
            if sha256(MODELS / name) != digest:
                raise RuntimeError(f"{name} changed without a new {kind} version")
    if seen != served:
        raise RuntimeError(f"model_versions.json {seen} does not match the code {served}")
    return [{
        "modelType": e["modelType"],
        "version": e["version"],
        "artifactUri": e["artifactUri"],
        "trainingPeriod": e["trainingPeriod"],
        "metrics": e["metrics"],
        "artifacts": e.get("artifacts", {}),
    } for e in entries]
