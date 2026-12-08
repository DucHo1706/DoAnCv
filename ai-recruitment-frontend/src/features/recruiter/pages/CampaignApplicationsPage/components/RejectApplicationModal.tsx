import { Alert, Input, Modal, Select, Space, Typography } from "antd";

const { Text } = Typography;

export const REJECT_REASON_OPTIONS = [
  { value: "Thiếu kinh nghiệm", label: "Thiếu kinh nghiệm" },
  { value: "Không phù hợp văn hóa", label: "Không phù hợp văn hóa" },
  { value: "Kỹ năng chưa phù hợp JD", label: "Kỹ năng chưa phù hợp JD" },
  { value: "Mức lương kỳ vọng chưa phù hợp", label: "Mức lương kỳ vọng chưa phù hợp" },
  { value: "Ứng viên không phản hồi", label: "Ứng viên không phản hồi" },
  { value: "Khác", label: "Khác" },
];

type RejectApplicationModalProps = {
  open: boolean;
  title?: string;
  candidateLabel: string;
  jobTitle?: string;
  reasonType?: string;
  note: string;
  submitting: boolean;
  onReasonChange: (value: string) => void;
  onNoteChange: (value: string) => void;
  onConfirm: () => void;
  onCancel: () => void;
};

export function RejectApplicationModal({
  open,
  title = "Xác nhận từ chối & Ghi chú",
  candidateLabel,
  jobTitle,
  reasonType,
  note,
  submitting,
  onReasonChange,
  onNoteChange,
  onConfirm,
  onCancel,
}: RejectApplicationModalProps) {
  return (
    <Modal
      title={title}
      open={open}
      onOk={onConfirm}
      onCancel={onCancel}
      okText="Xác nhận từ chối"
      cancelText="Hủy"
      okButtonProps={{ danger: true }}
      confirmLoading={submitting}
      destroyOnClose
    >
      <Space direction="vertical" style={{ width: "100%" }} size="middle">
        <div>
          <Text strong>Ứng viên</Text>
          <div style={{ marginTop: 4 }}>{candidateLabel}</div>
        </div>

        {jobTitle && (
          <div>
            <Text strong>Vị trí ứng tuyển</Text>
            <div style={{ marginTop: 4 }}>{jobTitle}</div>
          </div>
        )}

        <div>
          <Text strong>
            Lý do từ chối <span style={{ color: "#EF4444" }}>*</span>
          </Text>
          <Select
            placeholder="Chọn lý do từ chối"
            value={reasonType}
            onChange={onReasonChange}
            options={REJECT_REASON_OPTIONS}
            style={{ width: "100%", marginTop: 8 }}
          />
        </div>

        <div>
          <Text strong>Ghi chú thêm</Text>
          <Input.TextArea
            placeholder="Nhập ghi chú để lưu vào kho ứng viên..."
            value={note}
            onChange={(e) => onNoteChange(e.target.value)}
            rows={4}
            style={{ marginTop: 8 }}
          />
        </div>

        <Alert
          type="info"
          showIcon
          message="Sau khi xác nhận, hồ sơ sẽ chuyển sang trạng thái Đã từ chối và lịch sử sẽ được ghi nhận."
        />
      </Space>
    </Modal>
  );
}
