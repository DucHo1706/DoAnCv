import React from "react";

interface AiCoreIconProps {
  size?: number;
  style?: React.CSSProperties;
  className?: string;
  spin?: boolean;
}

/**
 * Logo thương hiệu RecruitInsight AI (Option 1):
 * Monogram chữ R (#2563EB Royal Blue) kết hợp tia sáng AI Insight (#10B981 Emerald Green).
 */
export const AiCoreIcon: React.FC<AiCoreIconProps> = ({
  size = 24,
  style,
  className,
  spin = false,
}) => {
  const spinStyle: React.CSSProperties = spin
    ? {
        animation: "saas-icon-spin 2s linear infinite",
        transformOrigin: "center",
      }
    : {};

  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 32 32"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      style={{ display: "block", ...spinStyle, ...style }}
      className={className}
      aria-hidden="true"
    >
      {/* Bold geometric R monogram */}
      <path
        d="M5 7.5C5 6.67157 5.67157 6 6.5 6H15.2C19.6 6 22.4 8.4 22.4 12.2C22.4 15.1 20.7 17.2 18.1 18L22.8 25.2C23.1 25.7 22.75 26.35 22.15 26.35H18.4C17.9 26.35 17.45 26.1 17.18 25.68L13.1 19H10.2V25.2C10.2 25.8351 9.68513 26.35 9.05 26.35H6.15C5.51487 26.35 5 25.8351 5 25.2V7.5ZM10.2 10.3V14.9H14.8C16.45 14.9 17.45 13.95 17.45 12.6C17.45 11.2 16.45 10.3 14.8 10.3H10.2Z"
        fill="#2563EB"
      />
      {/* 4-point Emerald AI Insight Spark */}
      <path
        d="M25.5 2.5C25.95 5.45 27.05 6.55 30 7C27.05 7.45 25.95 8.55 25.5 11.5C25.05 8.55 23.95 7.45 21 7C23.95 6.55 25.05 5.45 25.5 2.5Z"
        fill="#10B981"
      />
    </svg>
  );
};

export default AiCoreIcon;
