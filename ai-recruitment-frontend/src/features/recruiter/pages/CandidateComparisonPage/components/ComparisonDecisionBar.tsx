import { useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  CalendarOutlined,
  CheckCircleOutlined,
  CloseCircleOutlined,
  EyeOutlined,
} from "@ant-design/icons";
import { Button, Card, Col, message, Popconfirm, Row, Space, Tag, Typography } from "antd";
import { appTheme } from "../../../../../constants/theme";
import type { CandidateRankingItem } from "../../../services/candidateComparisonService";
import { recruitmentService } from "../../../services/recruitmentService";

const { Text } = Typography;

interface ComparisonDecisionBarProps {
  candidates: CandidateRankingItem[];
}

export default function ComparisonDecisionBar({ candidates }: ComparisonDecisionBarProps) {
  const navigate = useNavigate();
  const [busyId, setBusyId] = useState<string | null>(null);
  const [updatedStatuses, setUpdatedStatuses] = useState<Record<string, string>>({});

  const handleQuickStatus = async (applicationId: string, candidateName: string, status: string, label: string) => {
    try {
      setBusyId(`${applicationId}:${status}`);
      await recruitmentService.updateApplicationStatus(applicationId, status);
      setUpdatedStatuses((prev) => ({ ...prev, [applicationId]: status }));
      message.success(`Đã chuyển hồ sơ "${candidateName}" sang trạng thái ${label}.`);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể cập nhật trạng thái hồ sơ.");
    } finally {
      setBusyId(null);
    }
  };

  return (
    <Card
      title="Ra quyết định nhanh sau khi so sánh"
      style={{
        background: appTheme.colors.surface,
        border: `1px solid ${appTheme.colors.border}`,
        borderRadius: appTheme.radius.lg,
        boxShadow: appTheme.shadow.card,
      }}
      styles={{ body: { padding: appTheme.spacing.md } }}
    >
      <Row gutter={[16, 16]}>
        {candidates.map((candidate) => {
          const currentStatus = updatedStatuses[candidate.applicationId] || candidate.applicationStatus;
          return (
            <Col xs={24} md={12} lg={Math.max(6, Math.floor(24 / Math.max(candidates.length, 1)))} key={candidate.applicationId}>
              <div
                style={{
                  border: `1px solid ${appTheme.colors.border}`,
                  borderRadius: appTheme.radius.md,
                  padding: 16,
                  background: "#F8FAFC",
                }}
              >
                <div style={{ marginBottom: 12 }}>
                  <Text strong style={{ display: "block", fontSize: 15, color: appTheme.colors.textPrimary }}>
                    {candidate.candidateName}
                  </Text>
                  <Space size={6} style={{ marginTop: 4 }}>
                    <Tag color="blue" style={{ borderRadius: 8, margin: 0 }}>
                      AI: {Math.round(candidate.aiScore || 0)}%
                    </Tag>
                    <Tag style={{ borderRadius: 8, margin: 0 }}>{currentStatus}</Tag>
                  </Space>
                </div>

                <Space wrap size={8}>
                  <Button
                    size="small"
                    icon={<EyeOutlined />}
                    style={{ borderRadius: 8 }}
                    onClick={() => navigate(`/recruiter/candidates/${candidate.applicationId}`)}
                  >
                    Hồ sơ
                  </Button>
                  <Button
                    size="small"
                    type="primary"
                    ghost
                    icon={<CalendarOutlined />}
                    style={{ borderRadius: 8 }}
                    loading={busyId === `${candidate.applicationId}:Interview`}
                    onClick={() =>
                      void handleQuickStatus(candidate.applicationId, candidate.candidateName, "Interview", "Phỏng vấn")
                    }
                  >
                    Phỏng vấn
                  </Button>
                  <Button
                    size="small"
                    icon={<CheckCircleOutlined />}
                    style={{ borderRadius: 8, color: "#059669", borderColor: "#10B981" }}
                    loading={busyId === `${candidate.applicationId}:Offer`}
                    onClick={() =>
                      void handleQuickStatus(candidate.applicationId, candidate.candidateName, "Offer", "Đề nghị nhận việc")
                    }
                  >
                    Offer
                  </Button>
                  <Popconfirm
                    title="Chuyển hồ sơ sang Từ chối?"
                    okText="Xác nhận"
                    cancelText="Hủy"
                    onConfirm={() =>
                      void handleQuickStatus(candidate.applicationId, candidate.candidateName, "Rejected", "Từ chối")
                    }
                  >
                    <Button
                      size="small"
                      danger
                      icon={<CloseCircleOutlined />}
                      style={{ borderRadius: 8 }}
                      loading={busyId === `${candidate.applicationId}:Rejected`}
                    >
                      Từ chối
                    </Button>
                  </Popconfirm>
                </Space>
              </div>
            </Col>
          );
        })}
      </Row>
    </Card>
  );
}
