import { Space, Typography } from "antd";
import type { ReactNode } from "react";
import { appTheme } from "../../constants/theme";

const { Title, Paragraph } = Typography;

type PageContainerProps = {
  title?: string;
  subtitle?: string;
  extra?: ReactNode;
  children: ReactNode;
};

function PageContainer({ title, subtitle, extra, children }: PageContainerProps) {
  return (
    <div>
      {title || subtitle || extra ? (
        <div
          style={{
            marginBottom: 20,
            display: "flex",
            justifyContent: "space-between",
            alignItems: "flex-end",
            gap: 16,
            flexWrap: "wrap",
          }}
        >
          <Space direction="vertical" size={2} style={{ minWidth: 0 }}>
            {title ? (
              <Title
                level={3}
                style={{
                  margin: 0,
                  color: appTheme.colors.textPrimary,
                  fontWeight: 700,
                  fontSize: 22,
                  lineHeight: 1.3,
                  letterSpacing: "-0.02em",
                }}
              >
                {title}
              </Title>
            ) : null}
            {subtitle ? (
              <Paragraph
                type="secondary"
                style={{
                  margin: 0,
                  fontSize: 13.5,
                  color: appTheme.colors.textSecondary,
                }}
              >
                {subtitle}
              </Paragraph>
            ) : null}
          </Space>

          {extra ? (
            <div style={{ display: "flex", alignItems: "center", gap: 8, flexWrap: "wrap" }}>
              {extra}
            </div>
          ) : null}
        </div>
      ) : null}

      {children}
    </div>
  );
}

export default PageContainer;
