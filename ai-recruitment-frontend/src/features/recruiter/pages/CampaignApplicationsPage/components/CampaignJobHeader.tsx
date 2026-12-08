import {
  CalendarOutlined,
  DollarOutlined,
  EnvironmentOutlined,
  EyeOutlined,
  InfoCircleOutlined,
} from "@ant-design/icons";
import { Button, Card, Space, Typography } from "antd";
import StatusBadge, { type SemanticTone } from "../../../../../components/common/StatusBadge";
import { appTheme } from "../../../../../constants/theme";
import type { JobDto } from "../../../services/jobService";
import { formatJobDate, resolveJobLifecycle } from "../../../../../utils/jobLifecycle";

const { Text, Title, Paragraph } = Typography;

function getCampaignLifecycleBadge(status: string): { label: string; tone: SemanticTone } {
  if (status === "Recruiting") return { label: "Đang tuyển", tone: "success" };
  if (status === "Scheduled") return { label: "Sắp mở tuyển", tone: "info" };
  if (status === "Expired") return { label: "Đã duyệt · Hết hạn", tone: "error" };
  if (status === "Closed") return { label: "Đã duyệt · Tạm ẩn", tone: "neutral" };
  if (status === "Rejected") return { label: "Bị từ chối", tone: "error" };
  if (status === "Archived") return { label: "Đã lưu trữ", tone: "neutral" };
  if (status === "Flagged") return { label: "Đang kiểm duyệt", tone: "warning" };
  return { label: "Chờ duyệt", tone: "warning" };
}

type CampaignJobHeaderProps = {
  job: JobDto;
  onViewJob: (jobId: string) => void;
};

export function CampaignJobHeader({ job, onViewJob }: CampaignJobHeaderProps) {
  const lifecycle = resolveJobLifecycle(job);
  const badge = getCampaignLifecycleBadge(lifecycle);
  const deadlineText = job.deadline ? formatJobDate(job.deadline) : "Không giới hạn";

  return (
    <Card
      style={{
        marginBottom: 20,
        borderRadius: appTheme.radius.lg,
        border: `1px solid ${appTheme.colors.border}`,
        background: "rgba(255, 255, 255, 0.85)",
        backdropFilter: "blur(20px)",
        boxShadow: appTheme.shadow.card,
      }}
      styles={{ body: { padding: "20px 24px" } }}
    >
      <div
        style={{
          display: "flex",
          alignItems: "flex-start",
          justifyContent: "space-between",
          gap: 16,
          flexWrap: "wrap",
        }}
      >
        <div style={{ flex: 1, minWidth: 0 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 10, marginBottom: 12, flexWrap: "wrap" }}>
            <Title level={5} style={{ margin: 0, color: appTheme.colors.textPrimary, fontSize: 16 }}>
              Chiến dịch: {job.position?.name}
            </Title>
            <StatusBadge label={badge.label} tone={badge.tone} />
          </div>

          <Space size={16} wrap style={{ color: appTheme.colors.textSecondary, fontSize: 13, marginBottom: 12 }}>
            <span>
              <EnvironmentOutlined style={{ marginRight: 4 }} />
              {job.branch?.name}
            </span>
            <span>
              <DollarOutlined style={{ marginRight: 4 }} />
              Mức lương: {job.salaryRange || "Thỏa thuận"}
            </span>
            <span>
              <CalendarOutlined style={{ marginRight: 4 }} />
              Hạn nộp: {deadlineText}
            </span>
          </Space>

          {job.requirements && (
            <Paragraph
              ellipsis={{ rows: 2, expandable: true, symbol: "Xem thêm" }}
              style={{
                margin: 0,
                fontSize: 13,
                color: "#475569",
                lineHeight: 1.6,
                background: appTheme.colors.surfaceMuted,
                padding: "10px 14px",
                borderRadius: appTheme.radius.sm,
                border: `1px solid ${appTheme.colors.border}`,
              }}
            >
              <InfoCircleOutlined style={{ marginRight: 6, color: appTheme.colors.primary }} />
              <Text strong style={{ fontSize: 12, color: appTheme.colors.textPrimary }}>
                Yêu cầu:{" "}
              </Text>
              {job.requirements}
            </Paragraph>
          )}
        </div>

        <Button
          type="link"
          icon={<EyeOutlined />}
          onClick={() => onViewJob(job.id)}
          style={{ color: appTheme.colors.primary, fontWeight: 600, fontSize: 13, padding: "4px 0" }}
        >
          Xem chi tiết tin
        </Button>
      </div>
    </Card>
  );
}
