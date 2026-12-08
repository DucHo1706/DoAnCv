from fastapi import APIRouter, Request, HTTPException
from pydantic import BaseModel
from typing import List, Tuple
import re
import unicodedata
import numpy as np
from services.llm import gemini_service
from services.scoring import ml_service
from utils.logger import logger
from utils.rate_limiter import check_ip_rate_limit
from utils.error_handler import get_user_friendly_error_message

router = APIRouter()

class JobTextDto(BaseModel):
    id: str
    text: str

class SemanticSearchRequest(BaseModel):
    query: str
    jobs: List[JobTextDto]

class SemanticSearchResultItem(BaseModel):
    id: str
    score: float

class SemanticSearchResponse(BaseModel):
    results: List[SemanticSearchResultItem]
    search_mode: str = "gemini_embedding"
    is_fallback: bool = False


_VI_STOPWORDS = {
    "va", "cua", "cho", "voi", "tai", "cac", "mot", "la", "tim", "viec", "lam",
    "cong", "ty", "tuyen", "dung", "nhan", "vien", "vi", "tri", "can", "co",
    "kinh", "nghiem", "trong", "ve", "tu", "den", "theo", "nhu", "the", "and",
    "for", "with", "in", "at", "of", "to", "a", "an", "job", "jobs", "work",
}

_BILINGUAL_SYNONYMS: dict[str, tuple[str, ...]] = {
    "lap trinh": ("developer", "engineer", "programmer", "software", "code", "coding", "dev"),
    "lap trinh vien": ("developer", "engineer", "programmer", "software", "dev"),
    "web": ("frontend", "front-end", "fullstack", "full-stack", "html", "css", "javascript", "typescript", "website"),
    "giao dien": ("frontend", "front-end", "ui", "ux", "react", "vue", "angular"),
    "di dong": ("mobile", "android", "ios", "flutter", "react native", "swift", "kotlin"),
    "du lieu": ("data", "analytics", "analyst", "sql", "bi", "etl", "database"),
    "tri tue nhan tao": ("ai", "machine learning", "deep learning", "nlp", "llm"),
    "kiem thu": ("tester", "qa", "qc", "testing", "automation"),
    "thiet ke": ("design", "designer", "ui", "ux", "figma", "graphic"),
    "ke toan": ("accounting", "accountant", "finance", "audit"),
    "nhan su": ("hr", "human resources", "recruitment", "recruiter", "talent"),
    "kinh doanh": ("sales", "business", "b2b", "b2c", "account executive"),
    "tiep thi": ("marketing", "digital marketing", "seo", "content", "brand"),
    "quan tri": ("admin", "administrator", "management", "manager", "system"),
    "mang": ("network", "networking", "devops", "cloud", "infrastructure", "security"),
    "bao mat": ("security", "cybersecurity", "infosec", "pentest"),
}

_TECH_SUFFIX_STEMS = {"react", "vue", "node", "next", "nuxt", "express", "angular", "nest", "python", "dotnet"}


def _fold_vietnamese(text: str) -> str:
    lowered = (text or "").lower().replace("đ", "d")
    normalized = unicodedata.normalize("NFKD", lowered)
    stripped = "".join(ch for ch in normalized if not unicodedata.combining(ch))
    return re.sub(r"\s+", " ", stripped).strip()


def _extract_tokens(folded_text: str) -> List[str]:
    raw_tokens = re.findall(r"[a-z0-9+#\.]+", folded_text)
    cleaned: List[str] = []
    for token in raw_tokens:
        tok = token.strip(".")
        if len(tok) < 2 and tok not in {"c", "r"}:
            continue
        if tok in _VI_STOPWORDS:
            continue
        cleaned.append(tok)
    return cleaned


def _extract_title_segment(job_text: str) -> str:
    match = re.search(r"tiêu\s*đề\s*:\s*([^.\n]+)", job_text or "", re.IGNORECASE)
    if match:
        return match.group(1).strip()
    return (job_text or "").splitlines()[0][:120]


def _token_in_text(token: str, folded_text: str) -> bool:
    if not token or not folded_text:
        return False
    if token in _TECH_SUFFIX_STEMS:
        pattern = rf"(?<![a-z0-9]){re.escape(token)}(?:js|\.js|native|3)?(?![a-z0-9])"
    else:
        pattern = rf"(?<![a-z0-9]){re.escape(token)}(?![a-z0-9])"
    return bool(re.search(pattern, folded_text))


