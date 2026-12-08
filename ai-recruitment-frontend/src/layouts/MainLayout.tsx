import { useEffect, useState, useMemo } from "react";
import { Layout, Button, Breadcrumb, Typography, Tag, Space, message, notification as antdNotification } from "antd";
import { Link, Outlet, useLocation, useNavigate } from "react-router-dom";
import { MenuOutlined, SearchOutlined } from "@ant-design/icons";
import { authService } from "../features/auth/services/authService";
import { jobService } from "../features/recruiter/services/jobService";
import axiosClient from "../core/api/axiosClient";
import GlobalSearchPalette from "../components/common/GlobalSearchPalette";
import { appTheme } from "../constants/theme";
import { SideNav } from "./components/SideNav";
import { NotificationPopover } from "./components/NotificationPopover";
import { ProfileDropdown } from "./components/ProfileDropdown";
import {
  REALTIME_NOTIFICATION_EVENT,
  REALTIME_RESOURCE_EVENT,
  type RealtimeResourceEventDetail,
} from "../hooks/useRealtimeRefresh";
import { subscribeToHub } from "../core/realtime/signalrManager";

const { Header, Content } = Layout;
const { Text } = Typography;

// Map route path to human-readable breadcrumb label
const BREADCRUMB_MAP: Record<string, { group: string; label: string }> = {
  "/admin/dashboard": { group: "Tổng quan", label: "Thống kê & Phân tích" },
  "/admin/approval": { group: "Quản lý Nội dung", label: "Duyệt tin tuyển dụng" },
  "/admin/users": { group: "Quản lý Nhân sự", label: "Quản lý người dùng" },
  "/admin/recruiter-performance": { group: "Quản lý Nhân sự", label: "Hiệu suất Recruiter" },
  "/admin/roles": { group: "Quản lý Nhân sự", label: "Vai trò & Phân quyền" },
  "/admin/organization": { group: "Dữ liệu tuyển dụng", label: "Danh mục tuyển dụng" },
  "/admin/branches": { group: "Dữ liệu tuyển dụng", label: "Chi nhánh" },
  "/admin/categories": { group: "Dữ liệu tuyển dụng", label: "Lĩnh vực ngành nghề" },
  "/admin/job-levels": { group: "Dữ liệu tuyển dụng", label: "Cấp bậc công việc" },
  "/admin/job-positions": { group: "Dữ liệu tuyển dụng", label: "Vị trí công việc" },
  "/admin/audit-logs": { group: "Hệ thống & Bảo mật", label: "Nhật ký bảo mật" },
  "/admin/settings": { group: "Hệ thống & Bảo mật", label: "Cài đặt hệ thống" },
  "/admin/profile": { group: "Cá nhân", label: "Thông tin tài khoản Admin" },
  "/recruiter/dashboard": { group: "Recruiter Workspace", label: "Tổng quan tuyển dụng" },
  "/recruiter/jobs": { group: "Recruiter Workspace", label: "Tin tuyển dụng" },
  "/recruiter/jobs/create": { group: "Recruiter Workspace", label: "Tạo tin tuyển dụng mới" },
  "/recruiter/applications": { group: "Recruiter Workspace", label: "Quản lý Chiến dịch Tuyển dụng" },
  "/recruiter/schedules": { group: "Recruiter Workspace", label: "Lịch phỏng vấn" },
  "/recruiter/talent-pool": { group: "Recruiter Workspace", label: "Kho ứng viên tiềm năng" },
  "/recruiter/candidate-search": { group: "Recruiter Workspace", label: "Tìm ứng viên" },
  "/recruiter/email-logs": { group: "Recruiter Workspace", label: "Lịch sử Email" },
  "/recruiter/profile": { group: "Cá nhân", label: "Thông tin tài khoản" },
};

