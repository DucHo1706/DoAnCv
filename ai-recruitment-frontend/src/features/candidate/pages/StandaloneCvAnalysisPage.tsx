import { useEffect, useMemo, useState } from "react";
import { Button, Col, Row, Typography, Upload } from "antd";
import { FileSearchOutlined } from "@ant-design/icons";
import { Link, useNavigate } from "react-router-dom";
import axiosClient from "../../../core/api/axiosClient";
import { authService } from "../../auth/services/authService";
import {
  cvBuilderService,
  type CvBuilderDocumentSummary,
} from "../services/cvBuilderService";
import type {
  BuilderSettings,
  CvBuilderValues,
} from "./CvBuilderPage/CvBuilderPage";
import { buildCvBuilderText } from "../utils/cvBuilderText";
import PageContainer from "../../../components/common/PageContainer";
import { appTheme } from "../../../constants/theme";
import {
  StandaloneJobSelectorCard,
  type PublishedJobItem,
} from "../components/StandaloneJobSelectorCard";
import { StandaloneCvUploadCard } from "../components/StandaloneCvUploadCard";

const { Text, Paragraph } = Typography;

const FEATURE_HIGHLIGHTS = [
  {
    title: "Năng lực & Cảnh báo",
    desc: "Đối chiếu kỹ năng, kinh nghiệm và phát hiện điểm cần bổ sung theo từng tiêu chí JD.",
  },
  {
    title: "Ngôn từ & Chân thực",
    desc: "Rà soát cách diễn đạt, động từ hành động và gợi ý viết lại câu chữ thuyết phục hơn.",
  },
  {
    title: "Gợi ý phỏng vấn",
    desc: "Tổng hợp câu hỏi phỏng vấn trọng tâm kèm hướng dẫn trả lời theo cấu trúc STAR.",
  },
];

function normalizePublishedJobs(raw: any): PublishedJobItem[] {
  const list = Array.isArray(raw)
    ? raw
    : raw?.items?.$values || raw?.items || raw?.$values || [];
  if (!Array.isArray(list)) return [];

  const result: PublishedJobItem[] = [];
  for (const item of list) {
    const id = String(item?.id || item?.jobId || item?.jobID || "").trim();
    if (!id) continue;
    const salary =
      item?.salary ||
      item?.salaryRange ||
      (item?.salaryMin && item?.salaryMax
        ? `${Math.round(item.salaryMin / 1_000_000)} - ${Math.round(item.salaryMax / 1_000_000)} triệu`
        : "Thỏa thuận");
    result.push({
      id,
      title: String(item?.title || item?.jobTitle || "Vị trí tuyển dụng"),
      company: String(item?.company || item?.companyName || "RecruitInsight AI"),
      location: String(item?.location || item?.locationName || item?.branchName || "Toàn quốc"),
      salary: String(salary),
      jobLevelName: String(item?.jobLevelName || item?.levelName || ""),
      categoryName: String(item?.categoryName || ""),
      description: String(item?.description || ""),
      requirements: String(item?.requirements || ""),
    });
  }
  return result;
}

