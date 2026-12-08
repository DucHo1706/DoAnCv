import { useCallback, useEffect, useMemo, useState } from "react";
import {
  Alert,
  Badge,
  Button,
  Col,
  Drawer,
  Form,
  Input,
  Modal,
  Popconfirm,
  Popover,
  Row,
  Segmented,
  Space,
  Switch,
  Table,
  Tag,
  Typography,
  message,
} from "antd";
import {
  CheckOutlined,
  DeleteOutlined,
  PlusOutlined,
  RadarChartOutlined,
  ReloadOutlined,
  StopOutlined,
  TagsOutlined,
} from "@ant-design/icons";
import dayjs from "dayjs";
import TableToolbar from "../../../../../components/common/TableToolbar";
import EmptyState from "../../../../../components/common/EmptyState";
import { StatusBadge } from "../../../../../components/common/StatusBadge";
import { appTheme } from "../../../../../constants/theme";
import {
  skillCatalogService,
  type DiscoveredSkillItem,
  type SkillDiscoveryQueueResponse,
  type SkillTaxonomyItem,
} from "../../../services/skillCatalogService";
import { getApiErrorMessage } from "./organizationUtils";

const { Text } = Typography;

export function SkillTaxonomyTab() {
  const [skills, setSkills] = useState<SkillTaxonomyItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [searchText, setSearchText] = useState("");
  const [statusFilter, setStatusFilter] = useState<"all" | "approved" | "pending">("all");

  const [createModalOpen, setCreateModalOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const [aliasPopoverId, setAliasPopoverId] = useState<number | null>(null);
  const [newAliasText, setNewAliasText] = useState("");
  const [addingAlias, setAddingAlias] = useState(false);

  const [queueDrawerOpen, setQueueDrawerOpen] = useState(false);
  const [queueData, setQueueData] = useState<SkillDiscoveryQueueResponse>({
    generatedAtUtc: null,
    totalCvTransactions: 0,
    pendingCount: 0,
    pending: [],
  });
  const [loadingQueue, setLoadingQueue] = useState(false);
  const [collectingQueue, setCollectingQueue] = useState(false);

  const fetchSkills = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const data = await skillCatalogService.getAllForAdmin();
      setSkills(data);
    } catch (err) {
      setLoadError(getApiErrorMessage(err, "Không thể tải danh sách từ điển kỹ năng."));
    } finally {
      setLoading(false);
    }
  }, []);

  const fetchDiscoveryQueue = useCallback(async () => {
    setLoadingQueue(true);
    try {
      const data = await skillCatalogService.getDiscoveryQueue();
      setQueueData(data);
    } catch {
      // Không chặn màn hình chính nếu chưa có file hàng chờ
    } finally {
      setLoadingQueue(false);
    }
  }, []);

  useEffect(() => {
    void fetchSkills();
    void fetchDiscoveryQueue();
  }, [fetchSkills, fetchDiscoveryQueue]);

  const approvedCount = useMemo(() => skills.filter((s) => s.isApproved).length, [skills]);
  const pendingCount = skills.length - approvedCount;

  const filteredSkills = useMemo(() => {
    const keyword = searchText.trim().toLowerCase();
    return skills.filter((item) => {
      if (statusFilter === "approved" && !item.isApproved) return false;
      if (statusFilter === "pending" && item.isApproved) return false;
      if (!keyword) return true;
      const nameMatch = item.name.toLowerCase().includes(keyword);
      const aliasMatch = item.aliases.some((a) => a.alias.toLowerCase().includes(keyword));
      return nameMatch || aliasMatch;
    });
  }, [skills, searchText, statusFilter]);

  const handleCreateSkill = async () => {
    try {
      const values = await form.validateFields();
      setSaving(true);
      const aliasList = String(values.aliasesText || "")
        .split(",")
        .map((s) => s.trim())
        .filter(Boolean);
      await skillCatalogService.createSkill({
        name: values.name.trim(),
        isApproved: values.isApproved ?? true,
        aliases: aliasList,
      });
      message.success("Đã thêm kỹ năng mới vào từ điển.");
      setCreateModalOpen(false);
      form.resetFields();
      void fetchSkills();
    } catch (err: any) {
      if (err?.errorFields) return;
      message.error(getApiErrorMessage(err, "Không thể thêm kỹ năng."));
    } finally {
      setSaving(false);
    }
  };

  const handleToggleApproval = async (skill: SkillTaxonomyItem) => {
    try {
      await skillCatalogService.updateApproval(skill.id, !skill.isApproved);
      message.success(
        !skill.isApproved
          ? `Đã duyệt kỹ năng "${skill.name}" vào từ điển chuẩn.`
          : `Đã chuyển "${skill.name}" về chờ duyệt.`
      );
      void fetchSkills();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể cập nhật trạng thái duyệt."));
    }
  };

  const handleDeleteSkill = async (skill: SkillTaxonomyItem) => {
    try {
      await skillCatalogService.deleteSkill(skill.id);
      message.success(`Đã xóa kỹ năng "${skill.name}".`);
      void fetchSkills();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể xóa kỹ năng."));
    }
  };

  const handleAddAlias = async (skillId: number) => {
    const cleaned = newAliasText.trim();
    if (!cleaned) {
      message.warning("Vui lòng nhập bí danh.");
      return;
    }
    setAddingAlias(true);
    try {
      await skillCatalogService.createAlias(skillId, cleaned);
      message.success(`Đã thêm bí danh "${cleaned}".`);
      setNewAliasText("");
      setAliasPopoverId(null);
      void fetchSkills();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể thêm bí danh."));
    } finally {
      setAddingAlias(false);
    }
  };

  const handleDeleteAlias = async (skillId: number, aliasId: number, aliasName: string) => {
    try {
      await skillCatalogService.deleteAlias(skillId, aliasId);
      message.success(`Đã xóa bí danh "${aliasName}".`);
      void fetchSkills();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể xóa bí danh."));
    }
  };

  const handleCollectQueue = async () => {
    setCollectingQueue(true);
    try {
      const res = await skillCatalogService.collectDiscoveryQueue();
      setQueueData(res.queue);
      message.success(res.message);
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể quét kỹ năng từ CV."));
    } finally {
      setCollectingQueue(false);
    }
  };

  const handleApproveDiscovered = async (item: DiscoveredSkillItem) => {
    try {
      await skillCatalogService.createSkill({ name: item.rawSkill, isApproved: true });
      message.success(`Đã duyệt "${item.rawSkill}" vào từ điển chuẩn.`);
      setQueueData((prev) => ({
        ...prev,
        pendingCount: Math.max(0, prev.pendingCount - 1),
        pending: prev.pending.filter((p) => p.rawSkill !== item.rawSkill),
      }));
      void fetchSkills();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Không thể duyệt kỹ năng đề xuất."));
    }
  };

  const columns = [
    {
      title: "Kỹ năng chuẩn",
      dataIndex: "name",
      key: "name",
      width: 220,
      render: (name: string) => (
        <Text strong style={{ color: appTheme.colors.textPrimary }}>
          {name}
        </Text>
      ),
    },
    {
      title: "Trạng thái",
      dataIndex: "isApproved",
      key: "isApproved",
      width: 140,
      render: (isApproved: boolean) => (
        <StatusBadge
          status={isApproved ? "Approved" : "Pending"}
          label={isApproved ? "Đã duyệt" : "Chờ duyệt"}
        />
      ),
    },
    {
      title: "Bí danh (Alias đồng nghĩa)",
      dataIndex: "aliases",
      key: "aliases",
      render: (aliases: SkillTaxonomyItem["aliases"], record: SkillTaxonomyItem) => (
        <Space size={[6, 6]} wrap>
          {aliases.map((alias) => (
            <Tag
              key={alias.id}
              closable
              onClose={(e) => {
                e.preventDefault();
                void handleDeleteAlias(record.id, alias.id, alias.alias);
              }}
              style={{
                margin: 0,
                borderRadius: appTheme.radius.sm,
                background: appTheme.colors.surfaceMuted,
                borderColor: appTheme.colors.border,
              }}
            >
              {alias.alias}
            </Tag>
          ))}
          {record.isApproved ? (
            <Popover
              trigger="click"
              open={aliasPopoverId === record.id}
              onOpenChange={(open) => {
                setAliasPopoverId(open ? record.id : null);
                setNewAliasText("");
              }}
              title="Thêm bí danh đồng nghĩa"
              content={
                <Space>
                  <Input
                    size="small"
                    placeholder="VD: ReactJS, React.js"
                    value={newAliasText}
                    onChange={(e) => setNewAliasText(e.target.value)}
                    onPressEnter={() => void handleAddAlias(record.id)}
                    style={{ width: 180 }}
                  />
                  <Button
                    type="primary"
                    size="small"
                    loading={addingAlias}
                    onClick={() => void handleAddAlias(record.id)}
                  >
                    Thêm
                  </Button>
                </Space>
              }
            >
              <Button type="dashed" size="small" icon={<PlusOutlined />} style={{ fontSize: 12 }}>
                Alias
              </Button>
            </Popover>
          ) : (
            aliases.length === 0 && (
              <Text type="secondary" style={{ fontSize: 12 }}>
                Duyệt kỹ năng để thêm bí danh
              </Text>
            )
          )}
        </Space>
      ),
    },
    {
      title: "Thao tác",
      key: "actions",
      width: 190,
      align: "right" as const,
      render: (_: unknown, record: SkillTaxonomyItem) => (
        <Space size={6}>
          <Button
            size="small"
            type={record.isApproved ? "default" : "primary"}
            icon={record.isApproved ? <StopOutlined /> : <CheckOutlined />}
            onClick={() => void handleToggleApproval(record)}
          >
            {record.isApproved ? "Gỡ duyệt" : "Duyệt"}
          </Button>
          <Popconfirm
            title={`Xóa kỹ năng "${record.name}"?`}
            description="Toàn bộ bí danh của kỹ năng này cũng sẽ bị xóa."
            okText="Xóa"
            cancelText="Hủy"
            okButtonProps={{ danger: true }}
            onConfirm={() => void handleDeleteSkill(record)}
          >
            <Button size="small" danger icon={<DeleteOutlined />} />
          </Popconfirm>
        </Space>
      ),
    },
  ];

  return (
    <div>
      {loadError && (
        <Alert
          type="error"
          showIcon
          message={loadError}
          action={
            <Button size="small" onClick={() => void fetchSkills()}>
              Thử lại
            </Button>
          }
          style={{ marginBottom: 16, borderRadius: appTheme.radius.sm }}
        />
      )}

      {/* Tóm tắt gọn 3 chỉ số */}
      <Row gutter={[12, 12]} style={{ marginBottom: 16 }}>
        <Col xs={24} sm={8}>
          <div className="saas-card" style={{ padding: "12px 16px", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <Text type="secondary" style={{ fontSize: 13 }}>Tổng kỹ năng</Text>
            <Text strong className="tabular-nums" style={{ fontSize: 18 }}>{skills.length}</Text>
          </div>
        </Col>
        <Col xs={24} sm={8}>
          <div className="saas-card" style={{ padding: "12px 16px", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <Text type="secondary" style={{ fontSize: 13 }}>Đã duyệt (AI đang dùng)</Text>
            <Text strong className="tabular-nums" style={{ fontSize: 18, color: appTheme.colors.success }}>{approvedCount}</Text>
          </div>
        </Col>
        <Col xs={24} sm={8}>
          <div className="saas-card" style={{ padding: "12px 16px", display: "flex", justifyContent: "space-between", alignItems: "center" }}>
            <Text type="secondary" style={{ fontSize: 13 }}>Chờ duyệt</Text>
            <Text strong className="tabular-nums" style={{ fontSize: 18, color: appTheme.colors.warning }}>{pendingCount}</Text>
          </div>
        </Col>
      </Row>

      <TableToolbar
        searchPlaceholder="Tìm kỹ năng hoặc bí danh..."
        searchValue={searchText}
        onSearchChange={setSearchText}
        filters={
          <Segmented
            value={statusFilter}
            onChange={(val) => setStatusFilter(val as "all" | "approved" | "pending")}
            options={[
              { label: `Tất cả (${skills.length})`, value: "all" },
              { label: `Đã duyệt (${approvedCount})`, value: "approved" },
              { label: `Chờ duyệt (${pendingCount})`, value: "pending" },
            ]}
          />
        }
        extra={
          <Space size={8} wrap>
            <Badge count={queueData.pendingCount} size="small" offset={[-4, 4]}>
              <Button
                icon={<RadarChartOutlined />}
                onClick={() => {
                  setQueueDrawerOpen(true);
                  void fetchDiscoveryQueue();
                }}
              >
                Hàng chờ từ CV
              </Button>
            </Badge>
            <Button icon={<ReloadOutlined />} onClick={() => void fetchSkills()} />
            <Button
              type="primary"
              icon={<PlusOutlined />}
              onClick={() => {
                form.setFieldsValue({ isApproved: true });
                setCreateModalOpen(true);
              }}
            >
              Thêm kỹ năng
            </Button>
          </Space>
        }
      />

      <Table
        rowKey="id"
        loading={loading}
        dataSource={filteredSkills}
        columns={columns}
        pagination={{ pageSize: 12, showSizeChanger: false }}
        locale={{
          emptyText: (
            <EmptyState
              description="Chưa có kỹ năng nào trong từ điển"
              hint="Thêm kỹ năng chuẩn (VD: React, ASP.NET Core, SQL Server) để Python AI trích xuất và khai phá chính xác hơn."
            />
          ),
        }}
      />

      {/* Modal thêm kỹ năng chuẩn */}
      <Modal
        title={
          <Space>
            <TagsOutlined style={{ color: appTheme.colors.primary }} />
            <span>Thêm kỹ năng chuẩn vào từ điển</span>
          </Space>
        }
        open={createModalOpen}
        onCancel={() => setCreateModalOpen(false)}
        onOk={() => void handleCreateSkill()}
        confirmLoading={saving}
        okText="Lưu kỹ năng"
        cancelText="Hủy"
        destroyOnClose
      >
        <Form form={form} layout="vertical" style={{ marginTop: 12 }}>
          <Form.Item
            name="name"
            label="Tên kỹ năng chuẩn"
            rules={[{ required: true, message: "Vui lòng nhập tên kỹ năng." }]}
          >
            <Input placeholder="VD: ASP.NET Core, React, Docker, SQL Server..." maxLength={100} />
          </Form.Item>
          <Form.Item
            name="aliasesText"
            label="Bí danh đồng nghĩa (ngăn cách bằng dấu phẩy)"
            extra="Giúp AI gom các cách viết khác nhau về cùng một kỹ năng chuẩn."
          >
            <Input placeholder="VD: DotNet Core, .NET Core, ASP.NET" />
          </Form.Item>
          <Form.Item name="isApproved" label="Duyệt ngay cho AI sử dụng" valuePropName="checked">
            <Switch />
          </Form.Item>
        </Form>
      </Modal>

      {/* Drawer hàng chờ kỹ năng phát hiện từ CV */}
      <Drawer
        title="Kỹ năng đề xuất phát hiện từ CV"
        width={620}
        open={queueDrawerOpen}
        onClose={() => setQueueDrawerOpen(false)}
        extra={
          <Button
            type="primary"
            size="small"
            icon={<ReloadOutlined />}
            loading={collectingQueue}
            onClick={() => void handleCollectQueue()}
          >
            Quét lại từ CV
          </Button>
        }
      >
        <Alert
          type="info"
          showIcon
          style={{ marginBottom: 16, borderRadius: appTheme.radius.sm }}
          message={`Đã phân tích ${queueData.totalCvTransactions} CV${
            queueData.generatedAtUtc
              ? ` · Cập nhật lúc ${dayjs(queueData.generatedAtUtc).format("DD/MM/YYYY HH:mm")}`
              : ""
          }`}
          description="Các kỹ năng xuất hiện nhiều trong CV nhưng chưa có trong từ điển chuẩn sẽ hiển thị tại đây để Admin xét duyệt."
        />

        <Table
          rowKey="rawSkill"
          size="small"
          loading={loadingQueue}
          dataSource={queueData.pending}
          pagination={{ pageSize: 10 }}
          locale={{
            emptyText: (
              <EmptyState
                description="Chưa có kỹ năng đề xuất mới"
                hint="Bấm 'Quét lại từ CV' sau khi hệ thống có thêm hồ sơ ứng tuyển."
              />
            ),
          }}
          columns={[
            {
              title: "Kỹ năng thô",
              dataIndex: "rawSkill",
              key: "rawSkill",
              render: (v: string) => <Text strong>{v}</Text>,
            },
            {
              title: "Số CV",
              dataIndex: "occurrences",
              key: "occurrences",
              width: 80,
              align: "center" as const,
              render: (v: number) => <Text className="tabular-nums">{v}</Text>,
            },
            {
              title: "Đánh giá",
              dataIndex: "status",
              key: "status",
              width: 140,
              render: (st: string) => (
                <StatusBadge
                  status={st === "candidate_for_review" ? "Pending" : "Draft"}
                  label={st === "candidate_for_review" ? "Đề xuất duyệt" : "Tần suất thấp"}
                />
              ),
            },
            {
              title: "",
              key: "action",
              width: 110,
              align: "right" as const,
              render: (_: unknown, record: DiscoveredSkillItem) => (
                <Button
                  size="small"
                  type="primary"
                  icon={<CheckOutlined />}
                  onClick={() => void handleApproveDiscovered(record)}
                >
                  Duyệt
                </Button>
              ),
            },
          ]}
        />
      </Drawer>
    </div>
  );
}
