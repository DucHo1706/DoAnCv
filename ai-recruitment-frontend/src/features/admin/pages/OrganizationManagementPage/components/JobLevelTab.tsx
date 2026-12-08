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
  DeleteOutlined,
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

export function JobLevelTab() {
  const [levels, setLevels] = useState<any[]>([]);
  const [loading, setLoading] = useState(false);
  const [searchText, setSearchText] = useState("");
  const [statusFilter, setStatusFilter] = useState<string>("all");
  const [sortBy, setSortBy] = useState<string>("name-asc");
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<any>(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const fetchLevels = async () => {
    setLoading(true);
    try {
      const res = await axiosClient.get("/JobLevels");
      const data = Array.isArray(res.data) ? res.data : res.data?.$values || [];
      setLevels(data);
    } catch (err) {
      message.error("Không tải được danh sách Cấp bậc công việc");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchLevels();
  }, []);
  useRealtimeResourceRefresh(["job-levels"], fetchLevels);

  const levelMap = useMemo(() => {
    const map = new Map<string, string>();
    levels.forEach((l) => map.set(l.id, l.name));
    return map;
  }, [levels]);

  const isFiltered = searchText.trim() !== "" || statusFilter !== "all" || sortBy !== "name-asc";

  const handleResetFilters = () => {
    setSearchText("");
    setStatusFilter("all");
    setSortBy("name-asc");
  };

  const filteredLevels = useMemo(() => {
    return levels
      .filter((l) => {
        const q = searchText.trim().toLowerCase();
        const matchesSearch = !q || l.name.toLowerCase().includes(q);
        const matchesStatus =
          statusFilter === "all" ||
          (statusFilter === "active" && l.isActive) ||
          (statusFilter === "inactive" && !l.isActive);
        return matchesSearch && matchesStatus;
      })
      .sort((a, b) => {
        if (sortBy === "name-asc") return a.name.localeCompare(b.name);
        if (sortBy === "name-desc") return b.name.localeCompare(a.name);
        if (sortBy === "status") return Number(b.isActive) - Number(a.isActive);
        return 0;
      });
  }, [levels, searchText, statusFilter, sortBy]);

  const treeTableData = useMemo(() => {
    if (searchText.trim() !== "" || statusFilter !== "all") {
      return filteredLevels.map((l) => ({ ...l, key: l.id }));
    }
    const childrenByParent = new Map<string, any[]>();
    filteredLevels.forEach((l) => {
      if (l.parentId) {
        const list = childrenByParent.get(l.parentId) || [];
        list.push({ ...l, key: l.id });
        childrenByParent.set(l.parentId, list);
      }
    });
    return filteredLevels
      .filter((l) => !l.parentId || !levelMap.has(l.parentId))
      .map((root) => {
        const kids = childrenByParent.get(root.id);
        return {
          ...root,
          key: root.id,
          ...(kids && kids.length > 0 ? { children: kids } : {}),
        };
      });
  }, [filteredLevels, searchText, statusFilter, levelMap]);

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
        await axiosClient.put(`/JobLevels/${editingItem.id}`, {
          name: values.name,
          parentId: values.parentId || null,
        });
        message.success("Cập nhật Cấp bậc thành công!");
      } else {
        await axiosClient.post("/JobLevels", {
          name: values.name,
          parentId: values.parentId || null,
        });
        message.success("Thêm mới Cấp bậc thành công!");
      }
      setIsModalOpen(false);
      fetchLevels();
    } catch (err: any) {
      message.error(getApiErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleToggleStatus = async (id: string) => {
    try {
      await axiosClient.put(`/JobLevels/${id}/toggle-status`);
      message.success("Cập nhật trạng thái Cấp bậc thành công");
      fetchLevels();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Lỗi khi thay đổi trạng thái cấp bậc!"));
    }
  };

  const handleExportCsv = () => {
    const headers = ["ID Cấp Bậc", "Tên Cấp Bậc", "Nhóm Cha", "Trạng Thái"];
    const rows = filteredLevels.map((l) => [
      l.id,
      l.name,
      l.parentId ? levelMap.get(l.parentId) || l.parentId : "Cấp bậc chuẩn",
      l.isActive ? "Hoạt động" : "Đã khóa",
    ]);
    exportToCsv("Danh_Sach_Cap_Bac_Cong_Viec", headers, rows);
    message.success("Đã xuất danh sách Cấp bậc công việc ra file Excel (CSV)!");
  };

  const handleDelete = async (id: string) => {
    try {
      await axiosClient.delete(`/JobLevels/${id}`);
      message.success("Đã xóa cấp bậc công việc!");
      await fetchLevels();
    } catch (error: any) {
      message.error(error?.response?.data?.message || error?.response?.data || "Không thể xóa cấp bậc này!");
    }
  };

  const columns = [
    {
      title: "Tên Cấp bậc Công việc",
      dataIndex: "name",
      key: "name",
      sorter: (a: any, b: any) => a.name.localeCompare(b.name),
      render: (text: string, record: any) => (
        <Space>
          <OrderedListOutlined style={{ color: appTheme.colors.info }} />
          <Text strong style={{ color: record.isActive ? appTheme.colors.textPrimary : "#94A3B8" }}>
            {text}
          </Text>
        </Space>
      ),
    },
    {
      title: "Thuộc nhóm cấp bậc",
      dataIndex: "parentId",
      key: "parentId",
      render: (parentId: string | null) => {
        if (!parentId) return <Tag color="blue">Cấp bậc độc lập</Tag>;
        const parentName = levelMap.get(parentId);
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
            title={record.isActive ? "Bạn có chắc muốn khóa cấp bậc này?" : "Mở khóa cấp bậc này?"}
            onConfirm={() => handleToggleStatus(record.id)}
            okText="Đồng ý"
            cancelText="Hủy"
          >
            <Button icon={record.isActive ? <LockOutlined /> : <UnlockOutlined />} danger={record.isActive} size="small">
              {record.isActive ? "Khóa" : "Mở"}
            </Button>
          </Popconfirm>
          <Popconfirm
            title="Xóa hẳn cấp bậc này?"
            description="Chỉ xóa được khi không có tin tuyển dụng hoặc cấp bậc con nào đang sử dụng."
            onConfirm={() => void handleDelete(record.id)}
            okText="Xóa"
            cancelText="Hủy"
          >
            <Button icon={<DeleteOutlined />} danger size="small" />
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
            <Col xs={24} sm={9} md={7}>
              <Input
                placeholder="Tìm kiếm tên cấp bậc..."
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

            <Col xs={24} sm={8} md={6}>
              <Select
                style={{ width: "100%" }}
                value={sortBy}
                onChange={(val) => setSortBy(val)}
                suffixIcon={<SortAscendingOutlined />}
                options={[
                  { value: "name-asc", label: "Sắp xếp: Tên (A → Z)" },
                  { value: "name-desc", label: "Sắp xếp: Tên (Z → A)" },
                  { value: "status", label: "Sắp xếp: Hoạt động trước" },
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
                Hiển thị <Text strong>{filteredLevels.length}</Text> / {levels.length} cấp bậc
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
              style={{ background: appTheme.colors.info, borderRadius: 8 }}
            >
              Thêm Cấp bậc mới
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
        title={editingItem ? "Chỉnh sửa Cấp bậc Công việc" : "Thêm mới Cấp bậc Công việc"}
        open={isModalOpen}
        onOk={handleSave}
        confirmLoading={saving}
        onCancel={() => setIsModalOpen(false)}
        destroyOnClose
      >
        <Form form={form} layout="vertical" style={{ marginTop: 16 }}>
          <Form.Item
            name="name"
            label="Tên Cấp bậc Công việc"
            rules={[{ required: true, message: "Vui lòng nhập tên cấp bậc!" }]}
          >
            <Input placeholder="Ví dụ: Intern, Junior, Middle, Senior, Lead/Manager..." />
          </Form.Item>

          <Form.Item
            name="parentId"
            label="Thuộc nhóm cấp bậc (không bắt buộc)"
            extra="Để trống nếu cấp bậc này không nằm trong một nhóm lớn hơn."
          >
            <Select
              allowClear
              placeholder="Chọn nhóm cấp bậc nếu cần"
              options={levels
                .filter((l) => !editingItem || l.id !== editingItem.id)
                .map((l) => ({ value: l.id, label: l.name }))}
            />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}

/* ============================================================
   TAB 4: VỊ TRÍ CÔNG VIỆC (Job Positions Table List with Multi-filters & Sort)
   ============================================================ */
