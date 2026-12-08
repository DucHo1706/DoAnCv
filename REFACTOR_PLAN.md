# KẾ HOẠCH REFACTOR HỆ THỐNG — RECRUITINSIGHTAI

> **Trạng thái:** Bản kế hoạch kiến trúc cuối cùng (chờ duyệt trước khi triển khai).  
> **Cơ sở xác minh:** Kiểm tra tĩnh toàn bộ source code tại nhánh `feature/Check-Code` (commit `3a6079c`), đối chiếu tài liệu chính thức ASP.NET Core 8, EF Core 8, FastAPI 0.110.0, `google-genai` 2.17.0 và React 19.2.0 qua **Context7 MCP**.  
> **Nguyên tắc hiệu năng:** Mọi nhận định về tài nguyên (RAM, CPU, WebSocket, độ trễ) trong tài liệu này là **mục tiêu dự kiến**, không phải kết quả benchmark đã chứng minh.

---

## 0. Phạm vi KHÔNG được thay đổi

Trong toàn bộ đợt refactor này, tuyệt đối giữ nguyên:

1. **Không đổi API URL** (mọi route `/api/...`, `/hubs/...` giữa Frontend và Backend giữ tương thích 100%; ngoại lệ duy nhất là chuyển 4 lời gọi preview đang gọi thẳng `/ai-api/...` sang proxy nội bộ có xác thực trên Backend theo pha bảo mật).
2. **Không đổi database schema** (không tạo/sửa migration làm đổi cấu trúc bảng hoặc mất dữ liệu hiện có).
3. **Không thay đổi nghiệp vụ tuyển dụng** (luồng đăng tin, duyệt tin, ứng tuyển, chấm điểm tiêu chí, timeline, red flag, Talent Pool, phỏng vấn, Apriori/HUIM giữ nguyên quy tắc đã chốt trong `PROJECT_CONTEXT.md`).
4. **Không nâng cấp major version framework** (giữ nguyên React 19.2, TypeScript 5.9, Vite 7.3, ASP.NET Core 8.0, EF Core 8.0, FastAPI 0.110, Python 3.10).
5. **Không nâng hoặc refactor hàng loạt Ant Design v6** (không mở rộng phạm vi sang migration prop UI khi chưa có yêu cầu riêng).
6. **Không thay đổi giao diện (UI/UX)** nếu không thực sự cần thiết cho việc sửa lỗi hiển thị/bảo mật/trạng thái lỗi.
7. **Không xóa tính năng đang hoạt động.**

---

## 1. Kiến trúc cuối cùng & Cấu trúc thư mục mới

### 1.1 Frontend (`ai-recruitment-frontend/src/`)

**Nguyên tắc:**
- Giữ đúng **5 module theo Role**: `auth`, `public`, `candidate`, `recruiter`, `admin`.
- `core/api/` **chỉ quản lý** HTTP Client (`axiosClient`), interceptor xác thực/lỗi và cấu hình dùng chung — **không** tạo một file API service khổng lồ gom mọi nghiệp vụ.
- API nghiệp vụ đặt trong `services/` của đúng module Role sở hữu nghiệp vụ đó.
- Mỗi module chỉ tạo thư mục con (`pages/`, `components/`, `hooks/`, `services/`, `types/`) khi thực sự cần; không chia nhỏ component tùy tiện.

```text
ai-recruitment-frontend/src/
├── core/
│   ├── api/
│   │   └── axiosClient.ts              # HTTP client, Bearer token, 401/403 interceptor
│   ├── auth/
│   │   ├── authService.ts              # Quản lý token/user an toàn (không side-effect redirect)
│   │   ├── ProtectedRoute.tsx          # Route guard kiểm tra đăng nhập & vai trò
│   │   └── redirectGuard.ts            # Kiểm tra redirectUrl cùng origin & đúng vai trò
│   ├── realtime/
│   │   └── signalrManager.ts           # Quản lý tập trung kết nối hub (ref-count, onreconnected)
│   └── utils/
│       ├── safeJson.ts                 # Wrapper JSON.parse an toàn
│       └── lazyWithRetry.ts            # Lazy load route có retry
├── components/
│   ├── ai-report/                      # Thành phần hiển thị báo cáo AI dùng chung Candidate & Recruiter
│   └── common/                         # EmptyState, ErrorBoundary, PageContainer, TableToolbar, GlobalSearchPalette...
├── hooks/
│   └── useRealtimeRefresh.ts           # Hook lắng nghe sự kiện đồng bộ nền
├── layouts/
│   ├── AuthLayout.tsx
│   ├── PublicLayout.tsx
│   └── MainLayout.tsx
├── features/
│   ├── auth/                           # Role: Xác thực (Login, Register, ForgotPassword)
│   ├── public/                         # Role: Khách (Home, About, JobList, JobDetail, publicJobService)
│   ├── candidate/                      # Role: Ứng viên (Dashboard, Profile, CvBuilder, ApplicationStatus, SavedJobs, CvAnalysis, CandidateChatbot, services/)
│   ├── recruiter/                      # Role: Nhà tuyển dụng (Dashboard, Jobs, Campaigns, CampaignApplications, Interviews, TalentPool, CandidateSearch, Emails, Compare, services/)
│   └── admin/                          # Role: Quản trị viên (Dashboard, JobApproval, Users, Roles, Organization, AuditLogs, Settings, Profile, services/)
└── App.tsx
```

### 1.2 Backend (`RecruitmentBackend/RecruitmentBackend/`)

