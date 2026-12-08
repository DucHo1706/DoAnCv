import { ArrowLeftOutlined, DownloadOutlined } from "@ant-design/icons";
import {
  Alert,
  Button,
  Card,
  Col,
  Descriptions,
  Modal,
  Row,
  Skeleton,
  Space,
  Tag,
  Typography,
} from "antd";
import { SkillMatchedIcon, SkillMissingIcon } from "../../../../components/common/AppIcons";
import PageContainer from "../../../../components/common/PageContainer";
import EmptyState from "../../../../components/common/EmptyState";
import AiDetailedTabs from "../../../../components/ai-report/AiDetailedTabs";
import CompetencyTab from "../../../../components/ai-report/CompetencyTab";
import StarOptimizationTab from "../../../../components/ai-report/StarOptimizationTab";
import LanguageReviewTab from "../../../../components/ai-report/LanguageReviewTab";
import AiCoreIcon from "../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../constants/theme";
import { useCandidateDetail } from "./hooks/useCandidateDetail";
import { CandidateActionSidebar } from "./components/CandidateActionSidebar";
import { RejectApplicationModal } from "../CampaignApplicationsPage/components/RejectApplicationModal";
import { ScheduleModalContent } from "../CampaignApplicationsPage/components/ScheduleModalContent";

const { Text, Paragraph } = Typography;