export default function StandaloneCvAnalysisPage() {
  const navigate = useNavigate();
  const isAuthenticated = authService.isAuthenticated();
  const currentUser = isAuthenticated ? authService.getCurrentUser() : null;
  const userRole = String(currentUser?.role || currentUser?.Role || "").toLowerCase();
  const isCandidate = isAuthenticated && userRole === "candidate";

  const [jobs, setJobs] = useState<PublishedJobItem[]>([]);
  const [loadingJobs, setLoadingJobs] = useState(true);
  const [jobsError, setJobsError] = useState<string | null>(null);
  const [searchKeyword, setSearchKeyword] = useState("");
  const [selectedJobId, setSelectedJobId] = useState<string | null>(null);

  const [source, setSource] = useState<"stored" | "builder" | "upload">("upload");
  const [savedCvs, setSavedCvs] = useState<Array<{ id: string; name: string; isDefault: boolean }>>([]);
  const [builderDocuments, setBuilderDocuments] = useState<CvBuilderDocumentSummary[]>([]);
  const [savedCvId, setSavedCvId] = useState<string | undefined>();
  const [builderDocumentId, setBuilderDocumentId] = useState<string | undefined>();
  const [file, setFile] = useState<File | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [analyzing, setAnalyzing] = useState(false);

  const fetchPublishedJobs = async () => {
    setLoadingJobs(true);
    setJobsError(null);
    try {
      const response = await axiosClient.get("/jobs/published", {
        params: { PageIndex: 1, PageSize: 50 },
        skipAuthRedirect: true,
      });
      const normalized = normalizePublishedJobs(response.data);
      setJobs(normalized);
      if (normalized.length > 0) {
        setSelectedJobId((prev) =>
          prev && normalized.some((j) => j.id === prev) ? prev : normalized[0].id
        );
      }
    } catch (err: any) {
      setJobsError(
        err?.response?.data?.message ||
          "Không thể tải danh sách vị trí tuyển dụng. Vui lòng thử lại."
      );
    } finally {
      setLoadingJobs(false);
    }
  };

  useEffect(() => {
    void fetchPublishedJobs();
  }, []);

  useEffect(() => {
    if (!isCandidate) return;
    let active = true;
    Promise.all([
      axiosClient.get("/candidate-cvs", { skipAuthRedirect: true }).catch(() => ({ data: [] })),
      cvBuilderService.getAll().catch(() => []),
    ]).then(([savedRes, builderItems]) => {
      if (!active) return;
      const savedItems = Array.isArray(savedRes.data)
        ? savedRes.data
        : savedRes.data?.$values || [];
      setSavedCvs(savedItems);
      setBuilderDocuments(builderItems);
      if (builderItems.length > 0) {
        const preferred = builderItems.find((item) => item.isDefault) || builderItems[0];
        setSource("builder");
        setBuilderDocumentId(preferred.id);
      } else if (savedItems.length > 0) {
        setSource("stored");
        setSavedCvId(savedItems[0].id);
      }
    });
    return () => {
      active = false;
    };
  }, [isCandidate]);

  const filteredJobs = useMemo(() => {
    const q = searchKeyword.trim().toLowerCase();
    if (!q) return jobs;
    return jobs.filter((job) =>
      `${job.title} ${job.company} ${job.location} ${job.jobLevelName} ${job.categoryName}`
        .toLowerCase()
        .includes(q)
    );
  }, [jobs, searchKeyword]);

  const selectedJob = useMemo(
    () => jobs.find((item) => item.id === selectedJobId) || null,
    [jobs, selectedJobId]
  );

  const handleBeforeUpload = (uploadFile: any) => {
    const name = uploadFile.name?.toLowerCase() || "";
    const isValidType =
      uploadFile.type === "application/pdf" ||
      uploadFile.type === "application/msword" ||
      uploadFile.type ===
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document" ||
      uploadFile.type.startsWith("image/") ||
      name.endsWith(".pdf") ||
      name.endsWith(".doc") ||
      name.endsWith(".docx") ||
      name.endsWith(".png") ||
      name.endsWith(".jpg") ||
      name.endsWith(".jpeg");

    if (!isValidType) {
      setFormError("Vui lòng chọn đúng tệp CV (hỗ trợ PDF, DOC, DOCX, PNG, JPG, JPEG).");
      return Upload.LIST_IGNORE;
    }
    if (uploadFile.size / 1024 / 1024 >= 10) {
      setFormError("Tệp CV không được vượt quá 10 MB.");
      return Upload.LIST_IGNORE;
    }
    setFile(uploadFile);
    setFormError(null);
    return false;
  };

  const handleAnalyze = async () => {
    if (!selectedJob) {
      setFormError("Vui lòng chọn một vị trí tuyển dụng để đối chiếu CV.");
      return;
    }
    if (!isCandidate) return;

    if (source === "upload" && !file) {
      setFormError("Vui lòng tải lên tệp CV trước khi phân tích.");
      return;
    }
    if (source === "stored" && !savedCvId) {
      setFormError("Vui lòng chọn một CV đã lưu trên hệ thống.");
      return;
    }
    if (source === "builder" && !builderDocumentId) {
      setFormError("Vui lòng chọn một CV trực tuyến đã lưu.");
      return;
    }

    setAnalyzing(true);
    setFormError(null);
    try {
      let selectedFile = file;
      let structuredCvText: string | undefined;

      if (source === "stored" && savedCvId) {
        const chosen = savedCvs.find((item) => item.id === savedCvId);
        const res = await axiosClient.get(`/candidate-cvs/${savedCvId}/file`, {
          responseType: "blob",
        });
        selectedFile = new File([res.data], chosen?.name || "CV.pdf", {
          type: res.data.type || "application/pdf",
        });
      } else if (source === "builder" && builderDocumentId) {
        const doc = await cvBuilderService.getById<CvBuilderValues, BuilderSettings>(
          builderDocumentId
        );
        structuredCvText = buildCvBuilderText(doc.content);
        if (structuredCvText.length < 80) {
          setFormError(
            "CV trực tuyến chưa có đủ nội dung để phân tích. Vui lòng bổ sung thông tin trước."
          );
          return;
        }
        selectedFile = new File(
          [structuredCvText],
          `${doc.name || "CV trực tuyến"}.txt`,
          { type: "text/plain;charset=utf-8" }
        );
      }

      let fullDescription = [selectedJob.description, selectedJob.requirements]
        .filter(Boolean)
        .join("\n\n");
      if (!fullDescription.trim()) {
        try {
          const detailRes = await axiosClient.get(`/Jobs/published/${selectedJob.id}`, {
            skipAuthRedirect: true,
          });
          fullDescription = [detailRes.data?.description, detailRes.data?.requirements]
            .filter(Boolean)
            .join("\n\n");
        } catch {
          // Tiếp tục với thông tin hiện có nếu không lấy thêm được chi tiết
        }
      }

      navigate(`/jobs/${selectedJob.id}/cv-analysis`, {
        state: {
          file: selectedFile,
          jobTitle: selectedJob.title,
          companyName: selectedJob.company,
          jobDescription: fullDescription,
          triggerAnalysis: true,
          structuredCvText,
          cvBuilderDocumentId: source === "builder" ? builderDocumentId : undefined,
        },
      });
    } catch (err: any) {
      setFormError(
        err?.response?.data?.message ||
          "Không thể chuẩn bị dữ liệu CV để phân tích. Vui lòng thử lại."
      );
    } finally {
      setAnalyzing(false);
    }
  };

  return (
    <PageContainer
      title="Phân tích CV bằng AI"
      subtitle="Chọn vị trí tuyển dụng đang mở và tải CV của bạn để nhận đánh giá Năng lực & Cảnh báo, Ngôn từ & Chân thực và Gợi ý phỏng vấn."
      extra={
        <Link to="/jobs">
          <Button icon={<FileSearchOutlined />}>Xem tất cả việc làm</Button>
        </Link>
      }
    >
      <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
        {FEATURE_HIGHLIGHTS.map((item) => (
          <Col xs={24} md={8} key={item.title}>
            <div
              style={{
                height: "100%",
                padding: 16,
                borderRadius: appTheme.radius.md,
                background: appTheme.colors.surface,
                border: `1px solid ${appTheme.colors.border}`,
                boxShadow: appTheme.shadow.card,
              }}
            >
              <Text strong style={{ color: appTheme.colors.textPrimary, fontSize: 14.5 }}>
                {item.title}
              </Text>
              <Paragraph
                type="secondary"
                style={{ margin: "6px 0 0", fontSize: 13, lineHeight: 1.55 }}
              >
                {item.desc}
              </Paragraph>
            </div>
          </Col>
        ))}
      </Row>

      <Row gutter={[20, 20]} align="top">
        <Col xs={24} lg={13}>
          <StandaloneJobSelectorCard
            jobs={jobs}
            filteredJobs={filteredJobs}
            loading={loadingJobs}
            error={jobsError}
            searchKeyword={searchKeyword}
            selectedJobId={selectedJobId}
            onSearchChange={setSearchKeyword}
            onSelectJob={(jobId) => {
              setSelectedJobId(jobId);
              setFormError(null);
            }}
            onRetry={() => void fetchPublishedJobs()}
          />
        </Col>
        <Col xs={24} lg={11}>
          <StandaloneCvUploadCard
            selectedJob={selectedJob}
            isAuthenticated={isAuthenticated}
            isCandidate={isCandidate}
            source={source}
            savedCvs={savedCvs}
            builderDocuments={builderDocuments}
            savedCvId={savedCvId}
            builderDocumentId={builderDocumentId}
            file={file}
            formError={formError}
            analyzing={analyzing}
            onSourceChange={(val) => {
              setSource(val);
              setFormError(null);
            }}
            onSavedCvChange={setSavedCvId}
            onBuilderDocChange={setBuilderDocumentId}
            onBeforeUpload={handleBeforeUpload}
            onRemoveFile={() => setFile(null)}
            onAnalyze={() => void handleAnalyze()}
          />
        </Col>
      </Row>
    </PageContainer>
  );
}
