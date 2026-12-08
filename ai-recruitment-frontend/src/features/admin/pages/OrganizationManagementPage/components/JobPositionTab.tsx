import { useState, useEffect, useMemo } from "react";
import {
  Card,
  Table,
  Tag,
  Space,
  Button,
  Modal,
  Form,
  Input,
  InputNumber,
  message,
  Typography,
  Popconfirm,
  TreeSelect,
  Row,
  Col,
  Select,
  Badge,
  Tooltip,
} from "antd";
import {
  EnvironmentOutlined,
  AppstoreOutlined,
  OrderedListOutlined,
  SolutionOutlined,
  PlusOutlined,
  EditOutlined,
  LockOutlined,
  UnlockOutlined,
  SearchOutlined,
  ApartmentOutlined,
  DownloadOutlined,
  FilterOutlined,
  CheckCircleFilled,
  CloseCircleFilled,
  FolderOutlined,
  FileTextOutlined,
  ReloadOutlined,
  SortAscendingOutlined,
} from "@ant-design/icons";
import axiosClient from "../../../../../core/api/axiosClient";
import { branchService } from "../../../../recruiter/services/jobService";
import { appTheme } from "../../../../../constants/theme";
import { exportToCsv } from "../../../../../utils/exportUtils";
import { useRealtimeResourceRefresh } from "../../../../../hooks/useRealtimeRefresh";
import { getApiErrorMessage } from "./organizationUtils";

const { Text } = Typography;

