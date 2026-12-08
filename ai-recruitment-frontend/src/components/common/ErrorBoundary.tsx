import React from "react";
import { Button, Result } from "antd";

interface ErrorBoundaryState {
  hasError: boolean;
}

export default class ErrorBoundary extends React.Component<
  { children: React.ReactNode },
  ErrorBoundaryState
> {
  constructor(props: { children: React.ReactNode }) {
    super(props);
    this.state = { hasError: false };
  }

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }

  componentDidCatch(error: Error, info: React.ErrorInfo) {
    console.error("Lỗi giao diện chưa được xử lý:", error, info.componentStack);
  }

  render() {
    if (this.state.hasError) {
      return (
        <div
          style={{
            minHeight: "100vh",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            background: "#F8FAFC",
            padding: 24,
          }}
        >
          <Result
            status="error"
            title="Đã xảy ra lỗi hiển thị"
            subTitle="Trang vừa gặp sự cố không mong muốn. Bạn có thể tải lại trang để tiếp tục."
            extra={[
              <Button
                key="reload"
                type="primary"
                onClick={() => window.location.reload()}
              >
                Tải lại trang
              </Button>,
              <Button
                key="home"
                onClick={() => {
                  window.location.href = "/";
                }}
              >
                Về trang chủ
              </Button>,
            ]}
          />
        </div>
      );
    }

    return this.props.children;
  }
}
