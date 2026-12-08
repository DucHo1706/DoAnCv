import { Button, Col, Input, Row, Select, Space, Typography } from "antd";
import {
  ArrowRightOutlined,
  BankOutlined,
  EnvironmentOutlined,
  FileSearchOutlined,
  AppstoreOutlined,
  RightOutlined,
  RiseOutlined,
  SearchOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import { AiCoreIcon } from "../../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../../constants/theme";

const { Title, Text } = Typography;

type HomeHeroSectionProps = {
  keyword: string;
  onKeywordChange: (value: string) => void;
  selectedBranch: string;
  onBranchChange: (value: string) => void;
  selectedCategory: string;
  onCategoryChange: (value: string) => void;
  branches: string[];
  categories: { name: string; count: number }[];
  totalJobs: number;
  onSubmitSearch: () => void;
};

const FALLBACK_CATEGORIES = [
  { name: "Công nghệ thông tin", count: 0 },
  { name: "Kinh doanh / Bán hàng", count: 0 },
  { name: "Marketing / Truyền thông", count: 0 },
  { name: "Kế toán / Tài chính", count: 0 },
  { name: "Nhân sự / Hành chính", count: 0 },
  { name: "Thiết kế / Sản phẩm", count: 0 },
];

export function HomeHeroSection({
  keyword,
  onKeywordChange,
  selectedBranch,
  onBranchChange,
  selectedCategory,
  onCategoryChange,
  branches,
  categories,
  totalJobs,
  onSubmitSearch,
}: HomeHeroSectionProps) {
  const todayFormatted = new Date().toLocaleDateString("vi-VN", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  });

  const displayCategories =
    categories.length > 0 ? categories.slice(0, 6) : FALLBACK_CATEGORIES;

  return (
    <section
      style={{
        background: "linear-gradient(180deg, #0F172A 0%, #1E293B 100%)",
        color: "#FFFFFF",
        borderBottom: `1px solid ${appTheme.colors.border}`,
        padding: "44px 16px 48px",
      }}
    >
      <div style={{ maxWidth: 1240, margin: "0 auto" }}>
        {/* Headline + Search Bar */}
        <div style={{ maxWidth: 860, margin: "0 auto", textAlign: "center" }}>
          <Title
            level={1}
            style={{
              color: "#FFFFFF",
              margin: 0,
              fontSize: "clamp(26px, 4vw, 38px)",
              lineHeight: 1.25,
              fontWeight: 700,
              letterSpacing: "-0.015em",
            }}
          >
            Tìm việc làm nhanh, đánh giá độ phù hợp CV{" "}
            <span style={{ color: "#60A5FA" }}>bằng AI</span>
          </Title>
          <Text
            style={{
              display: "block",
              marginTop: 10,
              fontSize: 15,
              color: "#CBD5E1",
            }}
          >
            Kết nối ứng viên với cơ hội việc làm minh bạch — chấm điểm theo tiêu chí thực tế của từng vị trí.
          </Text>

          {/* White Pill Search Container */}
          <form
            onSubmit={(e) => {
              e.preventDefault();
              onSubmitSearch();
            }}
            style={{
              marginTop: 24,
              background: appTheme.colors.surface,
              borderRadius: appTheme.radius.md,
              padding: 8,
              boxShadow: "0 12px 32px rgba(15, 23, 42, 0.22)",
            }}
          >
            <Row gutter={[8, 8]} align="middle">
              <Col xs={24} md={12}>
                <Input
                  size="large"
                  allowClear
                  variant="borderless"
                  prefix={<SearchOutlined style={{ color: appTheme.colors.textMuted }} />}
                  placeholder="Vị trí tuyển dụng, kỹ năng (VD: Backend .NET, React...)"
                  value={keyword}
                  onChange={(e) => onKeywordChange(e.target.value)}
                />
              </Col>
              <Col xs={24} md={7}>
                <Select
                  size="large"
                  allowClear
                  style={{ width: "100%", textAlign: "left" }}
                  placeholder={
                    <Space size={6}>
                      <EnvironmentOutlined style={{ color: appTheme.colors.textMuted }} />
                      <span>Tất cả địa điểm</span>
                    </Space>
                  }
                  value={selectedBranch || undefined}
                  onChange={(val) => onBranchChange(val ?? "")}
                  options={branches.map((b) => ({ value: b, label: b }))}
                />
              </Col>
              <Col xs={24} md={5}>
                <Button
                  type="primary"
                  htmlType="submit"
                  size="large"
                  icon={<SearchOutlined />}
                  block
                  style={{ fontWeight: 600, height: 42 }}
                >
                  Tìm kiếm
                </Button>
              </Col>
            </Row>
          </form>
        </div>

        {/* 2-Column Hero Panel: Popular Categories (Left) + Market Snapshot & AI CTA (Right) */}
        <Row gutter={[16, 16]} style={{ marginTop: 32 }}>
          <Col xs={24} lg={8}>
            <div
              style={{
                background: appTheme.colors.surface,
                borderRadius: appTheme.radius.md,
                padding: 16,
                height: "100%",
                color: appTheme.colors.textPrimary,
              }}
            >
              <div
                style={{
                  display: "flex",
                  justifyContent: "space-between",
                  alignItems: "center",
                  paddingBottom: 10,
                  marginBottom: 8,
                  borderBottom: `1px solid ${appTheme.colors.border}`,
                }}
              >
                <Text
                  strong
                  style={{
                    fontSize: 12,
                    letterSpacing: "0.05em",
                    textTransform: "uppercase",
                    color: appTheme.colors.textSecondary,
                  }}
                >
                  Ngành nghề phổ biến
                </Text>
                {selectedCategory && (
                  <Button
                    type="link"
                    size="small"
                    style={{ padding: 0, height: "auto" }}
                    onClick={() => onCategoryChange("")}
                  >
                    Xem tất cả
                  </Button>
                )}
              </div>

              <div style={{ display: "flex", flexDirection: "column", gap: 2 }}>
                {displayCategories.map((cat) => {
                  const active = selectedCategory === cat.name;
                  return (
                    <button
                      key={cat.name}
                      type="button"
                      onClick={() => {
                        onCategoryChange(active ? "" : cat.name);
                        onSubmitSearch();
                      }}
                      style={{
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "space-between",
                        width: "100%",
                        padding: "9px 10px",
                        border: "none",
                        borderRadius: appTheme.radius.sm,
                        background: active ? appTheme.colors.primarySoft : "transparent",
                        color: active ? appTheme.colors.primary : appTheme.colors.textPrimary,
                        fontWeight: active ? 600 : 500,
                        fontSize: 14,
                        cursor: "pointer",
                        textAlign: "left",
                        transition: "background-color 150ms cubic-bezier(0.16, 1, 0.3, 1)",
                      }}
                    >
                      <span style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                        {cat.name}
                      </span>
                      <Space size={6} style={{ color: appTheme.colors.textMuted, fontSize: 12, flexShrink: 0 }}>
                        {cat.count > 0 && <span className="tabular-nums">{cat.count}</span>}
                        <RightOutlined style={{ fontSize: 11 }} />
                      </Space>
                    </button>
                  );
                })}
              </div>
            </div>
          </Col>

          <Col xs={24} lg={16}>
            <div
              style={{
                background: "rgba(30, 41, 59, 0.72)",
                border: "1px solid rgba(148, 163, 184, 0.22)",
                borderRadius: appTheme.radius.md,
                padding: 24,
                height: "100%",
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div>
                <div
                  style={{
                    display: "flex",
                    justifyContent: "space-between",
                    alignItems: "center",
                    flexWrap: "wrap",
                    gap: 8,
                  }}
                >
                  <Space size={8}>
                    <RiseOutlined style={{ color: "#34D399", fontSize: 16 }} />
                    <Text strong style={{ color: "#34D399", fontSize: 14 }}>
                      Thị trường việc làm hôm nay
                    </Text>
                  </Space>
                  <span
                    className="tabular-nums"
                    style={{
                      background: "rgba(255, 255, 255, 0.1)",
                      color: "#CBD5E1",
                      fontSize: 12,
                      fontWeight: 500,
                      padding: "3px 10px",
                      borderRadius: appTheme.radius.sm,
                    }}
                  >
                    {todayFormatted}
                  </span>
                </div>

                {/* Live Market Counters */}
                <Row gutter={[12, 12]} style={{ marginTop: 18 }}>
                  {[
                    {
                      label: "Việc làm đang tuyển",
                      value: totalJobs,
                      icon: <FileSearchOutlined style={{ color: "#60A5FA" }} />,
                    },
                    {
                      label: "Lĩnh vực đang mở",
                      value: categories.length,
                      icon: <AppstoreOutlined style={{ color: "#34D399" }} />,
                    },
                    {
                      label: "Chi nhánh tuyển dụng",
                      value: branches.length,
                      icon: <BankOutlined style={{ color: "#FBBF24" }} />,
                    },
                  ].map((stat) => (
                    <Col xs={24} sm={8} key={stat.label}>
                      <div
                        style={{
                          background: "rgba(15, 23, 42, 0.55)",
                          border: "1px solid rgba(255, 255, 255, 0.08)",
                          borderRadius: appTheme.radius.md,
                          padding: "14px 16px",
                        }}
                      >
                        <Space size={6} style={{ fontSize: 12, color: "#94A3B8" }}>
                          {stat.icon}
                          <span>{stat.label}</span>
                        </Space>
                        <div
                          className="tabular-nums"
                          style={{ fontSize: 26, fontWeight: 700, color: "#FFFFFF", marginTop: 4 }}
                        >
                          {stat.value}
                        </div>
                      </div>
                    </Col>
                  ))}
                </Row>
              </div>

              {/* AI CV Analysis Highlight Banner */}
              <div
                style={{
                  background: "rgba(37, 99, 235, 0.18)",
                  border: "1px solid rgba(96, 165, 250, 0.3)",
                  borderRadius: appTheme.radius.md,
                  padding: "16px 18px",
                  display: "flex",
                  justifyContent: "space-between",
                  alignItems: "center",
                  flexWrap: "wrap",
                  gap: 14,
                }}
              >
                <div style={{ display: "flex", alignItems: "center", gap: 12, minWidth: 0, flex: "1 1 260px" }}>
                  <div
                    style={{
                      width: 40,
                      height: 40,
                      borderRadius: appTheme.radius.sm,
                      background: "#FFFFFF",
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      flexShrink: 0,
                    }}
                  >
                    <AiCoreIcon size={24} />
                  </div>
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontSize: 14.5, fontWeight: 600, color: "#FFFFFF" }}>
                      Kiểm tra mức độ phù hợp CV bằng AI trước khi ứng tuyển
                    </div>
                    <div style={{ fontSize: 12.5, color: "#CBD5E1", marginTop: 2 }}>
                      Đọc CV PDF/DOCX đa cột · Năng lực & Cảnh báo · Gợi ý phỏng vấn
                    </div>
                  </div>
                </div>
                <Link to="/candidate/cv-analysis">
                  <Button
                    type="primary"
                    icon={<ArrowRightOutlined />}
                    iconPosition="end"
                    style={{
                      background: appTheme.colors.success,
                      borderColor: appTheme.colors.success,
                      fontWeight: 600,
                    }}
                  >
                    Phân tích CV ngay
                  </Button>
                </Link>
              </div>
            </div>
          </Col>
        </Row>
      </div>
    </section>
  );
}
