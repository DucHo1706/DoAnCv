import json
import os
import threading
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

import joblib
import numpy as np
from sklearn.ensemble import GradientBoostingClassifier
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import accuracy_score, f1_score, roc_auc_score
from sklearn.model_selection import StratifiedKFold, cross_val_predict
from sklearn.pipeline import Pipeline
from sklearn.preprocessing import StandardScaler

from core.runtime_paths import RUNTIME_DATA_DIR

MODEL_DIR = os.path.join(str(RUNTIME_DATA_DIR), "models")
MODEL_PATH = os.path.join(MODEL_DIR, "hire_probability_model.joblib")
META_PATH = os.path.join(MODEL_DIR, "hire_probability_meta.json")

MIN_TRAINING_SAMPLES = 20
MIN_CLASS_SAMPLES = 5

FEATURE_NAMES = [
    "fit_score",
    "matched_skills_ratio",
    "missing_skills_count",
    "years_of_experience",
    "semantic_similarity",
    "has_degree",
]

FEATURE_LABELS_VI = {
    "fit_score": "Điểm đánh giá AI tổng hợp",
    "matched_skills_ratio": "Tỷ lệ kỹ năng khớp JD",
    "missing_skills_count": "Số kỹ năng còn thiếu",
    "years_of_experience": "Số năm kinh nghiệm",
    "semantic_similarity": "Độ tương đồng ngữ nghĩa CV–JD",
    "has_degree": "Có thông tin bằng cấp",
}

_model_lock = threading.Lock()
_cached_model = None
_cached_meta: Optional[Dict[str, Any]] = None


def _extract_feature_vector(sample: Dict[str, Any]) -> List[float]:
    fit_score = float(sample.get("fit_score") or 0.0)
    matched = float(sample.get("matched_skills_count") or 0.0)
    missing = float(sample.get("missing_skills_count") or 0.0)
    total_skills = matched + missing
    ratio = float(sample["matched_skills_ratio"]) if sample.get("matched_skills_ratio") is not None else (
        matched / total_skills if total_skills > 0 else 0.0
    )
    years = float(sample.get("years_of_experience") or 0.0)
    semantic = float(sample.get("semantic_similarity") or fit_score)
    has_degree = 1.0 if sample.get("has_degree") else 0.0
    return [
        max(0.0, min(100.0, fit_score)),
        max(0.0, min(1.0, ratio)),
        max(0.0, missing),
        max(0.0, min(50.0, years)),
        max(0.0, min(100.0, semantic)),
        has_degree,
    ]


def _load_artifacts_if_needed():
    global _cached_model, _cached_meta
    if _cached_model is not None and _cached_meta is not None:
        return
    if os.path.exists(MODEL_PATH) and os.path.exists(META_PATH):
        try:
            _cached_model = joblib.load(MODEL_PATH)
            with open(META_PATH, "r", encoding="utf-8") as f:
                _cached_meta = json.load(f)
        except Exception:
            _cached_model = None
            _cached_meta = None


def get_hire_model_status() -> Dict[str, Any]:
    with _model_lock:
        _load_artifacts_if_needed()
        if _cached_model is None or _cached_meta is None:
            return {
                "model_status": "untrained",
                "message": f"Chưa huấn luyện mô hình dự đoán xác suất đậu (cần tối thiểu {MIN_TRAINING_SAMPLES} hồ sơ đã có kết quả Phỏng vấn/Đậu hoặc Từ chối).",
                "min_training_samples": MIN_TRAINING_SAMPLES,
                "min_class_samples": MIN_CLASS_SAMPLES,
                "feature_names": FEATURE_NAMES,
            }
        return {
            "model_status": "trained",
            **_cached_meta,
        }