def _build_query_concepts(folded_query: str) -> Tuple[List[Tuple[str, Tuple[str, ...]]], str]:
    """Tách truy vấn thành các cụm khái niệm (kèm từ đồng nghĩa song ngữ Việt-Anh)."""
    concepts: List[Tuple[str, Tuple[str, ...]]] = []
    remaining = folded_query
    expanded_terms: List[str] = [folded_query]

    for phrase in sorted(_BILINGUAL_SYNONYMS.keys(), key=len, reverse=True):
        if phrase in remaining:
            syns = _BILINGUAL_SYNONYMS[phrase]
            concepts.append((phrase, (phrase,) + syns))
            expanded_terms.extend(syns)
            remaining = remaining.replace(phrase, " ")

    for tok in _extract_tokens(remaining):
        syns = _BILINGUAL_SYNONYMS.get(tok, ())
        variants = (tok,) + syns
        concepts.append((tok, variants))
        if syns:
            expanded_terms.extend(syns)

    return concepts, " ".join(expanded_terms)


def _score_jobs_local_lexical(query: str, jobs: List[JobTextDto]) -> List[SemanticSearchResultItem]:
    folded_query = _fold_vietnamese(query)
    concepts, expanded_query = _build_query_concepts(folded_query)
    folded_jobs = [_fold_vietnamese(job.text) for job in jobs]
    folded_titles = [_fold_vietnamese(_extract_title_segment(job.text)) for job in jobs]

    tfidf_scores = [0.0] * len(jobs)
    if ml_service.HAS_SKLEARN and folded_jobs:
        try:
            from sklearn.feature_extraction.text import TfidfVectorizer
            from sklearn.metrics.pairwise import cosine_similarity as sk_cosine

            corpus = [expanded_query] + folded_jobs
            word_vec = TfidfVectorizer(ngram_range=(1, 2), token_pattern=r"(?u)\b[a-z0-9+#\.]+\b")
            word_mat = word_vec.fit_transform(corpus)
            word_sims = sk_cosine(word_mat[0:1], word_mat[1:])[0]

            char_vec = TfidfVectorizer(analyzer="char_wb", ngram_range=(3, 5))
            char_mat = char_vec.fit_transform(corpus)
            char_sims = sk_cosine(char_mat[0:1], char_mat[1:])[0]

            tfidf_scores = [
                float(0.7 * float(w) + 0.3 * float(c))
                for w, c in zip(word_sims, char_sims)
            ]
        except Exception as exc:
            logger.warning(f"Lỗi tính TF-IDF cục bộ trong semantic search: {exc}")

    # Trọng số cao hơn cho token chuyên biệt (không nằm trong nhóm quá chung như "lap trinh")
    generic_concepts = {"lap trinh", "lap trinh vien", "nhan su", "quan tri", "kinh doanh"}
    concept_weights = [
        0.7 if label in generic_concepts else 1.5
        for label, _ in concepts
    ]
    total_weight = sum(concept_weights) or 1.0

    results: List[SemanticSearchResultItem] = []
    for idx, job in enumerate(jobs):
        doc = folded_jobs[idx]
        title = folded_titles[idx]
        tfidf_sim = max(0.0, min(1.0, tfidf_scores[idx]))

        matched_weight = 0.0
        title_matched_weight = 0.0
        specific_matched = 0
        specific_total = 0

        for (label, variants), weight in zip(concepts, concept_weights):
            is_specific = label not in generic_concepts
            if is_specific:
                specific_total += 1
            in_title = any(_token_in_text(v, title) for v in variants)
            in_doc = in_title or any(_token_in_text(v, doc) for v in variants)
            if in_doc:
                matched_weight += weight
                if is_specific:
                    specific_matched += 1
            if in_title:
                title_matched_weight += weight

        coverage = matched_weight / total_weight
        title_coverage = title_matched_weight / total_weight
        exact_phrase = 1.0 if (folded_query and folded_query in doc) else 0.0

        # Nếu truy vấn có từ khóa chuyên biệt (VD: "react", "web") mà job không khớp từ nào,
        # giữ điểm thấp để không trả nhầm job khác ngành chỉ vì trùng chữ "lập trình".
        if specific_total > 0 and specific_matched == 0:
            score = min(0.45, 0.25 * coverage + 0.35 * tfidf_sim)
        elif matched_weight == 0:
            score = min(0.30, tfidf_sim * 0.5)
        else:
            score = (
                0.55 * coverage
                + 0.20 * title_coverage
                + 0.20 * min(1.0, tfidf_sim * 2.5)
                + 0.10 * exact_phrase
            )
            # Khi khớp đủ từ khóa chuyên biệt (VD: khớp cả "web" và "react"), bảo đảm xếp hạng rõ ràng
            if specific_total > 0 and specific_matched == specific_total:
                score = max(score, 0.78 + 0.12 * title_coverage)
            elif specific_total > 0 and specific_matched >= 1 and coverage >= 0.5:
                score = max(score, 0.66 + 0.10 * title_coverage)

        score = round(max(0.0, min(0.99, float(score))), 4)
        results.append(SemanticSearchResultItem(id=job.id, score=score))

    results.sort(key=lambda x: x.score, reverse=True)
    return results


