import { Avatar, Button, Space, Typography } from "antd";
import { DollarOutlined, EnvironmentOutlined, UserOutlined } from "@ant-design/icons";
import { AiCoreIcon } from "../../../../components/common/AiCoreIcon";
import { appTheme } from "../../../../constants/theme";

const { Text } = Typography;

type ChatbotMessageBubbleProps = {
  role: string;
  text: string;
  onNavigateInternal: (url: string) => void;
};

export function ChatbotMessageBubble({
  role,
  text,
  onNavigateInternal,
}: ChatbotMessageBubbleProps) {
  const isUser = role === "user";

  const parseInline = (raw: string) => {
    return raw.split(/(\*\*.*?\*\*|\[.*?\]\(.*?\))/g).map((part, i) => {
      if (part.startsWith("**") && part.endsWith("**")) {
        return (
          <strong key={i} style={{ color: isUser ? "#FFFFFF" : appTheme.colors.textPrimary }}>
            {part.slice(2, -2)}
          </strong>
        );
      }
      const linkMatch = part.match(/\[(.*?)\]\((.*?)\)/);
      if (linkMatch) {
        const [, linkText, url] = linkMatch;
        const isInternal = url.startsWith("/");
        const isSafeExternal = /^https?:\/\//i.test(url);
        if (!isInternal && !isSafeExternal) {
          return <span key={i}>{linkText}</span>;
        }
        return (
          <a
            key={i}
            href={url}
            onClick={(e) => {
              if (isInternal) {
                e.preventDefault();
                onNavigateInternal(url);
              }
            }}
            target={isInternal ? "_self" : "_blank"}
            rel={isInternal ? "" : "noopener noreferrer"}
            style={{
              color: isUser ? "#FFFFFF" : appTheme.colors.primary,
              fontWeight: 600,
              background: isUser ? "rgba(255,255,255,0.18)" : appTheme.colors.primarySoft,
              padding: "3px 10px",
              borderRadius: appTheme.radius.sm,
              display: "inline-block",
              marginTop: 6,
              border: isUser ? "1px solid rgba(255,255,255,0.25)" : "1px solid #BFDBFE",
            }}
          >
            {linkText}
          </a>
        );
      }
      return <span key={i}>{part}</span>;
    });
  };

  return (
    <div
      style={{
        marginBottom: 14,
        display: "flex",
        flexDirection: isUser ? "row-reverse" : "row",
        alignItems: "flex-start",
        gap: 8,
      }}
    >
      {isUser ? (
        <Avatar
          size={30}
          icon={<UserOutlined />}
          style={{ backgroundColor: appTheme.colors.textPrimary, flexShrink: 0 }}
        />
      ) : (
        <div
          style={{
            width: 30,
            height: 30,
            borderRadius: appTheme.radius.sm,
            background: appTheme.colors.surface,
            border: `1px solid ${appTheme.colors.border}`,
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            flexShrink: 0,
          }}
        >
          <AiCoreIcon size={18} />
        </div>
      )}

      <div
        style={{
          padding: "10px 14px",
          borderRadius: appTheme.radius.md,
          borderTopRightRadius: isUser ? 4 : appTheme.radius.md,
          borderTopLeftRadius: isUser ? appTheme.radius.md : 4,
          background: isUser ? appTheme.colors.primary : appTheme.colors.surface,
          color: isUser ? "#FFFFFF" : appTheme.colors.textPrimary,
          border: isUser ? "none" : `1px solid ${appTheme.colors.border}`,
          boxShadow: appTheme.shadow.card,
          maxWidth: "82%",
          fontSize: 13.5,
          lineHeight: 1.6,
          wordBreak: "break-word",
        }}
      >
        {text.split("\n").map((line, lineIdx) => {
          if (!line.trim()) return <div key={lineIdx} style={{ height: 6 }} />;

          if (line.includes("[RECOMMEND_JOB:")) {
            const match = line.match(
              /\[RECOMMEND_JOB:\s*(.*?)\s*\|\s*(.*?)\s*\|\s*(.*?)\s*\|\s*(.*?)\s*\]/
            );
            if (match) {
              const [, jobId, jobTitle, location, salary] = match;
              return (
                <div
                  key={lineIdx}
                  style={{
                    background: appTheme.colors.surfaceMuted,
                    border: `1px solid ${appTheme.colors.border}`,
                    borderRadius: appTheme.radius.sm,
                    padding: 12,
                    margin: "8px 0",
                    color: appTheme.colors.textPrimary,
                  }}
                >
                  <Text strong style={{ fontSize: 13, display: "block", marginBottom: 4 }}>
                    {jobTitle}
                  </Text>
                  <Space size={10} wrap style={{ fontSize: 12, color: appTheme.colors.textSecondary, marginBottom: 10 }}>
                    <span>
                      <EnvironmentOutlined style={{ marginRight: 4 }} />
                      {location}
                    </span>
                    <span style={{ color: "#047857", fontWeight: 600 }}>
                      <DollarOutlined style={{ marginRight: 4 }} />
                      {salary}
                    </span>
                  </Space>
                  <Button
                    type="primary"
                    size="small"
                    block
                    style={{ borderRadius: appTheme.radius.sm, height: 30, fontSize: 12, fontWeight: 600 }}
                    onClick={() => onNavigateInternal(`/jobs/${jobId}`)}
                  >
                    Xem chi tiết việc làm
                  </Button>
                </div>
              );
            }
          }

          const numberedMatch = line.match(/^(\d+\.)\s+(.*)/);
          if (numberedMatch) {
            return (
              <div
                key={lineIdx}
                style={{
                  display: "flex",
                  gap: 8,
                  marginTop: 8,
                  marginBottom: 4,
                  padding: "6px 10px",
                  background: isUser ? "rgba(255,255,255,0.12)" : appTheme.colors.surfaceMuted,
                  borderRadius: appTheme.radius.sm,
                  border: isUser ? "none" : `1px solid ${appTheme.colors.border}`,
                }}
              >
                <span style={{ fontWeight: 700, color: isUser ? "#FFFFFF" : appTheme.colors.primary }}>
                  {numberedMatch[1]}
                </span>
                <span>{parseInline(numberedMatch[2])}</span>
              </div>
            );
          }

          const bulletMatch = line.match(/^[*-]\s+(.*)/);
          if (bulletMatch) {
            return (
              <div key={lineIdx} style={{ display: "flex", gap: 8, marginLeft: 8, marginBottom: 4 }}>
                <span style={{ color: isUser ? "#FFFFFF" : appTheme.colors.primary }}>•</span>
                <span>{parseInline(bulletMatch[1])}</span>
              </div>
            );
          }

          return (
            <div key={lineIdx} style={{ marginBottom: 4 }}>
              {parseInline(line)}
            </div>
          );
        })}
      </div>
    </div>
  );
}