def train_hire_model(samples: List[Dict[str, Any]]) -> Dict[str, Any]:
    """
    Huấn luyện mô hình Supervised Learning từ lịch sử quyết định của HR.
    Nhãn: 1 = Interview / Offer / Hired, 0 = Rejected.
    """
    global _cached_model, _cached_meta

    valid_rows = [s for s in (samples or []) if s.get("label") in (0, 1)]
    total = len(valid_rows)
    positives = sum(1 for s in valid_rows if int(s["label"]) == 1)
    negatives = total - positives

    if total < MIN_TRAINING_SAMPLES or positives < MIN_CLASS_SAMPLES or negatives < MIN_CLASS_SAMPLES:
        return {
            "is_success": False,
            "model_status": "insufficient_data",
            "message": (
                f"Chưa đủ dữ liệu gán nhãn từ HR để huấn luyện đáng tin cậy "
                f"(hiện có {total} mẫu: {positives} Đậu/PV, {negatives} Từ chối; "
                f"cần tối thiểu {MIN_TRAINING_SAMPLES} mẫu và ít nhất {MIN_CLASS_SAMPLES} mẫu mỗi nhóm)."
            ),
            "sample_count": total,
            "positive_count": positives,
            "negative_count": negatives,
            "min_training_samples": MIN_TRAINING_SAMPLES,
            "min_class_samples": MIN_CLASS_SAMPLES,
        }

    X = np.array([_extract_feature_vector(s) for s in valid_rows], dtype=float)
    y = np.array([int(s["label"]) for s in valid_rows], dtype=int)

    # Dùng LogisticRegression cho tập vừa (ổn định, dễ giải thích) và GradientBoosting khi >= 60 mẫu
    use_gbdt = total >= 60
    if use_gbdt:
        pipeline = Pipeline([
            ("clf", GradientBoostingClassifier(n_estimators=80, max_depth=3, random_state=42)),
        ])
        algorithm = "GradientBoostingClassifier"
    else:
        pipeline = Pipeline([
            ("scaler", StandardScaler()),
            ("clf", LogisticRegression(class_weight="balanced", max_iter=500, random_state=42)),
        ])
        algorithm = "LogisticRegression (StandardScaler + Balanced)"

    n_splits = min(5, positives, negatives)
    cv = StratifiedKFold(n_splits=n_splits, shuffle=True, random_state=42)
    oof_probs = cross_val_predict(pipeline, X, y, cv=cv, method="predict_proba")[:, 1]
    oof_preds = (oof_probs >= 0.5).astype(int)

    metrics = {
        "cv_folds": n_splits,
        "accuracy": round(float(accuracy_score(y, oof_preds)), 4),
        "f1": round(float(f1_score(y, oof_preds, zero_division=0)), 4),
        "roc_auc": round(float(roc_auc_score(y, oof_probs)), 4),
    }

    pipeline.fit(X, y)

    # Trích xuất mức độ quan trọng của từng đặc trưng (Explainable AI)
    clf = pipeline.named_steps["clf"]
    if hasattr(clf, "feature_importances_"):
        raw_imp = np.abs(clf.feature_importances_)
    else:
        raw_imp = np.abs(clf.coef_[0])
    imp_sum = float(raw_imp.sum()) or 1.0
    feature_importances = [
        {
            "feature": name,
            "label": FEATURE_LABELS_VI[name],
            "importance_pct": round(float(val / imp_sum * 100.0), 1),
        }
        for name, val in sorted(zip(FEATURE_NAMES, raw_imp), key=lambda x: x[1], reverse=True)
    ]

    meta = {
        "algorithm": algorithm,
        "trained_at_utc": datetime.now(timezone.utc).isoformat(),
        "sample_count": total,
        "positive_count": positives,
        "negative_count": negatives,
        "metrics": metrics,
        "feature_importances": feature_importances,
    }

    os.makedirs(MODEL_DIR, exist_ok=True)
    with _model_lock:
        joblib.dump(pipeline, MODEL_PATH)
        with open(META_PATH, "w", encoding="utf-8") as f:
            json.dump(meta, f, ensure_ascii=False, indent=2)
        _cached_model = pipeline
        _cached_meta = meta

    return {
        "is_success": True,
        "model_status": "trained",
        "message": f"Huấn luyện thành công mô hình {algorithm} trên {total} hồ sơ HR (CV Accuracy: {metrics['accuracy']*100:.1f}%, AUC: {metrics['roc_auc']:.3f}).",
        **meta,
    }


def predict_hire_probability(features: Dict[str, Any]) -> Dict[str, Any]:
    with _model_lock:
        _load_artifacts_if_needed()
        model = _cached_model
        meta = _cached_meta

    if model is None or meta is None:
        return {
            "model_status": "untrained",
            "hire_probability": None,
            "confidence_band": "unavailable",
            "message": "Mô hình dự đoán xác suất đậu chưa được huấn luyện từ dữ liệu lịch sử HR.",
        }

    X = np.array([_extract_feature_vector(features)], dtype=float)
    prob = float(model.predict_proba(X)[0][1])
    pct = round(prob * 100.0, 1)

    if pct >= 75:
        band = "high"
    elif pct >= 45:
        band = "medium"
    else:
        band = "low"

    return {
        "model_status": "trained",
        "algorithm": meta.get("algorithm"),
        "hire_probability": pct,
        "confidence_band": band,
        "trained_sample_count": meta.get("sample_count", 0),
    }