export default function CandidateDetailPage() {
  const {
    navigate, candidate, loading, error, refetch,
    parsed, statusUpdating, retryingAi, savingTalentPool, savedToTalentPool,
    rejectModalOpen, setRejectModalOpen, rejectReasonType, setRejectReasonType,
    rejectNote, setRejectNote, rejectSubmitting,
    scheduleModalOpen, setScheduleModalOpen, scheduleSubmitting,
    handleStatusChange, handleConfirmReject, handleConfirmSchedule,
    handleRetryAi, handleSaveToTalentPool, handleExportPDF,
  } = useCandidateDetail();

  if (loading) {
    return (
      <PageContainer title="Chi tiết ứng viên">
        <Row gutter={[20, 20]}>
          <Col xs={24} xl={15}>
            <Card style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}`, padding: 12 }}>
              <Skeleton active paragraph={{ rows: 10 }} />
            </Card>
          </Col>
          <Col xs={24} xl={9}>
            <Card style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}`, padding: 12 }}>
              <Skeleton active paragraph={{ rows: 6 }} />
            </Card>
          </Col>
        </Row>
      </PageContainer>
    );
  }

  if (error) {
    return (
      <PageContainer
        title="Chi tiết ứng viên"
        extra={
          <Button icon={<ArrowLeftOutlined />} onClick={() => navigate(-1)} style={{ borderRadius: appTheme.radius.sm }}>
            Quay lại
          </Button>
        }
      >
        <Alert
          type="error"
          showIcon
          message="Không thể tải hồ sơ ứng viên"
          description={error}
          action={
            <Button size="small" type="primary" onClick={() => void refetch()}>
              Thử lại
            </Button>
          }
          style={{ borderRadius: appTheme.radius.md }}
        />
      </PageContainer>
    );
  }

  if (!candidate) {
    return (
      <PageContainer title="Không tìm thấy hồ sơ">
        <Card style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}`, padding: 24 }}>
          <EmptyState
            description="Không tìm thấy hồ sơ ứng viên này hoặc bạn không có quyền truy cập."
            action={
              <Button type="primary" icon={<ArrowLeftOutlined />} onClick={() => navigate(-1)} style={{ borderRadius: appTheme.radius.sm }}>
                Quay lại
              </Button>
            }
          />
        </Card>
      </PageContainer>
    );
  }

  return (
    <PageContainer
      title={candidate.candidateName}
      extra={
        <Space size="middle" wrap>
          <Button
            icon={<ArrowLeftOutlined />}
            onClick={() => navigate(-1)}
            style={{ borderRadius: appTheme.radius.sm, fontFamily: appTheme.font.family }}
          >
            Quay lại
          </Button>
          <Button
            type="primary"
            icon={<DownloadOutlined />}
            href={candidate.cvUrl ? candidate.cvUrl.replace(/https?:\/\/localhost:(7006|5286)/gi, window.location.origin) : "#"}
            target="_blank"
            style={{
              background: appTheme.colors.primary,
              borderColor: appTheme.colors.primary,
              borderRadius: appTheme.radius.sm,
              fontWeight: 600,
              fontFamily: appTheme.font.family,
            }}
          >
            Xem File CV
          </Button>
        </Space>
      }
    >
      <Row gutter={[20, 20]}>
        {/* ======= CỘT TRÁI: THÔNG TIN + BÁO CÁO AI ======= */}
        <Col xs={24} xl={15}>
          <Card
            title={<span style={{ fontFamily: appTheme.font.family, fontWeight: 700, fontSize: 16 }}>Thông tin cơ bản</span>}
            style={{
              borderRadius: appTheme.radius.lg,
              border: `1px solid ${appTheme.colors.border}`,
              background: appTheme.colors.surface,
              boxShadow: appTheme.shadow.card,
              marginBottom: 20,
            }}
            styles={{ body: { padding: 24 } }}
          >
            <Descriptions column={{ xs: 1, sm: 2 }} bordered style={{ fontFamily: appTheme.font.family }}>
              <Descriptions.Item label="Email">
                <Text style={{ color: appTheme.colors.textPrimary }}>{candidate.email}</Text>
              </Descriptions.Item>
              <Descriptions.Item label="Số điện thoại">
                <Text style={{ color: appTheme.colors.textPrimary }}>{candidate.phone || "Chưa cập nhật"}</Text>
              </Descriptions.Item>
              <Descriptions.Item label="Vị trí ứng tuyển">
                <Text strong style={{ color: appTheme.colors.primary }}>{candidate.jobTitle}</Text>
              </Descriptions.Item>
              <Descriptions.Item label="Đánh giá AI">
                {(() => {
                  let color = "#64748B";
                  let bg = "#F1F5F9";
                  let border = "#E2E8F0";
                  const classification = candidate.classification;
                  if (classification) {
                    if (classification.includes("Phù hợp cao") || classification === "Phù hợp") {
                      color = appTheme.colors.success; bg = "#F0FDF4"; border = "#BBF7D0";
                    } else if (classification.includes("Nên xem xét")) {
                      color = appTheme.colors.warning; bg = "#FFFBEB"; border = "#FDE68A";
                    } else {
                      color = appTheme.colors.error; bg = "#FEF2F2"; border = "#FECACA";
                    }
                  }
                  return (
                    <Tag style={{ background: bg, color, border: `1px solid ${border}`, borderRadius: appTheme.radius.sm, padding: "3px 10px", fontWeight: 600 }}>
                      {classification || "Đã nhận CV"}
                    </Tag>
                  );
                })()}
              </Descriptions.Item>
              <Descriptions.Item label="Điểm phù hợp" span={2}>
                {(() => {
                  let color = appTheme.colors.error; let bg = "#FEF2F2"; let border = "#FECACA";
                  const score = candidate.aiScore;
                  if (score >= 75) { color = appTheme.colors.success; bg = "#F0FDF4"; border = "#BBF7D0"; }
                  else if (score >= 50) { color = appTheme.colors.warning; bg = "#FFFBEB"; border = "#FDE68A"; }
                  return (
                    <Tag className="tabular-nums" style={{ background: bg, color, border: `1px solid ${border}`, fontWeight: 700, borderRadius: appTheme.radius.sm, padding: "3px 10px" }}>
                      {score} / 100
                    </Tag>
                  );
                })()}
              </Descriptions.Item>
            </Descriptions>

            {!parsed && (
              <div style={{ marginTop: 20 }}>
                <Alert
                  message="Báo cáo AI phiên bản cũ"
                  description={
                    <div>
                      <Paragraph style={{ marginBottom: 12, color: "#475569", fontFamily: appTheme.font.family }}>
                        Hồ sơ này chưa có báo cáo AI chi tiết dạng cấu trúc. Bạn có thể bấm "Đánh giá AI lại" ở thanh bên phải để chạy lại phân tích.
                      </Paragraph>
                      {candidate.aiReason && (
                        <Paragraph
                          style={{
                            padding: 14,
                            background: appTheme.colors.surfaceMuted,
                            borderRadius: appTheme.radius.sm,
                            border: `1px solid ${appTheme.colors.border}`,
                            color: "#334155",
                            marginBottom: 0,
                          }}
                        >
                          <Text strong style={{ display: "block", marginBottom: 6, color: appTheme.colors.textPrimary }}>
                            Nhận xét AI:
                          </Text>
                          {(() => {
                            try {
                              const raw = String(candidate.aiReason);
                              const braceIdx = raw.indexOf("{");
                              const jsonStr = braceIdx >= 0 ? raw.substring(braceIdx) : raw;
                              const parsedData = JSON.parse(jsonStr);
                              return (
                                <span>
                                  {parsedData.score_analysis?.summary && (
                                    <Paragraph style={{ marginBottom: 8, fontStyle: "italic" }}>
                                      "{parsedData.score_analysis.summary}"
                                    </Paragraph>
                                  )}
                                  {parsedData.score_analysis?.matched_skills?.length > 0 && (
                                    <div style={{ display: "flex", alignItems: "center", marginBottom: 4 }}>
                                      <SkillMatchedIcon size={14} />
                                      <Text strong style={{ color: appTheme.colors.textPrimary, marginRight: 6 }}>Kỹ năng khớp:</Text>
                                      <Text>{parsedData.score_analysis.matched_skills.join(", ")}</Text>
                                    </div>
                                  )}
                                  {parsedData.score_analysis?.missing_skills?.length > 0 && (
                                    <div style={{ display: "flex", alignItems: "center", marginBottom: 4 }}>
                                      <SkillMissingIcon size={14} />
                                      <Text strong style={{ color: appTheme.colors.textPrimary, marginRight: 6 }}>Kỹ năng thiếu:</Text>
                                      <Text>{parsedData.score_analysis.missing_skills.join(", ")}</Text>
                                    </div>
                                  )}
                                </span>
                              );
                            } catch {
                              return (
                                <Text style={{ whiteSpace: "pre-wrap", wordBreak: "break-word", fontSize: 13 }}>
                                  {String(candidate.aiReason).substring(0, 500)}
                                </Text>
                              );
                            }
                          })()}
                        </Paragraph>
                      )}
                    </div>
                  }
                  type="warning"
                  showIcon
                  style={{ borderRadius: appTheme.radius.md }}
                />
              </div>
            )}
          </Card>

          {parsed && (
            <>
              <Card
                title={
                  <span style={{ display: "inline-flex", alignItems: "center", fontWeight: 700, fontFamily: appTheme.font.family, fontSize: 16 }}>
                    <AiCoreIcon size={18} style={{ marginRight: 8 }} />
                    Báo cáo Phân tích chi tiết từ AI
                  </span>
                }
                extra={
                  <Button
                    type="primary"
                    icon={<DownloadOutlined />}
                    onClick={handleExportPDF}
                    style={{ borderRadius: appTheme.radius.sm, fontWeight: 600 }}
                  >
                    Xuất báo cáo PDF
                  </Button>
                }
                style={{
                  borderRadius: appTheme.radius.lg,
                  border: `1px solid ${appTheme.colors.border}`,
                  boxShadow: appTheme.shadow.card,
                  background: appTheme.colors.surface,
                }}
                styles={{ body: { padding: "20px 24px" } }}
              >
                <AiDetailedTabs parsedAnalysis={parsed} showLearningPath={false} />
              </Card>

              <div id="ai-report-printable-area" style={{ display: "none", padding: "24px", background: "#FFFFFF", color: appTheme.colors.textPrimary, fontFamily: appTheme.font.family }}>
                <div style={{ textAlign: "center", marginBottom: 30, borderBottom: `2px solid ${appTheme.colors.primary}`, paddingBottom: 16 }}>
                  <h1 style={{ fontSize: 22, fontWeight: 800, color: "#1E3A8A", margin: "0 0 8px" }}>
                    BÁO CÁO PHÂN TÍCH HỒ SƠ TUYỂN DỤNG CÁ NHÂN (AI)
                  </h1>
                  <p style={{ color: appTheme.colors.textSecondary, fontSize: 14, margin: 0 }}>
                    Hệ thống AI Recruitment Screening & Recommendation - {new Date().toLocaleDateString("vi-VN")}
                  </p>
                </div>
                <div style={{ marginBottom: 24, background: appTheme.colors.surfaceMuted, padding: "16px 20px", borderRadius: 12, border: `1px solid ${appTheme.colors.border}` }}>
                  <h3 style={{ margin: "0 0 12px", fontSize: 15, fontWeight: 700 }}>THÔNG TIN HỒ SƠ</h3>
                  <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: "10px 24px", fontSize: 14 }}>
                    <div><strong>Ứng viên:</strong> {candidate.candidateName}</div>
                    <div><strong>Email:</strong> {candidate.email}</div>
                    <div><strong>Vị trí ứng tuyển:</strong> {candidate.jobTitle}</div>
                    <div><strong>Điểm tương hợp AI:</strong> <span style={{ color: appTheme.colors.primary, fontWeight: 700 }}>{candidate.aiScore} / 100</span></div>
                  </div>
                </div>
                <div style={{ marginTop: 24 }}>
                  <h2 style={{ fontSize: 16, color: "#1E3A8A", borderBottom: `1px solid ${appTheme.colors.border}`, paddingBottom: 6, fontWeight: 700 }}>1. NĂNG LỰC & CẢNH BÁO</h2>
                  <CompetencyTab scoreAnalysis={parsed.score_analysis || {}} criteriaResults={parsed.criteria_results || []} />
                </div>
                <div style={{ marginTop: 34, pageBreakBefore: "always" }}>
                  <h2 style={{ fontSize: 16, color: "#1E3A8A", borderBottom: `1px solid ${appTheme.colors.border}`, paddingBottom: 6, fontWeight: 700 }}>2. TỐI ƯU HÓA (STAR)</h2>
                  <StarOptimizationTab optimizationTips={parsed.optimization_tips || []} />
                </div>
                <div style={{ marginTop: 34, pageBreakBefore: "always" }}>
                  <h2 style={{ fontSize: 16, color: "#1E3A8A", borderBottom: `1px solid ${appTheme.colors.border}`, paddingBottom: 6, fontWeight: 700 }}>3. NGÔN TỪ & CHÂN THỰC</h2>
                  <LanguageReviewTab languageReview={parsed.language_review || {}} />
                </div>
              </div>
            </>
          )}
        </Col>

        {/* ======= SIDEBAR BÊN PHẢI: THAO TÁC + ĐIỂM + LỊCH SỬ THẬT ======= */}
        <Col xs={24} xl={9}>
          <CandidateActionSidebar
            candidate={candidate}
            statusUpdating={statusUpdating}
            retryingAi={retryingAi}
            savingTalentPool={savingTalentPool}
            savedToTalentPool={savedToTalentPool}
            onStatusChange={handleStatusChange}
            onOpenSchedule={() => setScheduleModalOpen(true)}
            onOpenReject={() => {
              setRejectReasonType(undefined);
              setRejectNote("");
              setRejectModalOpen(true);
            }}
            onNavigateEmail={() => navigate(`/recruiter/candidates/${candidate.id}/email`)}
            onRetryAi={handleRetryAi}
            onSaveTalentPool={handleSaveToTalentPool}
          />
        </Col>
      </Row>

      <RejectApplicationModal
        open={rejectModalOpen}
        candidateLabel={candidate.candidateName}
        jobTitle={candidate.jobTitle}
        reasonType={rejectReasonType}
        note={rejectNote}
        submitting={rejectSubmitting}
        onReasonChange={setRejectReasonType}
        onNoteChange={setRejectNote}
        onConfirm={handleConfirmReject}
        onCancel={() => setRejectModalOpen(false)}
      />

      <Modal
        title={candidate.status === "Interview" ? "Chỉnh sửa lịch phỏng vấn" : "Lập lịch phỏng vấn"}
        open={scheduleModalOpen}
        onCancel={() => setScheduleModalOpen(false)}
        footer={null}
        destroyOnClose
        width={720}
      >
        <ScheduleModalContent
          application={candidate}
          submitting={scheduleSubmitting}
          onCancel={() => setScheduleModalOpen(false)}
          onConfirm={handleConfirmSchedule}
        />
      </Modal>
    </PageContainer>
  );
}
