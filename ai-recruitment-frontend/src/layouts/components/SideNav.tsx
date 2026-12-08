import { Layout, Menu, Typography, Badge, Button, Drawer, Tooltip } from "antd";
import { Link, useLocation } from "react-router-dom";
import {
  DashboardOutlined,
  FileTextOutlined,
  UsergroupAddOutlined,
  CalendarOutlined,
  DatabaseOutlined,
  MailOutlined,
  AuditOutlined,
  TeamOutlined,
  TrophyOutlined,
  SafetyCertificateOutlined,
  ApartmentOutlined,
  SecurityScanOutlined,
  SettingOutlined,
  SearchOutlined,
  MenuFoldOutlined,
  MenuUnfoldOutlined,
} from "@ant-design/icons";
import { appTheme } from "../../constants/theme";
import { AiCoreIcon } from "../../components/common/AiCoreIcon";

const { Sider } = Layout;
const { Text } = Typography;

interface SideNavProps {
  collapsed: boolean;
  onToggleCollapse: () => void;
  isAdminRoute: boolean;
  pendingCount: number;
  mobileMenuOpen: boolean;
  onMobileMenuClose: () => void;
}

export function SideNav({
  collapsed,
  onToggleCollapse,
  isAdminRoute,
  pendingCount,
  mobileMenuOpen,
  onMobileMenuClose,
}: SideNavProps) {
  const location = useLocation();

  const iconStyle = { fontSize: 16 };

  const hrMenuItems = [
    {
      type: "group" as const,
      label: collapsed ? null : "Tổng quan",
      children: [
        {
          key: "/recruiter/dashboard",
          icon: <DashboardOutlined style={iconStyle} />,
          label: <Link to="/recruiter/dashboard">Tổng quan tuyển dụng</Link>,
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Vận hành tuyển dụng",
      children: [
        {
          key: "/recruiter/jobs",
          icon: <FileTextOutlined style={iconStyle} />,
          label: <Link to="/recruiter/jobs">Tin tuyển dụng</Link>,
        },
        {
          key: "/recruiter/applications",
          icon: <UsergroupAddOutlined style={iconStyle} />,
          label: <Link to="/recruiter/applications">Quản lý ứng viên</Link>,
        },
        {
          key: "/recruiter/schedules",
          icon: <CalendarOutlined style={iconStyle} />,
          label: <Link to="/recruiter/schedules">Lịch phỏng vấn</Link>,
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Tài năng & Tương tác",
      children: [
        {
          key: "/recruiter/talent-pool",
          icon: <DatabaseOutlined style={iconStyle} />,
          label: <Link to="/recruiter/talent-pool">Kho ứng viên tiềm năng</Link>,
        },
        {
          key: "/recruiter/candidate-search",
          icon: <SearchOutlined style={iconStyle} />,
          label: <Link to="/recruiter/candidate-search">Tìm ứng viên</Link>,
        },
        {
          key: "/recruiter/email-logs",
          icon: <MailOutlined style={iconStyle} />,
          label: <Link to="/recruiter/email-logs">Lịch sử Email</Link>,
        },
      ],
    },
  ];

  const adminMenuItems = [
    {
      type: "group" as const,
      label: collapsed ? null : "Tổng quan",
      children: [
        {
          key: "/admin/dashboard",
          icon: <DashboardOutlined style={iconStyle} />,
          label: <Link to="/admin/dashboard">Thống kê & Phân tích</Link>,
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Nội dung tuyển dụng",
      children: [
        {
          key: "/admin/approval",
          icon: <AuditOutlined style={iconStyle} />,
          label: (
            <Link
              to="/admin/approval"
              style={{
                display: "flex",
                alignItems: "center",
                justifyContent: "space-between",
                width: "100%",
                gap: 6,
                paddingRight: 4,
              }}
            >
              <span style={{ overflow: "hidden", textOverflow: "ellipsis", whiteSpace: "nowrap" }}>
                Duyệt tin tuyển dụng
              </span>
              {pendingCount > 0 && (
                <Badge
                  count={pendingCount}
                  overflowCount={99}
                  size="small"
                  style={{
                    backgroundColor: appTheme.colors.accent,
                    boxShadow: "none",
                    fontWeight: 700,
                    fontSize: 11,
                    flexShrink: 0,
                  }}
                />
              )}
            </Link>
          ),
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Nhân sự & Phân quyền",
      children: [
        {
          key: "/admin/users",
          icon: <TeamOutlined style={iconStyle} />,
          label: <Link to="/admin/users">Quản lý người dùng</Link>,
        },
        {
          key: "/admin/recruiter-performance",
          icon: <TrophyOutlined style={iconStyle} />,
          label: <Link to="/admin/recruiter-performance">Hiệu suất Recruiter</Link>,
        },
        {
          key: "/admin/roles",
          icon: <SafetyCertificateOutlined style={iconStyle} />,
          label: <Link to="/admin/roles">Vai trò & Phân quyền</Link>,
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Cơ cấu tổ chức",
      children: [
        {
          key: "/admin/organization",
          icon: <ApartmentOutlined style={iconStyle} />,
          label: <Link to="/admin/organization">Danh mục tuyển dụng</Link>,
        },
      ],
    },
    {
      type: "group" as const,
      label: collapsed ? null : "Hệ thống & Bảo mật",
      children: [
        {
          key: "/admin/audit-logs",
          icon: <SecurityScanOutlined style={iconStyle} />,
          label: <Link to="/admin/audit-logs">Nhật ký bảo mật</Link>,
        },
        {
          key: "/admin/settings",
          icon: <SettingOutlined style={iconStyle} />,
          label: <Link to="/admin/settings">Cài đặt hệ thống</Link>,
        },
      ],
    },
  ];

  const menuItems = isAdminRoute ? adminMenuItems : hrMenuItems;

  let selectedMenuKey = location.pathname;
  if (
    location.pathname.startsWith("/recruiter/applications") ||
    location.pathname.startsWith("/recruiter/ranking") ||
    location.pathname.startsWith("/recruiter/candidates/")
  ) {
    selectedMenuKey = "/recruiter/applications";
  } else if (location.pathname.startsWith("/recruiter/jobs/")) {
    selectedMenuKey = "/recruiter/jobs";
  } else if (location.pathname.startsWith("/recruiter/talent-pool/")) {
    selectedMenuKey = "/recruiter/talent-pool";
  } else if (location.pathname.startsWith("/recruiter/candidate-search/")) {
    selectedMenuKey = "/recruiter/candidate-search";
  } else if (location.pathname.startsWith("/admin/jobs/")) {
    selectedMenuKey = "/admin/approval";
  }

  const renderSidebarBody = (isMobileDrawer = false) => {
    const isRail = collapsed && !isMobileDrawer;
    return (
      <div
        style={{
          display: "flex",
          flexDirection: "column",
          height: "100%",
          background: appTheme.colors.surface,
        }}
      >
        {/* Brand Header */}
        <div
          style={{
            height: appTheme.layout.headerHeight,
            padding: isRail ? "0 12px" : "0 16px",
            display: "flex",
            alignItems: "center",
            justifyContent: isRail ? "center" : "space-between",
            borderBottom: `1px solid ${appTheme.colors.border}`,
            flexShrink: 0,
          }}
        >
          <Link
            to="/"
            onClick={isMobileDrawer ? onMobileMenuClose : undefined}
            style={{ display: "flex", alignItems: "center", gap: 10, minWidth: 0 }}
          >
            <div
              style={{
                width: 34,
                height: 34,
                borderRadius: appTheme.radius.sm,
                background: appTheme.colors.primarySoft,
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                flexShrink: 0,
              }}
            >
              <AiCoreIcon size={20} />
            </div>
            {!isRail && (
              <div style={{ minWidth: 0 }}>
                <div
                  style={{
                    color: appTheme.colors.textPrimary,
                    fontSize: 15,
                    fontWeight: 700,
                    lineHeight: 1.2,
                    letterSpacing: "-0.01em",
                    whiteSpace: "nowrap",
                  }}
                >
                  RecruitInsight <span style={{ color: appTheme.colors.primary }}>AI</span>
                </div>
                <Text
                  style={{
                    fontSize: 11,
                    color: appTheme.colors.textSecondary,
                    display: "block",
                    lineHeight: 1.2,
                    marginTop: 2,
                  }}
                >
                  {isAdminRoute ? "Quản trị hệ thống" : "Không gian Tuyển dụng"}
                </Text>
              </div>
            )}
          </Link>

          {!isMobileDrawer && !isRail && (
            <Tooltip title="Thu gọn thanh bên" placement="right">
              <Button
                type="text"
                size="small"
                icon={<MenuFoldOutlined style={{ color: appTheme.colors.textSecondary }} />}
                onClick={onToggleCollapse}
                style={{ width: 30, height: 30, borderRadius: appTheme.radius.sm }}
              />
            </Tooltip>
          )}
        </div>

        {!isMobileDrawer && isRail && (
          <div
            style={{
              display: "flex",
              justifyContent: "center",
              padding: "10px 0",
              borderBottom: `1px solid ${appTheme.colors.border}`,
            }}
          >
            <Tooltip title="Mở rộng thanh bên" placement="right">
              <Button
                type="text"
                size="small"
                icon={<MenuUnfoldOutlined style={{ color: appTheme.colors.textSecondary }} />}
                onClick={onToggleCollapse}
                style={{ width: 32, height: 32, borderRadius: appTheme.radius.sm }}
              />
            </Tooltip>
          </div>
        )}

        {/* Menu list */}
        <div
          className="custom-scrollbar"
          style={{ flex: 1, overflowY: "auto", padding: "8px 6px 16px" }}
        >
          <Menu
            className="saas-sidebar-menu"
            theme="light"
            mode="inline"
            selectedKeys={[selectedMenuKey]}
            items={menuItems}
            onClick={isMobileDrawer ? onMobileMenuClose : undefined}
            style={{ background: "transparent", borderRight: 0 }}
          />
        </div>
      </div>
    );
  };

  return (
    <>
      <Sider
        width={appTheme.layout.siderWidth}
        collapsedWidth={72}
        collapsed={collapsed}
        className="admin-custom-sider main-sider-responsive"
        style={{
          background: appTheme.colors.surface,
          borderRight: `1px solid ${appTheme.colors.border}`,
          position: "sticky",
          top: 0,
          height: "100vh",
          overflow: "hidden",
          zIndex: 20,
        }}
      >
        {renderSidebarBody(false)}
      </Sider>

      <Drawer
        placement="left"
        onClose={onMobileMenuClose}
        open={mobileMenuOpen}
        closable={false}
        styles={{ body: { padding: 0, background: appTheme.colors.surface } }}
        width={264}
      >
        {renderSidebarBody(true)}
      </Drawer>
    </>
  );
}
