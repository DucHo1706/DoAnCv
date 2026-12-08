import { Button, Col, Row, Tag, Typography } from "antd";
import { ArrowRightOutlined, FormOutlined } from "@ant-design/icons";
import { Link } from "react-router-dom";
import { AiCoreIcon } from "../../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../../constants/theme";

const { Title, Paragraph } = Typography;

export function HomeCvToolsSection() {
  return (
    <section
      id="cv-tools"
      style={{
        background: appTheme.colors.surface,
        borderTop: `1px solid ${appTheme.colors.border}`,
        padding: "52px 16px",
      }}
    >
      <div style={{ maxWidth: 1240, margin: "0 auto" }}>
        <div style={{ marginBottom: 24 }}>
          <Title level={2} style={{ margin: 0, fontSize: 24, fontWeight: 700, color: appTheme.colors.textPrimary }}>
            Cùng RecruitInsight AI xây dựng hồ sơ nổi bật
          </Title>
          <Paragraph type="secondary" style={{ margin: "6px 0 0", fontSize: 14 }}>
            Bộ công cụ tạo CV chuẩn ATS và đánh giá năng lực giúp bạn tự tin vượt qua vòng sàng lọc.
          </Paragraph>
        </div>

        <Row gutter={[20, 20]}>
          {/* Tool 1: CV Builder */}
          <Col xs={24} md={12}>
            <div
              style={{
                height: "100%",
                borderRadius: appTheme.radius.lg,
                border: `1px solid ${appTheme.colors.border}`,
                background: appTheme.colors.surfaceMuted,
                padding: 28,
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 16 }}>
                <div>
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
                    CV Builder chuẩn ATS
                  </Tag>
                  <Title level={3} style={{ margin: "12px 0 8px", fontSize: 20, fontWeight: 700 }}>
                    Tạo CV chuyên nghiệp & xuất PDF trong vài phút
                  </Title>
                  <Paragraph type="secondary" style={{ margin: 0, fontSize: 14 }}>
                    Bố cục mạch lạc giúp hệ thống AI và nhà tuyển dụng đọc chính xác kỹ năng, học vấn
                    và kinh nghiệm làm việc của bạn.
                  </Paragraph>
                </div>
                <div
                  style={{
                    width: 48,
                    height: 48,
                    borderRadius: appTheme.radius.md,
                    background: appTheme.colors.primary,
                    color: "#FFFFFF",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    fontSize: 22,
                    flexShrink: 0,
                  }}
                >
                  <FormOutlined />
                </div>
              </div>
              <div>
                <Link to="/candidate/cv-builder">
                  <Button type="primary" icon={<ArrowRightOutlined />} iconPosition="end" style={{ fontWeight: 600 }}>
                    Tạo CV ngay
                  </Button>
                </Link>
              </div>
            </div>
          </Col>

          {/* Tool 2: AI CV Analysis */}
          <Col xs={24} md={12}>
            <div
              style={{
                height: "100%",
                borderRadius: appTheme.radius.lg,
                border: "1px solid #BBF7D0",
                background: "#F0FDF4",
                padding: 28,
                display: "flex",
                flexDirection: "column",
                justifyContent: "space-between",
                gap: 20,
              }}
            >
              <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: 16 }}>
                <div>
                  <Tag
                    style={{
                      margin: 0,
                      borderRadius: appTheme.radius.sm,
                      background: "#DCFCE7",
                      borderColor: "#86EFAC",
                      color: "#15803D",
                      fontWeight: 600,
                    }}
                  >
                    Phân tích CV bằng AI
                  </Tag>
                  <Title level={3} style={{ margin: "12px 0 8px", fontSize: 20, fontWeight: 700 }}>
                    Đánh giá Năng lực & Cảnh báo, Ngôn từ & Gợi ý phỏng vấn
                  </Title>
                  <Paragraph type="secondary" style={{ margin: 0, fontSize: 14 }}>
                    Tải CV hiện có để nhận báo cáo đối chiếu chi tiết theo từng tiêu chí, kiểm tra
                    Ngôn từ & Chân thực và chuẩn bị câu hỏi phỏng vấn.
                  </Paragraph>
                </div>
                <div
                  style={{
                    width: 48,
                    height: 48,
                    borderRadius: appTheme.radius.md,
                    background: "#FFFFFF",
                    border: "1px solid #BBF7D0",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                    flexShrink: 0,
                  }}
                >
                  <AiCoreIcon size={26} />
                </div>
              </div>
              <div>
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
                    Kiểm tra CV ngay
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
