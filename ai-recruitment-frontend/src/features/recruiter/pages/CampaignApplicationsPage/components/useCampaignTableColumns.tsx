import {
  CalendarOutlined,
  EyeOutlined,
  MailOutlined,
  TrophyOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { Button, Select, Space, Tag, Tooltip, Typography } from "antd";
import type { TableProps } from "antd";
import AiCoreIcon from "../../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../../constants/theme";
import type { ApplicationDto } from "../../../services/recruitmentService";
import type { CandidateRankingSortType } from "../../../services/candidateComparisonService";

const { Text } = Typography;

function renderAiDataStatusTag(application: ApplicationDto) {
  let color = "default";
  let label = "";

  if (application.aiDataStatus === "partial") {
    color = "gold";
    label = "AI chưa đầy đủ";
  } else if (application.aiDataStatus === "missing") {
    label = "Chưa phân tích AI";
  } else if (application.aiDataStatus === "error") {
    color = "red";
    label = "AI xử lý lỗi";
  } else if (application.aiDataStatus === "invalid") {
    color = "orange";
    label = "Dữ liệu AI không hợp lệ";
  }

  if (label.length === 0) return null;

  return (
    <Tooltip title={application.aiDataMessage || label}>
      <Tag color={color} style={{ borderRadius: appTheme.radius.sm }}>{label}</Tag>
    </Tooltip>
  );
}

type BuildColumnsParams = {
  jobId?: string;
  selectedSortType: CandidateRankingSortType;
  selectedCriterion: string | null;
  onStatusChange: (record: ApplicationDto, newStatus: string) => void;
  onViewDetail: (record: ApplicationDto) => void;
  onOpenScheduleModal: (record: ApplicationDto) => void;
  onNavigateEmail: (applicationId: string) => void;
  onNavigateDetail: (applicationId: string) => void;
};

export function buildCampaignTableColumns({
  jobId,
  selectedSortType,
  selectedCriterion,
  onStatusChange,
  onViewDetail,
  onOpenScheduleModal,
  onNavigateEmail,
  onNavigateDetail,
}: BuildColumnsParams): NonNullable<TableProps<ApplicationDto>["columns"]> {
  const columns: NonNullable<TableProps<ApplicationDto>["columns"]> = [
    {
      title: "Ứng viên",
      dataIndex: "candidateName",
      key: "candidateName",
      width: 220,
      render: (text: string, record: ApplicationDto) => (
        <div style={{ maxWidth: 200 }}>
          <Text strong ellipsis style={{ display: "block", color: appTheme.colors.textPrimary }}>
            {text}
          </Text>
          <Text type="secondary" style={{ fontSize: 12 }} ellipsis>
            {record.email}
          </Text>
        </div>
      ),
    },
    {
      title: "Vị trí ứng tuyển",
      dataIndex: "jobTitle",
      key: "jobTitle",
      width: 260,
      render: (text: string) => (
        <Tag
          color="blue"
          style={{
            maxWidth: 240,
            overflow: "hidden",
            textOverflow: "ellipsis",
            whiteSpace: "nowrap",
            borderRadius: appTheme.radius.sm,
            fontWeight: 500,
          }}
        >
          {text}
        </Tag>
      ),
    },
    {
      title: "Điểm AI Đánh giá",
      dataIndex: "aiScore",
      key: "aiScore",
      width: 170,
      sorter: (a: ApplicationDto, b: ApplicationDto) => {
        if (a.aiScore == null) return -1;
        if (b.aiScore == null) return 1;
        return a.aiScore - b.aiScore;
      },
      render: (score: number | null, record: ApplicationDto) => {
        let scoreBadge = <Tag style={{ borderRadius: appTheme.radius.sm }}>Chưa có điểm AI</Tag>;

        if (score != null) {
          const isOpt =
            score >= 75
              ? { bg: "#F0FDF4", border: "#BBF7D0", color: appTheme.colors.success }
              : score >= 50
                ? { bg: "#FFFBEB", border: "#FDE68A", color: appTheme.colors.warning }
                : { bg: "#FEF2F2", border: "#FECACA", color: appTheme.colors.error };

          scoreBadge = (
            <span
              className="ai-score-badge tabular-nums"
              style={{
                padding: "4px 8px",
                borderRadius: appTheme.radius.sm,
                fontSize: 13,
                fontWeight: 700,
                backgroundColor: isOpt.bg,
                border: `1px solid ${isOpt.border}`,
                color: isOpt.color,
                display: "inline-flex",
                alignItems: "center",
              }}
            >
              <AiCoreIcon size={14} style={{ marginRight: 4 }} />
              {score}/100
            </span>
          );
        }

        return (
          <Space direction="vertical" size={4}>
            {scoreBadge}
            {renderAiDataStatusTag(record)}
          </Space>
        );
      },
    },
    {
      title: "Trạng thái",
      dataIndex: "status",
      key: "status",
      width: 200,
      render: (status: string, record: ApplicationDto) => (
        <Select
          value={status || "Applied"}
          style={{ width: 170 }}
          onChange={(newStatus) => onStatusChange(record, newStatus)}
          options={[
            { value: "Applied", label: "Mới nộp" },
            { value: "Reviewing", label: "Đang xem xét" },
            { value: "Shortlisted", label: "Vào vòng tiếp" },
            { value: "Interview", label: "Phỏng vấn" },
            { value: "Offer", label: "Đề nghị nhận việc" },
            { value: "Rejected", label: "Đã từ chối" },
          ]}
        />
      ),
    },
    {
      title: "Thao tác",
      key: "action",
      width: 470,
      align: "center" as const,
      render: (_: unknown, record: ApplicationDto) => (
        <Space size="small" wrap={false}>
          <Button icon={<EyeOutlined />} onClick={() => onViewDetail(record)} style={{ borderRadius: appTheme.radius.sm }}>
            Xem nhanh AI
          </Button>
          <Button icon={<MailOutlined />} onClick={() => onNavigateEmail(record.id)} style={{ borderRadius: appTheme.radius.sm }}>
            Email
          </Button>
          <Button
            icon={<CalendarOutlined />}
            disabled={record.status === "Rejected"}
            onClick={() => onOpenScheduleModal(record)}
            style={{ borderRadius: appTheme.radius.sm, color: appTheme.colors.primary, borderColor: appTheme.colors.primary }}
          >
            {record.status === "Interview" ? "Sửa lịch" : "Tạo lịch"}
          </Button>
          <Button
            type="primary"
            icon={<UserOutlined />}
            onClick={() => onNavigateDetail(record.id)}
            style={{ borderRadius: appTheme.radius.sm }}
          >
            Hồ sơ chi tiết
          </Button>
        </Space>
      ),
    },
  ];

  if (jobId != null) {
    columns.unshift({
      title: "Hạng",
      key: "rank",
      width: 110,
      render: (_: unknown, record: ApplicationDto) => {
        const rank = selectedSortType === "criterion" ? record.selectedCriterionRank : record.overallRank;
        if (rank == null) return <Tag style={{ borderRadius: appTheme.radius.sm }}>Chưa xếp hạng</Tag>;
        if (rank === 1) return <Tag color="gold" style={{ borderRadius: appTheme.radius.sm }}><TrophyOutlined /> Hạng 1</Tag>;
        if (rank === 2) return <Tag color="default" style={{ borderRadius: appTheme.radius.sm }}>Hạng 2</Tag>;
        if (rank === 3) return <Tag color="orange" style={{ borderRadius: appTheme.radius.sm }}>Hạng 3</Tag>;
        return <Tag style={{ borderRadius: appTheme.radius.sm }}>#{rank}</Tag>;
      },
    });

    if (selectedSortType === "criterion" && selectedCriterion != null) {
      columns.splice(4, 0, {
        title: selectedCriterion,
        key: "selectedCriterionScore",
        width: 160,
        render: (_: unknown, record: ApplicationDto) => {
          const criterionResult = record.criteriaResults?.find(
            (c: any) => (c.criterionName || c.criterion_name || "").toLowerCase() === selectedCriterion.toLowerCase(),
          );
          const maxScore = criterionResult?.maxScore ?? criterionResult?.max_score ?? 0;
          if (!criterionResult || criterionResult.score == null || criterionResult.hasData === false || maxScore <= 0) {
            return <Text type="secondary">Chưa có dữ liệu</Text>;
          }
          return <Tag color="blue" style={{ borderRadius: appTheme.radius.sm }}>{criterionResult.score}/{maxScore}</Tag>;
        },
      });
    }
  }

  return columns;
}
