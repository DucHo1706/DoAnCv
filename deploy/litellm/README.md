# LiteLLM Proxy — Cổng quản lý tập trung LLM API & Chống lỗi 429

Thư mục này cung cấp **1 cổng API duy nhất (`http://127.0.0.1:4000/v1`)** cho toàn bộ dịch vụ `Python/` của RecruitInsightAI.

## 1. Cách chạy Local (trước khi đưa lên Internet)

1. Tạo file `.env` từ mẫu:
   ```powershell
   Copy-Item .\deploy\litellm\.env.example .\deploy\litellm\.env
   ```
2. Mở `deploy/litellm/.env`, điền các API key bạn có (Gemini Key 1/2, Groq, OpenRouter — không bắt buộc điền tất cả, chỉ cần ít nhất 1 key hoạt động).
3. Khởi động LiteLLM bằng Docker Desktop:
   ```powershell
   docker compose -f .\deploy\litellm\docker-compose.litellm.yml up -d
   ```
4. Kiểm tra hoạt động:
   - Health check: `http://127.0.0.1:4000/health/liveliness`
   - Danh sách model: `http://127.0.0.1:4000/v1/models` (header `Authorization: Bearer <LITELLM_MASTER_KEY>`)

## 2. Kết nối vào `Python/.env`

Thêm hoặc cập nhật 3 dòng sau trong `Python/.env`:

```env
LLM_ROUTER_BASE_URL=http://127.0.0.1:4000/v1
LLM_ROUTER_API_KEY=sk-recruitinsight-local-change-me
LLM_ROUTER_MODELS=recruit-ai
```

## 3. Cơ chế chống lỗi 429 tự động

- Khi `Python/` gọi `recruit-ai`, LiteLLM sẽ xoay vòng giữa `GEMINI_API_KEY_1` và `GEMINI_API_KEY_2`.
- Nếu dính `429 Too Many Requests` hoặc timeout, LiteLLM đưa key đó vào cooldown `60s` và **tự động chuyển sang Groq → OpenRouter → Ollama Local** mà ứng dụng không bị gián đoạn.
- Kết quả giống nhau trong vòng `300s` được trả thẳng từ **Local Cache** của LiteLLM (không tốn quota).
