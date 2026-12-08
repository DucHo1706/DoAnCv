import { useEffect, useState, type ReactNode } from "react";
import { Col, Row, Space, Tag, Typography } from "antd";
import {
  ApartmentOutlined,
  AppstoreOutlined,
  ArrowRightOutlined,
  EnvironmentOutlined,
  InfoCircleOutlined,
  OrderedListOutlined,
  SolutionOutlined,
  TagsOutlined,
} from "@ant-design/icons";
import { useSearchParams } from "react-router-dom";
import PageContainer from "../../../../components/common/PageContainer";
import StatCard from "../../../../components/common/StatCard";
import { appTheme } from "../../../../constants/theme";
import axiosClient from "../../../../core/api/axiosClient";
import { useRealtimeResourceRefresh } from "../../../../hooks/useRealtimeRefresh";
import { CategoryTab } from "./components/CategoryTab";
import { JobPositionTab } from "./components/JobPositionTab";
import { JobLevelTab } from "./components/JobLevelTab";
import { BranchTab } from "./components/BranchTab";
import { CriterionGroupTab } from "./components/CriterionGroupTab";
import { SkillTaxonomyTab } from "./components/SkillTaxonomyTab";

const { Text, Title } = Typography;

type SectionKey =
  | "branches"
  | "categories"
  | "job-positions"
  | "job-levels"
  | "criterion-groups"
  | "skills";

interface NavSectionItem {
  key: SectionKey;
  group: "company" | "ai";
  step?: string;
  label: string;
  shortDesc: string;
  usageHint: string;
  icon: ReactNode;
}

const SECTIONS: NavSectionItem[] = [
  {
    key: "branches",
    group: "company",
    step: "1",
    label: "Chi nhánh làm việc",
    shortDesc: "Khu vực / văn phòng công ty",
    usageHint: "HR chọn chi nhánh làm việc khi đăng tin và Admin phân quyền chi nhánh cho từng HR.",
    icon: <EnvironmentOutlined />,
  },
  {
    key: "categories",
    group: "company",
    step: "2",
    label: "Lĩnh vực & Chuyên ngành",
    shortDesc: "Nhóm ngành lớn → chuyên ngành",
    usageHint: "Cấu trúc cây 2 tầng giúp phân loại tin tuyển dụng và tự động điền khi HR chọn Vị trí.",
    icon: <AppstoreOutlined />,
  },
  {
    key: "job-positions",
    group: "company",
    step: "3",
    label: "Vị trí công việc",
    shortDesc: "Chức danh chuẩn toàn công ty",
    usageHint: "Danh mục vị trí chuẩn dùng chung toàn công ty để AI chấm điểm và thống kê Dashboard.",
    icon: <SolutionOutlined />,
  },
  {
    key: "job-levels",
    group: "company",
    step: "4",
    label: "Cấp bậc (Level)",
    shortDesc: "Thang cấp bậc từ Intern → Manager",
    usageHint: "Hiển thị dạng chọn nhanh theo nhóm (Chuyên môn cá nhân / Quản lý) trong form tạo tin của HR.",
    icon: <OrderedListOutlined />,
  },
  {
    key: "criterion-groups",
    group: "ai",
    step: "5",
    label: "Nhóm tiêu chí đánh giá",
    shortDesc: "Khung chia trọng số 100% JD",
    usageHint: "Quy định cách AI bóc tách và chấm điểm từng tiêu chí khi HR thiết lập bảng tiêu chí tuyển dụng.",
    icon: <ApartmentOutlined />,
  },
  {
    key: "skills",
    group: "ai",
    step: "6",
    label: "Từ điển kỹ năng AI",
    shortDesc: "Kỹ năng chuẩn & hàng đợi AI học",
    usageHint: "Duyệt kỹ năng mới AI phát hiện từ CV thực tế để huấn luyện mô hình Apriori & HUIM.",
    icon: <TagsOutlined />,
  },
];

interface CatalogCounts {
  branches: number;
  categories: number;
  positions: number;
  levels: number;
  criterionGroups: number;
  skills: number;
}

