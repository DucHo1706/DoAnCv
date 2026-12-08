"""Thread-safe bounded LRU + TTL cache cho tiến trình Python AI (single worker).

Lưu ý:
- Đảm bảo thread safety qua threading.RLock khi nhiều request chạy trong threadpool.
- Không chia sẻ bộ nhớ giữa nhiều process; nếu triển khai đa worker, mỗi worker giữ bản cache riêng.
"""

from __future__ import annotations

from collections import OrderedDict
import threading
import time
from typing import Any


class BoundedTTLCache:
    def __init__(self, max_size: int = 200, ttl_seconds: float = 1800.0) -> None:
        self._max_size = max(1, int(max_size))
        self._ttl_seconds = max(1.0, float(ttl_seconds))
        self._lock = threading.RLock()
        self._store: OrderedDict[str, tuple[float, Any]] = OrderedDict()

    def _evict_expired_locked(self, now: float) -> None:
        expired_keys = [k for k, (expires_at, _) in self._store.items() if expires_at <= now]
        for key in expired_keys:
            self._store.pop(key, None)

    def get(self, key: str, default: Any = None) -> Any:
        now = time.monotonic()
        with self._lock:
            entry = self._store.get(key)
            if entry is None:
                return default
            expires_at, value = entry
            if expires_at <= now:
                self._store.pop(key, None)
                return default
            self._store.move_to_end(key)
            return value

    def set(self, key: str, value: Any) -> None:
        now = time.monotonic()
        with self._lock:
            self._evict_expired_locked(now)
            if key in self._store:
                self._store.move_to_end(key)
            self._store[key] = (now + self._ttl_seconds, value)
            while len(self._store) > self._max_size:
                self._store.popitem(last=False)

    def setdefault(self, key: str, default: Any = None) -> Any:
        now = time.monotonic()
        with self._lock:
            entry = self._store.get(key)
            if entry is not None:
                expires_at, value = entry
                if expires_at > now:
                    self._store.move_to_end(key)
                    return value
                self._store.pop(key, None)
            self._evict_expired_locked(now)
            self._store[key] = (now + self._ttl_seconds, default)
            while len(self._store) > self._max_size:
                self._store.popitem(last=False)
            return default

    def pop(self, key: str, default: Any = None) -> Any:
        with self._lock:
            entry = self._store.pop(key, None)
            return default if entry is None else entry[1]

    def clear(self) -> None:
        with self._lock:
            self._store.clear()

    def __getitem__(self, key: str) -> Any:
        sentinel = object()
        value = self.get(key, sentinel)
        if value is sentinel:
            raise KeyError(key)
        return value

    def __setitem__(self, key: str, value: Any) -> None:
        self.set(key, value)

    def __contains__(self, key: object) -> bool:
        try:
            return self.get(key, None) is not None
        except TypeError:
            return False

    def __getitem__(self, key: Any) -> Any:
        sentinel = object()
        value = self.get(key, sentinel)
        if value is sentinel:
            raise KeyError(key)
        return value

    def __setitem__(self, key: Any, value: Any) -> None:
        self.set(key, value)

    def __len__(self) -> int:
        now = time.monotonic()
        with self._lock:
            self._evict_expired_locked(now)
            return len(self._store)
