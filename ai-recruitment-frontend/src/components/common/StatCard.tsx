import { Card, Typography } from "antd";
import { ArrowDownOutlined, ArrowUpOutlined } from "@ant-design/icons";
import type { CSSProperties, ReactNode } from "react";
import { appTheme } from "../../constants/theme";

const { Text } = Typography;

export type StatCardAccent = "primary" | "success" | "warning" | "error" | "info" | "accent";

export type StatCardTrend = {
  percent: number | null;
  direction: "up" | "down" | "flat";
};

type StatCardProps = {
  title: string;
  value: string | number;
  icon?: ReactNode;
  subtitle?: string;
  /** Semantic accent color for subtle icon tint. Defaults to "primary". */
  accent?: StatCardAccent;
  /** So sánh với kỳ trước, ví dụ +12% (xanh) hoặc -5% (đỏ). */
  trend?: StatCardTrend | null;
  /** Optional stagger index for entry animation when rendered in a grid (CSS var --i). */
  index?: number;
};

const ACCENT_MAP: Record<StatCardAccent, { fg: string; bg: string }> = {
  primary: { fg: appTheme.colors.primary, bg: appTheme.colors.primarySoft },
  success: { fg: appTheme.colors.success, bg: "#F0FDF4" },
  warning: { fg: appTheme.colors.warning, bg: "#FFFBEB" },
  error: { fg: appTheme.colors.error, bg: "#FEF2F2" },
  info: { fg: appTheme.colors.info, bg: "#F0F9FF" },
  accent: { fg: appTheme.colors.accent, bg: "#FFF7ED" },
};

function StatCard({
  title,
  value,
  icon,
  subtitle,
  accent = "primary",
  trend,
  index,
}: StatCardProps) {
  const { fg, bg } = ACCENT_MAP[accent];
  const showTrend = trend && trend.percent !== null && trend.direction !== "flat";
  const isUp = trend?.direction === "up";
  const trendColor = isUp ? appTheme.colors.success : appTheme.colors.error;
  const trendBg = isUp ? "#F0FDF4" : "#FEF2F2";

  return (
    <Card
      className="hover-card entry-anim"
      style={
        {
          borderRadius: appTheme.radius.md,
          border: `1px solid ${appTheme.colors.border}`,
          boxShadow: appTheme.shadow.card,
          background: appTheme.colors.surface,
          height: "100%",
          "--i": index ?? 0,
        } as CSSProperties
      }
      styles={{ body: { padding: "18px 20px" } }}
    >
      {/* Top row: Label + compact semantic icon */}
      <div
        style={{
          display: "flex",
          alignItems: "center",
          justifyContent: "space-between",
          gap: 12,
          marginBottom: 10,
        }}
      >
        <Text
          style={{
            fontSize: 13,
            fontWeight: 500,
            color: appTheme.colors.textSecondary,
          }}
        >
          {title}
        </Text>

        {icon ? (
          <div
            style={{
              width: 34,
              height: 34,
              borderRadius: appTheme.radius.sm,
              background: bg,
              color: fg,
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              fontSize: 16,
              flexShrink: 0,
            }}
          >
            {icon}
          </div>
        ) : null}
      </div>

      {/* Main Metric */}
      <div
        className="tabular-nums"
        style={{
          fontSize: 26,
          fontWeight: 700,
          lineHeight: 1.2,
          letterSpacing: "-0.02em",
          color: appTheme.colors.textPrimary,
          marginBottom: subtitle || showTrend ? 8 : 0,
        }}
      >
        {value}
      </div>

      {/* Footer: Trend pill + subtitle */}
      {subtitle || showTrend ? (
        <div
          style={{
            display: "flex",
            alignItems: "center",
            gap: 8,
            flexWrap: "wrap",
          }}
        >
          {showTrend ? (
            <span
              className="tabular-nums"
              style={{
                display: "inline-flex",
                alignItems: "center",
                gap: 3,
                fontSize: 12,
                fontWeight: 600,
                color: trendColor,
                background: trendBg,
                padding: "1px 7px",
                borderRadius: appTheme.radius.sm,
              }}
            >
              {isUp ? <ArrowUpOutlined style={{ fontSize: 10 }} /> : <ArrowDownOutlined style={{ fontSize: 10 }} />}
              {trend!.percent}%
            </span>
          ) : null}

          {subtitle ? (
            <Text style={{ fontSize: 12.5, color: appTheme.colors.textSecondary }}>
              {subtitle}
            </Text>
          ) : null}
        </div>
      ) : null}
    </Card>
  );
}

export default StatCard;
