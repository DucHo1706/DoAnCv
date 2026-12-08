import { Col, Layout, Row, Space, Typography } from "antd";
import { Link } from "react-router-dom";
import { AiCoreIcon } from "../../components/common/AiCoreIcon";
import { appTheme } from "../../constants/theme";

const { Footer } = Layout;
const { Text } = Typography;

const linkStyle: React.CSSProperties = {
  color: "#94A3B8",
  fontSize: 13.5,
  display: "inline-block",
  transition: "color 150ms ease",
};

export function PublicFooter() {
  return (
    <Footer
      style={{
        background: "#0F172A",
        color: "#CBD5E1",
        borderTop: "1px solid #1E293B",
        padding: "48px 16px 28px",
      }}
    >
      <div style={{ maxWidth: 1240, margin: "0 auto" }}>
        <Row gutter={[32, 28]}>
          {/* Col 1: Brand */}
          <Col xs={24} sm={12} lg={7}>
            <Link to="/" style={{ display: "inline-flex", alignItems: "center", gap: 10 }}>
              <div
                style={{
                  width: 34,
                  height: 34,
                  borderRadius: appTheme.radius.sm,
                  background: "rgba(37, 99, 235, 0.2)",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                }}
              >
                <AiCoreIcon size={20} />
              </div>
              <span style={{ fontSize: 16, fontWeight: 700, color: "#FFFFFF" }}>
                RecruitInsight <span style={{ color: "#60A5FA" }}>AI</span>
              </span>
            </Link>
            <p style={{ marginTop: 12, fontSize: 13, lineHeight: 1.65, color: "#94A3B8" }}>
              Hệ thống tuyển dụng và đánh giá hồ sơ ứng viên ứng dụng AI OCR, chấm điểm đa tiêu chí
              có dẫn chứng và khai phá kỹ năng.
            </p>
          </Col>

          {/* Col 2: Candidates */}
          <Col xs={24} sm={12} lg={6}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#FFFFFF", textTransform: "uppercase", letterSpacing: "0.06em" }}>
              Dành cho Ứng viên
            </div>
            <Space direction="vertical" size={8} style={{ marginTop: 12 }}>
              <Link to="/jobs" style={linkStyle}>Tìm kiếm việc làm</Link>
              <Link to="/candidate/cv-builder" style={linkStyle}>Tạo CV chuẩn ATS</Link>
              <Link to="/candidate/cv-analysis" style={linkStyle}>Phân tích CV bằng AI</Link>
              <Link to="/my-applications" style={linkStyle}>Theo dõi hồ sơ ứng tuyển</Link>
            </Space>
          </Col>

          {/* Col 3: Employers */}
          <Col xs={24} sm={12} lg={6}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#FFFFFF", textTransform: "uppercase", letterSpacing: "0.06em" }}>
              Dành cho Nhà tuyển dụng
            </div>
            <Space direction="vertical" size={8} style={{ marginTop: 12 }}>
              <Link to="/recruiter/jobs/create" style={linkStyle}>Đăng tin tuyển dụng</Link>
              <Link to="/recruiter/applications" style={linkStyle}>Quản lý chiến dịch & ứng viên</Link>
              <Link to="/recruiter/talent-pool" style={linkStyle}>Kho ứng viên tiềm năng</Link>
              <Link to="/admin/dashboard" style={linkStyle}>Cổng Quản trị hệ thống</Link>
            </Space>
          </Col>

          {/* Col 4: Platform */}
          <Col xs={24} sm={12} lg={5}>
            <div style={{ fontSize: 12, fontWeight: 700, color: "#FFFFFF", textTransform: "uppercase", letterSpacing: "0.06em" }}>
              Thông tin nền tảng
            </div>
            <Space direction="vertical" size={8} style={{ marginTop: 12 }}>
              <Link to="/about" style={linkStyle}>Giới thiệu hệ thống</Link>
              <Link to="/jobs" style={linkStyle}>Việc làm mới nhất</Link>
              <Link to="/login" style={linkStyle}>Đăng nhập tài khoản</Link>
            </Space>
          </Col>
        </Row>

        <div
          style={{
            marginTop: 36,
            paddingTop: 20,
            borderTop: "1px solid #1E293B",
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            flexWrap: "wrap",
            gap: 12,
          }}
        >
          <Text style={{ fontSize: 12.5, color: "#64748B" }}>
            © {new Date().getFullYear()} RecruitInsight AI. Bảo lưu mọi quyền.
          </Text>
          <Text style={{ fontSize: 12.5, color: "#64748B" }}>
            Nền tảng Tuyển dụng & Phân tích CV Minh bạch
          </Text>
        </div>
      </div>
    </Footer>
  );
}