**Nguyên tắc:**
- Giữ **một project ASP.NET Core 8** duy nhất.
- Giữ cấu trúc quen thuộc: `Controllers/`, `Services/`, `Data/`, `Models/`, `DTOs/`, `Hubs/`, `Interfaces/`, `Filters/`, `Constants/`, `Settings/`.
- **Không** thêm Generic Repository (`IRepository<T>`) hay tầng abstraction không có giá trị thực tế — tiếp tục dùng trực tiếp `AppDbContext` kèm `AsNoTracking()` và projection LINQ.
- **Phân quyền theo từng loại tài nguyên khi cần** (theo tài liệu Context7 ASP.NET Core `IAuthorizationHandler`), ví dụ `ApplicationAccessHandler` cho `Application`/`InterviewSchedule` và `JobAccessHandler` cho `JobPosting`, **không** gom mọi tài nguyên vào một handler khổng lồ.
- Giữ nguyên `[Route("api/...")]` trên mọi Controller nên việc sắp xếp thư mục con theo Role không làm đổi bất kỳ API URL nào.

```text
RecruitmentBackend/RecruitmentBackend/
├── Authorization/
│   ├── ApplicationAccessRequirement.cs
│   ├── ApplicationAccessHandler.cs     # Kiểm tra quyền trên Application & InterviewSchedule
│   ├── JobAccessRequirement.cs
│   └── JobAccessHandler.cs             # Kiểm tra quyền trên JobPosting & EmailLog theo Job
├── Background/
│   ├── IAiEvaluationQueue.cs           # Interface hàng đợi giới hạn
│   ├── AiEvaluationQueue.cs            # Bounded Channel<T> + chính sách khi queue đầy
│   └── AiEvaluationWorker.cs           # BackgroundService + phục hồi hồ sơ Processing khi khởi động
├── Controllers/
│   ├── Auth/                           # AuthController
│   ├── Candidate/                      # ProfileController, CandidateCvsController, CvBuilderDocumentsController, CvPreviewController, ChatbotController
│   ├── Recruiter/                      # JobsController, RecruitmentController, CandidateComparisonController, TalentPoolController, CandidateEmailsController
│   ├── Admin/                          # UsersController, RolesController, AuditLogsController, Branches/Categories/JobLevels/JobPositions/CriterionGroups/Skills/SystemSettings
│   └── Shared/                         # DashboardController, NotificationsController, MetadataController, Apriori/HighUtility/AiTraining
├── Services/                           # Giữ phân lớp rõ theo nghiệp vụ; tách riêng các hàm quá dài khi cần
├── Data/                               # AppDbContext, Migrations (không sửa schema), Seeders
├── Models/                             # Chỉ giữ entities đang dùng
├── DTOs/                               # Requests/, Responses/
├── Hubs/                               # AIEvaluationHub, NotificationHub
├── Filters/                            # InputSanitizerFilter, GlobalExceptionHandler (IExceptionHandler)
└── Program.cs
```

### 1.3 Python AI Service (`Python/`)

**Nguyên tắc:**
- Giữ đúng 4 nhóm chức năng: **Extraction**, **Scoring**, **LLM**, **Mining**.
- Hạn chế số lượng file và class; chỉ tách module khi có trách nhiệm độc lập hoặc cần kiểm thử unit riêng.
- Cache RAM có **giới hạn dung lượng + TTL**, không cache kết quả `degraded`/`fallback`.
- **Phân biệt rõ Thread Safety và Process Safety:**
  - **Thread safety** (bên trong 1 worker Uvicorn chạy nhiều luồng `run_in_threadpool`): dùng `threading.Lock` bảo vệ `TEXT_CACHE`, `SCORE_CACHE`, `_request_history`, trạng thái cooldown LLM và đọc/ghi model.
  - **Process safety** (nếu chạy nhiều worker/process hoặc đọc/ghi file dùng chung giữa tiến trình): dùng ghi tệp nguyên tử với tên tệp tạm duy nhất (`tempfile.NamedTemporaryFile(dir=target.parent, delete=False)` + `os.replace`) kết hợp khóa tệp (`fcntl`/`msvcrt` hoặc `filelock` nếu bật đa worker); ghi rõ trong tài liệu triển khai rằng cache RAM không chia sẻ giữa nhiều process.

```text
Python/
├── main.py                             # FastAPI app, lifespan, internal API key auth, tắt docs khi production
├── core/
│   ├── auth.py                         # Xác thực X-Internal-Api-Key (hmac.compare_digest)
│   ├── cache.py                        # BoundedTTLCache (thread-safe với threading.Lock)
│   └── file_store.py                   # Atomic JSON read/write an toàn (unique temp file + lock)
├── controllers/                        # analysis_controller, chat_controller, search_controller, skills_controller
├── dtos/                               # request_dtos.py
├── prompts/                            # scoring_prompts.py, interview_prompts.py, email_prompts.py, chat_prompts.py
├── services/
│   ├── extraction/                     # doc_parser_service, document_layout_service, section_segmentation_service
│   ├── scoring/                        # cv_analysis_service, scoring_service, criterion_validation_service, timeline_service, ml_service, nlp_processor
│   ├── llm/                            # gemini_service, interview_service, email_service
│   └── mining/                         # apriori_service, huim_service, mining_context_service, mining_model_store, skill_mining_guard, skills_sync_service
├── utils/                              # logger, rate_limiter (thread-safe + TTL), error_handler, runtime_paths
└── tests/                              # Unit & contract tests
```

---

## 2. Bảng mapping file cũ → file mới

### 2.1 Frontend (Loại bỏ 6 thư mục domain thừa, quy về 5 thư mục Role)

