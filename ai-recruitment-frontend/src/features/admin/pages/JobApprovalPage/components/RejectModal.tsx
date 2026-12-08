import { Modal, Input, Space, Tag, Typography } from "antd";

const { Text } = Typography;

const PRESET_REJECT_REASONS = [
  "Mô tả công việc còn chung chung, chưa nêu rõ trách nhiệm chính.",
  "Thiếu thông tin mức lương hoặc chế độ phúc lợi cho ứng viên.",
  "Trọng số tiêu chí đánh giá AI chưa hợp lý với yêu cầu vị trí.",
  "Thông tin hạn nộp hoặc số lượng cần tuyển chưa phù hợp.",
];

interface RejectModalProps {
  target: any | null;
  reasonText: string;
  rejecting: boolean;
  onReasonChange: (val: string) => void;
  onConfirm: () => void;
  onCancel: () => void;
}

export function RejectModal({
  target,
  reasonText,
  rejecting,
  onReasonChange,
  onConfirm,
  onCancel,
}: RejectModalProps) {
  return (
    <Modal
      title="Từ chối tin tuyển dụng"
      open={target !== null}
      onCancel={onCancel}
      onOk={onConfirm}
      okText="Xác nhận từ chối"
      okButtonProps={{ danger: true, loading: rejecting }}
      cancelText="Hủy"
      width={540}
      destroyOnHidden
    >
      <Text type="secondary" style={{ display: "block", marginBottom: 10 }}>
        Vui lòng nhập hoặc chọn nhanh lý do từ chối tin <strong>{target?.title}</strong>. Nhà tuyển dụng sẽ nhận được thông báo kèm lý do này.
      </Text>
      <Space wrap size={[6, 6]} style={{ marginBottom: 12 }}>
        {PRESET_REJECT_REASONS.map((preset) => (
          <Tag
            key={preset}
            color={reasonText === preset ? "red" : "default"}
            style={{ cursor: "pointer", borderRadius: 8, margin: 0, padding: "2px 8px" }}
            onClick={() => onReasonChange(preset)}
          >
            {preset}
          </Tag>
        ))}
      </Space>
      <Input.TextArea
        rows={4}
        placeholder="Ví dụ: Mô tả công việc chưa rõ ràng, thiếu thông tin mức lương..."
        value={reasonText}
        onChange={(e) => onReasonChange(e.target.value)}
        maxLength={500}
        showCount
      />
    </Modal>
  );
}
