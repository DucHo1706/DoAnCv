import { Alert, Button, Card, Divider, Radio, Select, Space, Tag, Typography, Upload } from "antd";
import {
  ArrowRightOutlined,
  CloseOutlined,
  ExperimentOutlined,
  InboxOutlined,
  LoginOutlined,
  UserAddOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import type { CvBuilderDocumentSummary } from "../services/cvBuilderService";
import type { PublishedJobItem } from "./StandaloneJobSelectorCard";
import { AiCoreIcon } from "../../../components/common/AiCoreIcon";
import { appTheme } from "../../../constants/theme";

const { Title, Text, Paragraph } = Typography;
const { Dragger } = Upload;

interface StandaloneCvUploadCardProps {
  selectedJob: PublishedJobItem | null;
  isAuthenticated: boolean;
  isCandidate: boolean;
  source: "stored" | "builder" | "upload";
  savedCvs: Array<{ id: string; name: string; isDefault: boolean }>;
  builderDocuments: CvBuilderDocumentSummary[];
  savedCvId?: string;
  builderDocumentId?: string;
  file: File | null;
  formError: string | null;
  analyzing: boolean;
  onSourceChange: (value: "stored" | "builder" | "upload") => void;
  onSavedCvChange: (value: string) => void;
  onBuilderDocChange: (value: string) => void;
  onBeforeUpload: (file: any) => boolean | string;
  onRemoveFile: () => void;
  onAnalyze: () => void;
}

export function StandaloneCvUploadCard({
  selectedJob,
  isAuthenticated,
  isCandidate,
  source,
  savedCvs,
  builderDocuments,
  savedCvId,
  builderDocumentId,
  file,
  formError,
  analyzing,
  onSourceChange,
  onSavedCvChange,
  onBuilderDocChange,
  onBeforeUpload,
  onRemoveFile,
  onAnalyze,
}: StandaloneCvUploadCardProps) {
  const loginUrl = `/login?redirect=${encodeURIComponent("/candidate/cv-analysis")}`;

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
          <Tag color="green" style={{ margin: 0, borderRadius: appTheme.radius.sm }}>
            Bước 2
          </Tag>
          <span style={{ fontWeight: 700, color: appTheme.colors.textPrimary }}>
            Tải CV & Chạy phân tích AI
          </span>
        </Space>
      }
    >
      {selectedJob ? (
        <div
          style={{
            padding: 14,
            borderRadius: appTheme.radius.md,
            background: appTheme.colors.surfaceMuted,
            border: `1px solid ${appTheme.colors.border}`,
            marginBottom: 16,
          }}
        >
          <div style={{ display: "flex", justifyContent: "space-between", gap: 8 }}>
            <div>
              <Text type="secondary" style={{ fontSize: 12, display: "block" }}>
                Vị trí đang chọn
              </Text>
              <Text strong style={{ fontSize: 15, color: appTheme.colors.textPrimary }}>
                {selectedJob.title}
              </Text>
              <Text type="secondary" style={{ fontSize: 13, display: "block" }}>
                {selectedJob.company} · {selectedJob.location}
              </Text>
            </div>
            <Link to={`/jobs/${(selectedJob as any).slug || selectedJob.id}`} style={{ flexShrink: 0 }}>
              <Button size="small" type="link" style={{ padding: 0 }}>
                Xem JD <ArrowRightOutlined />
              </Button>
            </Link>
          </div>
        </div>
      ) : (
        <Alert
          type="warning"
          showIcon
          message="Chưa chọn vị trí tuyển dụng"
          description="Hãy chọn một tin tuyển dụng ở cột bên trái để AI đối chiếu đúng tiêu chí."
          style={{ marginBottom: 16, borderRadius: appTheme.radius.sm }}
        />
      )}

      {!isCandidate ? (
        <div
          style={{
            padding: 20,
            borderRadius: appTheme.radius.md,
            background: appTheme.colors.primarySoft,
            border: "1px solid #BFDBFE",
          }}
        >
          <Space align="start" size={12} style={{ marginBottom: 14 }}>
            <div
              style={{
                width: 38,
                height: 38,
                borderRadius: appTheme.radius.sm,
                background: appTheme.colors.surface,
                border: "1px solid #BFDBFE",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                flexShrink: 0,
              }}
            >
              <AiCoreIcon size={22} />
            </div>
            <div>
              <Title level={5} style={{ margin: 0, color: appTheme.colors.textPrimary }}>
                {isAuthenticated
                  ? "Tính năng dành cho tài khoản Ứng viên"
                  : "Đăng nhập tài khoản Ứng viên để phân tích CV"}
              </Title>
              <Paragraph
                style={{
                  margin: "6px 0 0",
                  fontSize: 13.5,
                  color: appTheme.colors.textSecondary,
                }}
              >
                {isAuthenticated
                  ? "Bạn đang đăng nhập bằng tài khoản quản trị hoặc nhà tuyển dụng. Hãy sử dụng tài khoản Ứng viên để tải CV và xem báo cáo phân tích AI."
                  : "Đăng nhập để tải tệp CV (PDF, DOCX, ảnh) hoặc chọn CV đã lưu và nhận báo cáo chấm điểm chi tiết từ AI."}
              </Paragraph>
            </div>
          </Space>

          <Space wrap size={10}>
            <Link to={loginUrl}>
              <Button type="primary" icon={<LoginOutlined />} size="large" style={{ fontWeight: 600 }}>
                Đăng nhập để phân tích CV
              </Button>
            </Link>
            {!isAuthenticated && (
              <Link to="/register">
                <Button icon={<UserAddOutlined />} size="large">
                  Đăng ký Ứng viên
                </Button>
              </Link>
            )}
          </Space>
        </div>
      ) : (
        <>
          {(savedCvs.length > 0 || builderDocuments.length > 0) && (
            <Radio.Group
              value={source}
              onChange={(e) => onSourceChange(e.target.value)}
              style={{ display: "flex", marginBottom: 16 }}
            >
              {savedCvs.length > 0 && (
                <Radio.Button value="stored" style={{ flex: 1, textAlign: "center" }}>
                  CV đã lưu
                </Radio.Button>
              )}
              {builderDocuments.length > 0 && (
                <Radio.Button value="builder" style={{ flex: 1, textAlign: "center" }}>
                  CV trực tuyến
                </Radio.Button>
              )}
              <Radio.Button value="upload" style={{ flex: 1, textAlign: "center" }}>
                Tải tệp mới
              </Radio.Button>
            </Radio.Group>
          )}

          {source === "stored" && savedCvs.length > 0 ? (
            <Select
              size="large"
              value={savedCvId}
              onChange={onSavedCvChange}
              style={{ width: "100%", marginBottom: 16 }}
              options={savedCvs.map((cv) => ({
                value: cv.id,
                label: `${cv.name}${cv.isDefault ? " · Mặc định" : ""}`,
              }))}
            />
          ) : source === "builder" && builderDocuments.length > 0 ? (
            <Select
              size="large"
              value={builderDocumentId}
              onChange={onBuilderDocChange}
              style={{ width: "100%", marginBottom: 16 }}
              options={builderDocuments.map((doc) => ({
                value: doc.id,
                label: `${doc.name}${doc.isDefault ? " · Mặc định" : ""}`,
              }))}
            />
          ) : (
            <Dragger
              accept=".pdf,.doc,.docx,.png,.jpg,.jpeg"
              beforeUpload={onBeforeUpload}
              fileList={
                file ? [{ uid: "1", name: file.name, status: "done" as const }] : []
              }
              onRemove={onRemoveFile}
              showUploadList={
                file ? { showRemoveIcon: true, removeIcon: <CloseOutlined /> } : false
              }
              style={{
                borderRadius: appTheme.radius.md,
                border: file
                  ? `2px solid ${appTheme.colors.primary}`
                  : `1px dashed ${appTheme.colors.border}`,
                background: file
                  ? appTheme.colors.primarySoft
                  : appTheme.colors.surfaceMuted,
                padding: "18px 12px",
              }}
            >
              <p style={{ margin: "0 0 8px", fontSize: 28, color: appTheme.colors.primary }}>
                <InboxOutlined />
              </p>
              <p
                className="ant-upload-text"
                style={{
                  fontSize: 14.5,
                  color: file ? appTheme.colors.primary : appTheme.colors.textPrimary,
                  fontWeight: 600,
                  margin: 0,
                }}
              >
                {file ? file.name : "Kéo thả hoặc bấm để chọn tệp CV"}
              </p>
              <p
                className="ant-upload-hint"
                style={{ color: appTheme.colors.textSecondary, marginTop: 6, marginBottom: 0 }}
              >
                Hỗ trợ PDF, DOC, DOCX, PNG, JPG, JPEG · Tối đa 10 MB
              </p>
            </Dragger>
          )}

          {formError && (
            <Alert
              type="error"
              showIcon
              message={formError}
              style={{ marginTop: 14, borderRadius: appTheme.radius.sm }}
            />
          )}

          <Divider style={{ margin: "18px 0" }} />

          <Button
            type="primary"
            size="large"
            block
            icon={<ExperimentOutlined />}
            loading={analyzing}
            disabled={
              !selectedJob ||
              (source === "stored"
                ? !savedCvId
                : source === "builder"
                ? !builderDocumentId
                : !file)
            }
            onClick={onAnalyze}
            style={{ height: 46, fontWeight: 600, borderRadius: appTheme.radius.md }}
          >
            Phân tích CV với AI
          </Button>
        </>
      )}
    </Card>
  );
}
