import { ArrowLeftOutlined, TeamOutlined } from "@ant-design/icons";
import { Alert, Button, Card, Skeleton, Space, Tabs, Tag, Typography } from "antd";
import { useNavigate } from "react-router-dom";
import EmptyState from "../../../../components/common/EmptyState";
import PageContainer from "../../../../components/common/PageContainer";
import { appTheme } from "../../../../constants/theme";
import CandidateOverviewTab from "./components/CandidateOverviewTab";
import ComparisonDecisionBar from "./components/ComparisonDecisionBar";
import CompetencyAnalysisTab from "./components/CompetencyAnalysisTab";
import CriteriaRankingTab from "./components/CriteriaRankingTab";
import { useCandidateComparison } from "./hooks/useCandidateComparison";

const { Text } = Typography;

function CandidateComparisonPage() {
  const navigate = useNavigate();
  const { comparisonData, loading, errorMessage } = useCandidateComparison();

  const backButton = (
    <Button
      icon={<ArrowLeftOutlined />}
      onClick={() => navigate("/recruiter/applications")}
    >
      Quay lại danh sách hồ sơ
    </Button>
  );

  return (
    <PageContainer
      title="So sánh ứng viên"
      extra={backButton}
    >
      {loading ? (
        <Space orientation="vertical" size="large" style={{ width: "100%" }}>
          <Card style={stateCardStyle} styles={{ body: { padding: appTheme.spacing.md } }}>
            <Skeleton active title={{ width: "35%" }} paragraph={{ rows: 1 }} />
          </Card>
          <Card style={stateCardStyle} styles={{ body: { padding: appTheme.spacing.lg } }}>
            <Skeleton active paragraph={{ rows: 8 }} />
          </Card>
        </Space>
      ) : null}

      {loading === false && errorMessage.length > 0 ? (
        <Card style={stateCardStyle}>
          <Alert
            showIcon
            type="error"
            title="Không thể mở trang so sánh"
            description={errorMessage}
          />
        </Card>
      ) : null}

      {loading === false && errorMessage.length === 0 && comparisonData != null ? (
        comparisonData.candidates.length >= 2 ? (
          <Space orientation="vertical" size="large" style={{ width: "100%" }}>
            <Card
              style={{
                background: appTheme.colors.surface,
                border: `1px solid ${appTheme.colors.border}`,
                borderRadius: appTheme.radius.lg,
                boxShadow: appTheme.shadow.card,
              }}
              styles={{ body: { padding: appTheme.spacing.md } }}
            >
              <Space wrap size="middle">
                <div>
                  <Text style={{ display: "block", color: appTheme.colors.textSecondary }}>
                    Công việc đang so sánh
                  </Text>
                  <Text strong style={{ color: appTheme.colors.textPrimary, fontSize: 16 }}>
                    {comparisonData.jobTitle || "Chưa có dữ liệu"}
                  </Text>
                </div>
                <Tag color="blue" icon={<TeamOutlined />}>
                  {comparisonData.candidates.length} ứng viên
                </Tag>
              </Space>
            </Card>

            <Card
              style={{
                background: appTheme.colors.surface,
                border: `1px solid ${appTheme.colors.border}`,
                borderRadius: appTheme.radius.lg,
                boxShadow: appTheme.shadow.card,
              }}
              styles={{ body: { padding: appTheme.spacing.lg } }}
            >
              <Tabs
                defaultActiveKey="overview"
                items={[
                  {
                    key: "overview",
                    label: "Tổng quan",
                    children: <CandidateOverviewTab candidates={comparisonData.candidates} />,
                  },
                  {
                    key: "competency",
                    label: "Phân tích năng lực",
                    children: <CompetencyAnalysisTab candidates={comparisonData.candidates} />,
                  },
                  {
                    key: "criteria-ranking",
                    label: "Xếp hạng theo tiêu chí",
                    children: (
                      <CriteriaRankingTab
                        availableCriteria={comparisonData.availableCriteria}
                        candidates={comparisonData.candidates}
                      />
                    ),
                  },
                ]}
              />
            </Card>

            <ComparisonDecisionBar candidates={comparisonData.candidates} />
          </Space>
        ) : (
          <Card style={stateCardStyle}>
            {comparisonData.candidates.length === 1 ? (
              <Alert
                showIcon
                type="warning"
                message="Chưa đủ ứng viên để so sánh"
                description="Cần ít nhất 2 ứng viên để thực hiện so sánh."
              />
            ) : (
              <EmptyState description="Không có dữ liệu ứng viên để so sánh." />
            )}
          </Card>
        )
      ) : null}
    </PageContainer>
  );
}

const stateCardStyle = {
  background: appTheme.colors.surface,
  border: `1px solid ${appTheme.colors.border}`,
  borderRadius: appTheme.radius.lg,
  boxShadow: appTheme.shadow.card,
};

export default CandidateComparisonPage;
