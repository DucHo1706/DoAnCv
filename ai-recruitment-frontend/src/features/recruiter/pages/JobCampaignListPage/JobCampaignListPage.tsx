import { useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  CalendarOutlined,
  CheckCircleOutlined,
  DownloadOutlined,
  FileTextOutlined,
  MailOutlined,
  PlusOutlined,
  RotateLeftOutlined,
  SearchOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import {
  Alert,
  Button,
  Card,
  Col,
  DatePicker,
  Input,
  Pagination,
  Row,
  Segmented,
  Select,
  Skeleton,
  Space,
  Typography,
} from "antd";
import PageContainer from "../../../../components/common/PageContainer";
import EmptyState from "../../../../components/common/EmptyState";
import StatCard from "../../../../components/common/StatCard";
import { appTheme } from "../../../../constants/theme";
import { useJobCampaigns } from "./hooks/useJobCampaigns";
import { AllApplicationsTableView } from "./components/AllApplicationsTableView";
import { CampaignCard } from "./components/CampaignCard";

const { Text } = Typography;

export default function JobCampaignListPage() {
  const navigate = useNavigate();
  const [viewMode, setViewMode] = useState<"campaigns" | "all">("campaigns");
  const {
    loading,
    refreshing,
    cloningJobId,
    error,
    refetch,
    kpiSummary,
    jobSearchQuery,
    setJobSearchQuery,
    jobCategoryFilter,
    setJobCategoryFilter,
    jobStatusFilter,
    setJobStatusFilter,
    jobBranchFilter,
    setJobBranchFilter,
    jobLevelFilter,
    setJobLevelFilter,
    jobPositionFilter,
    setJobPositionFilter,
    jobRoundFilter,
    setJobRoundFilter,
    jobCvFilter,
    setJobCvFilter,
    jobDeadlineRange,
    setJobDeadlineRange,
    jobSortKey,
    setJobSortKey,
    jobCurrentPage,
    setJobCurrentPage,
    jobCategories,
    jobBranches,
    jobLevels,
    jobPositions,
    jobRounds,
    totalCampaigns,
    filteredAndSortedJobs,
    paginatedJobs,
    handleResetJobFilters,
    handleCloneJob,
    handleExportCsv,
  } = useJobCampaigns();

  const hasJobFilters = Boolean(
    jobSearchQuery || jobCategoryFilter || jobStatusFilter || jobBranchFilter ||
    jobLevelFilter || jobPositionFilter || jobRoundFilter || jobCvFilter || jobDeadlineRange,
  );

  return (
    <PageContainer
      title="Quản lý ứng viên & chiến dịch"
      subtitle="Xem tổng hợp toàn bộ ứng viên hoặc theo dõi tiến độ hồ sơ theo từng chiến dịch tuyển dụng."
      extra={
        <Space wrap>
          <Segmented
            value={viewMode}
            onChange={(val) => setViewMode(val as "campaigns" | "all")}
            options={[
              { label: "Theo chiến dịch", value: "campaigns" },
              { label: "Tất cả ứng viên", value: "all" },
            ]}
          />
          {viewMode === "campaigns" && (
            <Button
              icon={<DownloadOutlined />}
              onClick={handleExportCsv}
              style={{ borderRadius: appTheme.radius.sm }}
            >
              Xuất CSV
            </Button>
          )}
          <Button
            type="primary"
            icon={<PlusOutlined />}
            onClick={() => navigate("/recruiter/jobs/create")}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Tạo tin tuyển dụng
          </Button>
        </Space>
      }
    >
      {viewMode === "all" ? (
        <AllApplicationsTableView />
      ) : (
        <>
      {error && (
        <Alert
          type="error"
          showIcon
          title="Lỗi tải dữ liệu"
          description={error}
          action={
            <Button size="small" type="primary" onClick={refetch}>
              Thử lại
            </Button>
          }
          style={{ marginBottom: 20, borderRadius: appTheme.radius.md }}
        />
      )}

      {/* KPI Summary Strip - CSS Grid 5 cột đều 100% chiều rộng */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(auto-fit, minmax(185px, 1fr))",
          gap: 14,
          marginBottom: 20,
        }}
      >
        <StatCard
          title="Tổng số tin"
          value={kpiSummary.totalJobs}
          subtitle="Tất cả chiến dịch"
          icon={<FileTextOutlined />}
          accent="primary"
          index={0}
        />
        <StatCard
          title="Đang tuyển"
          value={kpiSummary.recruitingJobs}
          subtitle="Đang mở nhận CV"
          icon={<CheckCircleOutlined />}
          accent="success"
          index={1}
        />
        <StatCard
          title="Tổng ứng viên"
          value={kpiSummary.totalApplications}
          subtitle="Hồ sơ đã tiếp nhận"
          icon={<TeamOutlined />}
          accent="info"
          index={2}
        />
        <StatCard
          title="CV chưa xem"
          value={kpiSummary.totalUnread}
          subtitle="Cần HR sàng lọc"
          icon={<MailOutlined />}
          accent="error"
          index={3}
        />
        <StatCard
          title="Mời phỏng vấn"
          value={kpiSummary.totalInterview}
          subtitle="Đang ở vòng PV"
          icon={<CalendarOutlined />}
          accent="warning"
          index={4}
        />
      </div>

      <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
        {/* Bộ lọc chiến dịch */}
        <div
          style={{
            background: appTheme.colors.surface,
            padding: "16px 24px",
            borderRadius: appTheme.radius.lg,
            border: `1px solid ${appTheme.colors.border}`,
            boxShadow: appTheme.shadow.card,
          }}
        >
          <Row gutter={[12, 12]}>
            <Col xs={24} md={12} xl={8}>
              <Input
                placeholder="Tìm theo vị trí, lĩnh vực, cấp bậc hoặc chi nhánh"
                style={{ width: "100%", borderRadius: appTheme.radius.sm }}
                value={jobSearchQuery}
                onChange={(event) => {
                  setJobSearchQuery(event.target.value);
                  setJobCurrentPage(1);
                }}
                allowClear
                prefix={<SearchOutlined style={{ color: appTheme.colors.textMuted }} />}
              />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select showSearch optionFilterProp="label" placeholder="Vị trí tuyển dụng" style={{ width: "100%" }} allowClear value={jobPositionFilter} onChange={(value) => { setJobPositionFilter(value); setJobCurrentPage(1); }} options={jobPositions.map((value) => ({ label: value, value }))} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select showSearch optionFilterProp="label" placeholder="Lĩnh vực" style={{ width: "100%" }} allowClear value={jobCategoryFilter} onChange={(value) => { setJobCategoryFilter(value); setJobCurrentPage(1); }} options={jobCategories.map((value) => ({ label: value, value }))} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select showSearch optionFilterProp="label" placeholder="Cấp bậc" style={{ width: "100%" }} allowClear value={jobLevelFilter} onChange={(value) => { setJobLevelFilter(value); setJobCurrentPage(1); }} options={jobLevels.map((value) => ({ label: value, value }))} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select showSearch optionFilterProp="label" placeholder="Chi nhánh" style={{ width: "100%" }} allowClear value={jobBranchFilter} onChange={(value) => { setJobBranchFilter(value); setJobCurrentPage(1); }} options={jobBranches.map((value) => ({ label: value, value }))} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select placeholder="Trạng thái chiến dịch" style={{ width: "100%" }} allowClear value={jobStatusFilter} onChange={(value) => { setJobStatusFilter(value); setJobCurrentPage(1); }} options={[
                { label: "Đang tuyển", value: "Recruiting" },
                { label: "Sắp mở tuyển", value: "Scheduled" },
                { label: "Đã hết hạn", value: "Expired" },
                { label: "Chờ duyệt", value: "Pending" },
                { label: "Đã tạm ẩn", value: "Closed" },
                { label: "Bị từ chối", value: "Rejected" },
                { label: "Đang kiểm duyệt", value: "Flagged" },
                { label: "Đã lưu trữ", value: "Archived" },
              ]} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select placeholder="Tình trạng hồ sơ" style={{ width: "100%" }} allowClear value={jobCvFilter} onChange={(value) => { setJobCvFilter(value); setJobCurrentPage(1); }} options={[
                { label: "Có CV chưa xem", value: "has-new" },
                { label: "Có ứng viên AI ≥ 70%", value: "has-high-fit" },
                { label: "Đã có hồ sơ", value: "has-applications" },
                { label: "Chưa có hồ sơ", value: "no-applications" },
              ]} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select placeholder="Đợt tuyển dụng" style={{ width: "100%" }} allowClear value={jobRoundFilter} onChange={(value) => { setJobRoundFilter(value); setJobCurrentPage(1); }} options={jobRounds.map((value) => ({ label: `Đợt ${value}`, value }))} />
            </Col>
            <Col xs={24} md={12} xl={8}>
              <DatePicker.RangePicker placeholder={["Hạn từ ngày", "Đến ngày"]} format="DD/MM/YYYY" style={{ width: "100%" }} value={jobDeadlineRange} onChange={(value) => { setJobDeadlineRange(value); setJobCurrentPage(1); }} />
            </Col>
            <Col xs={24} sm={12} md={6} xl={4}>
              <Select style={{ width: "100%" }} value={jobSortKey} onChange={(value) => { setJobSortKey(value); setJobCurrentPage(1); }} options={[
                { label: "Mới tạo trước", value: "newest" },
                { label: "Cũ tạo trước", value: "oldest" },
                { label: "Sắp hết hạn", value: "deadline" },
                { label: "Nhiều CV chưa xem", value: "new_cvs" },
                { label: "Nhiều ứng viên AI ≥ 70%", value: "high_fit" },
                { label: "Nhiều hồ sơ nhất", value: "most_applications" },
                { label: "Nhiều lượt xem", value: "most_viewed" },
                { label: "Tên vị trí A–Z", value: "title" },
              ]} />
            </Col>
          </Row>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, marginTop: 14 }}>
            <Text type="secondary" style={{ fontSize: 13 }}>
              Hiển thị {filteredAndSortedJobs.length}/{totalCampaigns} chiến dịch{refreshing ? " · Đang đồng bộ dữ liệu mới" : ""}
            </Text>
            {hasJobFilters && <Button icon={<RotateLeftOutlined />} onClick={handleResetJobFilters}>Xóa bộ lọc</Button>}
          </div>
        </div>

        {/* Campaign Cards Grid */}
        {loading ? (
          <Row gutter={[20, 20]} style={{ marginTop: 8 }}>
            {[1, 2, 3, 4, 5, 6].map((idx) => (
              <Col xs={24} md={12} xl={8} key={idx}>
                <Card style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}` }}>
                  <Skeleton active paragraph={{ rows: 5 }} />
                </Card>
              </Col>
            ))}
          </Row>
        ) : paginatedJobs.length > 0 ? (
          <Row gutter={[20, 20]} style={{ marginTop: 8 }}>
            {paginatedJobs.map((job) => (
              <Col xs={24} md={12} xl={8} key={job.id}>
                <CampaignCard
                  job={job}
                  cloning={cloningJobId === job.id}
                  onOpenApplications={(id) => navigate(`/recruiter/applications/${id}`)}
                  onClone={handleCloneJob}
                />
              </Col>
            ))}
          </Row>
        ) : (
          <Card style={{ padding: "32px 24px", borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}`, marginTop: 12 }}>
            <EmptyState
              description={
                hasJobFilters
                  ? "Không tìm thấy chiến dịch tuyển dụng nào khớp với điều kiện lọc"
                  : "Chưa có chiến dịch tuyển dụng nào"
              }
              hint={
                hasJobFilters
                  ? "Thử tìm kiếm từ khóa khác hoặc bấm Xóa bộ lọc để hiển thị toàn bộ."
                  : "Bạn chưa tạo chiến dịch nào hoặc tin tuyển dụng đang chờ duyệt."
              }
              action={
                hasJobFilters ? (
                  <Button
                    type="primary"
                    icon={<RotateLeftOutlined />}
                    onClick={handleResetJobFilters}
                    style={{ borderRadius: appTheme.radius.sm }}
                  >
                    Xóa bộ lọc & Hiện lại tất cả
                  </Button>
                ) : null
              }
            />
          </Card>
        )}

        {filteredAndSortedJobs.length > 6 && (
          <div style={{ textAlign: "center", marginTop: 24 }}>
            <Pagination
              current={jobCurrentPage}
              pageSize={6}
              total={filteredAndSortedJobs.length}
              onChange={(page) => setJobCurrentPage(page)}
              showSizeChanger={false}
            />
          </div>
        )}
      </div>
        </>
      )}
    </PageContainer>
  );
}