export function JobPositionTab() {
  const [positions, setPositions] = useState<any[]>([]);
  const [categories, setCategories] = useState<any[]>([]);
  const [loading, setLoading] = useState(false);
  const [searchText, setSearchText] = useState("");
  const [selectedCategoryId, setSelectedCategoryId] = useState<string>("all");
  const [statusFilter, setStatusFilter] = useState<string>("all");
  const [sortBy, setSortBy] = useState<string>("name-asc");
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<any>(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const fetchData = async () => {
    setLoading(true);
    try {
      const [posRes, catRes] = await Promise.all([
        axiosClient.get("/JobPositions"),
        axiosClient.get("/Categories"),
      ]);
      setPositions(Array.isArray(posRes.data) ? posRes.data : posRes.data?.$values || []);
      setCategories(Array.isArray(catRes.data) ? catRes.data : catRes.data?.$values || []);
    } catch (error) {
      message.error("Lỗi tải dữ liệu Vị trí công việc");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchData();
  }, []);
  useRealtimeResourceRefresh(["job-positions", "categories"], fetchData);

  const isFiltered = searchText.trim() !== "" || selectedCategoryId !== "all" || statusFilter !== "all" || sortBy !== "name-asc";

  const handleResetFilters = () => {
    setSearchText("");
    setSelectedCategoryId("all");
    setStatusFilter("all");
    setSortBy("name-asc");
  };

  const filteredPositions = useMemo(() => {
    return positions
      .filter((pos) => {
        const q = searchText.trim().toLowerCase();
        const matchesSearch =
          !q ||
          pos.name.toLowerCase().includes(q) ||
          (pos.categoryName || "").toLowerCase().includes(q);

        const matchesCat =
          selectedCategoryId === "all" || pos.categoryId === selectedCategoryId;

        const matchesStatus =
          statusFilter === "all" ||
          (statusFilter === "active" && pos.isActive) ||
          (statusFilter === "inactive" && !pos.isActive);

        return matchesSearch && matchesCat && matchesStatus;
      })
      .sort((a, b) => {
        if (sortBy === "name-asc") return a.name.localeCompare(b.name);
        if (sortBy === "name-desc") return b.name.localeCompare(a.name);
        if (sortBy === "category") return (a.categoryName || "").localeCompare(b.categoryName || "");
        if (sortBy === "status") return Number(b.isActive) - Number(a.isActive);
        return 0;
      });
  }, [positions, searchText, selectedCategoryId, statusFilter, sortBy]);

  const treeTableData = useMemo(() => {
    if (searchText.trim() !== "" || selectedCategoryId !== "all" || statusFilter !== "all") {
      return filteredPositions.map((p) => ({ ...p, key: p.id }));
    }

    const groups = new Map<string, { id: string; name: string; items: any[] }>();
    filteredPositions.forEach((pos) => {
      const catId = pos.categoryId || "__uncategorized__";
      const catName = pos.categoryName || "Chưa phân loại";
      const existing = groups.get(catId);
      if (existing) {
        existing.items.push({ ...pos, key: pos.id });
      } else {
        groups.set(catId, {
          id: catId,
          name: catName,
          items: [{ ...pos, key: pos.id }],
        });
      }
    });

    return Array.from(groups.values())
      .sort((a, b) => a.name.localeCompare(b.name))
      .map((group) => ({
        key: `group-${group.id}`,
        id: `group-${group.id}`,
        isGroupRow: true,
        categoryId: group.id === "__uncategorized__" ? undefined : group.id,
        name: group.name,
        categoryName: group.name,
        positionCount: group.items.length,
        isActive: true,
        children: group.items,
      }));
  }, [filteredPositions, searchText, selectedCategoryId, statusFilter]);

  const handleOpenCreate = (presetCategoryId?: string) => {
    setEditingItem(null);
    form.resetFields();
    if (presetCategoryId) {
      form.setFieldsValue({ categoryId: presetCategoryId });
    }
    setIsModalOpen(true);
  };

  const handleOpenEdit = (record: any) => {
    setEditingItem(record);
    form.setFieldsValue({
      name: record.name,
      categoryId: record.categoryId,
    });
    setIsModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      setSaving(true);

      if (editingItem) {
        await axiosClient.put(`/JobPositions/${editingItem.id}`, values);
        message.success("Cập nhật Vị trí công việc thành công!");
      } else {
        await axiosClient.post("/JobPositions", values);
        message.success("Thêm mới Vị trí công việc thành công!");
      }
      setIsModalOpen(false);
      fetchData();
    } catch (err: any) {
      message.error(getApiErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleToggleStatus = async (id: string) => {
    try {
      await axiosClient.put(`/JobPositions/${id}/toggle-status`);
      message.success("Cập nhật trạng thái Vị trí thành công");
      fetchData();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Lỗi khi thay đổi trạng thái vị trí công việc!"));
    }
  };

  const handleExportCsv = () => {
    const headers = ["ID Vị Trí", "Tên Vị Trí Công Việc", "Lĩnh Vực Ngành Nghề", "Trạng Thái"];
    const rows = filteredPositions.map((p) => [
      p.id,
      p.name,
      p.categoryName || "Chưa phân loại",
      p.isActive ? "Hoạt động" : "Đã khóa",
    ]);
    exportToCsv("Danh_Sach_Vi_Tri_Cong_Viec", headers, rows);
    message.success("Đã xuất danh sách Vị trí công việc ra file Excel (CSV)!");
  };

  const columns = [
    {
      title: "Tên Vị trí Công việc",
      dataIndex: "name",
      key: "name",
      sorter: (a: any, b: any) => a.name.localeCompare(b.name),
      render: (text: string, record: any) =>
        record.isGroupRow ? (
          <Space size={8}>
            <AppstoreOutlined style={{ color: appTheme.colors.primary }} />
            <Text strong style={{ color: appTheme.colors.textPrimary, fontSize: 14 }}>
              {text}
            </Text>
            <Tag color="blue" style={{ borderRadius: 8, margin: 0, fontWeight: 600 }}>
              {record.positionCount} vị trí
            </Tag>
          </Space>
        ) : (
          <Space>
            <SolutionOutlined style={{ color: appTheme.colors.success }} />
            <Text strong style={{ color: record.isActive ? appTheme.colors.textPrimary : "#94A3B8" }}>
              {text}
            </Text>
          </Space>
        ),
    },
    {
      title: "Lĩnh vực / Ngành nghề",
      dataIndex: "categoryName",
      key: "categoryName",
      sorter: (a: any, b: any) => (a.categoryName || "").localeCompare(b.categoryName || ""),
      render: (categoryName: string, record: any) =>
        record.isGroupRow ? (
          <Text type="secondary" style={{ fontSize: 12 }}>
            Nhóm chuyên ngành
          </Text>
        ) : categoryName ? (
          <Tag color="blue" style={{ borderRadius: 8 }}>{categoryName}</Tag>
        ) : (
          <Tag color="default" style={{ borderRadius: 8 }}>Chưa phân loại</Tag>
        ),
    },
    {
      title: "Trạng thái",
      dataIndex: "isActive",
      key: "isActive",
      width: 150,
      filters: [
        { text: "Hoạt động", value: true },
        { text: "Đã khóa", value: false },
      ],
      onFilter: (value: any, record: any) => record.isGroupRow || record.isActive === value,
      render: (isActive: boolean, record: any) =>
        record.isGroupRow ? null : isActive ? (
          <Tag color="success" style={{ borderRadius: 8, fontWeight: 700, padding: "2px 10px" }}>
            Hoạt động
          </Tag>
        ) : (
          <Tag color="error" style={{ borderRadius: 8, fontWeight: 600, padding: "2px 10px" }}>
            Đã khóa
          </Tag>
        ),
    },
    {
      title: "Thao tác",
      key: "actions",
      width: 200,
      render: (_: any, record: any) =>
        record.isGroupRow ? (
          <Button
            size="small"
            type="link"
            icon={<PlusOutlined />}
            onClick={() => handleOpenCreate(record.categoryId)}
            style={{ padding: 0 }}
          >
            Thêm vào nhóm này
          </Button>
        ) : (
          <Space size={8}>
            <Button icon={<EditOutlined />} onClick={() => handleOpenEdit(record)} size="small">
              Sửa
            </Button>
            <Popconfirm
              title={record.isActive ? "Bạn có chắc muốn khóa vị trí này?" : "Mở khóa vị trí này?"}
              onConfirm={() => handleToggleStatus(record.id)}
              okText="Đồng ý"
              cancelText="Hủy"
            >
              <Button icon={record.isActive ? <LockOutlined /> : <UnlockOutlined />} danger={record.isActive} size="small">
                {record.isActive ? "Khóa" : "Mở"}
              </Button>
            </Popconfirm>
          </Space>
        ),
    },
  ];

  return (
    <div style={{ paddingTop: 12 }}>
      {/* Detailed Multi-filter Bar */}
      <Row gutter={[12, 12]} style={{ marginBottom: 16 }} align="middle" justify="space-between">
        <Col span={24}>
          <Row gutter={[10, 10]} align="middle">
            <Col xs={24} sm={8} md={6}>
              <Input
                placeholder="Tìm tên vị trí, lĩnh vực..."
                prefix={<SearchOutlined style={{ color: "#94A3B8" }} />}
                value={searchText}
                onChange={(e) => setSearchText(e.target.value)}
                allowClear
                style={{ borderRadius: 8 }}
              />
            </Col>

            <Col xs={24} sm={6} md={5}>
              <Select
                style={{ width: "100%" }}
                placeholder="Lọc theo Lĩnh vực"
                value={selectedCategoryId}
                onChange={(val) => setSelectedCategoryId(val)}
                options={[
                  { value: "all", label: "Tất cả lĩnh vực" },
                  ...categories.map((c) => ({ value: c.id, label: c.name })),
                ]}
              />
            </Col>

            <Col xs={24} sm={5} md={4}>
              <Select
                style={{ width: "100%" }}
                value={statusFilter}
                onChange={(val) => setStatusFilter(val)}
                options={[
                  { value: "all", label: "Tất cả trạng thái" },
                  {
                    value: "active",
                    label: (
                      <Space size={6}>
                        <CheckCircleFilled style={{ color: "#10B981" }} />
                        <span>Hoạt động</span>
                      </Space>
                    ),
                  },
                  {
                    value: "inactive",
                    label: (
                      <Space size={6}>
                        <CloseCircleFilled style={{ color: "#EF4444" }} />
                        <span>Đã khóa</span>
                      </Space>
                    ),
                  },
                ]}
              />
            </Col>

            <Col xs={24} sm={5} md={4}>
              <Select
                style={{ width: "100%" }}
                value={sortBy}
                onChange={(val) => setSortBy(val)}
                suffixIcon={<SortAscendingOutlined />}
                options={[
                  { value: "name-asc", label: "Tên (A → Z)" },
                  { value: "name-desc", label: "Tên (Z → A)" },
                  { value: "category", label: "Theo Lĩnh vực" },
                  { value: "status", label: "Hoạt động trước" },
                ]}
              />
            </Col>

            {isFiltered && (
              <Col xs={24} sm={6} md={3}>
                <Button icon={<ReloadOutlined />} onClick={handleResetFilters} danger type="dashed">
                  Xóa lọc
                </Button>
              </Col>
            )}

            <Col xs={24} sm={18} md={2}>
              <Text type="secondary" style={{ fontSize: 13, fontWeight: 500 }}>
                Hiển thị <Text strong>{filteredPositions.length}</Text> / {positions.length} vị trí
              </Text>
            </Col>
          </Row>
        </Col>

        <Col span={24} style={{ display: "flex", justifyContent: "flex-end" }}>
          <Space size={8} wrap>
            <Button icon={<DownloadOutlined />} onClick={handleExportCsv}>
              Xuất Excel
            </Button>
            <Button
              type="primary"
              icon={<PlusOutlined />}
              onClick={() => handleOpenCreate()}
              style={{ background: appTheme.colors.primary, borderRadius: 8 }}
            >
              Thêm Vị trí mới
            </Button>
          </Space>
        </Col>
      </Row>

      <Table scroll={{ x: "max-content" }}
        dataSource={treeTableData}
        columns={columns}
        loading={loading}
        expandable={{ defaultExpandAllRows: true }}
        pagination={{ pageSize: 10, showSizeChanger: true }}
        bordered={false}
        size="middle"
        style={{ background: "#FFFFFF", borderRadius: 12 }}
      />

      <Modal
        title={editingItem ? "Chỉnh sửa Vị trí Công việc" : "Thêm mới Vị trí Công việc"}
        open={isModalOpen}
        onOk={handleSave}
        confirmLoading={saving}
        onCancel={() => setIsModalOpen(false)}
        destroyOnHidden
      >
        <Form form={form} layout="vertical" style={{ marginTop: 16 }}>
          <Form.Item
            name="name"
            label="Tên Vị trí Công việc"
            rules={[{ required: true, message: "Vui lòng nhập tên vị trí!" }]}
          >
            <Input placeholder="Ví dụ: Lập trình viên ReactJS, Chuyên viên Marketing..." />
          </Form.Item>

          <Form.Item
            name="categoryId"
            label="Lĩnh vực Ngành nghề Trực thuộc"
            rules={[{ required: true, message: "Vui lòng chọn lĩnh vực!" }]}
          >
            <Select
              showSearch
              placeholder="Chọn lĩnh vực trực thuộc"
              options={categories.map((c) => ({ value: c.id, label: c.name }))}
            />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
