import os
import threading
import time
from fastapi import Request, HTTPException

# Bảng theo dõi lịch sử truy cập API theo IP và Endpoint (thread-safe + tự dọn mục cũ)
_request_history: dict[str, dict] = {}
_history_lock = threading.Lock()
_MAX_TRACKED_KEYS = 2000


def _is_internal_caller(request: Request, client_ip: str) -> bool:
    internal_key = (
        os.getenv("AI_INTERNAL_API_KEY", "").strip()
        or os.getenv("INTERNAL_API_KEY", "").strip()
    )
    if internal_key and request.headers.get("x-internal-api-key", "").strip() == internal_key:
        return True
    return (
        client_ip in {"127.0.0.1", "::1", "localhost"}
        or client_ip.startswith("172.")
        or client_ip.startswith("10.")
        or client_ip.startswith("192.168.")
    )


def check_ip_rate_limit(request: Request, cooldown_seconds: float = 2.0, max_requests_per_minute: int = 30):
    """
    Kiểm tra Rate Limit linh hoạt cho các API Python FastAPI:
    - cooldown_seconds: Thời gian giãn cách tối thiểu giữa 2 lượt gọi liên tiếp cùng 1 endpoint
    - max_requests_per_minute: Số lượt gọi tối đa trong cửa sổ 1 phút (60 giây)
    """
    if request is None or not hasattr(request, "client") or not request.client:
        return

    client_ip = request.client.host or "unknown"
    if client_ip == "unknown":
        return

    # Request từ Backend C# nội bộ đã qua rate limit theo AccountID ở ASP.NET Core;
    # bỏ cooldown theo IP để tránh nhiều người dùng dùng chung IP container bị 429 oan.
    is_internal = _is_internal_caller(request, client_ip)
    effective_cooldown = 0.0 if is_internal else cooldown_seconds
    effective_rpm = max(max_requests_per_minute * 4, 120) if is_internal else max_requests_per_minute

    endpoint = request.url.path if request and hasattr(request, "url") else ""
    key = f"{client_ip}:{endpoint}"
    now = time.time()

    with _history_lock:
        if len(_request_history) > _MAX_TRACKED_KEYS:
            stale_keys = [k for k, v in _request_history.items() if now - v.get("last_time", 0.0) > 120.0]
            for stale in stale_keys:
                _request_history.pop(stale, None)

        history = _request_history.get(key, {"last_time": 0.0, "timestamps": []})

        if effective_cooldown > 0:
            time_since_last = now - history["last_time"]
            if time_since_last < effective_cooldown:
                remaining = round(effective_cooldown - time_since_last, 1)
                raise HTTPException(
                    status_code=429,
                    detail=f"Thao tác quá nhanh trên endpoint {endpoint}. Vui lòng đợi {remaining}s trước khi gửi yêu cầu tiếp theo."
                )

        recent_timestamps = [t for t in history["timestamps"] if now - t < 60.0]
        if len(recent_timestamps) >= effective_rpm:
            raise HTTPException(
                status_code=429,
                detail=f"Bạn đã vượt quá giới hạn {effective_rpm} lượt truy cập trong 1 phút. Vui lòng thử lại sau."
            )

        recent_timestamps.append(now)
        _request_history[key] = {
            "last_time": now,
            "timestamps": recent_timestamps
        }
