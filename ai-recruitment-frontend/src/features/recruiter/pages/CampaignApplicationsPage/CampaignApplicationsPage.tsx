import React from "react";
import {
  ArrowLeftOutlined,
  DownloadOutlined,
  RotateLeftOutlined,
  TeamOutlined,
  UserOutlined,
} from "@ant-design/icons";
import {
  Alert,
  Button,
  Card,
  Col,
  Input,
  InputNumber,
  message,
  Modal,
  Radio,
  Row,
  Select,
  Space,
  Table,
  Tooltip,
  Typography,
} from "antd";
import type { TableProps } from "antd";
import PageContainer from "../../../../components/common/PageContainer";
import StatCard from "../../../../components/common/StatCard";
import TableToolbar from "../../../../components/common/TableToolbar";
import EmptyState from "../../../../components/common/EmptyState";
import { appTheme } from "../../../../constants/theme";
import type { ApplicationDto } from "../../services/recruitmentService";
import { useCampaignApplications } from "./hooks/useCampaignApplications";
import { useCampaignBulkActions } from "./hooks/useCampaignBulkActions";
import { KanbanBoard } from "./components/KanbanBoard";
import { AiReportDrawer } from "./components/AiReportDrawer";
import { ScheduleModalContent } from "./components/ScheduleModalContent";
import { CampaignJobHeader } from "./components/CampaignJobHeader";
import { CampaignBulkActionBar } from "./components/CampaignBulkActionBar";
import { RejectApplicationModal } from "./components/RejectApplicationModal";
import { buildCampaignTableColumns } from "./components/useCampaignTableColumns";

const { Text } = Typography;

