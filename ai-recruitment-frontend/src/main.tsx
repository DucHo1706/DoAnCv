import React from "react";
import ReactDOM from "react-dom/client";
import { ConfigProvider } from "antd";
import viVN from "antd/locale/vi_VN";
import dayjs from "dayjs";
import "dayjs/locale/vi";
import App from "./App";
import { appTheme } from "./constants/theme";
import "antd/dist/reset.css";
import "./index.css";

dayjs.locale("vi");

ReactDOM.createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    <ConfigProvider
      locale={viVN}
      theme={{
        token: {
          colorPrimary: appTheme.colors.primary,
          colorLink: appTheme.colors.primary,
          colorSuccess: appTheme.colors.success,
          colorWarning: appTheme.colors.warning,
          colorError: appTheme.colors.error,
          colorInfo: appTheme.colors.info,

          colorBgLayout: appTheme.colors.background,
          colorBgContainer: appTheme.colors.surface,
          colorBorder: appTheme.colors.border,
          colorBorderSecondary: appTheme.colors.border,

          colorText: appTheme.colors.textPrimary,
          colorTextSecondary: appTheme.colors.textSecondary,

          borderRadius: appTheme.radius.sm,
          borderRadiusLG: appTheme.radius.md,
          fontFamily: appTheme.font.family,
          fontSize: appTheme.font.size,

          boxShadow: appTheme.shadow.card,
        },
        components: {
          Layout: {
            headerBg: "rgba(255, 255, 255, 0.9)",
            siderBg: appTheme.colors.surface,
            bodyBg: appTheme.colors.background,
          },
          Menu: {
            itemBg: "transparent",
            itemColor: "#475569",
            itemHoverBg: appTheme.colors.surfaceHover,
            itemHoverColor: appTheme.colors.textPrimary,
            itemSelectedBg: appTheme.colors.primarySoft,
            itemSelectedColor: appTheme.colors.primary,
            itemBorderRadius: appTheme.radius.sm,
            fontSize: 14,
            itemHeight: 40,
            itemMarginInline: 6,
            itemMarginBlock: 2,
            groupTitleFontSize: 11,
          },
          Table: {
            headerBg: appTheme.colors.surfaceMuted,
            headerColor: "#475569",
            headerSplitColor: "transparent",
            borderColor: appTheme.colors.border,
            rowHoverBg: appTheme.colors.surfaceMuted,
            fontSize: 14,
            cellPaddingBlock: 12,
            cellPaddingInline: 14,
          },
          Card: {
            borderRadiusLG: appTheme.radius.md,
            headerFontSize: 15,
            paddingLG: 20,
          },
          Button: {
            borderRadius: appTheme.radius.sm,
            controlHeight: 38,
            fontWeight: appTheme.font.weightMedium,
            defaultBorderColor: appTheme.colors.border,
          },
          Input: {
            borderRadius: appTheme.radius.sm,
            controlHeight: 38,
          },
          Select: {
            borderRadius: appTheme.radius.sm,
            controlHeight: 38,
          },
          DatePicker: {
            borderRadius: appTheme.radius.sm,
            controlHeight: 38,
          },
          Tag: {
            borderRadiusSM: appTheme.radius.sm,
          },
          Tabs: {
            itemColor: appTheme.colors.textSecondary,
            itemSelectedColor: appTheme.colors.textPrimary,
            inkBarColor: appTheme.colors.primary,
          },
          Segmented: {
            trackBg: appTheme.colors.surfaceHover,
            itemSelectedBg: appTheme.colors.surface,
            itemSelectedColor: appTheme.colors.textPrimary,
            borderRadius: appTheme.radius.sm,
          },
          Drawer: {
            paddingLG: 20,
          },
        },
      }}
    >
      <App />
    </ConfigProvider>
  </React.StrictMode>
);
