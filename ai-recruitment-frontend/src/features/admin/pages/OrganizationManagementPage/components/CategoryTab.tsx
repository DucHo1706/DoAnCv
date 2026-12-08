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

export function CategoryTab() {
  const [categories, setCategories] = useState<any[]>([]);
  const [loading, setLoading] = useState(false);
  const [searchText, setSearchText] = useState("");
  const [statusFilter, setStatusFilter] = useState<string>("all");
  const [levelFilter, setLevelFilter] = useState<string>("all");
  const [sortBy, setSortBy] = useState<string>("name-asc");
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<any>(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const fetchCategories = async () => {
    setLoading(true);
    try {
      const res = await axiosClient.get("/Categories");
      const data = Array.isArray(res.data) ? res.data : res.data?.$values || [];
      setCategories(data);
    } catch (err) {
      message.error("Không tải được danh sách Lĩnh vực ngành nghề");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchCategories();
  }, []);
  useRealtimeResourceRefresh(["categories"], fetchCategories);

  const categoryMap = useMemo(() => {
    const map = new Map<string, string>();
    categories.forEach((c) => map.set(c.id, c.name));
    return map;
  }, [categories]);

  const isFiltered = searchText.trim() !== "" || statusFilter !== "all" || levelFilter !== "all" || sortBy !== "name-asc";

  const handleResetFilters = () => {
    setSearchText("");
    setStatusFilter("all");
    setLevelFilter("all");
    setSortBy("name-asc");
  };

  const buildTreeSelectData = (items: any[], parentId: string | null = null): any[] => {
    return items
      .filter((item) => item.parentId === parentId)
      .map((item) => {
        const children = buildTreeSelectData(items, item.id);
        return {
          value: item.id,
          title: item.name,
          children: children.length > 0 ? children : undefined,
        };
      });
  };

  const treeSelectData = useMemo(() => buildTreeSelectData(categories), [categories]);

  const filteredCategories = useMemo(() => {
    return categories
      .filter((c) => {
        const q = searchText.trim().toLowerCase();
        const matchesSearch =
          !q ||
          c.name.toLowerCase().includes(q) ||
          (categoryMap.get(c.parentId) || "").toLowerCase().includes(q);

        const matchesStatus =
          statusFilter === "all" ||
          (statusFilter === "active" && c.isActive) ||
          (statusFilter === "inactive" && !c.isActive);

        const matchesLevel =
          levelFilter === "all" ||
          (levelFilter === "root" && !c.parentId) ||
          (levelFilter === "child" && !!c.parentId);

        return matchesSearch && matchesStatus && matchesLevel;
      })
      .sort((a, b) => {
        if (sortBy === "name-asc") return a.name.localeCompare(b.name);
        if (sortBy === "name-desc") return b.name.localeCompare(a.name);
        if (sortBy === "status") return Number(b.isActive) - Number(a.isActive);
        return 0;
      });
  }, [categories, searchText, statusFilter, levelFilter, sortBy, categoryMap]);

  const treeTableData = useMemo(() => {
    if (searchText.trim() !== "" || levelFilter !== "all" || statusFilter !== "all") {
      return filteredCategories.map((c) => ({ ...c, key: c.id }));
    }
    const childrenByParent = new Map<string, any[]>();
    filteredCategories.forEach((c) => {
      if (c.parentId) {
        const list = childrenByParent.get(c.parentId) || [];
        list.push({ ...c, key: c.id });
        childrenByParent.set(c.parentId, list);
      }
    });
    const roots = filteredCategories
      .filter((c) => !c.parentId || !categoryMap.has(c.parentId))
      .map((root) => {
        const kids = childrenByParent.get(root.id);
        return {
          ...root,
          key: root.id,
          ...(kids && kids.length > 0 ? { children: kids } : {}),
        };
      });
    return roots;
  }, [filteredCategories, searchText, levelFilter, statusFilter, categoryMap]);

  const handleOpenCreate = () => {
    setEditingItem(null);
    form.resetFields();
    setIsModalOpen(true);
  };

  const handleOpenEdit = (record: any) => {
    setEditingItem(record);
    form.setFieldsValue({
      name: record.name,
      parentId: record.parentId || undefined,
    });
    setIsModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      setSaving(true);

      if (editingItem) {
        await axiosClient.put(`/Categories/${editingItem.id}`, {
          name: values.name,
          parentId: values.parentId || null,
        });
        message.success("Cập nhật Lĩnh vực thành công!");
      } else {
        await axiosClient.post("/Categories", {
          name: values.name,
          parentId: values.parentId || null,
        });
        message.success("Thêm mới Lĩnh vực ngành nghề thành công!");
      }
      setIsModalOpen(false);
      fetchCategories();
    } catch (err: any) {
      message.error(getApiErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleToggleStatus = async (id: string) => {
    try {
      await axiosClient.put(`/Categories/${id}/toggle-status`);
      message.success("Cập nhật trạng thái Lĩnh vực thành công");
      fetchCategories();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Lỗi khi thay đổi trạng thái lĩnh vực!"));
    }
  };

  const handleExportCsv = () => {
    const headers = ["ID Lĩnh Vực", "Tên Lĩnh Vực", "Danh Mục Cha", "Trạng Thái"];
    const rows = filteredCategories.map((c) => [
      c.id,
      c.name,
      c.parentId ? categoryMap.get(c.parentId) || c.parentId : "Danh mục gốc",
      c.isActive ? "Hoạt động" : "Đã khóa",
    ]);
    exportToCsv("Danh_Sach_Linh_Vuc_Nganh_Nghe", headers, rows);
    message.success("Đã xuất danh sách Lĩnh vực ra file Excel (CSV)!");
  };

  const columns = [
    {
      title: "Tên Lĩnh vực Ngành nghề",
      dataIndex: "name",
      key: "name",
      sorter: (a: any, b: any) => a.name.localeCompare(b.name),
      render: (text: string, record: any) => (
        <Space>
          <ApartmentOutlined style={{ color: appTheme.colors.primary }} />
          <Text strong style={{ color: record.isActive ? appTheme.colors.textPrimary : "#94A3B8" }}>
            {text}
          </Text>
        </Space>
      ),
    },
    {
      title: "Thuộc lĩnh vực lớn",
      dataIndex: "parentId",
      key: "parentId",
      render: (parentId: string | null) => {
        if (!parentId) return <Tag color="blue">Lĩnh vực cấp cao nhất</Tag>;
        const parentName = categoryMap.get(parentId);
        return parentName ? <Tag color="default">{parentName}</Tag> : <Text type="secondary">—</Text>;
      },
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
      onFilter: (value: any, record: any) => record.isActive === value,
      render: (isActive: boolean) =>
        isActive ? (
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
      render: (_: any, record: any) => (
        <Space size={8}>
          <Button icon={<EditOutlined />} onClick={() => handleOpenEdit(record)} size="small">
            Sửa
          </Button>
          <Popconfirm
            title={record.isActive ? "Bạn có chắc muốn khóa lĩnh vực này?" : "Mở khóa lĩnh vực này?"}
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
      {/* Multi-filter Bar */}
      <Row gutter={[12, 12]} style={{ marginBottom: 16 }} align="middle" justify="space-between">
        <Col span={24}>
          <Row gutter={[10, 10]} align="middle">
            <Col xs={24} sm={8} md={6}>
              <Input
                placeholder="Tìm tên lĩnh vực..."
                prefix={<SearchOutlined style={{ color: "#94A3B8" }} />}
                value={searchText}
                onChange={(e) => setSearchText(e.target.value)}
                allowClear
                style={{ borderRadius: 8 }}
              />
            </Col>

            <Col xs={24} sm={7} md={5}>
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

            <Col xs={24} sm={7} md={5}>
              <Select
                style={{ width: "100%" }}
                value={levelFilter}
                onChange={(val) => setLevelFilter(val)}
                options={[
                  { value: "all", label: "Tất cả cấp độ" },
                  {
                    value: "root",
                    label: (
                      <Space size={6}>
                        <FolderOutlined style={{ color: appTheme.colors.primary }} />
                        <span>Danh mục gốc</span>
                      </Space>
                    ),
                  },
                  {
                    value: "child",
                    label: (
                      <Space size={6}>
                        <FileTextOutlined style={{ color: appTheme.colors.textSecondary }} />
                        <span>Danh mục con</span>
                      </Space>
                    ),
                  },
                ]}
              />
            </Col>

            <Col xs={24} sm={8} md={5}>
              <Select
                style={{ width: "100%" }}
                value={sortBy}
                onChange={(val) => setSortBy(val)}
                suffixIcon={<SortAscendingOutlined />}
                options={[
                  { value: "name-asc", label: "Tên (A → Z)" },
                  { value: "name-desc", label: "Tên (Z → A)" },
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

            <Col xs={24} sm={18} md={3}>
              <Text type="secondary" style={{ fontSize: 13, fontWeight: 500 }}>
                Hiển thị <Text strong>{filteredCategories.length}</Text> / {categories.length} lĩnh vực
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
              onClick={handleOpenCreate}
              style={{ background: appTheme.colors.accent, borderRadius: 8 }}
            >
              Thêm Lĩnh vực mới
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
        title={editingItem ? "Chỉnh sửa Lĩnh vực Ngành nghề" : "Thêm mới Lĩnh vực Ngành nghề"}
        open={isModalOpen}
        onOk={handleSave}
        confirmLoading={saving}
        onCancel={() => setIsModalOpen(false)}
        destroyOnClose
      >
        <Form form={form} layout="vertical" style={{ marginTop: 16 }}>
          <Form.Item
            name="name"
            label="Tên Lĩnh vực Ngành nghề"
            rules={[{ required: true, message: "Vui lòng nhập tên lĩnh vực!" }]}
          >
            <Input placeholder="Ví dụ: Công nghệ thông tin, Marketing, Tài chính..." />
          </Form.Item>

          <Form.Item
            name="parentId"
            label="Thuộc lĩnh vực lớn (không bắt buộc)"
            extra="Để trống nếu đây là lĩnh vực cấp cao nhất, ví dụ: Công nghệ thông tin."
          >
            <TreeSelect
              showSearch
              style={{ width: "100%" }}
              dropdownStyle={{ maxHeight: 400, overflow: "auto" }}
              placeholder="Chọn lĩnh vực lớn nếu đây là lĩnh vực con"
              allowClear
              treeDefaultExpandAll
              treeData={treeSelectData}
            />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}

/* ============================================================
   TAB 3: CẤP BẬC CÔNG VIỆC (Job Levels Table List with Multi-filters & Sort)
   ============================================================ */
