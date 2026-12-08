import {
  CalendarOutlined,
  CheckCircleOutlined,
  CopyOutlined,
  DownloadOutlined,
  EditOutlined,
  EnvironmentOutlined,
  EyeOutlined,
  FileTextOutlined,
  InboxOutlined,
  LockOutlined,
  MailOutlined,
  MoreOutlined,
  PlusOutlined,
  ReloadOutlined,
  TeamOutlined,
  UndoOutlined,
  UnlockOutlined,
} from "@ant-design/icons";
import {
  Alert,
  Button,
  Card,
  Col,
  DatePicker,
  Dropdown,
  Modal,
  Row,
  Select,
  Space,
  Table,
  Tag,
  Tooltip,
  Typography,
} from "antd";
import type { MenuProps } from "antd";
import { useNavigate } from "react-router-dom";
import PageContainer from "../../../../components/common/PageContainer";
import StatCard from "../../../../components/common/StatCard";
import StatusBadge, { type SemanticTone } from "../../../../components/common/StatusBadge";
import TableToolbar from "../../../../components/common/TableToolbar";
import EmptyState from "../../../../components/common/EmptyState";
import { appTheme } from "../../../../constants/theme";
import type { JobLifecycleStatus } from "../../../../utils/jobLifecycle";
import { useJobManagement, type JobStatus, type JobTableItem } from "./hooks/useJobManagement";
import { JobApplicantBreakdownCell, JobTimeTrackingCell } from "./components/JobTrackingBadges";

const { Text } = Typography;

function getStatusBadgeMeta(status: JobStatus, lifecycleStatus: JobLifecycleStatus): { label: string; tone: SemanticTone } {
  if (lifecycleStatus === "Expired") return { label: "Đã duyệt · Hết hạn", tone: "error" };
  if (lifecycleStatus === "Scheduled") return { label: "Đã duyệt · Sắp mở", tone: "info" };
  if (status === "approved") return { label: "Đang tuyển", tone: "success" };
  if (status === "closed") return { label: "Tạm ẩn", tone: "neutral" };
  if (status === "rejected") return { label: "Bị từ chối", tone: "error" };
  if (status === "archived") return { label: "Đã lưu trữ", tone: "neutral" };
  if (status === "flagged") return { label: "Đang kiểm duyệt", tone: "warning" };
  return { label: "Chờ duyệt", tone: "warning" };
}

