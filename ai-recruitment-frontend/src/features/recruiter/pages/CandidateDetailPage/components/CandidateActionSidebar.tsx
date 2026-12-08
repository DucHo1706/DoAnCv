import {
  CalendarOutlined,
  CheckOutlined,
  CloseCircleOutlined,
  HistoryOutlined,
  MailOutlined,
  ReloadOutlined,
  UserAddOutlined,
} from "@ant-design/icons";
import { Button, Card, Divider, Progress, Select, Space, Timeline, Typography } from "antd";
import dayjs from "dayjs";
import EmptyState from "../../../../../components/common/EmptyState";
import StatusBadge from "../../../../../components/common/StatusBadge";
import { appTheme } from "../../../../../constants/theme";
import type { ApplicationDto } from "../../../services/recruitmentService";

const { Text } = Typography;

const STATUS_LABELS: Record<string, string> = {
  Applied: "Mới nộp",
  Reviewing: "Đang xem xét",
  Shortlisted: "Vào vòng tiếp",
  Interview: "Phỏng vấn",
  Offer: "Đề nghị nhận việc",
  Hired: "Đã tuyển",
  Rejected: "Đã từ chối",
  Withdrawn: "Đã rút đơn",
};

function formatStatusLabel(status?: string | null): string {
  if (!status) return "Không rõ";
  return STATUS_LABELS[status] || status;
}

function getTimelineColor(toStatus?: string): string {
  if (toStatus === "Hired" || toStatus === "Offer") return appTheme.colors.success;
  if (toStatus === "Interview") return appTheme.colors.warning;
  if (toStatus === "Rejected" || toStatus === "Withdrawn") return appTheme.colors.error;
  return appTheme.colors.primary;
}

type CandidateActionSidebarProps = {
  candidate: ApplicationDto;
  statusUpdating: boolean;
  retryingAi: boolean;
  savingTalentPool: boolean;
  savedToTalentPool: boolean;
  onStatusChange: (status: string) => void;
  onOpenSchedule: () => void;
  onOpenReject: () => void;
  onNavigateEmail: () => void;
  onRetryAi: () => void;
  onSaveTalentPool: () => void;
};