def cosine_similarity(v1, v2):
    dot_product = np.dot(v1, v2)
    norm_v1 = np.linalg.norm(v1)
    norm_v2 = np.linalg.norm(v2)
    if norm_v1 == 0 or norm_v2 == 0:
        return 0.0
    return float(dot_product / (norm_v1 * norm_v2))


def _execute_semantic_search(request: SemanticSearchRequest, req: Request) -> SemanticSearchResponse:
    check_ip_rate_limit(req, cooldown_seconds=1.0, max_requests_per_minute=40)
    if not request.query.strip() or not request.jobs:
        return SemanticSearchResponse(results=[], search_mode="empty_input", is_fallback=False)

    all_texts = [request.query] + [job.text for job in request.jobs]
    logger.info(
        f"Yeu cau tim kiem ngu nghia cho tu khoa: '{request.query}'. "
        f"Tong so cong viec can so sanh: {len(request.jobs)}"
    )

    # Tier 1: Direct Gemini Embedding API (khi co GEMINI_API_KEY)
    if gemini_service.clients:
        try:
            embeddings = gemini_service.embed_content_with_retry(all_texts)
            if embeddings and len(embeddings) == len(all_texts):
                query_vector = np.array(embeddings[0])
                job_vectors = [np.array(emb) for emb in embeddings[1:]]
                results = [
                    SemanticSearchResultItem(
                        id=job.id,
                        score=round(cosine_similarity(query_vector, job_vectors[idx]), 4),
                    )
                    for idx, job in enumerate(request.jobs)
                ]
                results.sort(key=lambda x: x.score, reverse=True)
                return SemanticSearchResponse(
                    results=results,
                    search_mode="gemini_embedding",
                    is_fallback=False,
                )
        except Exception as exc:
            logger.warning(f"[Semantic Search] Gemini Embedding không khả dụng ({exc}); chuyển sang tầng kế tiếp.")

    # Tier 2: Local SentenceTransformer (neu da cai dat)
    encoder = ml_service._get_semantic_encoder()
    if encoder is not None:
        try:
            vectors = encoder.encode(
                [text[:2000] for text in all_texts],
                normalize_embeddings=True,
                show_progress_bar=False,
            )
            query_vector = vectors[0]
            results = [
                SemanticSearchResultItem(
                    id=job.id,
                    score=round(max(0.0, min(1.0, float(np.dot(query_vector, vectors[idx + 1])))), 4),
                )
                for idx, job in enumerate(request.jobs)
            ]
            results.sort(key=lambda x: x.score, reverse=True)
            return SemanticSearchResponse(
                results=results,
                search_mode="sentence_transformer",
                is_fallback=False,
            )
        except Exception as exc:
            logger.warning(f"[Semantic Search] SentenceTransformer lỗi ({exc}); chuyển sang TF-IDF cục bộ.")

    # Tier 3: Local bilingual TF-IDF + token coverage fallback (honestly labeled)
    logger.info("[Semantic Search] Dùng bộ chấm tương đồng cục bộ (local_tfidf_lexical) do chưa có embedding provider.")
    local_results = _score_jobs_local_lexical(request.query, request.jobs)
    return SemanticSearchResponse(
        results=local_results,
        search_mode="local_tfidf_lexical",
        is_fallback=True,
    )


@router.post("/semantic-search", response_model=SemanticSearchResponse)
def semantic_search(request: SemanticSearchRequest, req: Request):
    try:
        return _execute_semantic_search(request, req)
    except HTTPException as he:
        raise he
    except Exception as e:
        get_user_friendly_error_message(e, "Lỗi tìm kiếm ngữ nghĩa.")
        return SemanticSearchResponse(results=[], search_mode="error", is_fallback=True)


@router.post("/search-semantic", response_model=SemanticSearchResponse, include_in_schema=False)
def search_semantic_alias(request: SemanticSearchRequest, req: Request):
    return semantic_search(request, req)
