import type { ReactNode } from "react";
import { Navigate, Outlet, useLocation } from "react-router-dom";
import { getDefaultDashboardByRole, type UserRole } from "./redirectGuard";

interface ProtectedRouteProps {
  allowedRoles?: UserRole[];
  children?: ReactNode;
}

function readAuthState(): { isAuthenticated: boolean; role?: string } {
  const token = localStorage.getItem("token");
  if (!token) {
    return { isAuthenticated: false };
  }

  const expiryStr = localStorage.getItem("tokenExpiry");
  if (expiryStr) {
    const expiry = Number.parseInt(expiryStr, 10);
    if (!Number.isNaN(expiry) && Date.now() > expiry) {
      localStorage.removeItem("token");
      localStorage.removeItem("user");
      localStorage.removeItem("tokenExpiry");
      return { isAuthenticated: false };
    }
  }

  const userStr = localStorage.getItem("user");
  if (!userStr) {
    return { isAuthenticated: false };
  }

  try {
    const parsed = JSON.parse(userStr);
    const role = parsed?.role || parsed?.Role;
    return { isAuthenticated: true, role };
  } catch {
    localStorage.removeItem("user");
    return { isAuthenticated: false };
  }
}

export default function ProtectedRoute({ allowedRoles, children }: ProtectedRouteProps) {
  const location = useLocation();
  const { isAuthenticated, role } = readAuthState();

  if (!isAuthenticated) {
    const redirect = encodeURIComponent(location.pathname + location.search);
    return <Navigate to={`/login?redirect=${redirect}`} replace />;
  }

  if (allowedRoles && allowedRoles.length > 0 && (!role || !allowedRoles.includes(role))) {
    return <Navigate to={getDefaultDashboardByRole(role)} replace />;
  }

  return children ? <>{children}</> : <Outlet />;
}
