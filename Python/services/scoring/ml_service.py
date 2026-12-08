import os
import threading
from typing import Dict, Any

# Tích hợp Machine Learning bằng Scikit-learn & Sentence-Transformers (Offline Local Semantic)
HAS_SKLEARN = False
try:
    from sklearn.feature_extraction.text import TfidfVectorizer
    from sklearn.metrics.pairwise import cosine_similarity
    HAS_SKLEARN = True
except ImportError:
    print("⚠️ Không tìm thấy thư viện scikit-learn. Điểm tương đồng thô mặc định bằng 0.")

HAS_SENTENCE_TRANSFORMERS = False
try:
    from sentence_transformers import SentenceTransformer
    import numpy as np
    HAS_SENTENCE_TRANSFORMERS = True
except ImportError:
    SentenceTransformer = None
    np = None

DEFAULT_SEMANTIC_MODEL = os.getenv(
    "LOCAL_SEMANTIC_MODEL",
    "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2",
).strip()

_encoder = None
_encoder_lock = threading.Lock()
_encoder_error: str | None = None


def _get_semantic_encoder():
    global _encoder, _encoder_error
    if not HAS_SENTENCE_TRANSFORMERS:
        return None
    if _encoder is not None:
        return _encoder
    with _encoder_lock:
        if _encoder is not None:
            return _encoder
        if _encoder_error is not None:
            return None
        try:
            _encoder = SentenceTransformer(DEFAULT_SEMANTIC_MODEL)
            return _encoder
        except Exception as exc:
            _encoder_error = str(exc)
            return None


def get_semantic_encoder_status() -> Dict[str, Any]:
    return {
        "sentence_transformers_installed": HAS_SENTENCE_TRANSFORMERS,
        "model_name": DEFAULT_SEMANTIC_MODEL,
        "loaded": _encoder is not None,
        "active_method": "sentence_transformer" if HAS_SENTENCE_TRANSFORMERS and _encoder_error is None else "tfidf_fallback",
        "error": _encoder_error,
    }


def calculate_scikit_similarity(cv_text: str, jd_text: str) -> float:
    """
    Tính tương đồng thô dựa trên tần suất từ khóa TF-IDF giữa CV và JD.
    """
    if not HAS_SKLEARN or not cv_text or not jd_text:
        return 0.0
    try:
        vectorizer = TfidfVectorizer(token_pattern=r"(?u)\b\w+\b")
        tfidf = vectorizer.fit_transform([cv_text, jd_text])
        sim = cosine_similarity(tfidf[0:1], tfidf[1:2])[0][0]
        return round(float(sim * 100), 2)
    except Exception as e:
        print(f"Lỗi tính tương đồng Scikit-learn trong ml_service: {e}")
        return 0.0


def calculate_semantic_similarity(cv_text: str, jd_text: str) -> Dict[str, Any]:
    """
    Tính độ tương đồng ngữ nghĩa song ngữ Việt-Anh hoàn toàn cục bộ (0 gọi API, 0 lỗi 429).
    Tự động fallback sang TF-IDF và gắn nhãn rõ phương pháp khi chưa cài sentence-transformers.
    """
    if not cv_text or not jd_text:
        return {
            "score": 0.0,
            "method": "empty_input",
            "model": DEFAULT_SEMANTIC_MODEL,
        }

    encoder = _get_semantic_encoder()
    if encoder is not None and np is not None:
        try:
            embeddings = encoder.encode(
                [cv_text[:4000], jd_text[:4000]],
                normalize_embeddings=True,
                show_progress_bar=False,
            )
            sim = float(np.dot(embeddings[0], embeddings[1]))
            score = round(max(0.0, min(1.0, sim)) * 100.0, 2)
            return {
                "score": score,
                "method": "sentence_transformer",
                "model": DEFAULT_SEMANTIC_MODEL,
            }
        except Exception:
            pass

    tfidf_score = calculate_scikit_similarity(cv_text, jd_text)
    return {
        "score": tfidf_score,
        "method": "tfidf_fallback",
        "model": "sklearn-tfidf-cosine",
    }
