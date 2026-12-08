import { Tag } from "antd";
import { appTheme } from "../../constants/theme";

export type SemanticTone = "success" | "warning" | "error" | "info" | "neutral";

type StatusMeta = {
  label: string;
  tone: SemanticTone;
};

const TONE_STYLES: Record<SemanticTone, { color: string; bg: string; border: string }> = {
  success: { color: "#047857", bg: "#F0FDF4", border: "#BBF7D0" },
  warning: { color: "#B45309", bg: "#FFFBEB", border: "#FDE68A" },
  error: { color: "#B91C1C", bg: "#FEF2F2", border: "#FECACA" },
  info: { color: "#1D4ED8", bg: "#EFF6FF", border: "#BFDBFE" },
  neutral: { color: "#475569", bg: "#F8FAFC", border: "#E2E8F0" },
};

const STATUS_MAP: Record<string, StatusMeta> = {
  // Job statuses
  published: { label: "Đang tuyển", tone: "success" },
  approved: { label: "Đã duyệt", tone: "success" },
  pending: { label: "Chờ duyệt", tone: "warning" },
  draft: { label: "Bản nháp", tone: "neutral" },
  closed: { label: "Đã đóng", tone: "neutral" },
  archived: { label: "Đã lưu trữ", tone: "neutral" },
  expired: { label: "Hết hạn", tone: "warning" },
  rejected: { label: "Từ chối", tone: "error" },

  // Application statuses
  applied: { label: "Mới nộp", tone: "info" },
  processing: { label: "AI đang chấm", tone: "info" },
  screening: { label: "Đang sàng lọc", tone: "info" },
  shortlisted: { label: "Vào vòng tiếp", tone: "success" },
  interview: { label: "Phỏng vấn", tone: "warning" },
  offered: { label: "Đã gửi Offer", tone: "success" },
  hired: { label: "Đã tuyển", tone: "success" },
  withdrawn: { label: "Đã rút đơn", tone: "neutral" },

  // Account statuses
  active: { label: "Hoạt động", tone: "success" },
  inactive: { label: "Ngừng hoạt động", tone: "neutral" },
  locked: { label: "Đã khóa", tone: "error" },
};

type StatusBadgeProps = {
  status?: string | null;
  label?: string;
  tone?: SemanticTone;
};

export function StatusBadge({ status, label, tone }: StatusBadgeProps) {
  const key = (status ?? "").trim().toLowerCase();
  const matched = STATUS_MAP[key];
  const resolvedLabel = label ?? matched?.label ?? (status || "Không rõ");
  const resolvedTone = tone ?? matched?.tone ?? "neutral";
  const palette = TONE_STYLES[resolvedTone];

  return (
    <Tag
      style={{
        margin: 0,
        borderRadius: appTheme.radius.sm,
        color: palette.color,
        background: palette.bg,
        border: `1px solid ${palette.border}`,
        fontWeight: 600,
        fontSize: 12,
        padding: "1px 8px",
        lineHeight: "20px",
      }}
    >
      {resolvedLabel}
    </Tag>
  );
}

export default StatusBadge;
