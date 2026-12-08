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

export function BranchTab() {
  const [branches, setBranches] = useState<any[]>([]);
  const [loading, setLoading] = useState(false);
  const [searchText, setSearchText] = useState("");
  const [statusFilter, setStatusFilter] = useState<string>("all");
  const [sortBy, setSortBy] = useState<string>("name-asc");
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingItem, setEditingItem] = useState<any>(null);
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm();

  const fetchBranches = async () => {
    setLoading(true);
    try {
      const res = await branchService.getBranches();
      const data = Array.isArray(res) ? res : (res as any)?.$values || [];
      setBranches(data);
    } catch (err) {
      message.error("Không tải được danh sách Chi nhánh");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchBranches();
  }, []);
  useRealtimeResourceRefresh(["branches"], fetchBranches);

  const isFiltered = searchText.trim() !== "" || statusFilter !== "all" || sortBy !== "name-asc";

  const handleResetFilters = () => {
    setSearchText("");
    setStatusFilter("all");
    setSortBy("name-asc");
  };

  const filteredBranches = useMemo(() => {
    return branches
      .filter((b) => {
        const q = searchText.trim().toLowerCase();
        const matchesSearch = !q || b.name.toLowerCase().includes(q);
        const matchesStatus =
          statusFilter === "all" ||
          (statusFilter === "active" && b.isActive) ||
          (statusFilter === "inactive" && !b.isActive);
        return matchesSearch && matchesStatus;
      })
      .sort((a, b) => {
        if (sortBy === "name-asc") return a.name.localeCompare(b.name);
        if (sortBy === "name-desc") return b.name.localeCompare(a.name);
        if (sortBy === "status") return Number(b.isActive) - Number(a.isActive);
        return 0;
      });
  }, [branches, searchText, statusFilter, sortBy]);

  const handleOpenCreate = () => {
    setEditingItem(null);
    form.resetFields();
    setIsModalOpen(true);
  };

  const handleOpenEdit = (record: any) => {
    setEditingItem(record);
    form.setFieldsValue({ name: record.name });
    setIsModalOpen(true);
  };

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      setSaving(true);

      if (editingItem) {
        await branchService.updateBranch(editingItem.id, { name: values.name });
        message.success("Cập nhật Chi nhánh thành công!");
      } else {
        await branchService.createBranch({ name: values.name });
        message.success("Thêm mới Chi nhánh thành công!");
      }
      setIsModalOpen(false);
      fetchBranches();
    } catch (err: any) {
      message.error(getApiErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  const handleToggleStatus = async (id: string) => {
    try {
      await branchService.toggleBranchStatus(id);
      message.success("Cập nhật trạng thái Chi nhánh thành công");
      fetchBranches();
    } catch (err) {
      message.error(getApiErrorMessage(err, "Lỗi khi thay đổi trạng thái chi nhánh!"));
    }
  };

  const handleExportCsv = () => {
    const headers = ["ID Chi Nhánh", "Tên Chi Nhánh", "Trạng Thái"];
    const rows = filteredBranches.map((b) => [
      b.id,
      b.name,
      b.isActive ? "Hoạt động" : "Đã khóa",
    ]);
    exportToCsv("Danh_Sach_Chi_Nhanh", headers, rows);
    message.success("Đã xuất danh sách Chi nhánh ra file Excel (CSV)!");
  };

  const columns = [
    {
      title: "Tên Chi nhánh Làm việc",
      dataIndex: "name",
      key: "name",
      sorter: (a: any, b: any) => a.name.localeCompare(b.name),
      render: (text: string, record: any) => (
        <Space>
          <EnvironmentOutlined style={{ color: appTheme.colors.primary }} />
          <Text strong style={{ color: record.isActive ? appTheme.colors.textPrimary : "#94A3B8" }}>
            {text}
          </Text>
        </Space>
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
            title={record.isActive ? "Khóa chi nhánh này?" : "Mở khóa chi nhánh này?"}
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
            <Col xs={24} sm={9} md={7}>
              <Input
                placeholder="Tìm kiếm chi nhánh..."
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
                        <span>Đang hoạt động</span>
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
                Hiển thị <Text strong>{filteredBranches.length}</Text> / {branches.length} chi nhánh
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
              style={{ background: appTheme.colors.primary, borderRadius: 8 }}
            >
              Thêm Chi nhánh
            </Button>
          </Space>
        </Col>
      </Row>

      <Table scroll={{ x: "max-content" }}
        dataSource={filteredBranches.map((b) => ({ ...b, key: b.id }))}
        columns={columns}
        loading={loading}
        pagination={{ pageSize: 10, showSizeChanger: true }}
        bordered
        style={{ background: "#FFFFFF", borderRadius: 12 }}
      />

      <Modal
        title={editingItem ? "Chỉnh sửa Chi nhánh làm việc" : "Thêm mới Chi nhánh làm việc"}
        open={isModalOpen}
        onOk={handleSave}
        confirmLoading={saving}
        onCancel={() => setIsModalOpen(false)}
        destroyOnClose
      >
        <Form form={form} layout="vertical" style={{ marginTop: 16 }}>
          <Form.Item
            name="name"
            label="Tên Chi nhánh làm việc"
            rules={[{ required: true, message: "Vui lòng nhập tên chi nhánh!" }]}
          >
            <Input placeholder="Ví dụ: Chi nhánh Hà Nội, Chi nhánh TP.HCM, Chi nhánh Đà Nẵng..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}

/* ============================================================
   TAB 2: LĨNH VỰC NGÀNH NGHỀ (Categories Table List with Multi-filters & Sort)
   ============================================================ */