| Đường dẫn cũ | Đường dẫn mới | Hành động |
|---|---|---|
| `src/services/axiosClient.ts` | `src/core/api/axiosClient.ts` | Di chuyển (giữ re-export tạm nếu cần trong bước chuyển đổi) |
| `src/features/auth/services/authService.ts` | `src/core/auth/authService.ts` | Di chuyển + bỏ side-effect `window.location.href` trong `getToken()` |
| `src/utils/lazyWithRetry.ts` | `src/core/utils/lazyWithRetry.ts` | Di chuyển |
| `src/features/candidate-portal/**` | `src/features/candidate/**` | Đổi tên thư mục cho thống nhất 5 Role |
| `src/features/candidates/components/CandidateChatbot/**` | `src/features/candidate/components/CandidateChatbot/**` | Di chuyển về đúng Role `candidate` |
| `src/features/candidates/services/candidateComparisonService.ts` | `src/features/recruiter/services/candidateComparisonService.ts` | Di chuyển về đúng Role `recruiter` |
| `src/features/talent-pool/services/talentPoolService.ts` | `src/features/recruiter/services/talentPoolService.ts` | Di chuyển về đúng Role `recruiter` |
| `src/features/admin-settings/components/SystemCategoryManager.tsx` | `src/features/admin/components/SystemCategoryManager.tsx` | Di chuyển về đúng Role `admin` |
| `src/features/admin-settings/services/roleService.ts` | `src/features/admin/services/roleService.ts` | Di chuyển về đúng Role `admin` |
| `src/features/admin-settings/services/systemSettingsService.ts` | `src/features/admin/services/systemSettingsService.ts` | Di chuyển về đúng Role `admin` |
| `src/features/admin-settings/services/userService.ts` | `src/features/admin/services/userService.ts` | Di chuyển về đúng Role `admin` |
| `src/features/applications/services/recruitmentService.ts` | Hợp nhất (xem Mục 3) | Hợp nhất rồi xóa bản trùng |
| `src/features/jobs/services/jobService.ts` | Hợp nhất (xem Mục 3) | Hợp nhất rồi xóa bản trùng |
| `src/features/dashboard/services/dashboardService.ts` | Hợp nhất (xem Mục 3) | Hợp nhất rồi xóa bản trùng |
| `src/services/{job,recruitment,dashboard}Service.ts` | Xóa sau khi cập nhật import | Loại bỏ lớp re-export bắc cầu gây nhầm lẫn |

### 2.2 Backend (Phân nhóm thư mục Controllers theo Role, giữ nguyên namespace hoặc route)

| Đường dẫn cũ | Đường dẫn mới | Ghi chú |
|---|---|---|
| `Controllers/AuthController.cs` | `Controllers/Auth/AuthController.cs` | Giữ `[Route("api/[controller]")]` |
| `Controllers/{Profile,CandidateCvs,CvBuilderDocuments,Chatbot}Controller.cs` | `Controllers/Candidate/*.cs` | Thêm `CvPreviewController.cs` (proxy 4 endpoint preview) |
| `Controllers/{Jobs,Recruitment,CandidateComparison,TalentPool,CandidateEmails}Controller.cs` | `Controllers/Recruiter/*.cs` | Giữ nguyên route URL |
| `Controllers/{Users,Roles,AuditLogs,Branches,Categories,JobLevels,JobPositions,CriterionGroups,Skills,SystemSettings}Controller.cs` | `Controllers/Admin/*.cs` | Giữ nguyên route URL |
| `Controllers/{Dashboard,Notifications,Metadata,Apriori,HighUtility,AiTraining}Controller.cs` | `Controllers/Shared/*.cs` | Giữ nguyên route URL |

### 2.3 Python AI (Phân nhóm 4 thư mục con trong `services/`)

| Đường dẫn cũ | Đường dẫn mới | Ghi chú |
|---|---|---|
| `services/{doc_parser,document_layout,section_segmentation}_service.py` | `services/extraction/*.py` | Nhóm Extraction |
| `services/{cv_analysis,scoring,criterion_validation,timeline,ml}_service.py`, `nlp_processor.py` | `services/scoring/*.py` | Nhóm Scoring & NLP |
| `services/{gemini,interview,email}_service.py` | `services/llm/*.py` | Nhóm LLM |
| `services/{apriori,huim,mining_context,mining_model_store,skill_mining_guard,skills_sync}_service.py` | `services/mining/*.py` | Nhóm Mining & Taxonomy |

---

## 3. Danh sách file cần hợp nhất (Có bằng chứng phân nhánh)

| Nhóm trùng lặp | File đang tồn tại song song | Bằng chứng phân nhánh trong source | Phương án hợp nhất theo Role (không tạo file khổng lồ) |
|---|---|---|---|
| **1. `recruitmentService`** | `src/features/applications/services/recruitmentService.ts` (171 dòng, re-export bởi `src/services/recruitmentService.ts`) **vs.** `src/features/recruiter/services/recruitmentService.ts` (192 dòng, re-export bởi `src/features/candidate-portal/services/recruitmentService.ts`) | Bản `applications/` có `suggestedToEmail`/`suggestedCcEmail`, còn bản `recruiter/` có `retryMyApplicationAi`, `withdrawMyApplication` và trường tiêu chí cấu trúc (`match_level`, `evidence_text`, `confidence`). | Tách đúng theo Role: API của Ứng viên (`getMyApplications`, `applyJob`, `retryMyApplicationAi`, `withdrawMyApplication`, `getInterviewSchedule`) đặt ở `features/candidate/services/candidateApplicationService.ts`; API của HR (`getHrApplications`, `updateApplicationStatus`, `rejectApplication`, `scheduleInterview`, `generateEmail`, `sendEmail`) đặt ở `features/recruiter/services/recruiterApplicationService.ts`. Xóa bản trùng `features/applications/`. |
| **2. `jobService`** | `src/features/jobs/services/jobService.ts` (226 dòng, re-export bởi `src/services/jobService.ts`) **vs.** `src/features/recruiter/services/jobService.ts` (271 dòng, re-export bởi `src/features/admin/services/jobService.ts`) | Bản `recruiter/` có `getMyCampaigns`, `RecruiterCampaignSummaryDto`, `JobCriterionDto`, `RepostJobPayload`; bản `jobs/` cũ hơn nhưng vẫn đang được `MainLayout.tsx:6`, `useCampaignApplications.ts:6`, `GlobalSearchPalette.tsx:21` import. | Tách gọn theo Role: tin công khai (`getPublishedJobs`, `getJobById`, `getTrendingJobs`, `getRelatedJobs`) đặt ở `features/public/services/publicJobService.ts`; quản lý tin & chiến dịch HR đặt ở `features/recruiter/services/recruiterJobService.ts`; duyệt tin Admin đặt ở `features/admin/services/adminJobService.ts`. Xóa bản trùng `features/jobs/`. |
| **3. `dashboardService`** | `src/features/dashboard/services/dashboardService.ts` (265 dòng, re-export bởi `src/services/dashboardService.ts`) **vs.** `src/features/admin/services/dashboardService.ts` (189 dòng) | Bản `dashboard/` có `DashboardFilterOption`, `FunnelData`, `totalViews`, `avgTimeToHireDays`; bản `admin/` là bản cũ hơn nhưng đang được `RecruiterPerformancePage.tsx:31` import. | Tách đúng Role: `features/recruiter/services/recruiterDashboardService.ts` (gọi `/Dashboard/hr-stats`) và `features/admin/services/adminDashboardService.ts` (gọi `/Dashboard/admin-stats`, `/Dashboard/recruiter-performance`, Apriori/HUIM). Xóa bản trùng `features/dashboard/`. |

