import { Input } from "antd";
import { SearchOutlined } from "@ant-design/icons";
import type { ReactNode } from "react";
import { useResponsive } from "../../hooks/useResponsive";
import { appTheme } from "../../constants/theme";

type TableToolbarProps = {
  searchPlaceholder?: string;
  searchValue?: string;
  onSearchChange?: (val: string) => void;
  onSearch?: (val: string) => void;
  filters?: ReactNode;
  extra?: ReactNode;
  action?: ReactNode;
  actions?: ReactNode;
};

function TableToolbar({
  searchPlaceholder = "Tìm kiếm...",
  searchValue,
  onSearchChange,
  onSearch,
  filters,
  extra,
  action,
  actions,
}: TableToolbarProps) {
  const { isMobile } = useResponsive();
  const toolbarExtra = extra ?? action ?? actions;

  return (
    <div
      style={{
        marginBottom: 16,
        display: "flex",
        justifyContent: "space-between",
        alignItems: "center",
        gap: 12,
        flexWrap: "wrap",
      }}
    >
      <div
        style={{
          display: "flex",
          alignItems: "center",
          gap: 10,
          flexWrap: "wrap",
          flex: isMobile ? "1 1 100%" : "1 1 360px",
          minWidth: 0,
        }}
      >
        <Input
          placeholder={searchPlaceholder}
          allowClear
          prefix={<SearchOutlined style={{ color: appTheme.colors.textMuted }} />}
          style={{
            width: isMobile ? "100%" : 280,
            maxWidth: "100%",
            minWidth: 0,
            flexShrink: 0,
          }}
          value={searchValue}
          onChange={(e) => onSearchChange?.(e.target.value)}
          onPressEnter={(e) => onSearch?.((e.target as HTMLInputElement).value)}
        />
        {filters}
      </div>

      {toolbarExtra && (
        <div
          style={{
            width: isMobile ? "100%" : "auto",
            minWidth: 0,
            display: "flex",
            flexWrap: "wrap",
            justifyContent: isMobile ? "stretch" : "flex-end",
            alignItems: "center",
            gap: 8,
          }}
        >
          {toolbarExtra}
        </div>
      )}
    </div>
  );
}

export default TableToolbar;