function JobManagementPage() {
  const navigate = useNavigate();
  const {
    loading, error, cloningJobId, fetchJobs,
    tableData, filteredTableData, kpiSummary,
    searchQuery, setSearchQuery,
    filterStatus, setFilterStatus,
    filterCategory, setFilterCategory,
    filterActivity, setFilterActivity,
    filterJobLevel, setFilterJobLevel,
    filterBranch, setFilterBranch,
    filterPosition, setFilterPosition,
    filterRound, setFilterRound,
    deadlineRange, setDeadlineRange,
    sortKey, setSortKey,
    hasActiveFilters, handleResetFilters,
    categoryOptions, jobLevelOptions, branchOptions, positionOptions, roundOptions,
    handleToggleStatus, handleArchive, handleRestore, handleCloneJob, handleExportCsv,
  } = useJobManagement();

  const columns = [
    {
      title: "Vị trí tuyển dụng",
      dataIndex: "title",
      key: "title",
      width: 240,
      render: (text: string, record: JobTableItem) => (
        <div>
          <Text strong style={{ color: appTheme.colors.textPrimary, fontSize: 14, display: "block" }}>
            {text}
          </Text>
          <Text type="secondary" style={{ fontSize: 12 }}>
            <EnvironmentOutlined style={{ marginRight: 4 }} />
            {record.location} · {record.field}
          </Text>
        </div>
      ),
    },
    {
      title: "Trạng thái",
      dataIndex: "status",
      key: "status",
      width: 155,
      render: (value: JobStatus, record: JobTableItem) => {
        const meta = getStatusBadgeMeta(value, record.lifecycleStatus);
        const badge = <StatusBadge label={meta.label} tone={meta.tone} />;
        if (value === "rejected" && record.raw.rejectReason) {
          return (
            <Tooltip title={`Lý do từ chối: ${record.raw.rejectReason}`}>
              <span style={{ cursor: "help" }}>{badge}</span>
            </Tooltip>
          );
        }
        return badge;
      },
    },
    {
      title: "Thời gian đăng & Hạn nộp",
      key: "timeTracking",
      width: 210,
      render: (_: unknown, record: JobTableItem) => <JobTimeTrackingCell record={record} />,
    },
    {
      title: "Theo dõi ứng viên",
      key: "applicantBreakdown",
      width: 310,
      render: (_: unknown, record: JobTableItem) => <JobApplicantBreakdownCell record={record} />,
    },
    {
      title: "Thao tác",
      key: "actions",
      width: 175,
      render: (_: unknown, record: JobTableItem) => {
        const menuItems: MenuProps["items"] = [
          {
            key: "detail",
            icon: <EyeOutlined />,
            label: "Xem chi tiết tin",
            onClick: () => navigate(`/recruiter/jobs/${record.id}`),
          },
          {
            key: "clone",
            icon: <CopyOutlined />,
            label: "Nhân bản tin",
            disabled: cloningJobId === record.id,
            onClick: () =>
              Modal.confirm({
                title: "Nhân bản tin tuyển dụng này?",
                content: "Tạo bản sao mới ở trạng thái Chờ duyệt với cùng JD và tiêu chí AI.",
                okText: "Nhân bản",
                cancelText: "Hủy",
                onOk: () => handleCloneJob(record.id),
              }),
          },
        ];

        if (record.status !== "archived" && record.raw.status !== "Flagged" && !record.isExpired) {
          menuItems.push({
            key: "edit",
            icon: <EditOutlined />,
            label: "Chỉnh sửa tin",
            onClick: () => navigate(`/recruiter/jobs/${record.id}/edit`),
          });
        }

        if ((record.status === "approved" || record.status === "closed") && !record.isExpired) {
          menuItems.push({
            key: "toggle",
            icon: record.status === "approved" ? <LockOutlined /> : <UnlockOutlined />,
            danger: record.status === "approved",
            label: record.status === "approved" ? "Tạm ẩn tin" : "Mở hiển thị lại",
            onClick: () =>
              Modal.confirm({
                title: record.status === "approved" ? "Tạm ẩn tin này?" : "Mở hiển thị lại tin này?",
                okText: "Đồng ý",
                cancelText: "Hủy",
                onOk: () => handleToggleStatus(record.id),
              }),
          });
        }

        if (record.isExpired) {
          menuItems.push({
            key: "repost",
            icon: <ReloadOutlined />,
            label: "Đăng lại đợt mới",
            onClick: () => navigate(`/recruiter/jobs/${record.id}/repost`),
          });
        }

        if (record.raw.status !== "Flagged") {
          menuItems.push({ type: "divider" });
          if (record.status === "archived") {
            menuItems.push({
              key: "restore",
              icon: <UndoOutlined />,
              label: "Khôi phục tin",
              onClick: () =>
                Modal.confirm({
                  title: "Khôi phục tin và gửi duyệt lại?",
                  okText: "Khôi phục",
                  cancelText: "Hủy",
                  onOk: () => handleRestore(record.id),
                }),
            });
          } else {
            menuItems.push({
              key: "archive",
              icon: <InboxOutlined />,
              label: "Lưu trữ tin",
              onClick: () =>
                Modal.confirm({
                  title: "Lưu trữ tin tuyển dụng này?",
                  content: "Tin sẽ ngừng hiển thị nhưng dữ liệu ứng viên vẫn được giữ.",
                  okText: "Lưu trữ",
                  cancelText: "Hủy",
                  onOk: () => handleArchive(record.id),
                }),
            });
          }
        }

        return (
          <Space size={6} wrap={false}>
            <Button
              size="small"
              type="primary"
              ghost
              icon={<TeamOutlined />}
              onClick={() => navigate(`/recruiter/applications/${record.id}`)}
              style={{ borderRadius: appTheme.radius.sm }}
            >
              Ứng viên
            </Button>
            <Tooltip title="Xem chi tiết">
              <Button
                size="small"
                icon={<EyeOutlined />}
                onClick={() => navigate(`/recruiter/jobs/${record.id}`)}
                style={{ borderRadius: appTheme.radius.sm }}
              />
            </Tooltip>
            <Dropdown menu={{ items: menuItems }} trigger={["click"]} placement="bottomRight">
              <Button
                size="small"
                icon={<MoreOutlined />}
                style={{ borderRadius: appTheme.radius.sm }}
              />
            </Dropdown>
          </Space>
        );
      },
    },
  ];

  return (
    <PageContainer
      title="Quản lý tin tuyển dụng"
      subtitle="Quản trị tin đăng, nhân bản nhanh và theo dõi phễu hồ sơ theo thời gian thực."
      extra={
        <Space wrap>
          <Button
            icon={<DownloadOutlined />}
            onClick={handleExportCsv}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Xuất CSV
          </Button>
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
      {error && (
        <Alert
          type="error"
          showIcon
          message="Lỗi tải dữ liệu"
          description={error}
          action={
            <Button size="small" type="primary" onClick={() => void fetchJobs(false)}>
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
        <StatCard title="Tổng số tin" value={kpiSummary.totalJobs} subtitle="Tất cả tin đã tạo" icon={<FileTextOutlined />} accent="primary" index={0} />
        <StatCard title="Đang tuyển" value={kpiSummary.recruitingJobs} subtitle="Đã duyệt & còn hạn" icon={<CheckCircleOutlined />} accent="success" index={1} />
        <StatCard title="Tổng ứng viên" value={kpiSummary.totalApplications} subtitle="Tổng hồ sơ nhận được" icon={<TeamOutlined />} accent="info" index={2} />
        <StatCard title="CV chưa xem" value={kpiSummary.totalUnread} subtitle="Cần sàng lọc ngay" icon={<MailOutlined />} accent="error" index={3} />
        <StatCard title="Mời phỏng vấn" value={kpiSummary.totalInterview} subtitle="Đang ở vòng PV" icon={<CalendarOutlined />} accent="warning" index={4} />
      </div>

      <Card
        style={{
          borderRadius: appTheme.radius.lg,
          boxShadow: appTheme.shadow.card,
          border: `1px solid ${appTheme.colors.border}`,
        }}
      >
        <TableToolbar
          searchPlaceholder="Tìm theo vị trí, lĩnh vực, cấp bậc hoặc chi nhánh..."
          searchValue={searchQuery}
          onSearchChange={setSearchQuery}
          extra={
            <Row gutter={[10, 10]} style={{ width: "100%" }}>
              <Col xs={24} sm={12} lg={8} xl={6}><Select showSearch optionFilterProp="label" placeholder="Vị trí tuyển dụng" style={{ width: "100%" }} allowClear value={filterPosition} onChange={setFilterPosition} options={positionOptions.map((v) => ({ label: v, value: v }))} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select showSearch optionFilterProp="label" placeholder="Lĩnh vực" style={{ width: "100%" }} allowClear value={filterCategory} onChange={setFilterCategory} options={categoryOptions.map((v) => ({ label: v, value: v }))} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select showSearch optionFilterProp="label" placeholder="Cấp bậc" style={{ width: "100%" }} allowClear value={filterJobLevel} onChange={setFilterJobLevel} options={jobLevelOptions.map((v) => ({ label: v, value: v }))} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select showSearch optionFilterProp="label" placeholder="Chi nhánh" style={{ width: "100%" }} allowClear value={filterBranch} onChange={setFilterBranch} options={branchOptions.map((v) => ({ label: v, value: v }))} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select placeholder="Trạng thái duyệt" style={{ width: "100%" }} allowClear value={filterStatus} onChange={setFilterStatus} options={[
                { label: "Đã duyệt", value: "approved" },
                { label: "Tạm ẩn", value: "closed" },
                { label: "Chờ duyệt", value: "pending" },
                { label: "Bị từ chối", value: "rejected" },
                { label: "Đã lưu trữ", value: "archived" },
                { label: "Đang kiểm duyệt", value: "flagged" },
              ]} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select placeholder="Vòng đời tuyển dụng" style={{ width: "100%" }} allowClear value={filterActivity} onChange={setFilterActivity} options={[
                { label: "Đang tuyển", value: "active" },
                { label: "Sắp mở tuyển", value: "scheduled" },
                { label: "Đã hết hạn", value: "expired" },
                { label: "Đã đóng / tạm ẩn", value: "closed" },
              ]} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select placeholder="Đợt tuyển dụng" style={{ width: "100%" }} allowClear value={filterRound} onChange={setFilterRound} options={roundOptions.map((v) => ({ label: `Đợt ${v}`, value: v }))} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><DatePicker.RangePicker placeholder={["Hạn từ ngày", "Đến ngày"]} format="DD/MM/YYYY" style={{ width: "100%" }} value={deadlineRange} onChange={setDeadlineRange} /></Col>
              <Col xs={24} sm={12} lg={8} xl={6}><Select value={sortKey} style={{ width: "100%" }} onChange={setSortKey} options={[
                { label: "Mới tạo trước", value: "newest" },
                { label: "Cũ tạo trước", value: "oldest" },
                { label: "Sắp hết hạn", value: "deadline" },
                { label: "Nhiều ứng viên nhất", value: "most_applications" },
                { label: "Nhiều CV chưa xem", value: "most_unread" },
                { label: "Tên vị trí A–Z", value: "title" },
              ]} /></Col>
              {hasActiveFilters && <Col xs={24} sm={12} lg={8} xl={6}><Button block icon={<ReloadOutlined />} onClick={handleResetFilters}>Xóa bộ lọc</Button></Col>}
            </Row>
          }
        />

        <Text type="secondary" style={{ display: "block", marginBottom: 8, fontSize: 13 }}>
          Hiển thị {filteredTableData.length}/{tableData.length} tin tuyển dụng
        </Text>

        <Table
          scroll={{ x: "max-content" }}
          rowKey="id"
          columns={columns}
          dataSource={filteredTableData}
          loading={loading}
          pagination={{ pageSize: 8, showSizeChanger: true }}
          locale={{
            emptyText: (
              <EmptyState
                description="Chưa có tin tuyển dụng nào"
                hint={hasActiveFilters ? "Thử xóa bộ lọc để xem toàn bộ tin tuyển dụng." : "Bắt đầu bằng cách tạo tin tuyển dụng mới."}
              />
            ),
          }}
          style={{ marginTop: 8 }}
        />
      </Card>
    </PageContainer>
  );
}

export default JobManagementPage;