---

## 4. Danh sách file & package cần xóa (Đã xác minh toàn bộ repo)

> **Phương pháp xác minh:** Đã chạy `git grep` toàn bộ `ai-recruitment-frontend/`, `RecruitmentBackend/`, `Python/`, `tools/` kiểm tra import tĩnh, dynamic import, routing (`App.tsx`), DI registration (`Program.cs`), EF Core `DbSet`/Migrations và các bộ test hiện có.

### 4.1 Frontend — 7 trang/component chết (Đủ điều kiện xóa)

| # | File / Thư mục | Bằng chứng kiểm tra toàn repo | Ảnh hưởng khi xóa |
|---|---|---|---|
| 1 | `ai-recruitment-frontend/src/components/common/AppHeader.tsx` (373 dòng) | `git grep AppHeader` chỉ ra 3 dòng tự khai báo trong chính file đó (`L10, L26, L373`); 0 import ở layout/route/test. | Không ảnh hưởng (đã thay bằng header trong `MainLayout`/`PublicLayout`). |
| 2 | `ai-recruitment-frontend/src/features/candidate-portal/pages/UploadCVPage/` | `git grep UploadCVPage` chỉ ra tự khai báo + `index.ts`; 0 route trong `App.tsx`, 0 import. | Không ảnh hưởng. |
| 3 | `ai-recruitment-frontend/src/features/recruiter/pages/CVRankingPage/` (402 dòng) | `git grep CVRankingPage` chỉ ra tự khai báo + `index.ts`; route `/recruiter/ranking` trong `App.tsx:102` đã `<Navigate to="/recruiter/applications" replace />`. | Không ảnh hưởng. |
| 4 | `ai-recruitment-frontend/src/features/admin/pages/BranchManagementPage/` | `git grep BranchManagementPage` chỉ ra tự khai báo + `index.ts`; `App.tsx:124` redirect `/admin/branches` → `/admin/organization?tab=branches`. | Không ảnh hưởng. |
| 5 | `ai-recruitment-frontend/src/features/admin/pages/CategoryManagementPage/` | `git grep CategoryManagementPage` chỉ ra tự khai báo + `index.ts`; `App.tsx:125` redirect → `/admin/organization?tab=categories`. | Không ảnh hưởng. |
| 6 | `ai-recruitment-frontend/src/features/admin/pages/JobLevelManagementPage/` | `git grep JobLevelManagementPage` chỉ ra tự khai báo + `index.ts`; `App.tsx:126` redirect → `/admin/organization?tab=job-levels`. | Không ảnh hưởng. |
| 7 | `ai-recruitment-frontend/src/features/admin/pages/JobPositionManagementPage/` | `git grep JobPositionManagementPage` chỉ ra tự khai báo + `index.ts`; `App.tsx:127` redirect → `/admin/organization?tab=job-positions`. | Không ảnh hưởng. |

### 4.2 Frontend — Package trong `package.json`

| Package | Bằng chứng kiểm tra | Quyết định |
|---|---|---|
| `@ant-design/plots` (`^2.6.8`) | `git grep "@ant-design/plots"` trả **0 kết quả** trong toàn bộ `src/`. | **Xóa an toàn** sau khi kiểm tra `npm run build`. |
| `html2canvas` (`^1.4.1`), `jspdf` (`^4.2.1`) | `git grep` trả **0 import trực tiếp** trong `src/` (`html2canvas` chỉ xuất hiện như tên option truyền vào `html2pdf.js`). | **Cần kiểm tra `node_modules/html2pdf.js/package.json` trước khi xóa** (chỉ xóa nếu `html2pdf.js` tự khai báo chúng trong `dependencies`, không phải `peerDependencies`). |
| `dayjs` | Được `import dayjs from "dayjs"` trực tiếp ở **14 file** (vd `AdminDashboardPage.tsx:19`, `ActivityTrendChart.tsx:3`, `EmailLogsPage.tsx:28`) nhưng **thiếu trong `package.json`**. | **Bổ sung** vào `dependencies` của `package.json` (không xóa). |

### 4.3 Backend — File/method chết

| File / Method | Bằng chứng kiểm tra toàn repo | Quyết định |
|---|---|---|
| `RecruitmentBackend/RecruitmentBackend/WeatherForecast.cs` | `git grep WeatherForecast` chỉ ra 1 dòng tự khai báo; 0 DI/Controller/Test. | **Xóa an toàn.** |
| `RecruitmentBackend/RecruitmentBackend/Models/{Job,Level,PositionLevel}.cs` | `git grep DbSet<Job>`, `DbSet<Level>`, `DbSet<PositionLevel>` trả **0 kết quả**. Chỉ xuất hiện dưới dạng **chuỗi string** trong các file lịch sử `Migrations/*.Designer.cs` (EF Core không tham chiếu CLR type từ Designer). | **Xóa có kiểm chứng**: xóa thử và bắt buộc chạy `dotnet build` + kiểm tra `dotnet ef migrations has-pending-model-changes` (đảm bảo 0 thay đổi schema). |
| `IAiService.SyncSkillsToAiAsync` (`Interfaces/IAiService.cs:14`, `Services/AiService.cs:172`) | `git grep SyncSkillsToAiAsync` trả **0 caller** trong toàn bộ Backend; endpoint đích `POST /update-skills` ở Python luôn trả `409 Conflict`. | **Xóa an toàn.** |