export default function MainLayout() {
  const location = useLocation();
  const navigate = useNavigate();
  const isAdminRoute = location.pathname.startsWith("/admin");
  const [currentUser, setCurrentUser] = useState<any>(null);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [searchOpen, setSearchOpen] = useState(false);

  const [collapsed, setCollapsed] = useState<boolean>(() => {
    return localStorage.getItem("sidebar_collapsed") === "true";
  });

  const [pendingCount, setPendingCount] = useState<number>(0);
  const [notifications, setNotifications] = useState<any[]>([]);
  const [loadingNotifs, setLoadingNotifs] = useState(false);

  const unreadNotifCount = useMemo(
    () => notifications.filter((n) => !n.isRead).length,
    [notifications]
  );

  const fetchNotifications = async (showLoading = true) => {
    try {
      if (showLoading) setLoadingNotifs(true);
      const res = await axiosClient.get("/Notifications");
      if (Array.isArray(res.data)) {
        // Chỉ cập nhật state khi dữ liệu thay đổi để tránh re-render toàn layout mỗi 30 giây
        setNotifications((prev) =>
          JSON.stringify(prev) === JSON.stringify(res.data) ? prev : res.data
        );
      }
    } catch {
      // Silent error
    } finally {
      if (showLoading) setLoadingNotifs(false);
    }
  };

  const handleMarkAllRead = async () => {
    try {
      await axiosClient.put("/Notifications/read-all");
      setNotifications((prev) => prev.map((n) => ({ ...n, isRead: true })));
      message.success("Đã đánh dấu tất cả thông báo là đã đọc!");
    } catch {
      message.error("Lỗi khi cập nhật thông báo.");
    }
  };

  const handleNotificationClick = async (notif: any) => {
    if (!notif.isRead) {
      try {
        await axiosClient.put(`/Notifications/${notif.id}/read`);
        setNotifications((prev) =>
          prev.map((n) => (n.id === notif.id ? { ...n, isRead: true } : n))
        );
      } catch {}
    }
    if (notif.redirectUrl) {
      const targetUrl = notif.redirectUrl;
      if (targetUrl.startsWith("http")) {
        try {
          const url = new URL(targetUrl);
          if (url.origin === window.location.origin) {
            navigate(url.pathname + url.search);
          } else {
            window.open(targetUrl, "_blank", "noopener,noreferrer");
          }
        } catch {
          navigate(targetUrl);
        }
      } else {
        navigate(targetUrl);
      }
    }
  };

  useEffect(() => {
    void fetchNotifications(true);
    const interval = window.setInterval(() => void fetchNotifications(false), 30000);

    const user = authService.getCurrentUser();
    const accountId = user?.accountId || user?.accountID || user?.id;
    let unsubNotifications: (() => void) | undefined;
    let unsubApplications: (() => void) | undefined;

    if (accountId) {
      unsubNotifications = subscribeToHub("/hubs/notifications", {
        handlers: {
          ReceiveNotification: (newNotif: any) => {
            window.dispatchEvent(new CustomEvent("recruitment:dashboard-refresh", { detail: newNotif }));
            const formattedNotif = {
              id: newNotif.id || newNotif.NotificationID,
              title: newNotif.title || newNotif.Title,
              content: newNotif.content || newNotif.Content,
              redirectUrl: newNotif.redirectUrl || newNotif.RedirectUrl,
              isRead: newNotif.isRead || newNotif.IsRead || false,
              createdAt: newNotif.createdAt || newNotif.CreatedAt || new Date().toISOString()
            };

            window.dispatchEvent(new CustomEvent(REALTIME_NOTIFICATION_EVENT, { detail: formattedNotif }));
            setNotifications((prev) =>
              prev.some((item) => item.id === formattedNotif.id)
                ? prev
                : [formattedNotif, ...prev]
            );

            antdNotification.info({
              message: formattedNotif.title,
              description: formattedNotif.content,
              placement: "bottomRight",
              onClick: () => {
                handleNotificationClick(formattedNotif);
              },
              style: {
                cursor: "pointer",
                borderRadius: "8px",
                boxShadow: "0 10px 15px -3px rgba(15, 23, 42, 0.1)",
              },
            });
          },
          MetadataChanged: (detail: RealtimeResourceEventDetail) => {
            window.dispatchEvent(new CustomEvent(REALTIME_RESOURCE_EVENT, { detail }));
          },
        },
        onConnected: async (conn) => {
          await conn.invoke("JoinGroup", accountId);
        },
        onReconnected: async (conn) => {
          await conn.invoke("JoinGroup", accountId);
          void fetchNotifications(false);
        },
      });

      const dispatchApplicationChange = (detail: RealtimeResourceEventDetail) => {
        const eventDetail = { ...detail, resource: "applications" };
        window.dispatchEvent(new CustomEvent(REALTIME_RESOURCE_EVENT, { detail: eventDetail }));
        window.dispatchEvent(new CustomEvent("recruitment:dashboard-refresh", { detail: eventDetail }));
      };

      unsubApplications = subscribeToHub("/hubs/ai-evaluation", {
        handlers: {
          ApplicationCreated: dispatchApplicationChange,
          ApplicationStatusChanged: dispatchApplicationChange,
          ApplicationAnalysisChanged: dispatchApplicationChange,
        },
        onConnected: async (conn) => {
          await conn.invoke("JoinStaffUpdates");
        },
        onReconnected: async (conn) => {
          await conn.invoke("JoinStaffUpdates");
        },
      });
    }

    return () => {
      window.clearInterval(interval);
      unsubNotifications?.();
      unsubApplications?.();
    };
  }, []);

  const toggleCollapse = () => {
    setCollapsed((prev) => {
      const next = !prev;
      localStorage.setItem("sidebar_collapsed", String(next));
      return next;
    });
  };

  useEffect(() => {
    const user = authService.getCurrentUser();
    setCurrentUser(user);

    if (!isAdminRoute) return;

    const refreshPendingCount = () => {
      void jobService
        .getAdminJobs()
        .then((data: any) => {
          const list = Array.isArray(data) ? data : data?.$values || [];
          setPendingCount(list.filter((job: any) => job.status === "Pending").length);
        })
        .catch((err) => console.error("Lỗi khi tải số tin chờ duyệt:", err));
    };

    const handleResourceChanged = (event: Event) => {
      const detail = (event as CustomEvent<RealtimeResourceEventDetail>).detail;
      if (detail?.resource === "jobs") refreshPendingCount();
    };

    refreshPendingCount();
    window.addEventListener(REALTIME_RESOURCE_EVENT, handleResourceChanged);
    return () => window.removeEventListener(REALTIME_RESOURCE_EVENT, handleResourceChanged);
  }, [isAdminRoute]);

  // Global Ctrl+K shortcut (chỉ bật ở trang Admin)
  useEffect(() => {
    if (!isAdminRoute) return;
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setSearchOpen((prev) => !prev);
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isAdminRoute]);

  const currentBreadcrumb = useMemo(() => {
    const matched = BREADCRUMB_MAP[location.pathname];
    if (matched) return matched;

    if (location.pathname.startsWith("/admin/jobs/")) {
      return { group: "Nội dung", label: "Chi tiết tin tuyển dụng" };
    }
    if (location.pathname.startsWith("/recruiter/jobs/")) {
      return { group: "Recruiter Workspace", label: "Chi tiết công việc" };
    }
    if (location.pathname.startsWith("/recruiter/applications/")) {
      return { group: "Recruiter Workspace", label: "Quản lý Ứng viên Chiến dịch" };
    }
    return {
      group: isAdminRoute ? "Quản trị hệ thống" : "Không gian làm việc",
      label: "Trang hiện tại",
    };
  }, [location.pathname, isAdminRoute]);

  const responsiveStyles = `
    @media (max-width: 992px) {
      .main-sider-responsive {
        display: none !important;
      }
      .mobile-menu-trigger {
        display: inline-flex !important;
      }
    }
    @media (max-width: 768px) {
      .main-content-responsive {
        margin: 16px auto !important;
        padding: 0 16px !important;
      }
    }
    @media (max-width: 640px) {
      .main-header-responsive {
        padding: 0 8px !important;
      }
      .main-breadcrumb-group {
        display: none !important;
      }
      .main-header-actions {
        gap: 4px !important;
      }
      .admin-header-search {
        width: 36px;
        padding: 0 !important;
        justify-content: center !important;
        gap: 0 !important;
      }
      .admin-header-search .admin-search-label,
      .admin-header-search .admin-search-kbd {
        display: none !important;
      }
    }
  `;

  return (
    <Layout style={{ minHeight: "100vh" }}>
      <style dangerouslySetInnerHTML={{ __html: responsiveStyles }} />

      <SideNav
        collapsed={collapsed}
        onToggleCollapse={toggleCollapse}
        isAdminRoute={isAdminRoute}
        pendingCount={pendingCount}
        mobileMenuOpen={mobileMenuOpen}
        onMobileMenuClose={() => setMobileMenuOpen(false)}
      />

      <Layout style={{ backgroundColor: appTheme.colors.background, minWidth: 0 }}>
        <Header
          className="main-header-responsive"
          style={{
            position: "sticky",
            top: 0,
            zIndex: 15,
            background: "rgba(255, 255, 255, 0.88)",
            backdropFilter: "blur(12px)",
            WebkitBackdropFilter: "blur(12px)",
            padding: "0 24px",
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            borderBottom: `1px solid ${appTheme.colors.border}`,
            height: appTheme.layout.headerHeight,
            lineHeight: "normal",
          }}
        >
          {/* Header Left */}
          <div style={{ display: "flex", alignItems: "center", gap: 12, minWidth: 0 }}>
            <Button
              className="mobile-menu-trigger"
              type="text"
              icon={<MenuOutlined style={{ fontSize: 18, color: appTheme.colors.textPrimary }} />}
              onClick={() => setMobileMenuOpen(true)}
              style={{ display: "none", alignItems: "center", justifyContent: "center", flexShrink: 0 }}
            />

            <Breadcrumb
              className="main-breadcrumb-group"
              items={[
                { title: <Text type="secondary" style={{ fontSize: 13 }}>{currentBreadcrumb.group}</Text> },
                { title: <Text strong style={{ fontSize: 13.5, color: appTheme.colors.textPrimary }}>{currentBreadcrumb.label}</Text> },
              ]}
            />
          </div>

          {/* Header Right */}
          <div className="main-header-actions" style={{ display: "flex", alignItems: "center", gap: 12, flexShrink: 0 }}>
            {isAdminRoute && (
              <Button
                className="admin-header-search"
                onClick={() => setSearchOpen(true)}
                style={{
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "space-between",
                  gap: 14,
                  height: 34,
                  borderRadius: appTheme.radius.sm,
                  color: appTheme.colors.textSecondary,
                  borderColor: appTheme.colors.border,
                  background: appTheme.colors.surfaceMuted,
                  padding: "0 10px",
                  fontSize: 13,
                  cursor: "pointer",
                  boxShadow: "none",
                }}
              >
                <Space size={6} align="center" style={{ lineHeight: 1 }}>
                  <SearchOutlined style={{ color: appTheme.colors.textMuted, fontSize: 13 }} />
                  <span className="admin-search-label" style={{ fontSize: 13, color: appTheme.colors.textSecondary }}>Tìm kiếm nhanh...</span>
                </Space>
                <Tag
                  className="admin-search-kbd"
                  variant="filled"
                  style={{
                    margin: 0,
                    fontSize: 11,
                    fontWeight: 600,
                    padding: "1px 6px",
                    borderRadius: appTheme.radius.sm,
                    background: appTheme.colors.surface,
                    border: `1px solid ${appTheme.colors.border}`,
                    color: appTheme.colors.textSecondary,
                    lineHeight: "18px",
                  }}
                >
                  Ctrl K
                </Tag>
              </Button>
            )}

            <NotificationPopover
              notifications={notifications}
              unreadNotifCount={unreadNotifCount}
              loadingNotifs={loadingNotifs}
              onMarkAllRead={handleMarkAllRead}
              onNotificationClick={handleNotificationClick}
            />

            <ProfileDropdown currentUser={currentUser} isAdminRoute={isAdminRoute} />
          </div>
        </Header>

        <Content
          className="main-content-responsive"
          style={{
            margin: "24px auto",
            padding: "0 24px",
            width: "100%",
            maxWidth: appTheme.layout.contentMaxWidth,
            background: "transparent",
            minHeight: 280,
          }}
        >
          <Outlet />
        </Content>

        {isAdminRoute && <GlobalSearchPalette open={searchOpen} onClose={() => setSearchOpen(false)} />}
      </Layout>
    </Layout>
  );
}
