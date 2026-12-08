import { CalendarOutlined, ClockCircleOutlined, FireOutlined } from "@ant-design/icons";
import { Space, Tag, Tooltip, Typography } from "antd";
import { appTheme } from "../../../../../constants/theme";
import { formatJobDate } from "../../../../../utils/jobLifecycle";
import type { JobTableItem } from "../hooks/useJobManagement";

const { Text } = Typography;

export function JobTimeTrackingCell({ record }: { record: JobTableItem }) {
  const postedText = record.daysSincePosted === 0 ? "Đăng hôm nay" : `Đăng ${record.daysSincePosted} ngày trước`;
  const remainingTag = record.isExpired || (record.daysRemaining != null && record.daysRemaining < 0)
    ? { label: "Hết hạn", color: appTheme.colors.error, bg: "#FEF2F2", border: "#FECACA" }
    : record.daysRemaining == null
      ? { label: "Không giới hạn", color: appTheme.colors.textSecondary, bg: "#F8FAFC", border: appTheme.colors.border }
      : record.daysRemaining <= 3
        ? { label: `Còn ${record.daysRemaining} ngày`, color: "#B45309", bg: "#FFFBEB", border: "#FDE68A" }
        : { label: `Còn ${record.daysRemaining} ngày`, color: "#047857", bg: "#F0FDF4", border: "#BBF7D0" };

  return (
    <Space direction="vertical" size={4}>
      <Text type="secondary" style={{ fontSize: 12 }}>
        <ClockCircleOutlined style={{ marginRight: 4 }} />
        {postedText}
      </Text>
      <Space size={6} wrap>
        <Tag
          icon={<CalendarOutlined />}
          style={{
            margin: 0,
            borderRadius: appTheme.radius.sm,
            background: remainingTag.bg,
            border: `1px solid ${remainingTag.border}`,
            color: remainingTag.color,
            fontWeight: 600,
            fontSize: 11.5,
          }}
        >
          {remainingTag.label}
        </Tag>
        {record.deadline && (
          <Text type="secondary" style={{ fontSize: 11.5 }}>
            {formatJobDate(record.deadline)}
          </Text>
        )}
      </Space>
    </Space>
  );
}

export function JobApplicantBreakdownCell({ record }: { record: JobTableItem }) {
  return (
    <div style={{ display: "flex", flexDirection: "column", gap: 6 }}>
      <Space size={6} wrap>
        <Text strong className="tabular-nums" style={{ fontSize: 13, color: appTheme.colors.textPrimary }}>
          Tổng: {record.totalApplications}
        </Text>
        <Tooltip title="Ứng viên có điểm AI từ 70 trở lên">
          <Tag
            icon={<FireOutlined />}
            style={{
              margin: 0,
              borderRadius: appTheme.radius.sm,
              background: record.highFitCount > 0 ? "#F0FDF4" : "#F8FAFC",
              border: `1px solid ${record.highFitCount > 0 ? "#BBF7D0" : appTheme.colors.border}`,
              color: record.highFitCount > 0 ? "#047857" : appTheme.colors.textSecondary,
              fontWeight: 600,
              fontSize: 11.5,
            }}
          >
            AI ≥ 70%: {record.highFitCount}
          </Tag>
        </Tooltip>
      </Space>
      <Space size={[4, 4]} wrap>
        <Tag
          style={{
            margin: 0,
            borderRadius: appTheme.radius.sm,
            fontSize: 11,
            background: record.unreadCount > 0 ? "#FEF2F2" : "#F8FAFC",
            border: `1px solid ${record.unreadCount > 0 ? "#FECACA" : appTheme.colors.border}`,
            color: record.unreadCount > 0 ? "#B91C1C" : appTheme.colors.textSecondary,
            fontWeight: record.unreadCount > 0 ? 600 : 400,
          }}
        >
          Chưa xem: {record.unreadCount}
        </Tag>
        <Tag style={{ margin: 0, borderRadius: appTheme.radius.sm, fontSize: 11, background: "#EFF6FF", border: "1px solid #BFDBFE", color: "#1D4ED8" }}>
          Đã xem: {record.reviewedCount}
        </Tag>
        <Tag style={{ margin: 0, borderRadius: appTheme.radius.sm, fontSize: 11, background: "#FFFBEB", border: "1px solid #FDE68A", color: "#B45309" }}>
          PV: {record.interviewCount}
        </Tag>
        <Tag style={{ margin: 0, borderRadius: appTheme.radius.sm, fontSize: 11, background: "#F0FDF4", border: "1px solid #BBF7D0", color: "#047857" }}>
          Offer: {record.offerCount}
        </Tag>
        <Tag style={{ margin: 0, borderRadius: appTheme.radius.sm, fontSize: 11, background: "#F8FAFC", border: `1px solid ${appTheme.colors.border}`, color: appTheme.colors.textSecondary }}>
          Từ chối: {record.rejectedCount}
        </Tag>
      </Space>
    </div>
  );
}