export function CandidateActionSidebar({
  candidate,
  statusUpdating,
  retryingAi,
  savingTalentPool,
  savedToTalentPool,
  onStatusChange,
  onOpenSchedule,
  onOpenReject,
  onNavigateEmail,
  onRetryAi,
  onSaveTalentPool,
}: CandidateActionSidebarProps) {
  const history = Array.isArray(candidate.statusHistory) ? candidate.statusHistory : [];

  const timelineItems = history.length > 0
    ? history.map((entry, idx) => {
        const fromLabel = entry.fromStatus ? formatStatusLabel(entry.fromStatus) : null;
        const toLabel = formatStatusLabel(entry.toStatus);
        const timeStr = entry.changedAtUtc ? dayjs(entry.changedAtUtc).format("DD/MM/YYYY HH:mm") : "";
        return {
          key: entry.id || `${idx}`,
          color: getTimelineColor(entry.toStatus),
          children: (
            <div>
              <Text strong style={{ fontSize: 13, color: appTheme.colors.textPrimary, display: "block" }}>
                {fromLabel ? `${fromLabel} → ${toLabel}` : toLabel}
              </Text>
              <Text type="secondary" style={{ fontSize: 12, display: "block" }}>
                {timeStr}
                {entry.changedByEmail ? ` · ${entry.changedByEmail}` : ""}
              </Text>
              {entry.source && (
                <Text type="secondary" style={{ fontSize: 11.5 }}>
                  Nguồn: {entry.source}
                </Text>
              )}
            </div>
          ),
        };
      })
    : candidate.appliedAt
      ? [
          {
            key: "applied-initial",
            color: appTheme.colors.primary,
            children: (
              <div>
                <Text strong style={{ fontSize: 13, color: appTheme.colors.textPrimary, display: "block" }}>
                  Ứng viên nộp hồ sơ
                </Text>
                <Text type="secondary" style={{ fontSize: 12 }}>
                  {dayjs(candidate.appliedAt).format("DD/MM/YYYY HH:mm")}
                </Text>
              </div>
            ),
          },
        ]
      : [];

  return (
    <Space direction="vertical" size={20} style={{ width: "100%" }}>
      {/* Quick Actions Card */}
      <Card
        title={
          <span style={{ fontFamily: appTheme.font.family, fontWeight: 700, fontSize: 16 }}>
            Thao tác tuyển dụng
          </span>
        }
        style={{
          borderRadius: appTheme.radius.lg,
          border: `1px solid ${appTheme.colors.border}`,
          background: appTheme.colors.surface,
          boxShadow: appTheme.shadow.card,
        }}
        styles={{ body: { padding: 20 } }}
      >
        <Space direction="vertical" size={12} style={{ width: "100%" }}>
          <div>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 }}>
              <Text type="secondary" style={{ fontSize: 12.5 }}>Trạng thái hiện tại</Text>
              <StatusBadge status={candidate.status || "Applied"} label={formatStatusLabel(candidate.status || "Applied")} />
            </div>
            <Select
              value={candidate.status || "Applied"}
              loading={statusUpdating}
              disabled={statusUpdating}
              style={{ width: "100%" }}
              onChange={onStatusChange}
              options={[
                { value: "Applied", label: "Mới nộp" },
                { value: "Reviewing", label: "Đang xem xét" },
                { value: "Interview", label: "Phỏng vấn" },
                { value: "Offer", label: "Đề nghị nhận việc" },
                { value: "Hired", label: "Đã tuyển" },
                { value: "Rejected", label: "Đã từ chối" },
              ]}
            />
          </div>

          <Button
            type="primary"
            block
            icon={<CalendarOutlined />}
            disabled={candidate.status === "Rejected"}
            onClick={onOpenSchedule}
            style={{ borderRadius: appTheme.radius.sm, fontWeight: 600 }}
          >
            {candidate.status === "Interview" ? "Cập nhật lịch phỏng vấn" : "Lên lịch phỏng vấn"}
          </Button>

          <Button
            block
            icon={<MailOutlined />}
            onClick={onNavigateEmail}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Gửi email ứng viên
          </Button>

          <Button
            block
            danger
            icon={<CloseCircleOutlined />}
            disabled={candidate.status === "Rejected"}
            onClick={onOpenReject}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Từ chối hồ sơ
          </Button>

          <Divider style={{ margin: "6px 0" }} />

          <Button
            block
            icon={<ReloadOutlined />}
            loading={retryingAi}
            onClick={onRetryAi}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Đánh giá AI lại
          </Button>

          <Button
            block
            icon={savedToTalentPool ? <CheckOutlined /> : <UserAddOutlined />}
            loading={savingTalentPool}
            onClick={onSaveTalentPool}
            style={{
              borderRadius: appTheme.radius.sm,
              color: savedToTalentPool ? appTheme.colors.success : appTheme.colors.primary,
              borderColor: savedToTalentPool ? appTheme.colors.success : appTheme.colors.primary,
            }}
          >
            {savedToTalentPool ? "Đã lưu vào Talent Pool" : "Lưu vào Talent Pool"}
          </Button>
        </Space>
      </Card>

      {/* Fit Score Circle */}
      <Card
        title={
          <span style={{ fontFamily: appTheme.font.family, fontWeight: 700, fontSize: 16 }}>
            Mức độ phù hợp
          </span>
        }
        style={{
          borderRadius: appTheme.radius.lg,
          border: `1px solid ${appTheme.colors.border}`,
          background: appTheme.colors.surface,
          boxShadow: appTheme.shadow.card,
          textAlign: "center",
        }}
        styles={{ body: { padding: 28 } }}
      >
        <Progress
          type="circle"
          percent={candidate.aiScore ?? 0}
          strokeColor={
            (candidate.aiScore ?? 0) >= 75
              ? appTheme.colors.success
              : (candidate.aiScore ?? 0) >= 50
                ? appTheme.colors.warning
                : appTheme.colors.error
          }
          strokeWidth={7}
          trailColor="#E2E8F0"
          format={(percent) => (
            <div style={{ fontFamily: appTheme.font.family, fontWeight: 800, fontSize: 24, color: appTheme.colors.textPrimary }}>
              {percent}
              <span style={{ fontSize: 12, color: appTheme.colors.textSecondary, fontWeight: 500 }}>/100</span>
            </div>
          )}
        />
      </Card>

      {/* Real Status History Timeline */}
      <Card
        title={
          <Space style={{ display: "inline-flex", alignItems: "center" }}>
            <HistoryOutlined style={{ color: appTheme.colors.primary }} />
            <span style={{ fontFamily: appTheme.font.family, fontWeight: 700, fontSize: 16 }}>
              Lịch sử xử lý hồ sơ
            </span>
          </Space>
        }
        style={{
          borderRadius: appTheme.radius.lg,
          border: `1px solid ${appTheme.colors.border}`,
          background: appTheme.colors.surface,
          boxShadow: appTheme.shadow.card,
        }}
        styles={{ body: { padding: 20 } }}
      >
        {timelineItems.length > 0 ? (
          <Timeline style={{ fontFamily: appTheme.font.family, marginTop: 6 }} items={timelineItems} />
        ) : (
          <EmptyState description="Chưa có lịch sử chuyển trạng thái" />
        )}
      </Card>
    </Space>
  );
}
