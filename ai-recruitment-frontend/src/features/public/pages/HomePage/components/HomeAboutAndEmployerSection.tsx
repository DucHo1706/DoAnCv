import { Button, Col, Row, Space, Tag, Typography } from "antd";
import {
  ArrowRightOutlined,
  BankOutlined,
  CheckCircleOutlined,
  RadarChartOutlined,
  FileSearchOutlined,
  SafetyCertificateOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import { appTheme } from "../../../../../constants/theme";

const { Title, Paragraph, Text } = Typography;

const FUNNEL_STEPS = [
  {
    step: "BƯỚC 01",
    title: "Đọc & Chuẩn hóa CV đa bố cục",
    desc: "Bóc tách PDF, DOCX và ảnh scan tiếng Việt có kiểm soát chất lượng OCR trước khi chấm điểm.",
    icon: <FileSearchOutlined />,
  },
  {
    step: "BƯỚC 02",
    title: "Chấm điểm đa tiêu chí có dẫn chứng",
    desc: "Đánh giá Năng lực & Cảnh báo theo trọng số vị trí kết hợp khai phá kỹ năng Apriori & HUIM.",
    icon: <RadarChartOutlined />,
  },
  {
    step: "BƯỚC 03",
    title: "Kết nối & Gợi ý phỏng vấn",
    desc: "Xếp hạng ứng viên minh bạch cho HR, đồng thời tạo Gợi ý phỏng vấn bám sát hồ sơ thực tế.",
    icon: <SafetyCertificateOutlined />,
  },
];

const COMMITMENTS = [
  "Tách bạch 3 không gian làm việc: Ứng viên, Nhà tuyển dụng và Quản trị viên.",
  "Bảo vệ dữ liệu cá nhân: ẩn thông tin liên hệ trong Kho ứng viên khi chưa được cho phép.",
  "Cập nhật tiến độ phân tích AI và trạng thái hồ sơ theo thời gian thực.",
];

export function HomeAboutAndEmployerSection() {
  return (
    <>
      {/* About RecruitInsight AI + 3-Step Conversion Funnel */}
      <section
        id="about"
        style={{
          background: appTheme.colors.background,
          borderTop: `1px solid ${appTheme.colors.border}`,
          padding: "56px 16px",
        }}
      >
        <div style={{ maxWidth: 1240, margin: "0 auto" }}>
          <Row gutter={[36, 28]} align="top">
            <Col xs={24} lg={10}>
              <Tag
                style={{
                  margin: 0,
                  borderRadius: appTheme.radius.sm,
                  background: appTheme.colors.primarySoft,
                  borderColor: "#BFDBFE",
                  color: appTheme.colors.primary,
                  fontWeight: 600,
                }}
              >
                Về RecruitInsight AI
              </Tag>
              <Title
                level={2}
                style={{
                  margin: "12px 0 12px",
                  fontSize: 26,
                  lineHeight: 1.3,
                  fontWeight: 700,
                  color: appTheme.colors.textPrimary,
                }}
              >
                Nền tảng tuyển dụng ứng dụng AI minh bạch cho doanh nghiệp và ứng viên Việt Nam
              </Title>
              <Paragraph style={{ fontSize: 14, color: appTheme.colors.textSecondary, lineHeight: 1.65 }}>
                RecruitInsight AI giải quyết bài toán sàng lọc hồ sơ thủ công tốn thời gian và thiếu
                nhất quán. Mọi điểm số đánh giá đều kèm dẫn chứng trích từ CV để cả ứng viên lẫn nhà
                tuyển dụng đều có thể kiểm chứng rõ ràng.
              </Paragraph>

              <div style={{ display: "flex", flexDirection: "column", gap: 10, marginTop: 18 }}>
                {COMMITMENTS.map((item) => (
                  <div key={item} style={{ display: "flex", alignItems: "flex-start", gap: 10 }}>
                    <CheckCircleOutlined
                      style={{ color: appTheme.colors.success, fontSize: 16, marginTop: 3, flexShrink: 0 }}
                    />
                    <Text style={{ fontSize: 14, color: appTheme.colors.textPrimary }}>{item}</Text>
                  </div>
                ))}
              </div>
            </Col>

            <Col xs={24} lg={14}>
              <div style={{ display: "flex", flexDirection: "column", gap: 14 }}>
                {FUNNEL_STEPS.map((item) => (
                  <div
                    key={item.step}
                    style={{
                      display: "flex",
                      alignItems: "flex-start",
                      gap: 16,
                      background: appTheme.colors.surface,
                      border: `1px solid ${appTheme.colors.border}`,
                      borderRadius: appTheme.radius.md,
                      padding: 20,
                      boxShadow: appTheme.shadow.card,
                    }}
                  >
                    <div
                      style={{
                        width: 44,
                        height: 44,
                        borderRadius: appTheme.radius.md,
                        background: appTheme.colors.primarySoft,
                        color: appTheme.colors.primary,
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                        fontSize: 20,
                        flexShrink: 0,
                      }}
                    >
                      {item.icon}
                    </div>
                    <div style={{ minWidth: 0 }}>
                      <Space size={8} wrap>
                        <Text
                          strong
                          className="tabular-nums"
                          style={{ fontSize: 11.5, color: appTheme.colors.primary, letterSpacing: "0.04em" }}
                        >
                          {item.step}
                        </Text>
                        <Text strong style={{ fontSize: 15.5, color: appTheme.colors.textPrimary }}>
                          {item.title}
                        </Text>
                      </Space>
                      <Paragraph
                        type="secondary"
                        style={{ margin: "6px 0 0", fontSize: 13.5, lineHeight: 1.55 }}
                      >
                        {item.desc}
                      </Paragraph>
                    </div>
                  </div>
                ))}
              </div>
            </Col>
          </Row>
        </div>
      </section>

      {/* Employer CTA Band */}
      <section
        id="employers"
        style={{
          background: appTheme.colors.surface,
          borderTop: `1px solid ${appTheme.colors.border}`,
          padding: "44px 16px",
        }}
      >
        <div style={{ maxWidth: 1240, margin: "0 auto" }}>
          <div
            style={{
              background: "#0F172A",
              borderRadius: appTheme.radius.lg,
              padding: "32px 36px",
              display: "flex",
              justifyContent: "space-between",
              alignItems: "center",
              flexWrap: "wrap",
              gap: 24,
            }}
          >
            <div style={{ maxWidth: 660 }}>
              <Space size={8} style={{ color: "#60A5FA", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>
                <BankOutlined />
                <span>Dành cho Doanh nghiệp & HR</span>
              </Space>
              <Title level={2} style={{ color: "#FFFFFF", margin: "8px 0 8px", fontSize: 24, fontWeight: 700 }}>
                Đăng tin tuyển dụng & quản lý chiến dịch tập trung trên một hệ thống
              </Title>
              <Text style={{ color: "#CBD5E1", fontSize: 14 }}>
                Tạo bộ tiêu chí đánh giá riêng, so sánh ứng viên song song, đặt lịch phỏng vấn và xây
                dựng Kho ứng viên tiềm năng cho nhiều chi nhánh.
              </Text>
            </div>
            <Link to="/recruiter/dashboard">
              <Button
                type="primary"
                size="large"
                icon={<ArrowRightOutlined />}
                iconPosition="end"
                style={{ fontWeight: 600, height: 44, padding: "0 22px" }}
              >
                Vào cổng Nhà tuyển dụng
              </Button>
            </Link>
          </div>
        </div>
      </section>
    </>
  );
}
