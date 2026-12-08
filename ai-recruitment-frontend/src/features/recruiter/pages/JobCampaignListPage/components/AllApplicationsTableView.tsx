import { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  EyeOutlined,
  RedoOutlined,
  SearchOutlined,
  TrophyOutlined,
} from "@ant-design/icons";
import { Alert, Button, Card, Col, Input, Row, Select, Space, Table, Tag, Typography } from "antd";
import EmptyState from "../../../../../components/common/EmptyState";
import { appTheme } from "../../../../../constants/theme";
import { recruitmentService, type ApplicationDto } from "../../../services/recruitmentService";

const { Text } = Typography;

const STATUS_META: Record<string, { label: string; color: string }> = {
  Applied: { label: "Chưa xem", color: "gold" },
  Reviewing: { label: "Đang xem xét", color: "blue" },
  Interview: { label: "Phỏng vấn", color: "purple" },
  Offer: { label: "Đề nghị nhận việc", color: "cyan" },
  Hired: { label: "Đã tuyển", color: "green" },
  Rejected: { label: "Từ chối", color: "red" },
  Withdrawn: { label: "Ứng viên rút", color: "default" },
};

export function AllApplicationsTableView() {
  const navigate = useNavigate();
  const [applications, setApplications] = useState<ApplicationDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [searchText, setSearchText] = useState("");
  const [statusFilter, setStatusFilter] = useState<string | null>(null);
  const [minScoreFilter, setMinScoreFilter] = useState<number | null>(null);

  const fetchApplications = async () => {
    try {
      setLoading(true);
      setError(null);
      const data = await recruitmentService.getHrApplications(false);
      setApplications(Array.isArray(data) ? data : []);
    } catch (err: any) {
      setError(err?.response?.data?.message || "Không thể tải danh sách hồ sơ ứng tuyển.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void fetchApplications();
  }, []);

  const filtered = useMemo(() => {
    const q = searchText.trim().toLowerCase();
    return applications.filter((item) => {
      if (statusFilter && item.status !== statusFilter) return false;
      if (minScoreFilter !== null && (item.aiScore || 0) < minScoreFilter) return false;
      if (!q) return true;
      return (
        (item.candidateName || "").toLowerCase().includes(q) ||
        (item.email || "").toLowerCase().includes(q) ||
        (item.jobTitle || "").toLowerCase().includes(q)
      );
    });
  }, [applications, searchText, statusFilter, minScoreFilter]);

  const hasFilters = Boolean(searchText || statusFilter || minScoreFilter !== null);

  const columns = [
    {
      title: "Ứng viên",
      key: "candidate",
      render: (_: any, record: ApplicationDto) => (
        <div>
          <Text strong style={{ color: appTheme.colors.textPrimary, display: "block" }}>
            {record.candidateName || "Chưa rõ tên"}
          </Text>
          <Text type="secondary" style={{ fontSize: 12 }}>
            {record.email}
          </Text>
        </div>
      ),
    },
    {
      title: "Vị trí ứng tuyển",
      dataIndex: "jobTitle",
      key: "jobTitle",
      render: (val: string, record: ApplicationDto) => (
        <Button
          type="link"
          style={{ padding: 0, height: "auto", textAlign: "left" }}
          onClick={() => navigate(`/recruiter/applications/${record.jobId}`)}
        >
          {val || "Vị trí tuyển dụng"}
        </Button>
      ),
    },
    {
      title: "Điểm AI",
      dataIndex: "aiScore",
      key: "aiScore",
      width: 110,
      sorter: (a: ApplicationDto, b: ApplicationDto) => (a.aiScore || 0) - (b.aiScore || 0),
      render: (score: number) => {
        const val = Math.round(score || 0);
        const color = val >= 75 ? "green" : val >= 50 ? "blue" : "default";
        return (
          <Tag color={color} icon={<TrophyOutlined />} style={{ borderRadius: 8 }}>
            {val}%
          </Tag>
        );
      },
    },
    {
      title: "Trạng thái",
      dataIndex: "status",
      key: "status",
      width: 150,
      render: (status: string) => {
        const meta = STATUS_META[status] || { label: status, color: "default" };
        return (
          <Tag color={meta.color} style={{ borderRadius: 8 }}>
            {meta.label}
          </Tag>
        );
      },
    },
    {
      title: "Ngày nộp",
      dataIndex: "appliedAt",
      key: "appliedAt",
      width: 130,
      render: (value: string) =>
        value ? new Date(value).toLocaleDateString("vi-VN") : "Chưa rõ",
    },
    {
      title: "Thao tác",
      key: "actions",
      width: 130,
      render: (_: any, record: ApplicationDto) => (
        <Button
          size="small"
          type="primary"
          ghost
          icon={<EyeOutlined />}
          style={{ borderRadius: 8 }}
          onClick={() => navigate(`/recruiter/candidates/${record.id}`)}
        >
          Xem hồ sơ
        </Button>
      ),
    },
  ];

  return (
    <Space orientation="vertical" size="middle" style={{ width: "100%" }}>
      {error && (
        <Alert
          type="error"
          showIcon
          title="Không thể tải danh sách ứng viên"
          description={error}
          action={
            <Button size="small" onClick={() => void fetchApplications()}>
              Thử lại
            </Button>
          }
        />
      )}

      <Card
        style={{
          borderRadius: appTheme.radius.lg,
          border: `1px solid ${appTheme.colors.border}`,
          boxShadow: appTheme.shadow.card,
        }}
        styles={{ body: { padding: 20 } }}
      >
        <Row gutter={[12, 12]} align="middle" style={{ marginBottom: 16 }}>
          <Col xs={24} md={8}>
            <Input
              id="all-apps-search"
              placeholder="Tìm theo tên ứng viên, email, vị trí..."
              prefix={<SearchOutlined style={{ color: "#94A3B8" }} />}
              value={searchText}
              onChange={(e) => setSearchText(e.target.value)}
              allowClear
            />
          </Col>
          <Col xs={12} md={5}>
            <Select
              placeholder="Trạng thái hồ sơ"
              style={{ width: "100%" }}
              value={statusFilter}
              onChange={setStatusFilter}
              allowClear
              options={Object.entries(STATUS_META).map(([value, meta]) => ({
                value,
                label: meta.label,
              }))}
            />
          </Col>
          <Col xs={12} md={5}>
            <Select
              placeholder="Điểm AI tối thiểu"
              style={{ width: "100%" }}
              value={minScoreFilter}
              onChange={setMinScoreFilter}
              allowClear
              options={[
                { value: 50, label: "AI ≥ 50%" },
                { value: 70, label: "AI ≥ 70% (Phù hợp cao)" },
                { value: 85, label: "AI ≥ 85% (Xuất sắc)" },
              ]}
            />
          </Col>
          {hasFilters && (
            <Col xs={12} md={4}>
              <Button
                icon={<RedoOutlined />}
                onClick={() => {
                  setSearchText("");
                  setStatusFilter(null);
                  setMinScoreFilter(null);
                }}
              >
                Xóa lọc
              </Button>
            </Col>
          )}
        </Row>

        <Table
          scroll={{ x: "max-content" }}
          columns={columns}
          dataSource={filtered}
          rowKey="id"
          loading={loading}
          locale={{
            emptyText: (
              <EmptyState
                description={
                  hasFilters
                    ? "Không tìm thấy hồ sơ ứng viên phù hợp bộ lọc."
                    : "Chưa có hồ sơ ứng tuyển nào trong hệ thống."
                }
                hint={
                  hasFilters
                    ? "Thử xóa bớt điều kiện lọc để xem toàn bộ hồ sơ."
                    : "Khi ứng viên nộp CV vào các tin đang mở, hồ sơ sẽ hiển thị ngay tại đây."
                }
              />
            ),
          }}
          pagination={{
            pageSize: 10,
            showSizeChanger: true,
            showTotal: (total) => `Tổng cộng ${total} hồ sơ`,
          }}
          size="middle"
        />
      </Card>
    </Space>
  );
}