### 4.4 Python AI — File & Package thừa

| File / Package | Bằng chứng kiểm tra toàn repo | Quyết định |
|---|---|---|
| `pandas==2.2.1` (`Python/requirements.txt:16`) | `git grep pandas` chỉ ra duy nhất dòng trong `requirements.txt`; **0 import** trong toàn bộ `Python/` và `tools/`. | **Xóa an toàn.** |
| `spacy==3.7.4` (`Python/requirements.txt:14`, `Python/nlp_processor.py:15-23`) | `git grep spacy` chỉ ra `nlp_processor.py:15-23` cố nạp `en_core_web_sm` (không cài trong `Dockerfile`) rồi fallback `nlp = lambda x: str(x)`. `git grep nlp Python/nlp_processor.py` xác nhận biến `nlp` **chưa từng được gọi ở bất kỳ dòng nào**. (`Python/skills.json:212` chỉ là tên kỹ năng `"spacy"` trong dữ liệu). | **Xóa an toàn** (gỡ khối import chết ở `nlp_processor.py:14-23` và bỏ `spacy==3.7.4` khỏi `requirements.txt`). |
| `Python/pdf_extractor.py`, `auto_trainer.py`, `data_augmenter.py`, `generate_seed_cvs.py` | `git grep` xác nhận **0 import runtime**; `Python/SOURCE_FLOW_GUIDE.md:59-60` đã xác nhận là implementation/script cũ không còn chạy. | **Chuyển vào thư mục lưu trữ hoặc xóa** sau khi chạy toàn bộ `Python/tests/`. |

---

## 5. Xác minh chi tiết 7 lỗi Critical & 6 kết nối SignalR trùng lặp

### 5.1 Bảng xác minh 7 lỗi Critical (đủ 7 trường bắt buộc)

