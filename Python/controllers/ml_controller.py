from fastapi import APIRouter
from pydantic import BaseModel, Field
from typing import Any, Dict, List, Optional

from services.scoring.ml_service import (
    calculate_semantic_similarity,
    get_semantic_encoder_status,
)
from services.scoring.hire_model_service import (
    get_hire_model_status,
    predict_hire_probability,
    train_hire_model,
)

router = APIRouter(prefix="/api/ml", tags=["Machine Learning"])


class SemanticSimilarityRequest(BaseModel):
    cv_text: str = Field(..., min_length=1)
    jd_text: str = Field(..., min_length=1)


class HireSampleItem(BaseModel):
    fit_score: float = 0.0
    matched_skills_count: float = 0.0
    missing_skills_count: float = 0.0
    matched_skills_ratio: Optional[float] = None
    years_of_experience: float = 0.0
    semantic_similarity: Optional[float] = None
    has_degree: bool = False
    label: int = Field(..., ge=0, le=1)


class TrainHireModelRequest(BaseModel):
    samples: List[HireSampleItem] = Field(default_factory=list)


class PredictHireRequest(BaseModel):
    fit_score: float = 0.0
    matched_skills_count: float = 0.0
    missing_skills_count: float = 0.0
    matched_skills_ratio: Optional[float] = None
    years_of_experience: float = 0.0
    semantic_similarity: Optional[float] = None
    has_degree: bool = False


@router.get("/status")
def ml_status() -> Dict[str, Any]:
    return {
        "semantic_encoder": get_semantic_encoder_status(),
        "hire_probability_model": get_hire_model_status(),
    }


@router.post("/semantic-similarity")
def semantic_similarity(request: SemanticSimilarityRequest) -> Dict[str, Any]:
    return calculate_semantic_similarity(request.cv_text, request.jd_text)


@router.post("/train-hire-model")
def train_model(request: TrainHireModelRequest) -> Dict[str, Any]:
    raw_samples = [item.model_dump() for item in request.samples]
    return train_hire_model(raw_samples)


@router.post("/predict-hire-probability")
def predict_model(request: PredictHireRequest) -> Dict[str, Any]:
    return predict_hire_probability(request.model_dump())