export default function CampaignApplicationsPage() {
  const {
    jobId, currentJob, navigate, loading, fetchError, refetch,
    searchQuery, setSearchQuery, filterClassification, setFilterClassification,
    filterStatus, setFilterStatus, filterSkill, setFilterSkill,
    minAiScore, setMinAiScore, minYearsOfExperience, setMinYearsOfExperience,
    handleResetFilters, isModalOpen, setIsModalOpen, selectedApp, detailLoading,
    viewMode, setViewMode, applicationStatusStages,
    rejectModalOpen, setRejectModalOpen, rejectReasonType, setRejectReasonType,
    rejectNote, setRejectNote, rejectSubmitting, rejectTargetApplication, handleConfirmReject,
    scheduleModalOpen, setScheduleModalOpen, scheduleTargetApplication, scheduleSubmitting, handleConfirmSchedule,
    filteredApplications, kanbanData, openRejectModal, openScheduleModal,
    handleStatusChange, handleViewDetail, parseSkills,
    rankingError, rankingCandidateCount, eligibleComparisonCandidateCount,
    selectedSortType, selectedCriterion, setSelectedCriterion, availableCriteria, handleSortTypeChange,
    selectionMode, selectedApplicationIds, setSelectedApplicationIds,
    handleEnableSelection, handleCancelSelection, handleCompareCandidates,
  } = useCampaignApplications();

  const {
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
  } = useCampaignBulkActions({
    selectedIds: selectedApplicationIds,
    filteredApplications,
    parseSkills,
    onClearSelection: () => setSelectedApplicationIds([]),
    onRefresh: () => void refetch(true),
  });

  const isEligibleForComparison = (application: ApplicationDto) => {
    if (application.aiDataStatus === "ready") return true;
    if (application.aiDataStatus !== "partial") return false;
    if (application.aiScore != null) return true;
    return application.criteriaResults?.some((c: any) => {
      const maxScore = c.maxScore ?? c.max_score ?? 0;
      return c.hasData === true && c.score != null && maxScore > 0;
    }) === true;
  };

  const getSelectionDisabledReason = (): string | undefined => {
    if (!jobId) return "Vui lòng chọn một công việc cụ thể trước.";
    if (rankingCandidateCount < 2) return "Cần ít nhất 2 ứng viên để thực hiện so sánh.";
    if (eligibleComparisonCandidateCount < 2)
      return "Cần ít nhất 2 ứng viên có dữ liệu AI sử dụng được để thực hiện so sánh.";
    return undefined;
  };

  const selectionDisabledReason = getSelectionDisabledReason();

  const selectedApplications = filteredApplications.filter((a) => selectedApplicationIds.includes(a.id));
  const canCompare =
    Boolean(jobId) &&
    selectedApplicationIds.length >= 2 &&
    selectedApplicationIds.length <= 4 &&
    selectedApplications.every(isEligibleForComparison);

  const rowSelection: TableProps<ApplicationDto>["rowSelection"] = {
    selectedRowKeys: selectedApplicationIds,
    onChange: (selectedRowKeys: React.Key[]) => {
      const normalizedIds = selectedRowKeys.map((key) => String(key));
      if (selectionMode && normalizedIds.length > 4) {
        message.warning("Chế độ so sánh chỉ chọn tối đa 4 ứng viên.");
        return;
      }
      setSelectedApplicationIds(normalizedIds);
    },
    getCheckboxProps: (application: ApplicationDto) => {
      if (!selectionMode) return {};
      const isSelected = selectedApplicationIds.includes(application.id);
      const reachedLimit = selectedApplicationIds.length >= 4 && !isSelected;
      const isEligible = isEligibleForComparison(application);
      return {
        disabled: !isEligible || reachedLimit,
        title: !isEligible
          ? "Hồ sơ chưa có đủ dữ liệu AI để so sánh."
          : reachedLimit
            ? "Chỉ được chọn tối đa bốn ứng viên."
            : undefined,
      };
    },
  };

  const columns = buildCampaignTableColumns({
    jobId,
    selectedSortType,
    selectedCriterion,
    onStatusChange: handleStatusChange,
    onViewDetail: handleViewDetail,
    onOpenScheduleModal: openScheduleModal,
    onNavigateEmail: (id) => navigate(`/recruiter/candidates/${id}/email`),
    onNavigateDetail: (id) => navigate(`/recruiter/candidates/${id}`),
  });

  const hasFilters = Boolean(
    searchQuery || filterStatus || filterClassification || filterSkill || minAiScore != null || minYearsOfExperience != null,
  );

  return (
    <PageContainer
      title="Quản lý ứng viên"
      extra={
        <Space wrap>
          <Button
            icon={<DownloadOutlined />}
            onClick={() => exportApplicationsCsv(false)}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Xuất CSV
          </Button>
          <Button
            icon={<ArrowLeftOutlined />}
            onClick={() => navigate("/recruiter/applications")}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Quay lại danh sách chiến dịch
          </Button>
        </Space>
      }
    >
      {fetchError && (
        <Alert
          type="error"
          showIcon
          message="Lỗi tải dữ liệu"
          description={fetchError}
          action={
            <Button size="small" type="primary" onClick={() => void refetch()}>
              Thử lại
            </Button>
          }
          style={{ marginBottom: 20, borderRadius: appTheme.radius.md }}
        />
      )}

      {currentJob && (
        <CampaignJobHeader
          job={currentJob}
          onViewJob={(id) => navigate(`/recruiter/jobs/${id}`)}
        />
      )}

      <Row gutter={[16, 16]} style={{ marginBottom: 24 }}>
        <Col xs={24} sm={8}>
          <StatCard title="Tổng số CV đã nhận" value={filteredApplications.length} subtitle="Chiến dịch đã chọn" accent="primary" index={0} />
        </Col>
        <Col xs={24} sm={8}>
          <StatCard
            title="Hồ sơ tiềm năng (≥ 70đ)"
            value={filteredApplications.filter((a) => a.aiScore != null && a.aiScore >= 70).length}
            subtitle="AI đánh giá phù hợp cao"
            accent="success"
            index={1}
          />
        </Col>
        <Col xs={24} sm={8}>
          <StatCard
            title="CV chưa xem"
            value={filteredApplications.filter((a) => !a.status || a.status === "Applied").length}
            subtitle="Cần HR sàng lọc"
            accent="error"
            index={2}
          />
        </Col>
      </Row>

      <Card style={{ overflow: "hidden", borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}` }}>
        <TableToolbar
          searchPlaceholder="Tìm theo tên, email, SĐT, vị trí hoặc kỹ năng..."
          searchValue={searchQuery}
          onSearchChange={setSearchQuery}
          extra={
            <Space wrap>
              <Input
                aria-label="Lọc theo kỹ năng"
                placeholder="Kỹ năng: Python, tiếng Nhật..."
                style={{ width: 200 }}
                allowClear
                value={filterSkill}
                onChange={(e) => setFilterSkill(e.target.value)}
              />
              <InputNumber aria-label="Điểm AI tối thiểu" placeholder="Điểm AI từ" min={0} max={100} precision={0} style={{ width: 120 }} value={minAiScore} onChange={setMinAiScore} />
              <InputNumber aria-label="Số năm kinh nghiệm tối thiểu" placeholder="KN từ" min={0} max={80} precision={1} addonAfter="năm" style={{ width: 155 }} value={minYearsOfExperience} onChange={setMinYearsOfExperience} disabled={!jobId} />
              <Select
                placeholder="Lọc trạng thái"
                style={{ width: 155 }}
                allowClear
                value={filterStatus}
                onChange={setFilterStatus}
                options={[
                  { label: "Mới nộp", value: "Applied" },
                  { label: "Đang xem xét", value: "Reviewing" },
                  { label: "Vào vòng tiếp", value: "Shortlisted" },
                  { label: "Phỏng vấn", value: "Interview" },
                  { label: "Đề nghị nhận việc", value: "Offer" },
                  { label: "Đã từ chối", value: "Rejected" },
                ]}
              />
              <Select
                placeholder="Phân loại AI"
                style={{ width: 150 }}
                allowClear
                value={filterClassification}
                onChange={setFilterClassification}
                options={[
                  { label: "Phù hợp", value: "Phù hợp" },
                  { label: "Nên xem xét", value: "Nên xem xét" },
                  { label: "Chưa phù hợp", value: "Chưa phù hợp" },
                ]}
              />
              {hasFilters && (
                <Button icon={<RotateLeftOutlined />} onClick={handleResetFilters} style={{ borderRadius: appTheme.radius.sm }}>
                  Xóa lọc
                </Button>
              )}
              <Select
                aria-label="Xếp hạng theo"
                style={{ width: 160 }}
                value={selectedSortType}
                disabled={!jobId}
                onChange={handleSortTypeChange}
                options={[
                  { label: "Điểm tổng thể", value: "overall" },
                  { label: "Theo tiêu chí", value: "criterion", disabled: availableCriteria.length === 0 },
                ]}
              />
              {selectedSortType === "criterion" && (
                <Select
                  aria-label="Chọn tiêu chí xếp hạng"
                  placeholder="Chọn tiêu chí"
                  style={{ width: 190 }}
                  value={selectedCriterion}
                  onChange={(name) => { setSelectedCriterion(name); setSelectedApplicationIds([]); }}
                  options={availableCriteria.map((c) => ({ label: `${c.criterionName} (${c.weight}%)`, value: c.criterionName }))}
                />
              )}
              <Tooltip title={selectionDisabledReason}>
                <span>
                  <Button type="primary" icon={<TeamOutlined />} disabled={selectionDisabledReason != null || selectionMode} onClick={handleEnableSelection} style={{ borderRadius: appTheme.radius.sm }}>
                    So sánh AI
                  </Button>
                </span>
              </Tooltip>
              <Radio.Group value={viewMode} onChange={(e) => setViewMode(e.target.value)} optionType="button" buttonStyle="solid">
                <Radio.Button value="table"><UserOutlined /> Bảng</Radio.Button>
                <Radio.Button value="kanban" disabled={selectionMode}><TeamOutlined /> Kanban</Radio.Button>
              </Radio.Group>
            </Space>
          }
        />

        {rankingError.length > 0 && (
          <Alert type="error" showIcon message="Không thể tải dữ liệu xếp hạng" description={rankingError} style={{ marginBottom: 16 }} />
        )}

        {jobId != null && rankingError.length === 0 && !loading && rankingCandidateCount === 1 && (
          <Text type="secondary" style={{ display: "block", marginBottom: 16 }}>
            Cần ít nhất hai ứng viên để thực hiện so sánh.
          </Text>
        )}

        <CampaignBulkActionBar
          selectedCount={selectedApplicationIds.length}
          selectionMode={selectionMode}
          canCompare={canCompare}
          bulkSubmitting={bulkSubmitting}
          onClearSelection={() => setSelectedApplicationIds([])}
          onCancelSelectionMode={handleCancelSelection}
          onCompare={handleCompareCandidates}
          onBulkStatusChange={handleBulkStatusChange}
          onOpenBulkReject={openBulkRejectModal}
          onExportSelectedCsv={() => exportApplicationsCsv(true)}
        />

        {viewMode === "table" ? (
          <Table
            rowSelection={rowSelection}
            columns={columns}
            dataSource={filteredApplications}
            rowKey="id"
            loading={loading}
            pagination={{ pageSize: 10, showSizeChanger: true }}
            scroll={{ x: 1100 }}
            tableLayout="fixed"
            locale={{
              emptyText: (
                <EmptyState
                  description="Chưa có hồ sơ ứng viên nào"
                  hint={hasFilters ? "Thử xóa bộ lọc để xem toàn bộ ứng viên trong chiến dịch." : "Ứng viên ứng tuyển vào chiến dịch này sẽ xuất hiện tại đây."}
                />
              ),
            }}
          />
        ) : (
          <KanbanBoard
            applicationStatusStages={applicationStatusStages}
            kanbanData={kanbanData}
            onStatusChange={handleStatusChange}
            onViewDetail={handleViewDetail}
            onNavigateEmail={(id) => navigate(`/recruiter/candidates/${id}/email`)}
            onNavigateDetail={(id) => navigate(`/recruiter/candidates/${id}`)}
            onOpenScheduleModal={openScheduleModal}
            onOpenRejectModal={openRejectModal}
          />
        )}
      </Card>

      <AiReportDrawer
        open={isModalOpen}
        application={selectedApp}
        loading={detailLoading}
        onClose={() => setIsModalOpen(false)}
        parseSkills={parseSkills}
      />

      <RejectApplicationModal
        open={rejectModalOpen}
        candidateLabel={rejectTargetApplication?.candidateName || "Chưa chọn ứng viên"}
        jobTitle={rejectTargetApplication?.jobTitle}
        reasonType={rejectReasonType}
        note={rejectNote}
        submitting={rejectSubmitting}
        onReasonChange={setRejectReasonType}
        onNoteChange={setRejectNote}
        onConfirm={handleConfirmReject}
        onCancel={() => setRejectModalOpen(false)}
      />

      <RejectApplicationModal
        open={bulkRejectOpen}
        title={`Từ chối hàng loạt (${selectedApplicationIds.length} ứng viên)`}
        candidateLabel={`Đang chọn ${selectedApplicationIds.length} hồ sơ ứng viên`}
        jobTitle={currentJob?.position?.name}
        reasonType={bulkRejectReason}
        note={bulkRejectNote}
        submitting={bulkSubmitting}
        onReasonChange={setBulkRejectReason}
        onNoteChange={setBulkRejectNote}
        onConfirm={handleConfirmBulkReject}
        onCancel={() => setBulkRejectOpen(false)}
      />

      <Modal
        title={scheduleTargetApplication?.status === "Interview" ? "Chỉnh sửa lịch phỏng vấn & Gửi Email" : "Lập lịch phỏng vấn & Gửi Email"}
        open={scheduleModalOpen}
        onCancel={() => setScheduleModalOpen(false)}
        footer={null}
        destroyOnClose
        width={720}
      >
        <ScheduleModalContent
          application={scheduleTargetApplication}
          submitting={scheduleSubmitting}
          onCancel={() => setScheduleModalOpen(false)}
          onConfirm={handleConfirmSchedule}
        />
      </Modal>
    </PageContainer>
  );
}