| Mã | Đường dẫn & Dòng | Bằng chứng (đoạn code thực tế) | Nguyên nhân | Ưu tiên | Phương án xử lý | Ảnh hưởng chức năng |
|---|---|---|---|---|---|---|
| **CRIT-01** | `Python/controllers/analysis_controller.py:1-10, 95` | `info = nlp_processor.extract_information(cv_text)` trong khi `nlp_processor` không được import. | Thiếu câu lệnh `import nlp_processor`; gọi đồng bộ trên event loop. | **P0 (Khẩn cấp)** | Thêm `import nlp_processor` và chạy `extract_information` + `extract_experience_timeline` trong `run_in_threadpool`; thêm unit test cho `/extract-cv`. | Khôi phục chức năng tải CV mặc định & tự động điền hồ sơ ứng viên (`ProfileService.cs:219, 382`). |
| **CRIT-02** | `ai-recruitment-frontend/nginx.conf:84-94`, `Python/main.py:59-124` | `location /ai-api/ { proxy_pass http://ai-service:8000/; }` không auth, không allowlist; FastAPI mở `/docs` và `/train-apriori` (`reset_models=True`). | Frontend gọi trực tiếp Python cho 4 endpoint preview nên Nginx mở toàn bộ `/ai-api/`. | **P0 (Khẩn cấp)** | Thêm `X-Internal-Api-Key` (`hmac.compare_digest`) + tắt `/docs` ở production trên FastAPI; tạo `CvPreviewController` (`[Authorize]`) trên Backend proxy 4 endpoint preview; cập nhật Frontend gọi Backend rồi gỡ `location /ai-api/` khỏi Nginx. | Người dùng chưa đăng nhập không gọi được preview (cần xác nhận nếu muốn mở preview ẩn danh thì dùng endpoint Backend có rate-limit riêng); chặn triệt để xóa model & spam quota Gemini. |
| **CRIT-03** | `RecruitmentBackend/RecruitmentBackend/Hubs/AIEvaluationHub.cs:23-35` | `_context.RecruiterBranches.Any(branch => branch.RecruiterID == recruiter.RecruiterID && branch.BranchID == job.BranchID)` | Kiểm tra `recruiter` (chủ job) thay vì kiểm tra `accountId` của người gọi; không xử lý role `Admin`. | **P0 (Khẩn cấp)** | Kiểm tra `Admin`, `candidate.AccountID == accountId`, hoặc `callerRecruiter` (truy theo `accountId`) sở hữu job/thuộc chi nhánh job. Thêm `JoinStaffUpdates()` để bỏ `Clients.All`. | Chỉ đúng chủ hồ sơ, HR phụ trách và Admin nhận sự kiện tiến độ AI; không thay đổi UI. |
| **CRIT-04** | `RecruitmentBackend/RecruitmentBackend/Services/InterviewService.cs:165-205` | `_context.InterviewSchedules.FirstOrDefaultAsync(s => s.ApplicationID == applicationId)` | Chỉ kiểm tra `accountId != null`, không đối chiếu quyền sở hữu `Application`/`JobPosting`. | **P0 (Khẩn cấp)** | Áp dụng `ApplicationAccessHandler` (hoặc kiểm tra tương đương) xác nhận caller là Admin, ứng viên nộp đơn, hoặc HR phụ trách job trước khi trả lịch phỏng vấn. | Chặn đọc trộm link họp/passcode/ghi chú HR; luồng hợp lệ của Ứng viên & HR hoạt động bình thường. |
| **CRIT-05** | `Python/services/mining_model_store.py:35-90`, `apriori_service.py:150-189`, `huim_service.py:136-212` | `_atomic_write` dùng chung tên `.tmp` cố định không lock; `write_metadata(...)` ghi đè phẳng lên file v2 `{"version": 2, "models": {...}}`; `LAST_TRAINING_METADATA` là biến toàn cục. | Thiếu đồng bộ hóa khi nhiều domain train song song và còn hàm ghi metadata cũ từ v1. | **P0 (Khẩn cấp)** | Tạo `core/file_store.py` dùng `threading.Lock` + `NamedTemporaryFile(dir=target.parent)` + `os.replace`; xóa các lệnh `write_metadata` phá schema v2; trả trực tiếp `(results, metadata)`. | Loại bỏ lỗi hỏng JSON model & mất dữ liệu domain khi mining định kỳ/khởi động. |
| **CRIT-06** | `ai-recruitment-frontend/src/App.tsx:76-130`, `MainLayout.tsx:48-242` | Các `<Route path="/admin">`, `<Route path="/recruiter">`, `/my-applications`, `/profile`, `/candidate/*` không có wrapper kiểm tra đăng nhập/role. | Thiếu component `ProtectedRoute` ở tầng router. | **P0 (Khẩn cấp)** | Tạo `src/core/auth/ProtectedRoute.tsx` kiểm tra token + `allowedRoles`, bọc toàn bộ route cần xác thực trong `App.tsx`. | Chặn truy cập trái vai trò ngay ở client (chuyển hướng về `/login` hoặc dashboard đúng vai trò). |
| **CRIT-07** | `ai-recruitment-frontend/src/features/auth/pages/LoginPage.tsx:20-30` | `const redirectUrl = queryParams.get("redirect"); navigate(redirectUrl \|\| ...)` | Không kiểm tra `redirectUrl` là đường dẫn nội bộ hợp lệ và khớp với vai trò đăng nhập. | **P0 (Khẩn cấp)** | Tạo `redirectGuard.ts`: chỉ chấp nhận đường dẫn bắt đầu bằng `/` (không `//`, không `/\`) và nằm trong tiền tố route được phép của `response.role`. | Chặn Open Redirect và chặn chuyển hướng nhầm sang giao diện vai trò khác sau đăng nhập. |

### 5.2 Xác minh 6 điểm khởi tạo kết nối SignalR trong Frontend

| # | File & Dòng | Hub đích | Vấn đề thực tế có bằng chứng | Phương án xử lý |
|---|---|---|---|---|
| 1 | `src/components/common/AppHeader.tsx:69` | `/hubs/notifications` | Nằm trong component chết (0 import). | Xóa cùng `AppHeader.tsx`. |
| 2 | `src/layouts/MainLayout.tsx:145` | `/hubs/notifications` | Không kiểm tra `if (cancelled)` sau `await notificationConnection.start()`. | Chuyển sang `signalrManager.ts` (dùng chung 1 connection/hub, tự cleanup an toàn). |
| 3 | `src/layouts/MainLayout.tsx:198` | `/hubs/ai-evaluation` | Tạo `applicationConnection` sau `await` mà không kiểm tra `if (cancelled)`; chưa gọi `JoinStaffUpdates` sau khi bỏ `Clients.All`. | Chuyển sang `signalrManager.ts`, gọi `JoinStaffUpdates` khi `start` và `onreconnected`. |
| 4 | `src/layouts/PublicLayout.tsx:107` | `/hubs/notifications` | Đăng ký `.on("ReceiveNotification")` **sau** `start()` & `JoinGroup`; thiếu `onreconnected`; dùng `.replace("/api", ...)` dễ lỗi; thiếu `skipAuthRedirect: true` ở dòng 78. | Dùng `signalrManager.ts`; đăng ký listener trước `start()`, tự `JoinGroup` khi reconnect; thêm `skipAuthRedirect: true`. |
| 5 | `src/features/candidate-portal/pages/ApplicationStatusPage/hooks/useApplicationStatus.tsx:60` | `/hubs/ai-evaluation` | Mở kết nối riêng biệt mỗi lần vào trang; thiếu kiểm tra `cancelled` sau `start()`; thiếu `onreconnected` để `JoinApplicationGroup` lại. | Dùng chung connection `/hubs/ai-evaluation` từ `signalrManager.ts` + re-join group khi reconnect. |
| 6 | `src/features/candidate-portal/pages/CandidateProfilePage/CandidateProfilePage.tsx:190` | `/hubs/ai-evaluation` | Mở thêm kết nối `/hubs/ai-evaluation` riêng biệt; thiếu `onreconnected` và kiểm tra `cancelled` sau `start()`. | Dùng chung connection `/hubs/ai-evaluation` từ `signalrManager.ts`. |

---

## 6. Danh sách Design Patterns thực sự cần dùng

Chỉ giữ **5 mẫu thiết kế có vấn đề thực tế cần giải quyết** (bỏ các pattern dư thừa để code đơn giản, dễ đọc):

1. **Resource-Based Authorization (`IAuthorizationHandler` theo từng loại tài nguyên — ASP.NET Core 8):**
   - *Vấn đề giải quyết:* Vá `CRIT-03`, `CRIT-04`, `HIGH-01` và loại bỏ lặp code kiểm tra quyền ở 6 service.
   - *Cách dùng gọn:* Tách riêng `ApplicationAccessHandler` (cho `Application`/`InterviewSchedule`) và `JobAccessHandler` (cho `JobPosting`/`EmailLog`), không gom thành 1 handler đa năng.
2. **Bounded Producer–Consumer Queue (`Channel<T>` + `BackgroundService` — ASP.NET Core 8):**
   - *Vấn đề giải quyết:* Thay `Task.Run` fire-and-forget ở `ApplicationService.cs:638-657` dễ mất tác vụ đánh giá AI khi ứng dụng restart.
   - *Thiết kế an toàn bắt buộc:*
     - **Giới hạn hàng đợi:** `BoundedChannelOptions(capacity)` (vd: 100 tác vụ).
     - **Chính sách khi queue đầy:** `FullMode = BoundedChannelFullMode.Wait` kèm timeout ngắn (hoặc ghi nhận trạng thái `PendingRetry` trong DB rồi worker tự quét lại) — tuyệt đối không drop âm thầm.
     - **Phục hồi khi restart:** Khi `AiEvaluationWorker` khởi động (`ExecuteAsync`), truy vấn các `Application` đang ở trạng thái chưa hoàn tất phân tích AI (chưa có `AIEvaluation` hoặc đánh dấu chờ xử lý trong khung thời gian gần) để đưa lại vào hàng đợi từ file CV đã lưu, không làm mất trạng thái xử lý CV.
     - *Mục tiêu dự kiến:* Ổn định bộ nhớ và kiểm soát số lượng tác vụ AI chạy đồng thời (cần đo đạc thực tế khi test tải).
3. **Connection Manager tập trung (Frontend `signalrManager.ts`):**
   - *Vấn đề giải quyết:* Loại bỏ 5 điểm mở `HubConnectionBuilder` rời rạc, chống rò rỉ WebSocket trong React 19 `StrictMode` và tự động `JoinGroup` khi `onreconnected`.
   - *Mục tiêu dự kiến:* Giảm kết nối WebSocket dư thừa trên mỗi phiên trình duyệt.
4. **Bounded TTL Cache + Locked Atomic File Store (Python `core/cache.py`, `core/file_store.py`):**
   - *Vấn đề giải quyết:* Sửa `CRIT-05`, `HIGH-09` (dict cache không lock, không TTL, cache mãi kết quả fallback; ghi file JSON mining race condition).
   - *Phân biệt rõ:* `threading.Lock` bảo vệ đa luồng trong 1 worker; `NamedTemporaryFile` + `os.replace` (+ file lock nếu bật đa worker) bảo vệ tính toàn vẹn tệp ở mức hệ điều hành.
5. **State Transition Table (Backend `ApplicationStatuses.CanTransition`):**
   - *Vấn đề giải quyết:* Chặn chuyển trạng thái phi logic (`Rejected -> Accepted`) và bảo đảm luôn dọn `InterviewSchedule` khi từ chối (`HIGH-06`), chỉ bằng một bảng tĩnh nhỏ gọn, không cần tạo hệ thống class State cồng kềnh.

---

## 7. Thứ tự refactor ít rủi ro nhất (6 Giai đoạn)

> **Lưu ý trạng thái hiện tại:** Worktree đang có 5 file vá Critical đã chỉnh cục bộ trước đó (`Python/controllers/analysis_controller.py`, `Python/main.py`, `AIEvaluationHub.cs`, `InterviewService.cs`, `AuthController.cs`). Khi bắt đầu Giai đoạn 1, các file này sẽ được rà soát và hoàn thiện trọn vẹn trong cùng đợt (hoặc hoàn nguyên trước nếu bạn muốn bắt đầu từ worktree trắng).

### Giai đoạn 1 — Khóa bảo mật & sửa lỗi crash P0 (Ít thay đổi cấu trúc nhất)
- **Python:** Hoàn thiện fix `POST /extract-cv` (`CRIT-01`), middleware `X-Internal-Api-Key` + tắt docs production (`CRIT-02`), sửa `mining_model_store.py` lock + atomic write + bỏ `write_metadata` phá schema v2 (`CRIT-05`).
- **Backend:** Hoàn thiện `AIEvaluationHub` (`CRIT-03`), `ApplicationAccessHandler` / `JobAccessHandler` cho `InterviewService` (`CRIT-04`) & `CandidateEmailsController` (`HIGH-01`), cứng hóa `AuthController` OTP (`HIGH-02`), thay `Clients.All` sang group theo role/recruiter/branch (`HIGH-04`), thêm `CvPreviewController` proxy 4 endpoint preview (`CRIT-02`), gỡ `/Uploads` công khai (`HIGH-03`).
- **Frontend:** Thêm `ProtectedRoute` (`CRIT-06`), `redirectGuard` cho `LoginPage` (`CRIT-07`), sửa `axiosClient` 401 & `PublicLayout` `skipAuthRedirect`, chuyển `CvAnalysisResultPage` + `PdfExportUtils` sang `/api/cv-preview/*`.
- **Deploy:** Gỡ `location /ai-api/` và `/Uploads/` khỏi `nginx.conf`, thêm `AI_INTERNAL_API_KEY` vào `docker-compose.yml` & `.env.example`.

### Giai đoạn 2 — Ổn định nền tảng dùng chung (Core)
- **Frontend:** Đưa `axiosClient`, `authService`, `lazyWithRetry`, `safeJson` vào `src/core/`, tạo `signalrManager.ts` gom 5 kết nối SignalR, thêm `ErrorBoundary` trong `App.tsx`.
- **Backend:** Thêm `IExceptionHandler` toàn cục, chuyển `new HttpClient()` sang `IHttpClientFactory`, triển khai `AiEvaluationQueue` (`Channel<T>`) + `AiEvaluationWorker` có recovery khi khởi động.
- **Python:** Tạo `core/cache.py` (`BoundedTTLCache`, không cache `degraded`/`fallback`), đổi các endpoint blocking (`async def` → `def` / `run_in_threadpool`), sửa `rate_limiter.py` thread-safe + TTL, giới hạn trang PDF/ảnh chống OOM.

### Giai đoạn 3 — Refactor Role Khách & Ứng viên (`public` & `candidate`)
- Đổi `features/candidate-portal/` → `features/candidate/`, chuyển `CandidateChatbot` về `features/candidate/components/`.
- Xóa `UploadCVPage` (đã xác minh 0 reference).
- Tách `publicJobService.ts` và `candidateApplicationService.ts` sạch sẽ.
- Backend: thêm kiểm tra định dạng/magic-byte cho upload avatar (`ProfileService`) và tệp chatbot (`ChatbotController`).

### Giai đoạn 4 — Refactor Role Nhà tuyển dụng (`recruiter`)
- Di chuyển `candidateComparisonService.ts` và `talentPoolService.ts` về `features/recruiter/services/`; tạo `recruiterJobService.ts`, `recruiterApplicationService.ts`, `recruiterDashboardService.ts`; xóa bản trùng trong `features/jobs/`, `features/applications/`, `features/dashboard/` và xóa `CVRankingPage`.
- Backend: viết lại `GetHrInterviewSchedulesAsync` (sửa 2N+1 và lỗi `aiScore=0`/thiếu email), thêm `CanTransition` & xóa lịch phỏng vấn trong `RejectApplicationAsync`, sửa rò rỉ quyền riêng tư trong `TalentPoolService`, sửa `RepostJobAsync` backfill `CampaignGroupID`.

### Giai đoạn 5 — Refactor Role Quản trị viên (`admin`)
- Di chuyển 4 file từ `features/admin-settings/` về `features/admin/`, xóa 4 thư mục trang tổ chức cũ đã chết và `AppHeader.tsx`.
- Gỡ 4 bản ghi giả trong `AuditLogsPage.tsx` (thay bằng `<Alert type="error" />` + `<EmptyState />`).
- Backend: đẩy lọc/tổng hợp `DashboardService.GetAdminDashboardStatsAsync` xuống SQL, thêm `AsNoTracking()` + phân trang cho `AuditLogs`/`Users`/`GetAdminJobsAsync`, xóa file chết (`WeatherForecast.cs`, `Models/{Job,Level,PositionLevel}.cs`, `SyncSkillsToAiAsync`).

### Giai đoạn 6 — Tinh gọn Python AI Service, Package & Deploy
- Sắp xếp `Python/services/` vào 4 nhóm `extraction/`, `scoring/`, `llm/`, `mining/` (giữ tương thích import và chỉ tách thêm file khi đã có contract test bảo vệ `/score-cv`, `/score-cv-text`, `/analyze-cv-preview`).
- Sửa các lỗi logic AI còn lại: `partition_red_flags` cho `/analyze-cv-preview`, trả `skill_mining_context` trong `analyze_cv_deep`, sửa `_extract_text_legacy`, sửa khớp token kỹ năng (`Java` vs `JavaScript`), batch `embed_content`.
- Dọn `pandas`, `spacy` (và khối `nlp` chết), script cũ; bổ sung `dayjs` và xóa `@ant-design/plots` (kiểm tra kỹ `html2canvas`/`jspdf` trước khi xóa).
- Sửa `deploy/vps/deploy.sh` (rollback khi timeout + `--profile`), hoàn thiện `nginx.conf` (security headers, `proxy_buffering off` cho `/hubs/`).

---

## 8. Tiêu chí nghiệm thu từng giai đoạn

| Giai đoạn | Tiêu chí nghiệm thu bắt buộc (PASS mới sang giai đoạn kế) |
|---|---|
| **GĐ 1 (Bảo mật & Crash P0)** | 1. `dotnet build` 0 lỗi, `npm run build` 0 lỗi, Python `unittest` (gồm test mới cho `/extract-cv`, `X-Internal-Api-Key`, concurrency `mining_model_store`) đạt 100%.<br>2. Kiểm thử tay/API: User B không join được `AIEvaluationHub` và không đọc được lịch phỏng vấn/email của User A; OTP sai 5 lần bị vô hiệu hóa; `/ai-api/` không còn mở công khai trên Nginx; truy cập `/admin/*` ẩn danh tự chuyển về `/login`. |
| **GĐ 2 (Core & Queue)** | 1. Mở DevTools WS: mỗi hub chỉ có tối đa 1 kết nối; rớt mạng rồi nối lại vẫn nhận thông báo/trạng thái AI.<br>2. Restart Backend khi đang có hồ sơ `Processing`: `AiEvaluationWorker` tự phục hồi xử lý tiếp, không kẹt vĩnh viễn.<br>3. Khi 1 request `/analyze-cv-preview` chạy chậm, `GET /health` Python vẫn phản hồi nhanh, không bị treo event loop. |
| **GĐ 3 (Public & Candidate)** | 1. Toàn bộ luồng Khách xem tin + Ứng viên đăng nhập, tải CV mặc định (`/extract-cv`), tạo CV Builder, xem trước AI (`/api/cv-preview/*`), ứng tuyển, rút đơn, theo dõi trạng thái hoạt động bình thường.<br>2. Upload file sai định dạng vào avatar/chatbot bị từ chối rõ ràng bằng tiếng Việt. |
| **GĐ 4 (Recruiter)** | 1. 0 file service trùng lặp còn lại trong `features/jobs/`, `features/applications/`, `features/dashboard/`.<br>2. Trang Lịch phỏng vấn HR hiển thị đúng `aiScore`, phân loại, email ứng viên; ứng viên bị từ chối biến mất khỏi lịch phỏng vấn.<br>3. Đăng lại tin giữ cùng `CampaignGroupID` giữa vòng 1 và vòng 2; Talent Pool không lộ `FullName`/`Address`/contact khi ứng viên tắt quyền liên hệ. |
| **GĐ 5 (Admin)** | 1. `AuditLogsPage` hiển thị đúng trạng thái rỗng/lỗi, không còn dữ liệu mock.<br>2. Dashboard Admin, duyệt tin, quản lý tổ chức, quản lý người dùng hoạt động đúng; `dotnet ef migrations has-pending-model-changes` xác nhận **không thay đổi schema**. |
| **GĐ 6 (AI & Deploy)** | 1. Full `unittest` Python + benchmark offline + `docker compose config --quiet` (cả mặc định và `--profile llm-router`) đạt.<br>2. Chạy lại Selenium `portal-audit` cho 17 route HR/Admin + smoke luồng Candidate đạt 0 lỗi console/network.<br>3. Cập nhật đầy đủ `WORK_LOG.md` và `PROJECT_CONTEXT.md` theo `AGENTS.md`. |
