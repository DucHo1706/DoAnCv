import { useEffect, useState } from "react";
import {
  CheckCircleOutlined,
  CloseCircleOutlined,
  NotificationOutlined,
  ReloadOutlined,
  SyncOutlined,
} from "@ant-design/icons";
import {
  Button,
  Card,
  Divider,
  Form,
  Input,
  message,
  Select,
  Space,
  Tag,
  Typography,
} from "antd";
import { appTheme } from "../../../../../constants/theme";
import {
  systemSettingsService,
  type SystemHealthStatus,
} from "../../../services/systemSettingsService";

const { Text } = Typography;

export function SystemHealthAndBroadcastPanel() {
  const [health, setHealth] = useState<SystemHealthStatus | null>(null);
  const [loadingHealth, setLoadingHealth] = useState(false);
  const [retryingAi, setRetryingAi] = useState(false);
  const [mlStatus, setMlStatus] = useState<any>(null);
  const [trainingMl, setTrainingMl] = useState(false);
  const [sendingBroadcast, setSendingBroadcast] = useState(false);
  const [broadcastForm] = Form.useForm();

  const fetchHealth = async () => {
    try {
      setLoadingHealth(true);
      const [data, ml] = await Promise.all([
        systemSettingsService.getHealth(),
        systemSettingsService.getMlStatus().catch(() => null),
      ]);
      setHealth(data);
      setMlStatus(ml);
    } catch {
      setHealth(null);
    } finally {
      setLoadingHealth(false);
    }
  };

  const handleTrainMlModel = async () => {
    try {
      setTrainingMl(true);
      const res = await systemSettingsService.trainHireModel();
      if (res?.is_success) {
        message.success(res.message || "Huấn luyện mô hình AI thành công!");
      } else {
        message.info(res?.message || "Chưa đủ dữ liệu gán nhãn từ HR để huấn luyện.");
      }
      await fetchHealth();
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể huấn luyện mô hình AI lúc này.");
    } finally {
      setTrainingMl(false);
    }
  };

  useEffect(() => {
    void fetchHealth();
  }, []);

  const handleRetryFailedAi = async () => {
    try {
      setRetryingAi(true);
      const res = await systemSettingsService.retryFailedAi();
      message.success(res.message);
      await fetchHealth();
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể kích hoạt chạy lại hàng đợi AI.");
    } finally {
      setRetryingAi(false);
    }
  };

  const handleBroadcast = async (values: { targetRole: string; title: string; message: string }) => {
    try {
      setSendingBroadcast(true);
      const res = await systemSettingsService.broadcast(values);
      message.success(res.message);
      broadcastForm.resetFields(["title", "message"]);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể gửi thông báo hệ thống.");
    } finally {
      setSendingBroadcast(false);
    }
  };

  return (
    <Space orientation="vertical" size={16} style={{ width: "100%", marginTop: 16 }}>
      <Card
        title="Sức khỏe hệ thống & Hàng đợi AI"
        variant="borderless"
        style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}` }}
        extra={
          <Button
            size="small"
            icon={<ReloadOutlined />}
            loading={loadingHealth}
            onClick={() => void fetchHealth()}
          >
            Kiểm tra
          </Button>
        }
      >
        <Space orientation="vertical" size={10} style={{ width: "100%" }}>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <Text strong>Cơ sở dữ liệu SQL Server</Text>
            <Tag
              color={health?.database.healthy ? "success" : "error"}
              icon={health?.database.healthy ? <CheckCircleOutlined /> : <CloseCircleOutlined />}
              style={{ borderRadius: 8, margin: 0 }}
            >
              {health?.database.healthy ? "Ổn định" : "Chưa kiểm tra"}
            </Tag>
          </div>
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <Text strong>Python AI Service</Text>
            <Tag
              color={health?.pythonAi.healthy ? "success" : "warning"}
              icon={health?.pythonAi.healthy ? <CheckCircleOutlined /> : <CloseCircleOutlined />}
              style={{ borderRadius: 8, margin: 0 }}
            >
              {health?.pythonAi.healthy ? "Đang hoạt động" : "Ngoại tuyến"}
            </Tag>
          </div>
          <Divider style={{ margin: "8px 0" }} />
          <div style={{ display: "flex", justifyContent: "space-between", fontSize: 13 }}>
            <Text type="secondary">Đã chấm AI / Tổng hồ sơ:</Text>
            <Text strong>
              {health?.aiQueue.evaluatedCount ?? 0} / {health?.aiQueue.totalApplications ?? 0}
            </Text>
          </div>
          <div style={{ display: "flex", justifyContent: "space-between", fontSize: 13 }}>
            <Text type="secondary">Hồ sơ chờ / lỗi AI:</Text>
            <Text strong style={{ color: (health?.aiQueue.failedOrMissingCount ?? 0) > 0 ? "#EF4444" : "#10B981" }}>
              {health?.aiQueue.failedOrMissingCount ?? 0}
            </Text>
          </div>
          <Button
            block
            icon={<SyncOutlined />}
            loading={retryingAi}
            onClick={() => void handleRetryFailedAi()}
            style={{ borderRadius: 8, marginTop: 4 }}
          >
            Chạy lại hồ sơ AI bị lỗi / chưa chấm
          </Button>
          <Divider style={{ margin: "10px 0" }} />
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", fontSize: 13 }}>
            <Text strong>Mô hình ML dự đoán đậu:</Text>
            <Tag
              color={mlStatus?.hire_probability_model?.model_status === "trained" ? "success" : "default"}
              style={{ borderRadius: 8, margin: 0 }}
            >
              {mlStatus?.hire_probability_model?.model_status === "trained"
                ? `Đã train (AUC ${mlStatus.hire_probability_model?.metrics?.roc_auc ?? "—"})`
                : "Chưa huấn luyện"}
            </Tag>
          </div>
          <Button
            block
            type="primary"
            ghost
            loading={trainingMl}
            onClick={() => void handleTrainMlModel()}
            style={{ borderRadius: 8 }}
          >
            Huấn luyện mô hình AI từ dữ liệu HR
          </Button>
        </Space>
      </Card>

      <Card
        title={
          <Space size={8}>
            <NotificationOutlined style={{ color: appTheme.colors.primary }} />
            <span>Gửi thông báo toàn hệ thống</span>
          </Space>
        }
        variant="borderless"
        style={{ borderRadius: appTheme.radius.lg, border: `1px solid ${appTheme.colors.border}` }}
      >
        <Form
          form={broadcastForm}
          layout="vertical"
          initialValues={{ targetRole: "All" }}
          onFinish={(vals) => void handleBroadcast(vals)}
        >
          <Form.Item label="Đối tượng nhận" name="targetRole" rules={[{ required: true }]}>
            <Select
              options={[
                { value: "All", label: "Tất cả người dùng đang hoạt động" },
                { value: "Recruiter", label: "Chỉ Nhà tuyển dụng (HR)" },
                { value: "Candidate", label: "Chỉ Ứng viên" },
              ]}
            />
          </Form.Item>
          <Form.Item
            label="Tiêu đề thông báo"
            name="title"
            rules={[{ required: true, message: "Vui lòng nhập tiêu đề thông báo" }]}
          >
            <Input placeholder="Ví dụ: Cập nhật chính sách duyệt tin tuyển dụng..." maxLength={120} />
          </Form.Item>
          <Form.Item
            label="Nội dung"
            name="message"
            rules={[{ required: true, message: "Vui lòng nhập nội dung thông báo" }]}
          >
            <Input.TextArea rows={3} placeholder="Nhập nội dung thông báo gửi tới người dùng..." maxLength={500} />
          </Form.Item>
          <Button
            type="primary"
            htmlType="submit"
            block
            icon={<NotificationOutlined />}
            loading={sendingBroadcast}
            style={{ borderRadius: 8 }}
          >
            Phát thông báo ngay
          </Button>
        </Form>
      </Card>
    </Space>
  );
}
