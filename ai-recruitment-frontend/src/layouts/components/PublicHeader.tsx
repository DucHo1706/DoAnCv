import type { ReactNode } from "react";
import { Avatar, Badge, Button, Divider, Drawer, Dropdown, Layout, Popover, Space, Tag, Typography } from "antd";
import type { MenuProps } from "antd";
import {
  BankOutlined,
  BellOutlined,
  DashboardOutlined,
  FileTextOutlined,
  HomeOutlined,
  LogoutOutlined,
  MenuOutlined,
  ProfileOutlined,
  FileSearchOutlined,
  StarOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { Link, useLocation, useNavigate } from "react-router-dom";
import { AiCoreIcon } from "../../components/common/AiCoreIcon";
import { appTheme } from "../../constants/theme";

const { Header } = Layout;
const { Text } = Typography;

type PublicHeaderProps = {
  user: any | null;
  isAuthenticated: boolean;
  unreadCount: number;
  bellRinging: boolean;
  popoverOpen: boolean;
  onPopoverOpenChange: (open: boolean) => void;
  notifPopoverContent: ReactNode;
  mobileMenuOpen: boolean;
  onMobileMenuOpen: () => void;
  onMobileMenuClose: () => void;
  onLogout: () => void;
};

function getNormalizedRole(user: any): string {
  return String(user?.role || user?.Role || "").trim();
}

function getWorkspaceMeta(role: string): { path: string; label: string; roleLabel: string } {
  const lower = role.toLowerCase();
  if (lower === "admin") {
    return { path: "/admin/dashboard", label: "Trang Quản trị", roleLabel: "Quản trị viên" };
  }
  if (lower === "recruiter" || lower === "hr") {
    return { path: "/recruiter/dashboard", label: "Cổng Recruiter", roleLabel: "Nhà tuyển dụng" };
  }
  return { path: "/candidate/dashboard", label: "Báo cáo năng lực", roleLabel: "Ứng viên" };
}

export function PublicHeader({
  user,
  isAuthenticated,
  unreadCount,
  bellRinging,
  popoverOpen,
  onPopoverOpenChange,
  notifPopoverContent,
  mobileMenuOpen,
  onMobileMenuOpen,
  onMobileMenuClose,
  onLogout,
}: PublicHeaderProps) {
  const location = useLocation();
  const navigate = useNavigate();

  const role = getNormalizedRole(user);
  const isCandidate = isAuthenticated && role.toLowerCase() === "candidate";
  const isStaff = isAuthenticated && (role.toLowerCase() === "admin" || role.toLowerCase() === "recruiter" || role.toLowerCase() === "hr");
  const workspace = getWorkspaceMeta(role);
  const displayName = user?.fullName || user?.FullName || user?.email || user?.Email || "Tài khoản";

  const mainNavLinks = [
    { to: "/jobs", label: "Tìm việc làm" },
    { to: "/candidate/cv-builder", label: "Tạo CV" },
    { to: "/candidate/cv-analysis", label: "Phân tích CV AI" },
    { to: "/about", label: "Giới thiệu" },
  ];

  const userDropdownItems: MenuProps["items"] = [
    {
      key: "workspace",
      icon: <DashboardOutlined />,
      label: workspace.label,
      onClick: () => navigate(workspace.path),
    },
    ...(isCandidate
      ? [
          {
            key: "saved",
            icon: <StarOutlined />,
            label: "Việc làm đã lưu",
            onClick: () => navigate("/candidate/saved-jobs"),
          },
          {
            key: "profile",
            icon: <ProfileOutlined />,
            label: "Hồ sơ cá nhân",
            onClick: () => navigate("/profile"),
          },
        ]
      : [
          {
            key: "staff-profile",
            icon: <ProfileOutlined />,
            label: "Thông tin tài khoản",
            onClick: () => navigate(role.toLowerCase() === "admin" ? "/admin/profile" : "/recruiter/profile"),
          },
        ]),
    { type: "divider" },
    {
      key: "logout",
      icon: <LogoutOutlined />,
      label: "Đăng xuất",
      danger: true,
      onClick: onLogout,
    },
  ];

  return (
    <>
      <Header
        style={{
          position: "sticky",
          top: 0,
          zIndex: 100,
          height: 68,
          lineHeight: "normal",
          padding: "0 16px",
          background: "rgba(255, 255, 255, 0.94)",
          backdropFilter: "blur(12px)",
          WebkitBackdropFilter: "blur(12px)",
          borderBottom: `1px solid ${appTheme.colors.border}`,
        }}
      >
        <div
          style={{
            maxWidth: 1240,
            margin: "0 auto",
            height: "100%",
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            gap: 16,
          }}
        >
          {/* Left: Logo + Navigation */}
          <div style={{ display: "flex", alignItems: "center", gap: 28, minWidth: 0 }}>
            <Link to="/" style={{ display: "inline-flex", alignItems: "center", gap: 10, flexShrink: 0 }}>
              <div
                style={{
                  width: 34,
                  height: 34,
                  borderRadius: appTheme.radius.sm,
                  background: appTheme.colors.primarySoft,
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                }}
              >
                <AiCoreIcon size={20} />
              </div>
              <div style={{ lineHeight: 1.2 }}>
                <span style={{ fontSize: 15.5, fontWeight: 700, color: appTheme.colors.textPrimary, whiteSpace: "nowrap" }}>
                  RecruitInsight <span style={{ color: appTheme.colors.primary }}>AI</span>
                </span>
                <span style={{ display: "block", fontSize: 11, color: appTheme.colors.textSecondary }}>
                  Tuyển dụng thông minh
                </span>
              </div>
            </Link>

            <nav className="desktop-only-flex" style={{ alignItems: "center", gap: 4 }}>
              {mainNavLinks.map((item) => {
                const active = location.pathname === item.to;
                return (
                  <Link
                    key={item.to}
                    to={item.to}
                    style={{
                      padding: "8px 12px",
                      borderRadius: appTheme.radius.sm,
                      fontSize: 14,
                      fontWeight: active ? 600 : 500,
                      color: active ? appTheme.colors.primary : "#475569",
                      background: active ? appTheme.colors.primarySoft : "transparent",
                      transition: "all 150ms ease",
                    }}
                  >
                    {item.label}
                  </Link>
                );
              })}
            </nav>
          </div>

          {/* Right: Authenticated User Controls OR Guest Auth + Employer Switcher */}
          <div style={{ display: "flex", alignItems: "center", gap: 10, flexShrink: 0 }}>
            {isAuthenticated ? (
              <>
                {isStaff && (
                  <Link to={workspace.path} className="desktop-only-flex">
                    <Button
                      type="primary"
                      icon={<DashboardOutlined />}
                      style={{ fontWeight: 600, background: "#0F172A", borderColor: "#0F172A" }}
                    >
                      {workspace.label}
                    </Button>
                  </Link>
                )}

                <Popover
                  content={notifPopoverContent}
                  title={null}
                  trigger="click"
                  open={popoverOpen}
                  onOpenChange={onPopoverOpenChange}
                  placement="bottomRight"
                >
                  <Badge count={unreadCount} size="small" offset={[-2, 4]} style={{ cursor: "pointer" }}>
                    <Button
                      type="text"
                      shape="circle"
                      icon={<BellOutlined style={{ fontSize: 18, color: appTheme.colors.textSecondary }} />}
                      style={{
                        transform: bellRinging ? "scale(1.12) rotate(12deg)" : "scale(1)",
                        transition: "transform 180ms ease",
                      }}
                    />
                  </Badge>
                </Popover>

                <Dropdown menu={{ items: userDropdownItems }} trigger={["click"]} placement="bottomRight">
                  <div
                    style={{
                      display: "inline-flex",
                      alignItems: "center",
                      gap: 8,
                      padding: "4px 10px 4px 5px",
                      borderRadius: appTheme.radius.sm,
                      border: `1px solid ${appTheme.colors.border}`,
                      background: appTheme.colors.surface,
                      cursor: "pointer",
                    }}
                  >
                    <Avatar
                      size={28}
                      icon={<UserOutlined />}
                      style={{ backgroundColor: appTheme.colors.primary, flexShrink: 0 }}
                    />
                    <div className="user-name-responsive" style={{ lineHeight: 1.2, textAlign: "left" }}>
                      <Text strong style={{ display: "block", fontSize: 13, color: appTheme.colors.textPrimary, maxWidth: 130 }} ellipsis>
                        {displayName}
                      </Text>
                      <Text style={{ display: "block", fontSize: 11, color: appTheme.colors.textSecondary }}>
                        {workspace.roleLabel}
                      </Text>
                    </div>
                  </div>
                </Dropdown>
              </>
            ) : (
              <div className="desktop-only-flex" style={{ alignItems: "center", gap: 8 }}>
                <Link to="/login">
                  <Button style={{ fontWeight: 500 }}>Đăng nhập</Button>
                </Link>
                <Link to="/register">
                  <Button type="primary" style={{ fontWeight: 600 }}>
                    Đăng ký
                  </Button>
                </Link>
                <Divider type="vertical" style={{ height: 22, margin: "0 4px" }} />
                <Link to="/recruiter/dashboard">
                  <Button
                    icon={<BankOutlined style={{ color: "#60A5FA" }} />}
                    style={{
                      background: "#0F172A",
                      borderColor: "#0F172A",
                      color: "#FFFFFF",
                      fontWeight: 600,
                    }}
                  >
                    Đăng tuyển & tìm hồ sơ
                  </Button>
                </Link>
              </div>
            )}

            {/* Mobile Hamburger */}
            <Button
              className="mobile-only-btn"
              type="text"
              icon={<MenuOutlined style={{ fontSize: 20, color: appTheme.colors.textPrimary }} />}
              onClick={onMobileMenuOpen}
              style={{ display: "none", alignItems: "center", justifyContent: "center", width: 38, height: 38 }}
            />
          </div>
        </div>
      </Header>

      {/* Mobile Drawer */}
      <Drawer
        title={
          <Space size={8}>
            <AiCoreIcon size={20} />
            <span style={{ fontWeight: 700 }}>RecruitInsight AI</span>
          </Space>
        }
        placement="right"
        onClose={onMobileMenuClose}
        open={mobileMenuOpen}
        width={290}
      >
        <Space direction="vertical" size={8} style={{ width: "100%" }}>
          {isAuthenticated && (
            <div
              style={{
                padding: 12,
                borderRadius: appTheme.radius.sm,
                background: appTheme.colors.surfaceMuted,
                border: `1px solid ${appTheme.colors.border}`,
                marginBottom: 6,
              }}
            >
              <Text strong style={{ display: "block" }}>{displayName}</Text>
              <Tag color="blue" style={{ marginTop: 6, borderRadius: appTheme.radius.sm }}>
                {workspace.roleLabel}
              </Tag>
            </div>
          )}

          <Link to="/" onClick={onMobileMenuClose}>
            <Button type="text" block icon={<HomeOutlined />} style={{ textAlign: "left" }}>Trang chủ</Button>
          </Link>
          <Link to="/jobs" onClick={onMobileMenuClose}>
            <Button type="text" block icon={<FileTextOutlined />} style={{ textAlign: "left" }}>Tìm việc làm</Button>
          </Link>
          <Link to="/candidate/cv-builder" onClick={onMobileMenuClose}>
            <Button type="text" block icon={<FileTextOutlined />} style={{ textAlign: "left" }}>Tạo CV chuẩn ATS</Button>
          </Link>
          <Link to="/candidate/cv-analysis" onClick={onMobileMenuClose}>
            <Button type="text" block icon={<FileSearchOutlined />} style={{ textAlign: "left" }}>Phân tích CV AI</Button>
          </Link>

          <Divider style={{ margin: "10px 0" }} />

          {isAuthenticated ? (
            <>
              <Link to={workspace.path} onClick={onMobileMenuClose}>
                <Button type="primary" block icon={<DashboardOutlined />}>
                  {workspace.label}
                </Button>
              </Link>
              <Button danger block icon={<LogoutOutlined />} onClick={() => { onMobileMenuClose(); onLogout(); }}>
                Đăng xuất
              </Button>
            </>
          ) : (
            <>
              <Link to="/login" onClick={onMobileMenuClose}>
                <Button block>Đăng nhập</Button>
              </Link>
              <Link to="/register" onClick={onMobileMenuClose}>
                <Button type="primary" block>Đăng ký</Button>
              </Link>
              <Link to="/recruiter/dashboard" onClick={onMobileMenuClose}>
                <Button block icon={<BankOutlined />} style={{ background: "#0F172A", color: "#FFFFFF", borderColor: "#0F172A" }}>
                  Đăng tuyển & tìm hồ sơ
                </Button>
              </Link>
            </>
          )}
        </Space>
      </Drawer>
    </>
  );
}
