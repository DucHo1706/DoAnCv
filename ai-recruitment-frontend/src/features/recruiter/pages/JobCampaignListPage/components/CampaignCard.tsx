import {
  CalendarOutlined,
  ClockCircleOutlined,
  CopyOutlined,
  EnvironmentOutlined,
  FireOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import { Button, Card, Divider, Popconfirm, Space, Tag, Tooltip, Typography } from "antd";
import AiCoreIcon from "../../../../../components/common/AiCoreIcon";
import StatusBadge, { type SemanticTone } from "../../../../../components/common/StatusBadge";
import { appTheme } from "../../../../../constants/theme";
import { formatJobDate } from "../../../../../utils/jobLifecycle";
import type { RecruiterCampaignItem } from "../hooks/useJobCampaigns";

const { Text, Title } = Typography;

function getCampaignStatusBadge(status: string): { label: string; tone: SemanticTone } {
  if (status === "Recruiting") return { label: "Đang tuyển", tone: "success" };
  if (status === "Scheduled") return { label: "Sắp mở tuyển", tone: "info" };
  if (status === "Expired") return { label: "Đã hết hạn", tone: "error" };
  if (status === "Draft") return { label: "Bản nháp", tone: "neutral" };
  if (status === "Pending") return { label: "Chờ duyệt", tone: "warning" };
  if (status === "Rejected") return { label: "Bị từ chối", tone: "error" };
  if (status === "Closed") return { label: "Đã tạm ẩn", tone: "neutral" };
  if (status === "Archived") return { label: "Đã lưu trữ", tone: "neutral" };
  if (status === "Flagged") return { label: "Đang kiểm duyệt", tone: "warning" };
  return { label: status || "Chưa xác định", tone: "neutral" };
}

type CampaignCardProps = {
  job: RecruiterCampaignItem;
  cloning: boolean;
  onOpenApplications: (jobId: string) => void;
  onClone: (jobId: string) => void;
};

export function CampaignCard({ job, cloning, onOpenApplications, onClone }: CampaignCardProps) {
  const { stats } = job;
  const statusMeta = getCampaignStatusBadge(job.lifecycleStatus);
  const postedText = job.daysSincePosted === 0 ? "Đăng hôm nay" : `Đăng ${job.daysSincePosted} ngày trước`;
  const remainingTag = job.isExpired || (job.daysRemaining != null && job.daysRemaining < 0)
    ? { label: "Hết hạn", color: appTheme.colors.error, bg: "#FEF2F2", border: "#FECACA" }
    : job.daysRemaining == null
      ? { label: "Không giới hạn", color: appTheme.colors.textSecondary, bg: "#F8FAFC", border: appTheme.colors.border }
      : job.daysRemaining <= 3
        ? { label: `Còn ${job.daysRemaining} ngày`, color: "#B45309", bg: "#FFFBEB", border: "#FDE68A" }
        : { label: `Còn ${job.daysRemaining} ngày`, color: "#047857", bg: "#F0FDF4", border: "#BBF7D0" };

  return (
    <Card
      hoverable
      className="hover-card"
      style={{
        borderRadius: appTheme.radius.lg,
        border: `1px solid ${appTheme.colors.border}`,
        boxShadow: appTheme.shadow.card,
        background: appTheme.colors.surface,
        height: "100%",
      }}
      styles={{ body: { padding: 20, display: "flex", flexDirection: "column", height: "100%" } }}
      onClick={() => onOpenApplications(job.id)}
    >
      {/* Header */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 10 }}>
        <div style={{ minWidth: 0, flex: 1 }}>
          <Title level={4} ellipsis style={{ margin: 0, fontSize: 17, color: appTheme.colors.textPrimary }}>
            {job.title || job.position?.name || "Chưa cập nhật"}
          </Title>
          <Text type="secondary" style={{ fontSize: 12.5, display: "block", marginTop: 2 }}>
            <EnvironmentOutlined style={{ marginRight: 4 }} />
            {job.branch?.name || "Chưa cập nhật"} · {job.category?.name || "Lĩnh vực khác"}
          </Text>
        </div>
        <StatusBadge label={statusMeta.label} tone={statusMeta.tone} />
      </div>

      {/* Posting & Remaining Time */}
      <div style={{ display: "flex", alignItems: "center", flexWrap: "wrap", gap: 6, marginTop: 12 }}>
        <Tag
          icon={<ClockCircleOutlined />}
          style={{
            margin: 0,
            borderRadius: appTheme.radius.sm,
            background: "#F8FAFC",
            border: `1px solid ${appTheme.colors.border}`,
            color: appTheme.colors.textSecondary,
            fontSize: 12,
          }}
        >
          {postedText}
        </Tag>
        <Tag
          icon={<CalendarOutlined />}
          style={{
            margin: 0,
            borderRadius: appTheme.radius.sm,
            background: remainingTag.bg,
            border: `1px solid ${remainingTag.border}`,
            color: remainingTag.color,
            fontWeight: 600,
            fontSize: 12,
          }}
        >
          {remainingTag.label}
        </Tag>
        {job.deadline && (
          <Text type="secondary" style={{ fontSize: 11.5 }}>
            (Hạn: {formatJobDate(job.deadline)})
          </Text>
        )}
      </div>

      <Divider style={{ margin: "14px 0" }} />

      {/* Total + High Fit Highlight */}
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 10, gap: 8, flexWrap: "wrap" }}>
        <Space size={6}>
          <TeamOutlined style={{ color: appTheme.colors.primary }} />
          <Text strong style={{ fontSize: 14, color: appTheme.colors.textPrimary }}>
            Tổng ứng tuyển: <span className="tabular-nums">{stats.total}</span>
          </Text>
        </Space>
        <Tooltip title="Ứng viên đạt điểm AI từ 70 trở lên">
          <Tag
            icon={<FireOutlined />}
            style={{
              margin: 0,
              borderRadius: appTheme.radius.sm,
              background: stats.highFitCount > 0 ? "#F0FDF4" : "#F8FAFC",
              border: `1px solid ${stats.highFitCount > 0 ? "#BBF7D0" : appTheme.colors.border}`,
              color: stats.highFitCount > 0 ? "#047857" : appTheme.colors.textSecondary,
              fontWeight: 600,
              fontSize: 12,
            }}
          >
            Phù hợp cao (AI ≥ 70%): {stats.highFitCount}
          </Tag>
        </Tooltip>
      </div>

      {/* 5-Stage Status Breakdown */}
      <div
        style={{
          display: "grid",
          gridTemplateColumns: "repeat(5, 1fr)",
          gap: 6,
          background: appTheme.colors.surfaceMuted,
          borderRadius: appTheme.radius.md,
          padding: "10px 6px",
          border: `1px solid ${appTheme.colors.border}`,
          textAlign: "center",
          marginBottom: 16,
        }}
      >
        <div
          style={{
            background: stats.unreadCount > 0 ? "#FEF2F2" : "transparent",
            borderRadius: appTheme.radius.sm,
            padding: "2px 0",
          }}
        >
          <Text style={{ fontSize: 11, display: "block", color: stats.unreadCount > 0 ? "#B91C1C" : appTheme.colors.textSecondary }}>
            Chưa xem
          </Text>
          <Text strong className="tabular-nums" style={{ fontSize: 15, color: stats.unreadCount > 0 ? appTheme.colors.error : appTheme.colors.textPrimary }}>
            {stats.unreadCount}
          </Text>
        </div>
        <div>
          <Text style={{ fontSize: 11, display: "block", color: appTheme.colors.textSecondary }}>Đã xem</Text>
          <Text strong className="tabular-nums" style={{ fontSize: 15, color: appTheme.colors.primary }}>
            {stats.reviewedCount}
          </Text>
        </div>
        <div>
          <Text style={{ fontSize: 11, display: "block", color: appTheme.colors.textSecondary }}>Phỏng vấn</Text>
          <Text strong className="tabular-nums" style={{ fontSize: 15, color: appTheme.colors.warning }}>
            {stats.interviewCount}
          </Text>
        </div>
        <div>
          <Text style={{ fontSize: 11, display: "block", color: appTheme.colors.textSecondary }}>Offer</Text>
          <Text strong className="tabular-nums" style={{ fontSize: 15, color: appTheme.colors.success }}>
            {stats.offerCount}
          </Text>
        </div>
        <div>
          <Text style={{ fontSize: 11, display: "block", color: appTheme.colors.textSecondary }}>Từ chối</Text>
          <Text strong className="tabular-nums" style={{ fontSize: 15, color: appTheme.colors.textSecondary }}>
            {stats.rejectedCount}
          </Text>
        </div>
      </div>

      {/* Actions */}
      <div style={{ display: "flex", gap: 8, marginTop: "auto" }} onClick={(e) => e.stopPropagation()}>
        <Button
          type="primary"
          icon={<AiCoreIcon size={15} style={{ filter: "brightness(0) invert(1)" }} />}
          style={{
            flex: 1,
            borderRadius: appTheme.radius.sm,
            background: appTheme.colors.primary,
            borderColor: appTheme.colors.primary,
            fontWeight: 600,
          }}
          onClick={() => onOpenApplications(job.id)}
        >
          Quản lý ứng viên
        </Button>
        <Popconfirm
          title="Nhân bản tin tuyển dụng này?"
          description="Hệ thống sẽ tạo bản sao mới ở trạng thái Chờ duyệt với toàn bộ mô tả và tiêu chí AI."
          onConfirm={() => onClone(job.id)}
          okText="Nhân bản"
          cancelText="Hủy"
        >
          <Tooltip title="Nhân bản tin tuyển dụng">
            <Button
              icon={<CopyOutlined />}
              loading={cloning}
              style={{ borderRadius: appTheme.radius.sm }}
            >
              Nhân bản
            </Button>
          </Tooltip>
        </Popconfirm>
      </div>
    </Card>
  );
}
