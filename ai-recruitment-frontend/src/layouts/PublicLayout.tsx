import { useEffect, useState } from "react";
import { Button, Layout, List, Typography, message, notification as antdNotification } from "antd";
import {
  CheckOutlined,
  DashboardOutlined,
  FileTextOutlined,
  ProfileOutlined,
  StarOutlined,
} from "@ant-design/icons";
import { Link, Outlet, useLocation, useNavigate } from "react-router-dom";
import { authService } from "../features/auth/services/authService";
import CandidateChatbot from "../features/candidate/components/CandidateChatbot";
import axiosClient from "../core/api/axiosClient";
import { subscribeToHub } from "../core/realtime/signalrManager";
import { appTheme } from "../constants/theme";
import { PublicHeader } from "./components/PublicHeader";
import { PublicFooter } from "./components/PublicFooter";

const { Content } = Layout;
const { Text } = Typography;

const CANDIDATE_WORKSPACE_PATHS = [
  "/candidate/dashboard",
  "/candidate/saved-jobs",
  "/candidate/cv-builder",
  "/profile",
];

const CANDIDATE_SUB_NAV = [
  { path: "/candidate/dashboard", label: "Báo cáo năng lực", icon: <DashboardOutlined /> },
  { path: "/candidate/saved-jobs", label: "Việc làm đã lưu", icon: <StarOutlined /> },
  { path: "/candidate/cv-builder", label: "Tạo CV", icon: <FileTextOutlined /> },
  { path: "/profile", label: "Hồ sơ cá nhân", icon: <ProfileOutlined /> },
];

