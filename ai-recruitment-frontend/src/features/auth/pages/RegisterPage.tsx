import { LockOutlined, MailOutlined, SafetyCertificateOutlined, UserOutlined } from "@ant-design/icons";
import { Alert, Button, Form, Input, Space, Typography, message } from "antd";
import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { userService } from "../../admin/services/userService";
import { authService } from "../services/authService";

const { Title, Paragraph, Link, Text } = Typography;

function RegisterPage() {
  const navigate = useNavigate();
  const [messageApi, contextHolder] = message.useMessage();
  const [loading, setLoading] = useState(false);
  const [resending, setResending] = useState(false);

  const [pendingEmail, setPendingEmail] = useState<string | null>(null);
  const [maskedEmail, setMaskedEmail] = useState<string>("");
  const [otpValue, setOtpValue] = useState("");

  const handleRegister = async (values: any) => {
    setLoading(true);
    try {
      const res: any = await userService.registerCandidate({
        name: values.fullName,
        email: values.email,
        password: values.password,
        role: "Candidate",
        branchIds: [],
      });

      if (res?.requiresEmailVerification) {
        setPendingEmail(res.email || values.email);
        setMaskedEmail(res.maskedEmail || values.email);
        messageApi.success(res.message || "Đăng ký thành công! Vui lòng nhập mã xác minh email.");
        return;
      }

      messageApi.success("Đăng ký thành công! Vui lòng đăng nhập hệ thống.");
      navigate("/login");
    } catch (error: any) {
      const responseData = error.response?.data;
      if (responseData?.errors) {
        const errorMessages = Object.values(responseData.errors).flat().join(" - ");
        messageApi.error(errorMessages);
      } else {
        messageApi.error(
          responseData?.message || responseData || "Đăng ký thất bại. Vui lòng kiểm tra lại."
        );
      }
    } finally {
      setLoading(false);
    }
  };

  const handleVerifyEmail = async () => {
    if (!pendingEmail || !otpValue.trim()) {
      messageApi.warning("Vui lòng nhập mã xác minh 6 số.");
      return;
    }
    setLoading(true);
    try {
      const res = await authService.verifyEmailOtp({ email: pendingEmail, otp: otpValue.trim() });
      messageApi.success(res?.message || "Xác minh email thành công! Đang chuyển sang đăng nhập...");
      navigate("/login");
    } catch (error: any) {
      messageApi.error(error.response?.data?.message || "Mã xác minh không chính xác hoặc đã hết hạn.");
    } finally {
      setLoading(false);
    }
  };

  const handleResendOtp = async () => {
    if (!pendingEmail) return;
    setResending(true);
    try {
      const res = await authService.resendVerificationOtp(pendingEmail);
      messageApi.success(res?.message || "Đã gửi lại mã xác minh 6 số tới email của bạn.");
    } catch (error: any) {
      messageApi.error(error.response?.data?.message || "Chưa thể gửi lại mã lúc này.");
    } finally {
      setResending(false);
    }
  };

  if (pendingEmail) {
    return (
      <>
        {contextHolder}
        <div>
          <Text style={{ color: "#2563EB", fontWeight: 600, fontSize: 14, display: "block", marginBottom: 8 }}>
            Xác minh tài khoản mới
          </Text>
          <Title level={2} style={{ marginBottom: 8 }}>
            Nhập mã xác minh email
          </Title>
          <Alert
            type="info"
            showIcon
            icon={<SafetyCertificateOutlined />}
            message="Kiểm tra hộp thư của bạn"
            description={`Chúng tôi đã gửi mã OTP 6 số tới ${maskedEmail || pendingEmail}. Mã có hiệu lực trong 10 phút.`}
            style={{ marginBottom: 20, borderRadius: 12 }}
          />
          <Space direction="vertical" size={16} style={{ width: "100%" }}>
            <div>
              <Text strong style={{ display: "block", marginBottom: 8 }}>
                Mã xác minh (6 chữ số)
              </Text>
              <Input
                size="large"
                maxLength={6}
                value={otpValue}
                onChange={(e) => setOtpValue(e.target.value.replace(/\D/g, ""))}
                onPressEnter={handleVerifyEmail}
                placeholder="Nhập 6 số OTP"
                style={{ letterSpacing: 6, fontWeight: 700, textAlign: "center", fontSize: 18 }}
              />
            </div>

            <Button
              type="primary"
              block
              size="large"
              loading={loading}
              onClick={handleVerifyEmail}
              style={{ background: "#2563EB", borderColor: "#2563EB" }}
            >
              Xác minh & Hoàn tất đăng ký
            </Button>

            <Button block size="large" loading={resending} onClick={handleResendOtp}>
              Gửi lại mã xác minh
            </Button>
          </Space>
        </div>
      </>
    );
  }

  return (
    <>
      {contextHolder}

      <div>
        <Text
          style={{
            color: "#2563EB",
            fontWeight: 600,
            fontSize: 14,
            display: "block",
            marginBottom: 8,
          }}
        >
          Tạo tài khoản mới
        </Text>

        <Title level={2} style={{ marginBottom: 8 }}>
          Đăng ký tài khoản
        </Title>

        <Paragraph type="secondary" style={{ marginBottom: 28, lineHeight: 1.7 }}>
          Tạo tài khoản mới và xác minh email để bắt đầu trải nghiệm hệ thống tuyển dụng AI.
        </Paragraph>

        <Form layout="vertical" onFinish={handleRegister} requiredMark={false}>
          <Form.Item
            label="Họ và tên"
            name="fullName"
            rules={[
              { required: true, message: "Vui lòng nhập họ và tên" },
              { min: 3, message: "Họ và tên tối thiểu 3 ký tự" },
            ]}
          >
            <Input
              size="large"
              prefix={<UserOutlined style={{ color: "#94A3B8" }} />}
              placeholder="Nhập họ và tên"
            />
          </Form.Item>

          <Form.Item
            label="Email"
            name="email"
            rules={[
              { required: true, message: "Vui lòng nhập email" },
              { type: "email", message: "Email không đúng định dạng" },
            ]}
          >
            <Input
              size="large"
              prefix={<MailOutlined style={{ color: "#94A3B8" }} />}
              placeholder="Nhập email"
            />
          </Form.Item>

          <Form.Item
            label="Mật khẩu"
            name="password"
            rules={[
              { required: true, message: "Vui lòng nhập mật khẩu" },
              { min: 6, message: "Mật khẩu tối thiểu 6 ký tự" },
            ]}
          >
            <Input.Password
              size="large"
              prefix={<LockOutlined style={{ color: "#94A3B8" }} />}
              placeholder="Nhập mật khẩu"
            />
          </Form.Item>

          <Form.Item
            label="Xác nhận mật khẩu"
            name="confirmPassword"
            dependencies={["password"]}
            rules={[
              { required: true, message: "Vui lòng xác nhận mật khẩu" },
              ({ getFieldValue }) => ({
                validator(_, value) {
                  if (!value || getFieldValue("password") === value) {
                    return Promise.resolve();
                  }
                  return Promise.reject(new Error("Mật khẩu xác nhận không khớp"));
                },
              }),
            ]}
          >
            <Input.Password
              size="large"
              prefix={<LockOutlined style={{ color: "#94A3B8" }} />}
              placeholder="Nhập lại mật khẩu"
            />
          </Form.Item>

          <Form.Item style={{ marginBottom: 16 }}>
            <Button
              type="primary"
              htmlType="submit"
              block
              size="large"
              loading={loading}
              style={{ background: "#2563EB", borderColor: "#2563EB" }}
            >
              Đăng ký
            </Button>
          </Form.Item>
        </Form>

        <Paragraph style={{ marginBottom: 0, textAlign: "center" }}>
          Đã có tài khoản?{" "}
          <Link onClick={() => navigate("/login")} style={{ color: "#2563EB" }}>
            Đăng nhập ngay
          </Link>
        </Paragraph>
      </div>
    </>
  );
}

export default RegisterPage;
