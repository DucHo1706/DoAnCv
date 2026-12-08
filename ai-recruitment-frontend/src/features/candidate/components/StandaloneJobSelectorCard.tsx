import { Alert, Button, Card, Input, Skeleton, Space, Tag, Typography } from "antd";
import {
  CheckCircleOutlined,
  DollarOutlined,
  EnvironmentOutlined,
  ReloadOutlined,
  SearchOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import EmptyState from "../../../components/common/EmptyState";
import { appTheme } from "../../../constants/theme";

const { Text } = Typography;

export interface PublishedJobItem {
  id: string;
  title: string;
  company: string;
  location: string;
  salary: string;
  jobLevelName: string;
  categoryName: string;
  description: string;
  requirements: string;
}

interface StandaloneJobSelectorCardProps {
  jobs: PublishedJobItem[];
  filteredJobs: PublishedJobItem[];
  loading: boolean;
  error: string | null;
  searchKeyword: string;
  selectedJobId: string | null;
  onSearchChange: (value: string) => void;
  onSelectJob: (jobId: string) => void;
  onRetry: () => void;
}

export function StandaloneJobSelectorCard({
  jobs,
  filteredJobs,
  loading,
  error,
  searchKeyword,
  selectedJobId,
  onSearchChange,
  onSelectJob,
  onRetry,
}: StandaloneJobSelectorCardProps) {
  return (
    <Card
      style={{
        borderRadius: appTheme.radius.lg,
        border: `1px solid ${appTheme.colors.border}`,
        boxShadow: appTheme.shadow.card,
        background: appTheme.colors.surface,
      }}
      title={
        <Space size={8}>
          <Tag color="blue" style={{ margin: 0, borderRadius: appTheme.radius.sm }}>
            Bước 1
          </Tag>
          <span style={{ fontWeight: 700, color: appTheme.colors.textPrimary }}>
            Chọn vị trí tuyển dụng cần đối chiếu
          </span>
        </Space>
      }
    >
      <Input
        allowClear
        size="large"
        prefix={<SearchOutlined style={{ color: appTheme.colors.textMuted }} />}
        placeholder="Tìm theo chức danh, công ty, địa điểm hoặc cấp bậc..."
        value={searchKeyword}
        onChange={(e) => onSearchChange(e.target.value)}
        style={{ marginBottom: 16, borderRadius: appTheme.radius.sm }}
      />

      {loading ? (
        <Skeleton active paragraph={{ rows: 7 }} />
      ) : error ? (
        <Alert
          type="error"
          showIcon
          message="Không thể tải danh sách việc làm"
          description={error}
          action={
            <Button size="small" icon={<ReloadOutlined />} onClick={onRetry}>
              Thử lại
            </Button>
          }
        />
      ) : filteredJobs.length === 0 ? (
        <EmptyState
          description={
            jobs.length === 0
              ? "Hiện chưa có vị trí tuyển dụng đang mở"
              : "Không tìm thấy vị trí phù hợp với từ khóa"
          }
          hint={
            jobs.length === 0
              ? "Vui lòng quay lại sau hoặc khám phá danh sách việc làm mới nhất."
              : "Hãy thử xóa bộ lọc hoặc nhập từ khóa ngắn gọn hơn."
          }
          action={
            jobs.length === 0 ? (
              <Link to="/jobs">
                <Button type="primary">Khám phá việc làm</Button>
              </Link>
            ) : (
              <Button onClick={() => onSearchChange("")}>Xóa bộ lọc tìm kiếm</Button>
            )
          }
        />
      ) : (
        <div
          className="custom-scrollbar"
          style={{
            maxHeight: 460,
            overflowY: "auto",
            display: "flex",
            flexDirection: "column",
            gap: 10,
            paddingRight: 4,
          }}
        >
          {filteredJobs.map((job) => {
            const isSelected = job.id === selectedJobId;
            return (
              <div
                key={job.id}
                role="button"
                tabIndex={0}
                onClick={() => onSelectJob(job.id)}
                onKeyDown={(e) => {
                  if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    onSelectJob(job.id);
                  }
                }}
                style={{
                  padding: 14,
                  borderRadius: appTheme.radius.md,
                  border: isSelected
                    ? `2px solid ${appTheme.colors.primary}`
                    : `1px solid ${appTheme.colors.border}`,
                  background: isSelected
                    ? appTheme.colors.primarySoft
                    : appTheme.colors.surface,
                  cursor: "pointer",
                  transition:
                    "border-color 150ms cubic-bezier(0.16, 1, 0.3, 1), background-color 150ms cubic-bezier(0.16, 1, 0.3, 1)",
                }}
              >
                <div
                  style={{
                    display: "flex",
                    justifyContent: "space-between",
                    alignItems: "flex-start",
                    gap: 10,
                  }}
                >
                  <div style={{ minWidth: 0 }}>
                    <Text
                      strong
                      style={{
                        fontSize: 14.5,
                        color: appTheme.colors.textPrimary,
                        display: "block",
                      }}
                    >
                      {job.title}
                    </Text>
                    <Text
                      type="secondary"
                      style={{ fontSize: 13, display: "block", marginTop: 2 }}
                    >
                      {job.company}
                    </Text>
                  </div>
                  {isSelected && (
                    <CheckCircleOutlined
                      style={{ color: appTheme.colors.primary, fontSize: 18, flexShrink: 0 }}
                    />
                  )}
                </div>
                <Space wrap size={6} style={{ marginTop: 10 }}>
                  <Tag style={{ margin: 0, borderRadius: appTheme.radius.sm }}>
                    <EnvironmentOutlined /> {job.location}
                  </Tag>
                  <Tag
                    color="green"
                    style={{ margin: 0, borderRadius: appTheme.radius.sm, fontWeight: 600 }}
                  >
                    <DollarOutlined /> {job.salary}
                  </Tag>
                  {job.jobLevelName && (
                    <Tag color="purple" style={{ margin: 0, borderRadius: appTheme.radius.sm }}>
                      {job.jobLevelName}
                    </Tag>
                  )}
                </Space>
              </div>
            );
          })}
        </div>
      )}
    </Card>
  );
}