function PublicLayout() {
  const navigate = useNavigate();
  const location = useLocation();

  const [isAuthenticated, setIsAuthenticated] = useState<boolean>(() => authService.isAuthenticated());
  const [user, setUser] = useState<any>(() => (authService.isAuthenticated() ? authService.getCurrentUser() : null));

  const [notifications, setNotifications] = useState<any[]>([]);
  const [popoverOpen, setPopoverOpen] = useState(false);
  const [bellRinging, setBellRinging] = useState(false);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  // Đồng bộ trạng thái auth mỗi khi đổi route hoặc localStorage thay đổi (tab khác login/logout)
  useEffect(() => {
    const syncAuth = () => {
      const authed = authService.isAuthenticated();
      setIsAuthenticated(authed);
      setUser(authed ? authService.getCurrentUser() : null);
    };
    syncAuth();
    window.addEventListener("storage", syncAuth);
    return () => window.removeEventListener("storage", syncAuth);
  }, [location.pathname]);

  const accountId = isAuthenticated ? (user?.accountId || user?.AccountId || user?.id) : null;
  const role = String(user?.role || user?.Role || "").toLowerCase();
  const isFullWidthPage = location.pathname === "/";
  const isWorkspace = CANDIDATE_WORKSPACE_PATHS.some((path) => location.pathname === path);

  const fetchNotifications = async () => {
    try {
      const response = await axiosClient.get("/notifications", { skipAuthRedirect: true });
      if (Array.isArray(response.data)) {
        setNotifications(response.data);
      }
    } catch {
      // Im lặng trên trang công khai nếu phiên vừa hết hạn
    }
  };

  useEffect(() => {
    if (accountId) {
      void fetchNotifications();
    } else {
      setNotifications([]);
    }
  }, [accountId]);

  useEffect(() => {
    if (!accountId) return;

    return subscribeToHub("/hubs/notifications", {
      handlers: {
        ReceiveNotification: (newNotif: any) => {
          const formattedNotif = {
            id: newNotif.id || newNotif.NotificationID,
            title: newNotif.title || newNotif.Title,
            content: newNotif.content || newNotif.Content,
            redirectUrl: newNotif.redirectUrl || newNotif.RedirectUrl,
            isRead: newNotif.isRead || newNotif.IsRead || false,
            createdAt: newNotif.createdAt || newNotif.CreatedAt || new Date().toISOString(),
          };

          setBellRinging(true);
          window.setTimeout(() => setBellRinging(false), 1000);

          setNotifications((prev) =>
            prev.some((item) => item.id === formattedNotif.id) ? prev : [formattedNotif, ...prev]
          );

          antdNotification.info({
            message: formattedNotif.title,
            description: formattedNotif.content,
            placement: "bottomRight",
            onClick: () => void handleNotifClick(formattedNotif),
            style: { cursor: "pointer", borderRadius: appTheme.radius.sm },
          });
        },
      },
      onConnected: async (conn) => {
        await conn.invoke("JoinGroup", accountId);
      },
      onReconnected: async (conn) => {
        await conn.invoke("JoinGroup", accountId);
        void fetchNotifications();
      },
    });
  }, [accountId]);

  const handleNotifClick = async (notif: any) => {
    setPopoverOpen(false);
    if (!notif.isRead) {
      try {
        await axiosClient.put(`/notifications/${notif.id}/read`);
        setNotifications((prev) =>
          prev.map((n) => (n.id === notif.id ? { ...n, isRead: true } : n))
        );
      } catch {}
    }
    if (notif.redirectUrl) {
      navigate(notif.redirectUrl);
    }
  };

  const handleMarkAllRead = async () => {
    try {
      await axiosClient.put("/notifications/read-all");
      setNotifications((prev) => prev.map((n) => ({ ...n, isRead: true })));
      message.success("Đã đánh dấu đọc tất cả thông báo.");
    } catch {
      message.error("Không thể cập nhật thông báo.");
    }
  };

  const handleLogout = () => {
    authService.logout();
  };

  const unreadCount = notifications.filter((n) => !n.isRead).length;

  const notifPopoverContent = (
    <div
      style={{ width: 340, maxWidth: "calc(100vw - 24px)", maxHeight: 420, display: "flex", flexDirection: "column" }}
      onClick={(e) => e.stopPropagation()}
    >
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          paddingBottom: 10,
          borderBottom: `1px solid ${appTheme.colors.border}`,
        }}
      >
        <Text strong>Thông báo ({unreadCount})</Text>
        {unreadCount > 0 && (
          <Button type="link" size="small" icon={<CheckOutlined />} onClick={() => void handleMarkAllRead()}>
            Đọc tất cả
          </Button>
        )}
      </div>
      <div className="custom-scrollbar" style={{ overflowY: "auto", flex: 1, marginTop: 8 }}>
        <List
          size="small"
          dataSource={notifications}
          locale={{ emptyText: "Chưa có thông báo mới." }}
          renderItem={(item: any) => (
            <List.Item
              onClick={() => void handleNotifClick(item)}
              style={{
                cursor: "pointer",
                padding: "10px 8px",
                borderRadius: appTheme.radius.sm,
                background: item.isRead ? "transparent" : appTheme.colors.primarySoft,
                marginBottom: 4,
              }}
            >
              <List.Item.Meta
                title={<Text strong={!item.isRead} style={{ fontSize: 13 }}>{item.title}</Text>}
                description={<Text type="secondary" style={{ fontSize: 12 }}>{item.content}</Text>}
              />
            </List.Item>
          )}
        />
      </div>
    </div>
  );

  const responsiveStyles = `
    .desktop-only-flex { display: flex; }
    @media (max-width: 992px) {
      .desktop-only-flex { display: none !important; }
      .mobile-only-btn { display: inline-flex !important; }
      .user-name-responsive { display: none !important; }
    }
  `;

  return (
    <Layout style={{ minHeight: "100vh", background: appTheme.colors.background }}>
      <style dangerouslySetInnerHTML={{ __html: responsiveStyles }} />

      <PublicHeader
        user={user}
        isAuthenticated={isAuthenticated}
        unreadCount={unreadCount}
        bellRinging={bellRinging}
        popoverOpen={popoverOpen}
        onPopoverOpenChange={setPopoverOpen}
        notifPopoverContent={notifPopoverContent}
        mobileMenuOpen={mobileMenuOpen}
        onMobileMenuOpen={() => setMobileMenuOpen(true)}
        onMobileMenuClose={() => setMobileMenuOpen(false)}
        onLogout={handleLogout}
      />

      {/* Candidate Workspace Sub-Navigation */}
      {isAuthenticated && role === "candidate" && isWorkspace && (
        <div
          style={{
            background: appTheme.colors.surface,
            borderBottom: `1px solid ${appTheme.colors.border}`,
            padding: "0 16px",
          }}
        >
          <div style={{ maxWidth: 1240, margin: "0 auto", display: "flex", gap: 6, overflowX: "auto", padding: "8px 0" }}>
            {CANDIDATE_SUB_NAV.map((item) => {
              const active = location.pathname === item.path;
              return (
                <Link key={item.path} to={item.path}>
                  <Button
                    type={active ? "primary" : "text"}
                    ghost={active}
                    icon={item.icon}
                    size="small"
                    style={{ fontWeight: active ? 600 : 500, height: 34 }}
                  >
                    {item.label}
                  </Button>
                </Link>
              );
            })}
          </div>
        </div>
      )}

      <Content
        style={
          isFullWidthPage
            ? { width: "100%" }
            : { maxWidth: 1240, width: "100%", margin: "24px auto", padding: "0 16px" }
        }
      >
        <Outlet />
      </Content>

      <PublicFooter />

      <CandidateChatbot />
    </Layout>
  );
}

export default PublicLayout;