export default function OrganizationManagementPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const rawTab = searchParams.get("tab") as SectionKey | null;
  const activeKey: SectionKey = SECTIONS.some((s) => s.key === rawTab) ? (rawTab as SectionKey) : "categories";

  const [counts, setCounts] = useState<CatalogCounts>({
    branches: 0,
    categories: 0,
    positions: 0,
    levels: 0,
    criterionGroups: 0,
    skills: 0,
  });

  const fetchCounts = async () => {
    try {
      const toLen = (res: any) => {
        const d = res?.data;
        if (Array.isArray(d)) return d.length;
        if (Array.isArray(d?.items)) return d.items.length;
        if (typeof d?.total === "number") return d.total;
        if (Array.isArray(d?.$values)) return d.$values.length;
        return 0;
      };
      const [br, ca, po, lv, cg, sk] = await Promise.all([
        axiosClient.get("/Branches").catch(() => null),
        axiosClient.get("/Categories").catch(() => null),
        axiosClient.get("/JobPositions").catch(() => null),
        axiosClient.get("/JobLevels").catch(() => null),
        axiosClient.get("/CriterionGroups").catch(() => null),
        axiosClient.get("/Skills/manage").catch(() => null),
      ]);
      setCounts({
        branches: toLen(br),
        categories: toLen(ca),
        positions: toLen(po),
        levels: toLen(lv),
        criterionGroups: toLen(cg),
        skills: toLen(sk),
      });
    } catch {
      // Giữ nguyên số đếm nếu nền lỗi tạm thời
    }
  };

  useEffect(() => {
    void fetchCounts();
  }, []);

  useRealtimeResourceRefresh(
    ["branches", "categories", "job-positions", "job-levels", "criterion-groups", "skills"],
    fetchCounts,
  );

  const handleSelectSection = (key: SectionKey) => {
    setSearchParams({ tab: key });
  };

  const activeSection = SECTIONS.find((s) => s.key === activeKey) || SECTIONS[1];

  const getCountForKey = (key: SectionKey): number => {
    if (key === "branches") return counts.branches;
    if (key === "categories") return counts.categories;
    if (key === "job-positions") return counts.positions;
    if (key === "job-levels") return counts.levels;
    if (key === "criterion-groups") return counts.criterionGroups;
    return counts.skills;
  };

  const renderSectionContent = () => {
    switch (activeKey) {
      case "branches":
        return <BranchTab />;
      case "categories":
        return <CategoryTab />;
      case "job-positions":
        return <JobPositionTab />;
      case "job-levels":
        return <JobLevelTab />;
      case "criterion-groups":
        return <CriterionGroupTab />;
      case "skills":
        return <SkillTaxonomyTab />;
      default:
        return <CategoryTab />;
    }
  };

  const renderNavGroup = (title: string, items: NavSectionItem[]) => (
    <div style={{ marginBottom: 20 }}>
      <Text
        style={{
          display: "block",
          fontSize: 11,
          fontWeight: 700,
          letterSpacing: "0.06em",
          color: appTheme.colors.textMuted,
          padding: "0 12px 8px",
          textTransform: "uppercase",
        }}
      >
        {title}
      </Text>
      <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
        {items.map((item) => {
          const isActive = item.key === activeKey;
          const count = getCountForKey(item.key);
          return (
            <button
              key={item.key}
              type="button"
              onClick={() => handleSelectSection(item.key)}
              style={{
                width: "100%",
                textAlign: "left",
                border: isActive ? "1px solid #BFDBFE" : "1px solid transparent",
                background: isActive ? "#EFF6FF" : "transparent",
                borderRadius: appTheme.radius.sm,
                padding: "10px 12px",
                cursor: "pointer",
                transition: "background 150ms cubic-bezier(0.16, 1, 0.3, 1)",
                display: "flex",
                alignItems: "flex-start",
                justifyContent: "space-between",
                gap: 10,
              }}
            >
              <div style={{ display: "flex", alignItems: "flex-start", gap: 10, minWidth: 0 }}>
                <span
                  style={{
                    color: isActive ? appTheme.colors.primary : appTheme.colors.textSecondary,
                    fontSize: 16,
                    marginTop: 2,
                  }}
                >
                  {item.icon}
                </span>
                <div style={{ minWidth: 0 }}>
                  <div
                    style={{
                      fontSize: 13.5,
                      fontWeight: isActive ? 700 : 600,
                      color: isActive ? appTheme.colors.primary : appTheme.colors.textPrimary,
                      lineHeight: 1.35,
                    }}
                  >
                    {item.step ? `${item.step}. ` : ""}
                    {item.label}
                  </div>
                  <div
                    style={{
                      fontSize: 11.5,
                      color: appTheme.colors.textSecondary,
                      marginTop: 2,
                      lineHeight: 1.35,
                    }}
                  >
                    {item.shortDesc}
                  </div>
                </div>
              </div>
              <Tag
                color={isActive ? "blue" : "default"}
                style={{
                  margin: 0,
                  borderRadius: appTheme.radius.sm,
                  fontSize: 11.5,
                  fontWeight: 600,
                  minWidth: 28,
                  textAlign: "center",
                }}
              >
                {count}
              </Tag>
            </button>
          );
        })}
      </div>
    </div>
  );

  return (
    <PageContainer
      title="Danh mục tuyển dụng & Cấu hình AI"
      subtitle="Thiết lập cơ cấu tuyển dụng chuẩn toàn công ty cho HR và bộ tiêu chí / kỹ năng cho hệ thống AI."
    >
      {/* KPI Strip đồng nhất khuôn với HR Dashboard / Chiến dịch */}
      <Row gutter={[16, 16]} style={{ marginBottom: 16 }}>
        <Col xs={12} md={6}>
          <div onClick={() => handleSelectSection("branches")} style={{ cursor: "pointer" }}>
            <StatCard
              title="Chi nhánh làm việc"
              value={counts.branches}
              subtitle="Khu vực / văn phòng"
              icon={<EnvironmentOutlined />}
              accent="primary"
              index={0}
            />
          </div>
        </Col>
        <Col xs={12} md={6}>
          <div onClick={() => handleSelectSection("categories")} style={{ cursor: "pointer" }}>
            <StatCard
              title="Lĩnh vực & Chuyên ngành"
              value={counts.categories}
              subtitle="Cây ngành nghề 2 tầng"
              icon={<AppstoreOutlined />}
              accent="info"
              index={1}
            />
          </div>
        </Col>
        <Col xs={12} md={6}>
          <div onClick={() => handleSelectSection("job-positions")} style={{ cursor: "pointer" }}>
            <StatCard
              title="Vị trí tuyển dụng"
              value={counts.positions}
              subtitle="Chức danh chuẩn hóa"
              icon={<SolutionOutlined />}
              accent="success"
              index={2}
            />
          </div>
        </Col>
        <Col xs={12} md={6}>
          <div onClick={() => handleSelectSection("job-levels")} style={{ cursor: "pointer" }}>
            <StatCard
              title="Cấp bậc (Level)"
              value={counts.levels}
              subtitle="Thang cấp bậc nội bộ"
              icon={<OrderedListOutlined />}
              accent="warning"
              index={3}
            />
          </div>
        </Col>
      </Row>

      {/* Thanh sơ đồ luồng 1 dòng giúp người mới nhìn là hiểu ngay */}
      <div
        style={{
          background: "#EFF6FF",
          border: "1px solid #BFDBFE",
          borderRadius: appTheme.radius.md,
          padding: "10px 16px",
          marginBottom: 16,
          display: "flex",
          alignItems: "center",
          gap: 10,
          flexWrap: "wrap",
          fontSize: 13,
          color: "#1E3A8A",
        }}
      >
        <InfoCircleOutlined style={{ color: appTheme.colors.primary, fontSize: 16 }} />
        <Text strong style={{ color: "#1E3A8A", fontSize: 13 }}>
          Luồng vận hành:
        </Text>
        <Space size={6} wrap>
          <Tag color="blue" style={{ margin: 0, borderRadius: 8 }}>1. Chi nhánh</Tag>
          <ArrowRightOutlined style={{ fontSize: 11, color: "#60A5FA" }} />
          <Tag color="blue" style={{ margin: 0, borderRadius: 8 }}>2. Lĩnh vực</Tag>
          <ArrowRightOutlined style={{ fontSize: 11, color: "#60A5FA" }} />
          <Tag color="blue" style={{ margin: 0, borderRadius: 8 }}>3. Vị trí + 4. Cấp bậc</Tag>
          <ArrowRightOutlined style={{ fontSize: 11, color: "#60A5FA" }} />
          <Tag color="green" style={{ margin: 0, borderRadius: 8, fontWeight: 600 }}>HR đăng tin</Tag>
          <ArrowRightOutlined style={{ fontSize: 11, color: "#60A5FA" }} />
          <Tag color="purple" style={{ margin: 0, borderRadius: 8 }}>5. Tiêu chí + 6. Kỹ năng AI</Tag>
        </Space>
      </div>

      {/* Khối 2 cột Master–Detail theo chuẩn Surface Card Light Mode */}
      <div
        style={{
          background: appTheme.colors.surface,
          border: `1px solid ${appTheme.colors.border}`,
          borderRadius: appTheme.radius.lg,
          boxShadow: appTheme.shadow.card,
          overflow: "hidden",
        }}
      >
        <Row gutter={0}>
          <Col
            xs={24}
            lg={6}
            style={{
              background: "#F8FAFC",
              borderRight: `1px solid ${appTheme.colors.border}`,
              padding: "20px 14px",
            }}
          >
            {renderNavGroup(
              "Cơ cấu tuyển dụng công ty",
              SECTIONS.filter((s) => s.group === "company"),
            )}
            {renderNavGroup(
              "Cấu hình lõi chấm điểm AI",
              SECTIONS.filter((s) => s.group === "ai"),
            )}
          </Col>

          <Col xs={24} lg={18} style={{ padding: "20px 24px", minWidth: 0, overflow: "hidden" }}>
            <div
              style={{
                paddingBottom: 14,
                marginBottom: 12,
                borderBottom: `1px solid ${appTheme.colors.border}`,
                display: "flex",
                alignItems: "center",
                justifyContent: "space-between",
                flexWrap: "wrap",
                gap: 8,
              }}
            >
              <div>
                <Space size={8} align="center">
                  <span style={{ color: appTheme.colors.primary, fontSize: 18 }}>
                    {activeSection.icon}
                  </span>
                  <Title level={4} style={{ margin: 0, color: appTheme.colors.textPrimary, fontSize: 18 }}>
                    {activeSection.label}
                  </Title>
                </Space>
                <Text type="secondary" style={{ display: "block", fontSize: 13, marginTop: 4 }}>
                  {activeSection.usageHint}
                </Text>
              </div>
            </div>

            {renderSectionContent()}
          </Col>
        </Row>
      </div>
    </PageContainer>
  );
}
