import { Alert, Button, Card, Col, Row, Skeleton, Space, Tag, Typography } from "antd";
import {
  ArrowRightOutlined,
  BankOutlined,
  CalendarOutlined,
  EnvironmentOutlined,
  ReloadOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import EmptyState from "../../../../../components/common/EmptyState";
import { appTheme } from "../../../../../constants/theme";

const { Title, Text } = Typography;

export interface HomePublicJob {
  jobID?: string;
  jobId?: string;
  id?: string;
  slug?: string;
  title?: string;
  positionName?: string;
  branchName?: string;
  categoryName?: string;
  jobLevelName?: string;
  salaryRange?: string;
  deadline?: string;
}

type HomeFeaturedJobsSectionProps = {
  jobs: HomePublicJob[];
  loading: boolean;
  error: string | null;
  branches: string[];
  selectedBranch: string;
  onBranchChange: (value: string) => void;
  selectedCategory: string;
  onClearFilters: () => void;
  onRetry: () => void;
};

function formatDeadline(dateStr?: string) {
  if (!dateStr) return "Đang nhận hồ sơ";
  const d = new Date(dateStr);
  if (Number.isNaN(d.getTime())) return "Đang nhận hồ sơ";
  return d.toLocaleDateString("vi-VN");
}

export function HomeFeaturedJobsSection({
  jobs,
  loading,
  error,
  branches,
  selectedBranch,
  onBranchChange,
  selectedCategory,
  onClearFilters,
  onRetry,
}: HomeFeaturedJobsSectionProps) {
  return (
    <section id="home-jobs" style={{ background: appTheme.colors.background, padding: "52px 16px" }}>
      <div style={{ maxWidth: 1240, margin: "0 auto" }}>
        {/* Header */}
        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            alignItems: "flex-end",
            flexWrap: "wrap",
            gap: 12,
            marginBottom: 18,
          }}
        >
          <div>
            <Title level={2} style={{ margin: 0, fontSize: 24, fontWeight: 700, color: appTheme.colors.textPrimary }}>
              Việc làm tốt nhất
            </Title>
            <Text type="secondary" style={{ fontSize: 14 }}>
              Cập nhật trực tiếp từ các chi nhánh và chiến dịch đang mở tuyển dụng.
            </Text>
          </div>
          <Link
            to="/jobs"
            style={{
              display: "inline-flex",
              alignItems: "center",
              gap: 6,
              color: appTheme.colors.primary,
              fontWeight: 600,
              fontSize: 14,
            }}
          >
            <span>Xem tất cả việc làm</span>
            <ArrowRightOutlined style={{ fontSize: 12 }} />
          </Link>
        </div>

        {/* Visible Quick Filter Pills */}
        <div style={{ display: "flex", flexWrap: "wrap", gap: 8, marginBottom: 22 }}>
          <Button
            size="small"
            shape="round"
            type={!selectedBranch ? "primary" : "default"}
            onClick={() => onBranchChange("")}
            style={{ fontWeight: 600, height: 32, padding: "0 14px" }}
          >
            Tất cả địa điểm
          </Button>
          {branches.slice(0, 6).map((branch) => (
            <Button
              key={branch}
              size="small"
              shape="round"
              type={selectedBranch === branch ? "primary" : "default"}
              onClick={() => onBranchChange(selectedBranch === branch ? "" : branch)}
              style={{ fontWeight: 500, height: 32, padding: "0 14px" }}
            >
              {branch}
            </Button>
          ))}
          {selectedCategory && (
            <Tag
              closable
              color="blue"
              onClose={(e) => {
                e.preventDefault();
                onClearFilters();
              }}
              style={{
                margin: 0,
                display: "inline-flex",
                alignItems: "center",
                borderRadius: 999,
                padding: "0 12px",
                height: 32,
                fontWeight: 600,
              }}
            >
              Ngành: {selectedCategory}
            </Tag>
          )}
        </div>

        {/* Loading / Error / Empty / Populated (chỉ hiện 1 trạng thái duy nhất) */}
        {loading ? (
          <Row gutter={[16, 16]}>
            {[0, 1, 2, 3, 4, 5].map((idx) => (
              <Col xs={24} md={12} lg={8} key={idx}>
                <Card
                  style={{
                    borderRadius: appTheme.radius.md,
                    border: `1px solid ${appTheme.colors.border}`,
                  }}
                  styles={{ body: { padding: 18 } }}
                >
                  <Skeleton active avatar={{ shape: "square", size: 48 }} paragraph={{ rows: 2 }} />
                </Card>
              </Col>
            ))}
          </Row>
        ) : error ? (
          <Alert
            type="error"
            showIcon
            message={error}
            description="Vui lòng kiểm tra kết nối máy chủ Backend rồi bấm Thử lại."
            action={
              <Button size="small" icon={<ReloadOutlined />} onClick={onRetry}>
                Thử lại
              </Button>
            }
            style={{ borderRadius: appTheme.radius.md }}
          />
        ) : jobs.length === 0 ? (
          <Card
            style={{
              borderRadius: appTheme.radius.md,
              border: `1px dashed ${appTheme.colors.border}`,
              background: appTheme.colors.surface,
            }}
            styles={{ body: { padding: "36px 20px" } }}
          >
            <EmptyState
              description="Chưa có tin tuyển dụng nào đang mở khớp bộ lọc"
              hint="Dữ liệu việc làm được đồng bộ trực tiếp từ hệ thống. Bạn có thể xóa bộ lọc hoặc quay lại sau."
              action={
                <Space>
                  {(selectedBranch || selectedCategory) && (
                    <Button onClick={onClearFilters}>Xóa bộ lọc</Button>
                  )}
                  <Button type="primary" icon={<ReloadOutlined />} onClick={onRetry}>
                    Tải lại danh sách
                  </Button>
                </Space>
              }
            />
          </Card>
        ) : (
          <Row gutter={[16, 16]}>
            {jobs.slice(0, 9).map((job, idx) => {
              const id = job.jobID || job.jobId || job.id || String(idx);
              const slugOrId = job.slug || id;
              const title = job.positionName || job.title || "Vị trí đang tuyển";
              return (
                <Col xs={24} md={12} lg={8} key={id}>
                  <Link to={`/jobs/${slugOrId}`} style={{ display: "block", height: "100%" }}>
                    <Card
                      className="hover-card entry-anim"
                      style={
                        {
                          height: "100%",
                          borderRadius: appTheme.radius.md,
                          border: `1px solid ${appTheme.colors.border}`,
                          boxShadow: appTheme.shadow.card,
                          "--i": idx,
                        } as React.CSSProperties
                      }
                      styles={{ body: { padding: 16, display: "flex", flexDirection: "column", height: "100%", justifyContent: "space-between" } }}
                    >
                      <div style={{ display: "flex", gap: 12, alignItems: "flex-start" }}>
                        <div
                          style={{
                            width: 48,
                            height: 48,
                            borderRadius: appTheme.radius.sm,
                            border: `1px solid ${appTheme.colors.border}`,
                            background: appTheme.colors.surfaceMuted,
                            color: appTheme.colors.primary,
                            display: "flex",
                            alignItems: "center",
                            justifyContent: "center",
                            fontSize: 20,
                            flexShrink: 0,
                          }}
                        >
                          <BankOutlined />
                        </div>
                        <div style={{ minWidth: 0, flex: 1 }}>
                          <div
                            style={{
                              fontSize: 15,
                              fontWeight: 600,
                              color: appTheme.colors.textPrimary,
                              lineHeight: 1.35,
                              display: "-webkit-box",
                              WebkitLineClamp: 2,
                              WebkitBoxOrient: "vertical",
                              overflow: "hidden",
                            }}
                          >
                            {title}
                          </div>
                          <Text
                            type="secondary"
                            ellipsis
                            style={{ display: "block", fontSize: 12.5, marginTop: 4 }}
                          >
                            {job.categoryName || "Tuyển dụng"} · {job.branchName || "Toàn quốc"}
                          </Text>
                        </div>
                      </div>

                      <div
                        style={{
                          marginTop: 14,
                          paddingTop: 12,
                          borderTop: `1px solid ${appTheme.colors.border}`,
                          display: "flex",
                          flexWrap: "wrap",
                          alignItems: "center",
                          gap: 6,
                        }}
                      >
                        <Tag
                          className="tabular-nums"
                          style={{
                            margin: 0,
                            borderRadius: appTheme.radius.sm,
                            background: "#F0FDF4",
                            borderColor: "#BBF7D0",
                            color: "#047857",
                            fontWeight: 600,
                          }}
                        >
                          {job.salaryRange || "Thỏa thuận"}
                        </Tag>
                        <Tag
                          style={{
                            margin: 0,
                            borderRadius: appTheme.radius.sm,
                            background: appTheme.colors.surfaceMuted,
                            borderColor: appTheme.colors.border,
                            color: appTheme.colors.textSecondary,
                          }}
                        >
                          <EnvironmentOutlined style={{ marginRight: 4 }} />
                          {job.branchName || "Toàn quốc"}
                        </Tag>
                        {job.jobLevelName && (
                          <Tag
                            style={{
                              margin: 0,
                              borderRadius: appTheme.radius.sm,
                              background: appTheme.colors.primarySoft,
                              borderColor: "#BFDBFE",
                              color: appTheme.colors.primary,
                            }}
                          >
                            {job.jobLevelName}
                          </Tag>
                        )}
                        <span
                          className="tabular-nums"
                          style={{
                            marginLeft: "auto",
                            fontSize: 11.5,
                            color: appTheme.colors.textMuted,
                            display: "inline-flex",
                            alignItems: "center",
                            gap: 4,
                          }}
                        >
                          <CalendarOutlined />
                          {formatDeadline(job.deadline)}
                        </span>
                      </div>
                    </Card>
                  </Link>
                </Col>
              );
            })}
          </Row>
        )}
      </div>
    </section>
  );
}
