import { useCallback, useEffect, useState } from "react";
import { message } from "antd";
import dayjs from "dayjs";
import { useNavigate, useParams } from "react-router-dom";
import { recruitmentService, type ApplicationDto } from "../../../services/recruitmentService";
import { talentPoolService } from "../../../services/talentPoolService";
import { downloadElementAsPdf } from "../../../../../utils/exportUtils";

export function useCandidateDetail() {
  const navigate = useNavigate();
  const { id } = useParams();

  const [candidate, setCandidate] = useState<ApplicationDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [statusUpdating, setStatusUpdating] = useState(false);
  const [retryingAi, setRetryingAi] = useState(false);
  const [savingTalentPool, setSavingTalentPool] = useState(false);
  const [savedToTalentPool, setSavedToTalentPool] = useState(false);

  // Reject Modal
  const [rejectModalOpen, setRejectModalOpen] = useState(false);
  const [rejectReasonType, setRejectReasonType] = useState<string | undefined>(undefined);
  const [rejectNote, setRejectNote] = useState("");
  const [rejectSubmitting, setRejectSubmitting] = useState(false);

  // Schedule Modal
  const [scheduleModalOpen, setScheduleModalOpen] = useState(false);
  const [scheduleSubmitting, setScheduleSubmitting] = useState(false);

  const getParsedAnalysis = (app: ApplicationDto | null) => {
    if (!app || !app.aiReason) return null;
    if (typeof app.aiReason === "object" && !Array.isArray(app.aiReason)) return app.aiReason;
    try {
      let reasonStr = String(app.aiReason).trim();
      const firstBrace = reasonStr.indexOf("{");
      if (firstBrace > 0) reasonStr = reasonStr.substring(firstBrace);
      if (reasonStr.startsWith("{")) return JSON.parse(reasonStr);
    } catch {
      return null;
    }
    return null;
  };

  const fetchDetail = useCallback(
    async (showLoading = false) => {
      try {
        if (showLoading) setLoading(true);
        setError(null);
        if (!id) {
          setCandidate(null);
          return null;
        }
        const found = await recruitmentService.getHrApplicationDetail(id);
        setCandidate(found || null);
        return found;
      } catch (err: unknown) {
        const typedErr = err as { response?: { status?: number } };
        const errMsg =
          typedErr?.response?.status === 403
            ? "Bạn không có quyền truy cập hồ sơ này (403). Vui lòng đăng nhập lại."
            : typedErr?.response?.status === 401
              ? "Phiên đăng nhập hết hạn. Vui lòng đăng nhập lại."
              : "Không thể tải chi tiết hồ sơ ứng viên. Vui lòng thử lại.";
        setError(errMsg);
        return null;
      } finally {
        if (showLoading) setLoading(false);
      }
    },
    [id],
  );

  useEffect(() => {
    void fetchDetail(true);
  }, [fetchDetail]);

  const handleStatusChange = async (newStatus: string) => {
    if (!candidate) return;
    if (newStatus === "Rejected") {
      setRejectReasonType(undefined);
      setRejectNote("");
      setRejectModalOpen(true);
      return;
    }
    if (newStatus === "Interview") {
      setScheduleModalOpen(true);
      return;
    }
    try {
      setStatusUpdating(true);
      await recruitmentService.updateApplicationStatus(candidate.id, newStatus);
      message.success("Đã cập nhật trạng thái hồ sơ.");
      await fetchDetail(false);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể cập nhật trạng thái.");
    } finally {
      setStatusUpdating(false);
    }
  };

  const handleConfirmReject = async () => {
    if (!candidate) return;
    if (!rejectReasonType) {
      message.warning("Vui lòng chọn lý do từ chối.");
      return;
    }
    try {
      setRejectSubmitting(true);
      await recruitmentService.rejectApplication(candidate.id, {
        reasonType: rejectReasonType,
        note: rejectNote,
      });
      message.success("Đã từ chối hồ sơ và cập nhật vào Talent Pool.");
      setRejectModalOpen(false);
      await fetchDetail(false);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể từ chối hồ sơ.");
    } finally {
      setRejectSubmitting(false);
    }
  };

  const handleConfirmSchedule = async (values: any) => {
    if (!candidate) return;
    try {
      setScheduleSubmitting(true);
      await recruitmentService.scheduleInterview(candidate.id, values);
      message.success("Đã thiết lập lịch phỏng vấn thành công.");
      setScheduleModalOpen(false);
      await fetchDetail(false);

      const dateStr = dayjs(values.interviewDate).format("DD/MM/YYYY HH:mm");
      const emailContext = `Mời phỏng vấn vào lúc ${dateStr}. Hình thức: ${
        values.format === "Online" ? "Trực tuyến (Online)" : "Trực tiếp tại văn phòng"
      }. Địa điểm/Đường dẫn: ${values.locationOrLink}. ${values.notes ? `Ghi chú thêm: ${values.notes}` : ""}`;
      navigate(`/recruiter/candidates/${candidate.id}/email`, {
        state: { source: "interview-schedule", emailType: "invite", emailContext },
      });
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể lập lịch phỏng vấn.");
    } finally {
      setScheduleSubmitting(false);
    }
  };

  const handleRetryAi = async () => {
    if (!candidate) return;
    try {
      setRetryingAi(true);
      const res = await recruitmentService.retryAiEvaluation(candidate.id);
      message.success(res?.message || "Đã gửi yêu cầu đánh giá AI lại. Kết quả sẽ tự động cập nhật.");
      await fetchDetail(false);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể gửi yêu cầu đánh giá AI lại.");
    } finally {
      setRetryingAi(false);
    }
  };

  const handleSaveToTalentPool = async () => {
    if (!candidate) return;
    try {
      setSavingTalentPool(true);
      const res = await talentPoolService.saveFromApplication(candidate.id);
      setSavedToTalentPool(true);
      message.success(res?.message || "Đã lưu ứng viên vào Talent Pool.");
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể lưu ứng viên vào Talent Pool.");
    } finally {
      setSavingTalentPool(false);
    }
  };

  const handleExportPDF = async () => {
    const element = document.getElementById("ai-report-printable-area");
    if (!element) {
      message.error("Không tìm thấy vùng báo cáo để xuất!");
      return;
    }
    const hideMessage = message.loading("Đang khởi tạo tệp PDF báo cáo AI...", 0);
    try {
      const safeName = (candidate?.candidateName || "UngVien").replace(/[\\/:*?"<>|]+/g, "-");
      await downloadElementAsPdf(element, `BaoCao_AI_${safeName}.pdf`, [15, 15, 15, 15]);
      message.success("Xuất báo cáo PDF thành công!");
    } catch (err) {
      console.error(err);
      message.error("Có lỗi xảy ra khi xuất PDF!");
    } finally {
      hideMessage();
    }
  };

  const parsed = getParsedAnalysis(candidate);

  return {
    navigate, id, candidate, loading, error, refetch: () => fetchDetail(true),
    parsed, statusUpdating, retryingAi, savingTalentPool, savedToTalentPool,
    rejectModalOpen, setRejectModalOpen, rejectReasonType, setRejectReasonType,
    rejectNote, setRejectNote, rejectSubmitting,
    scheduleModalOpen, setScheduleModalOpen, scheduleSubmitting,
    handleStatusChange, handleConfirmReject, handleConfirmSchedule,
    handleRetryAi, handleSaveToTalentPool, handleExportPDF,
  };
}
