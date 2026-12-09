import { ArrowLeftOutlined, LockOutlined, MailOutlined, SafetyCertificateOutlined } from "@ant-design/icons";
import { Alert, Button, Checkbox, Form, Input, Space, Typography, message } from "antd";
import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { authService } from "../services/authService";
import { getSafeRedirectPath } from "../../../core/auth/redirectGuard";

const { Title, Paragraph, Link, Text } = Typography;

type VerificationStep = "credentials" | "email-otp" | "device-otp";

function LoginPage() {
  const navigate = useNavigate();
  const [messageApi, contextHolder] = message.useMessage();
  const [loading, setLoading] = useState(false);
  const [resending, setResending] = useState(false);

  const [step, setStep] = useState<VerificationStep>("credentials");
  const [pendingEmail, setPendingEmail] = useState("");
  const [maskedEmail, setMaskedEmail] = useState("");
  const [stepNotice, setStepNotice] = useState("");
  const [otpValue, setOtpValue] = useState("");
  const [trustDevice, setTrustDevice] = useState(true);

  const finishLoginRedirect = (role?: string) => {
    const queryParams = new URLSearchParams(window.location.search);
    const redirectUrl = queryParams.get("redirect");
    navigate(getSafeRedirectPath(redirectUrl, role), { replace: true });
  };

  const handleLogin = async (values: { email: string; password: string }) => {
    setLoading(true);
    try {
      const response = await authService.login(values);

      if (response?.requiresEmailVerification) {
        setPendingEmail(response.email || values.email);
        setMaskedEmail(response.maskedEmail || values.email);
        setStepNotice(
          response.message || "Tài khoản chưa xác minh email. Vui lòng nhập mã OTP 6 số đã gửi tới hộp thư của bạn."
        );
        setOtpValue("");
        setStep("email-otp");
        return;
      }

      if (response?.requiresDeviceVerification) {
        setPendingEmail(response.email || values.email);
        setMaskedEmail(response.maskedEmail || values.email);
        setStepNotice(
          response.message || "Phát hiện đăng nhập từ thiết bị mới. Vui lòng nhập mã xác minh 6 số đã gửi về email."
        );
        setOtpValue("");
        setStep("device-otp");
        return;
      }

      messageApi.success("Đăng nhập thành công! Đang chuyển vào hệ thống...");
      finishLoginRedirect(response.role);
    } catch (error: any) {
      messageApi.error(
        error.response?.data?.message || "Đăng nhập thất bại. Vui lòng kiểm tra lại."
      );
    } finally {
      setLoading(false);
    }
  };

  const handleVerifyEmailOtp = async () => {
    if (!otpValue.trim()) {
      messageApi.warning("Vui lòng nhập mã xác minh 6 số.");
      return;
    }
    setLoading(true);
    try {
      const res = await authService.verifyEmailOtp({ email: pendingEmail, otp: otpValue.trim() });
      messageApi.success(res?.message || "Xác minh email thành công! Vui lòng đăng nhập lại.");
      setStep("credentials");
      setOtpValue("");
    } catch (error: any) {
      messageApi.error(error.response?.data?.message || "Mã xác minh không chính xác hoặc đã hết hạn.");
    } finally {
      setLoading(false);
    }
  };

  const handleResendEmailOtp = async () => {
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

  const handleVerifyDeviceOtp = async () => {
    if (!otpValue.trim()) {
      messageApi.warning("Vui lòng nhập mã xác minh thiết bị 6 số.");
      return;
    }
    setLoading(true);
    try {
      const response = await authService.verifyDeviceOtp({
        email: pendingEmail,
        otp: otpValue.trim(),
        trustDevice,
      });
      messageApi.success("Xác minh thiết bị mới thành công! Đang vào hệ thống...");
      finishLoginRedirect(response.role);
    } catch (error: any) {
      messageApi.error(error.response?.data?.message || "Mã xác minh thiết bị không chính xác.");
    } finally {
      setLoading(false);
    }
  };

  if (step === "email-otp" || step === "device-otp") {
    const isDeviceStep = step === "device-otp";
    return (
      <>
        {contextHolder}
        <div>
          <Text style={{ color: "#2563EB", fontWeight: 600, fontSize: 14, display: "block", marginBottom: 8 }}>
            {isDeviceStep ? "Bảo mật thiết bị mới" : "Xác minh email lần đầu"}
          </Text>

          <Title level={2} style={{ marginBottom: 8 }}>
            {isDeviceStep ? "Xác minh đăng nhập" : "Nhập mã xác minh email"}
          </Title>

          <Alert
            type={isDeviceStep ? "warning" : "info"}
            showIcon
            icon={<SafetyCertificateOutlined />}
            message={stepNotice}
            description={`Mã OTP 6 số đã được gửi tới ${maskedEmail || pendingEmail}.`}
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
                onPressEnter={isDeviceStep ? handleVerifyDeviceOtp : handleVerifyEmailOtp}
                placeholder="Nhập 6 số OTP từ email"
                style={{ letterSpacing: 6, fontWeight: 700, textAlign: "center", fontSize: 18 }}
              />
            </div>

            {isDeviceStep && (
              <Checkbox checked={trustDevice} onChange={(e) => setTrustDevice(e.target.checked)}>
                Tin cậy thiết bị này trong 30 ngày (không hỏi lại mã trên trình duyệt này)
              </Checkbox>
            )}

            <Button
              type="primary"
              block
              size="large"
              loading={loading}
              onClick={isDeviceStep ? handleVerifyDeviceOtp : handleVerifyEmailOtp}
              style={{ background: "#2563EB", borderColor: "#2563EB" }}
            >
              {isDeviceStep ? "Xác nhận & Đăng nhập" : "Xác minh email"}
            </Button>

            {!isDeviceStep && (
              <Button block size="large" loading={resending} onClick={handleResendEmailOtp}>
                Gửi lại mã xác minh
              </Button>
            )}

            <Button
              type="link"
              icon={<ArrowLeftOutlined />}
              onClick={() => {
                setStep("credentials");
                setOtpValue("");
              }}
              style={{ padding: 0, color: "#64748B" }}
            >
              Quay lại đăng nhập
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
          Chào mừng trở lại
        </Text>

        <Title level={2} style={{ marginBottom: 8 }}>
          Đăng nhập hệ thống
        </Title>

        <Paragraph type="secondary" style={{ marginBottom: 28, lineHeight: 1.7 }}>
          Nhập email và mật khẩu của bạn để truy cập vào hệ thống quản trị tuyển dụng.
        </Paragraph>

        <Form layout="vertical" onFinish={handleLogin} requiredMark={false}>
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
              placeholder="name@example.com"
            />
          </Form.Item>

          <Form.Item
            label="Mật khẩu"
            name="password"
            rules={[{ required: true, message: "Vui lòng nhập mật khẩu" }]}
          >
            <Input.Password
              size="large"
              prefix={<LockOutlined style={{ color: "#94A3B8" }} />}
              placeholder="********"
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
              Đăng nhập
            </Button>
          </Form.Item>

          <Button
            block
            size="large"
            type="link"
            onClick={() => navigate("/forgot-password")}
            style={{ marginBottom: 8, color: "#2563EB" }}
          >
            Quên mật khẩu?
          </Button>
        </Form>

        <Paragraph style={{ marginTop: 24, marginBottom: 0, textAlign: "center" }}>
          Chưa có tài khoản?{" "}
          <Link onClick={() => navigate("/register")} style={{ color: "#2563EB" }}>
            Đăng ký ngay
          </Link>
        </Paragraph>
      </div>
    </>
  );
}

export default LoginPage;
