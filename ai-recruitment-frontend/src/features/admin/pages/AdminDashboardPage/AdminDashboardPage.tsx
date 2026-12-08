import { useState } from "react";
import {
  Badge,
  Button,
  Card,
  Col,
  DatePicker,
  Divider,
  Row,
  Select,
  Skeleton,
  Space,
  Tag,
  Typography,
} from "antd";
import {
  CloudServerOutlined,
  FileTextOutlined,
  FilterOutlined,
  ReloadOutlined,
  SwapOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import dayjs from "dayjs";
import { AiCoreIcon } from "../../../../components/common/AiCoreIcon";
import PageContainer from "../../../../components/common/PageContainer";
import StatCard from "../../../../components/common/StatCard";
import { StatusBadge } from "../../../../components/common/StatusBadge";
import ActivityTrendChart from "./components/ActivityTrendChart";
import CategoryDonutChart from "./components/CategoryDonutChart";
import ConversionFunnelChart from "./components/ConversionFunnelChart";
import OcrErrorRateChart from "./components/OcrErrorRateChart";
import { useAdminDashboard, getStatusTagColor, formatNumber } from "./hooks/useAdminDashboard";
import { appTheme } from "../../../../constants/theme";

const { RangePicker } = DatePicker;
const { Text } = Typography;

const flatCardStyle: React.CSSProperties = {
  borderRadius: appTheme.radius.md,
  boxShadow: appTheme.shadow.card,
  border: `1px solid ${appTheme.colors.border}`,
  background: appTheme.colors.surface,
};

export default function AdminDashboardPage() {
  const [filtersOpen, setFiltersOpen] = useState(false);

  const {
    loading,
    stats,
    trends,
    selectedCategoryId,
    setSelectedCategoryId,
    selectedPositionId,
    setSelectedPositionId,
    selectedJobLevelId,
    setSelectedJobLevelId,
    selectedBranchId,
    setSelectedBranchId,
    selectedJobId,
    setSelectedJobId,
    selectedDateRange,
    setSelectedDateRange,
    categorySelectOptions,
    positionOptions,
    jobLevelOptions,
    branchOptions,
    jobOptions,
    aiStatusColor,
    averageProcessingText,
  } = useAdminDashboard();

  const activeFilterCount = [
    selectedCategoryId,
    selectedPositionId,
    selectedJobLevelId,
    selectedBranchId,
    selectedJobId,
  ].filter(Boolean).length;

  const handleResetFilters = () => {
    setSelectedCategoryId(undefined);
    setSelectedPositionId(undefined);
    setSelectedJobLevelId(undefined);
    setSelectedBranchId(undefined);
    setSelectedJobId(undefined);
    setSelectedDateRange(null);
  };

  const jobBreakdownRows = [
    { status: "Published", label: "Đang tuyển", count: stats.quickMetrics.activeJobs },
    { status: "Pending", label: "Chờ duyệt", count: stats.quickMetrics.pendingJobs },
    { status: "Closed", label: "Đã đóng / Hết hạn", count: stats.quickMetrics.closedJobs },
    { status: "Rejected", label: "Từ chối", count: stats.quickMetrics.rejectedJobs },
  ];

  return (
    <PageContainer
      title="Thống kê và phân tích"
      subtitle="Tổng quan vận hành tuyển dụng, hiệu suất AI và lưu lượng hồ sơ toàn hệ thống"
      extra={
        <Space wrap size={8}>
          <RangePicker
            format="DD/MM/YYYY"
            value={selectedDateRange}
            allowClear
            placeholder={["Từ ngày", "Đến ngày"]}
            presets={[
              { label: "Hôm nay", value: [dayjs().startOf("day"), dayjs().endOf("day")] },
              { label: "7 ngày gần nhất", value: [dayjs().subtract(6, "day").startOf("day"), dayjs().endOf("day")] },
              { label: "30 ngày gần nhất", value: [dayjs().subtract(29, "day").startOf("day"), dayjs().endOf("day")] },
              { label: "Tháng này", value: [dayjs().startOf("month"), dayjs().endOf("month")] },
              { label: "Năm nay", value: [dayjs().startOf("year"), dayjs().endOf("year")] },
            ]}
            onChange={(dates) => {
              if (!dates || !dates[0] || !dates[1]) {
                setSelectedDateRange(null);
                return;
              }
              setSelectedDateRange([dates[0], dates[1]]);
            }}
          />

          <Badge count={activeFilterCount} size="small" offset={[-4, 4]}>
            <Button
              type={filtersOpen || activeFilterCount > 0 ? "primary" : "default"}
              ghost={filtersOpen || activeFilterCount > 0}
              icon={<FilterOutlined />}
              onClick={() => setFiltersOpen((prev) => !prev)}
            >
              Bộ lọc
            </Button>
          </Badge>

          {(activeFilterCount > 0 || selectedDateRange) && (
            <Button icon={<ReloadOutlined />} onClick={handleResetFilters}>
              Đặt lại
            </Button>
          )}
        </Space>
      }
    >
      {/* Collapsible Filter Panel */}
      {filtersOpen && (
        <Card style={{ marginBottom: 20, ...flatCardStyle }} styles={{ body: { padding: 16 } }}>
          <Row gutter={[12, 12]}>
            <Col xs={24} sm={12} lg={6}>
              <Text type="secondary" style={{ display: "block", fontSize: 12, marginBottom: 4 }}>
                Lĩnh vực tuyển dụng
              </Text>
              <Select
                showSearch
                allowClear
                style={{ width: "100%" }}
                placeholder="Tất cả lĩnh vực"
                value={selectedCategoryId}
                options={categorySelectOptions}
                optionFilterProp="label"
                onChange={(value) => setSelectedCategoryId(value)}
              />
            </Col>
            <Col xs={24} sm={12} lg={5}>
              <Text type="secondary" style={{ display: "block", fontSize: 12, marginBottom: 4 }}>
                Ngành nghề / vị trí
              </Text>
              <Select
                showSearch
                allowClear
                style={{ width: "100%" }}
                placeholder="Tất cả vị trí"
                value={selectedPositionId}
                options={positionOptions.map((item) => ({ value: item.id, label: item.name }))}
                optionFilterProp="label"
                onChange={(value) => {
                  setSelectedPositionId(value);
                  setSelectedJobId(undefined);
                }}
              />
            </Col>
            <Col xs={24} sm={12} lg={4}>
              <Text type="secondary" style={{ display: "block", fontSize: 12, marginBottom: 4 }}>
                Cấp bậc
              </Text>
              <Select
                showSearch
                allowClear
                style={{ width: "100%" }}
                placeholder="Tất cả cấp bậc"
                value={selectedJobLevelId}
                options={jobLevelOptions.map((item) => ({ value: item.id, label: item.name }))}
                optionFilterProp="label"
                onChange={setSelectedJobLevelId}
              />
            </Col>
            <Col xs={24} sm={12} lg={4}>
              <Text type="secondary" style={{ display: "block", fontSize: 12, marginBottom: 4 }}>
                Chi nhánh
              </Text>
              <Select
                showSearch
                allowClear
                style={{ width: "100%" }}
                placeholder="Tất cả chi nhánh"
                value={selectedBranchId}
                options={branchOptions.map((item) => ({ value: item.id, label: item.name }))}
                optionFilterProp="label"
                onChange={setSelectedBranchId}
              />
            </Col>
            <Col xs={24} sm={12} lg={5}>
              <Text type="secondary" style={{ display: "block", fontSize: 12, marginBottom: 4 }}>
                Tin tuyển dụng
              </Text>
              <Select
                showSearch
                allowClear
                style={{ width: "100%" }}
                placeholder="Tất cả tin"
                value={selectedJobId}
                options={jobOptions.map((item) => ({
                  value: item.jobId,
                  label: `${item.jobTitle} · ${item.status === "Published" ? "Đang mở" : "Đã đóng"}${item.deadline ? ` · ${dayjs(item.deadline).format("DD/MM")}` : ""}`,
                }))}
                optionFilterProp="label"
                onChange={setSelectedJobId}
              />
            </Col>
          </Row>
        </Card>
      )}

      {loading ? (
        <>
          <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
            {[0, 1, 2, 3].map((key) => (
              <Col xs={24} sm={12} lg={6} key={key}>
                <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                  <Skeleton active paragraph={{ rows: 2 }} />
                </Card>
              </Col>
            ))}
          </Row>
          <Row gutter={[16, 16]}>
            <Col xs={24} xl={16}>
              <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                <Skeleton active paragraph={{ rows: 6 }} />
              </Card>
            </Col>
            <Col xs={24} xl={8}>
              <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                <Skeleton active paragraph={{ rows: 6 }} />
              </Card>
            </Col>
          </Row>
        </>
      ) : (
        <>
          {/* Hàng 1: 4 KPI Cards phẳng kiểu shadcndashboard */}
          <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Tổng người dùng"
                value={formatNumber(stats.quickMetrics.totalUsers)}
                subtitle={`${formatNumber(stats.quickMetrics.totalHrUsers)} HR · ${formatNumber(stats.quickMetrics.totalCandidateUsers)} Ứng viên`}
                icon={<TeamOutlined />}
                accent="primary"
                trend={trends?.totalUsers}
                index={0}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Tin đang tuyển"
                value={formatNumber(stats.quickMetrics.activeJobs)}
                subtitle={`Tổng ${formatNumber(stats.quickMetrics.totalJobs)} tin · ${formatNumber(stats.quickMetrics.pendingJobs)} chờ duyệt`}
                icon={<FileTextOutlined />}
                accent="success"
                trend={trends?.activeJobs}
                index={1}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="CV đã phân tích AI"
                value={formatNumber(stats.quickMetrics.analyzedCvs)}
                subtitle="AI OCR/NLP xử lý thành công"
                icon={<AiCoreIcon size={18} />}
                accent="accent"
                trend={trends?.analyzedCvs}
                index={2}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <Card
                className="hover-card entry-anim"
                style={{ height: "100%", "--i": 3, ...flatCardStyle } as React.CSSProperties}
                styles={{ body: { padding: "18px 20px" } }}
              >
                <div
                  style={{
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "space-between",
                    marginBottom: 10,
                  }}
                >
                  <Text style={{ fontSize: 13, fontWeight: 500, color: appTheme.colors.textSecondary }}>
                    Máy chủ AI
                  </Text>
                  <div
                    style={{
                      width: 34,
                      height: 34,
                      borderRadius: appTheme.radius.sm,
                      backgroundColor: `${aiStatusColor}14`,
                      color: aiStatusColor,
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      fontSize: 16,
                    }}
                  >
                    <CloudServerOutlined />
                  </div>
                </div>
                <div style={{ marginBottom: 8 }}>
                  <Tag
                    color={getStatusTagColor(stats.quickMetrics.aiServerStatus)}
                    style={{
                      margin: 0,
                      fontSize: 13,
                      padding: "3px 10px",
                      borderRadius: appTheme.radius.sm,
                      fontWeight: 600,
                    }}
                  >
                    {stats.quickMetrics.aiServerStatus}
                  </Tag>
                </div>
                <Text style={{ fontSize: 12.5, color: appTheme.colors.textSecondary }}>
                  {averageProcessingText}
                </Text>
              </Card>
            </Col>
          </Row>

          {/* Hàng 2: Lưới 16/8 chuẩn shadcndashboard — Biểu đồ chính + Trạng thái tin & Hoạt động hôm nay */}
          <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
            <Col xs={24} xl={16}>
              <Card
                title="Lưu lượng hoạt động theo thời gian"
                extra={<Text type="secondary" style={{ fontSize: 12.5 }}>CV nộp mới & tin tuyển dụng</Text>}
                style={{ height: "100%", ...flatCardStyle }}
              >
                <ActivityTrendChart data={stats.activityTrend} />
              </Card>
            </Col>

            <Col xs={24} xl={8}>
              <Card
                title="Trạng thái tin & Hôm nay"
                extra={<Text type="secondary" style={{ fontSize: 12 }}>GMT+7</Text>}
                style={{ height: "100%", ...flatCardStyle }}
                styles={{ body: { padding: "16px 20px" } }}
              >
                {/* Breakdown trạng thái tin tuyển dụng (dữ liệu thật từ Backend) */}
                <div style={{ display: "flex", flexDirection: "column", gap: 10 }}>
                  {jobBreakdownRows.map((row) => (
                    <div
                      key={row.status}
                      style={{
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "space-between",
                        padding: "6px 10px",
                        borderRadius: appTheme.radius.sm,
                        background: appTheme.colors.surfaceMuted,
                      }}
                    >
                      <StatusBadge status={row.status} label={row.label} />
                      <Text strong className="tabular-nums" style={{ fontSize: 15 }}>
                        {formatNumber(row.count)}
                      </Text>
                    </div>
                  ))}
                </div>

                <Divider style={{ margin: "16px 0" }} />

                {/* Hoạt động hôm nay gọn 2 cột */}
                <Text
                  type="secondary"
                  style={{ display: "block", fontSize: 12, fontWeight: 600, marginBottom: 10 }}
                >
                  HOẠT ĐỘNG HÔM NAY
                </Text>
                <Row gutter={12}>
                  <Col span={12}>
                    <div
                      style={{
                        padding: "10px 12px",
                        borderRadius: appTheme.radius.sm,
                        border: `1px solid ${appTheme.colors.border}`,
                      }}
                    >
                      <Space size={6} style={{ marginBottom: 4 }}>
                        <FileTextOutlined style={{ color: appTheme.colors.primary, fontSize: 13 }} />
                        <Text type="secondary" style={{ fontSize: 12 }}>CV mới</Text>
                      </Space>
                      <div className="tabular-nums" style={{ fontSize: 22, fontWeight: 700, color: appTheme.colors.textPrimary }}>
                        {formatNumber(stats.quickMetrics.applicationsToday)}
                      </div>
                    </div>
                  </Col>
                  <Col span={12}>
                    <div
                      style={{
                        padding: "10px 12px",
                        borderRadius: appTheme.radius.sm,
                        border: `1px solid ${appTheme.colors.border}`,
                      }}
                    >
                      <Space size={6} style={{ marginBottom: 4 }}>
                        <SwapOutlined style={{ color: appTheme.colors.success, fontSize: 13 }} />
                        <Text type="secondary" style={{ fontSize: 12 }}>Đổi trạng thái</Text>
                      </Space>
                      <div className="tabular-nums" style={{ fontSize: 22, fontWeight: 700, color: appTheme.colors.textPrimary }}>
                        {formatNumber(stats.quickMetrics.statusChangesToday)}
                      </div>
                    </div>
                  </Col>
                </Row>
              </Card>
            </Col>
          </Row>

          {/* Hàng 3: Phễu chuyển đổi, Tỷ trọng lĩnh vực & Chất lượng OCR/NLP */}
          <Row gutter={[16, 16]}>
            <Col xs={24} xl={10}>
              <Card
                title="Tỷ lệ chuyển đổi tổng thể"
                extra={<Text type="secondary" style={{ fontSize: 12.5 }}>Toàn hệ thống</Text>}
                style={{ height: "100%", ...flatCardStyle }}
              >
                <ConversionFunnelChart data={stats.conversionFunnel} />
              </Card>
            </Col>
            <Col xs={24} md={12} xl={7}>
              <Card
                title="Tỷ trọng tin theo lĩnh vực"
                style={{ height: "100%", ...flatCardStyle }}
              >
                <CategoryDonutChart data={stats.jobCategoryShare} />
              </Card>
            </Col>
            <Col xs={24} md={12} xl={7}>
              <Card
                title="Tỷ lệ lỗi OCR/NLP"
                extra={<Text type="secondary" style={{ fontSize: 12.5 }}>Chất lượng trích xuất</Text>}
                style={{ height: "100%", ...flatCardStyle }}
              >
                <OcrErrorRateChart data={stats.ocrErrorRate} />
              </Card>
            </Col>
          </Row>
        </>
      )}
    </PageContainer>
  );
}
