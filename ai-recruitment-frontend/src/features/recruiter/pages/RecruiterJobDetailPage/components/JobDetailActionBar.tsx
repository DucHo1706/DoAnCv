import {
  ArrowLeftOutlined,
  CopyOutlined,
  EditOutlined,
  EyeInvisibleOutlined,
  EyeOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import { Button, Space } from "antd";

interface JobDetailActionBarProps {
  jobId?: string;
  lifecycleStatus: string;
  isExpired: boolean;
  actionLoading: boolean;
  onBack: () => void;
  onViewApplications: () => void;
  onEdit: () => void;
  onToggleStatus: () => void;
  onClone: () => void;
  onRepost: () => void;
}

export default function JobDetailActionBar({
  jobId,
  lifecycleStatus,
  isExpired,
  actionLoading,
  onBack,
  onViewApplications,
  onEdit,
  onToggleStatus,
  onClone,
  onRepost,
}: JobDetailActionBarProps) {
  const canToggleVisibility =
    lifecycleStatus === "Recruiting" ||
    lifecycleStatus === "Closed" ||
    lifecycleStatus === "Scheduled";

  return (
    <div
      style={{
        marginBottom: 16,
        display: "flex",
        alignItems: "center",
        justifyContent: "space-between",
        gap: 12,
        flexWrap: "wrap",
      }}
    >
      <Button
        icon={<ArrowLeftOutlined />}
        onClick={onBack}
        style={{ borderRadius: 8 }}
      >
        Quay lại danh sách
      </Button>
      <Space wrap size={8}>
        {jobId && (
          <Button
            icon={<TeamOutlined />}
            onClick={onViewApplications}
            style={{ borderRadius: 8 }}
          >
            Xem ứng viên
          </Button>
        )}
        {jobId && lifecycleStatus !== "Archived" && (
          <Button
            icon={<EditOutlined />}
            onClick={onEdit}
            style={{ borderRadius: 8 }}
          >
            Chỉnh sửa tin
          </Button>
        )}
        {jobId && canToggleVisibility && (
          <Button
            icon={lifecycleStatus === "Closed" ? <EyeOutlined /> : <EyeInvisibleOutlined />}
            loading={actionLoading}
            onClick={onToggleStatus}
            style={{ borderRadius: 8 }}
          >
            {lifecycleStatus === "Closed" ? "Mở lại tin" : "Tạm ẩn tin"}
          </Button>
        )}
        {jobId && (
          <Button
            icon={<CopyOutlined />}
            loading={actionLoading}
            onClick={onClone}
            style={{ borderRadius: 8 }}
          >
            Nhân bản tin
          </Button>
        )}
        {isExpired && jobId && (
          <Button
            type="primary"
            icon={<CopyOutlined />}
            onClick={onRepost}
            style={{ borderRadius: 8 }}
          >
            Đăng lại tin này
          </Button>
        )}
      </Space>
    </div>
  );
}
