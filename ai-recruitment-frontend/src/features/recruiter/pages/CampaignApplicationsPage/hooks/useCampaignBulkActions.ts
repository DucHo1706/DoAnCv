import { useState } from "react";
import { message } from "antd";
import { recruitmentService, type ApplicationDto } from "../../../services/recruitmentService";
import { exportToCsv } from "../../../../../utils/exportUtils";
import { formatJobDate } from "../../../../../utils/jobLifecycle";

type UseCampaignBulkActionsParams = {
  selectedIds: string[];
  filteredApplications: ApplicationDto[];
  parseSkills: (value: string | string[] | undefined) => string[];
  onClearSelection: () => void;
  onRefresh: () => void;
};

export function useCampaignBulkActions({
  selectedIds,
  filteredApplications,
  parseSkills,
  onClearSelection,
  onRefresh,
}: UseCampaignBulkActionsParams) {
  const [bulkSubmitting, setBulkSubmitting] = useState(false);
  const [bulkRejectOpen, setBulkRejectOpen] = useState(false);
  const [bulkRejectReason, setBulkRejectReason] = useState<string | undefined>(undefined);
  const [bulkRejectNote, setBulkRejectNote] = useState("");

  const handleBulkStatusChange = async (status: string) => {
    if (selectedIds.length === 0) return;
    try {
      setBulkSubmitting(true);
      const res = await recruitmentService.bulkUpdateApplicationStatus({
        applicationIds: selectedIds,
        status,
      });
      message.success(res?.message || `Đã cập nhật trạng thái cho ${selectedIds.length} ứng viên.`);
      onClearSelection();
      onRefresh();
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể cập nhật trạng thái hàng loạt.");
    } finally {
      setBulkSubmitting(false);
    }
  };

  const openBulkRejectModal = () => {
    if (selectedIds.length === 0) return;
    setBulkRejectReason(undefined);
    setBulkRejectNote("");
    setBulkRejectOpen(true);
  };

  const handleConfirmBulkReject = async () => {
    if (selectedIds.length === 0) return;
    if (!bulkRejectReason) {
      message.warning("Vui lòng chọn lý do từ chối.");
      return;
    }
    try {
      setBulkSubmitting(true);
      const res = await recruitmentService.bulkUpdateApplicationStatus({
        applicationIds: selectedIds,
        status: "Rejected",
        reasonType: bulkRejectReason,
        note: bulkRejectNote,
      });
      message.success(res?.message || `Đã từ chối ${selectedIds.length} hồ sơ ứng viên.`);
      setBulkRejectOpen(false);
      onClearSelection();
      onRefresh();
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể từ chối hàng loạt.");
    } finally {
      setBulkSubmitting(false);
    }
  };

  const exportApplicationsCsv = (onlySelected: boolean) => {
    const targetList = onlySelected
      ? filteredApplications.filter((app) => selectedIds.includes(app.id))
      : filteredApplications;

    if (targetList.length === 0) {
      message.warning("Không có ứng viên nào để xuất CSV.");
      return;
    }

    const headers = [
      "Họ tên", "Email", "Số điện thoại", "Vị trí ứng tuyển", "Điểm AI",
      "Phân loại AI", "Trạng thái", "Kinh nghiệm (năm)", "Kỹ năng khớp", "Ngày nộp",
    ];
    const rows = targetList.map((app) => [
      app.candidateName,
      app.email,
      app.phone || "",
      app.jobTitle,
      app.aiScore ?? "",
      app.classification || "",
      app.status || "Applied",
      app.yearsOfExperience ?? "",
      parseSkills(app.matchedSkills).join("; "),
      formatJobDate(app.appliedAt),
    ]);
    exportToCsv(onlySelected ? "UngVienDaChon" : "DanhSachUngVien", headers, rows);
    message.success(`Đã xuất ${targetList.length} hồ sơ ứng viên ra file CSV.`);
  };

  return {
    bulkSubmitting,
    bulkRejectOpen,
    setBulkRejectOpen,
    bulkRejectReason,
    setBulkRejectReason,
    bulkRejectNote,
    setBulkRejectNote,
    handleBulkStatusChange,
    openBulkRejectModal,
    handleConfirmBulkReject,
    exportApplicationsCsv,
  };
}
