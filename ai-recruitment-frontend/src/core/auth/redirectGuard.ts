export type UserRole = "Admin" | "Recruiter" | "Candidate" | string;

export function getDefaultDashboardByRole(role?: UserRole): string {
  if (role === "Admin") return "/admin/dashboard";
  if (role === "Recruiter") return "/recruiter/dashboard";
  return "/candidate/dashboard";
}

export function isPathAllowedForRole(path: string, role?: UserRole): boolean {
  if (!path.startsWith("/") || path.startsWith("//") || path.startsWith("/\\")) {
    return false;
  }

  const pathname = path.split(/[?#]/)[0];
  if (pathname === "/login" || pathname === "/register" || pathname === "/forgot-password") {
    return false;
  }

  if (pathname.startsWith("/admin")) {
    return role === "Admin";
  }

  if (pathname.startsWith("/recruiter")) {
    return role === "Recruiter";
  }

  if (
    pathname.startsWith("/candidate") ||
    pathname === "/my-applications" ||
    pathname === "/profile"
  ) {
    return role === "Candidate";
  }

  return true;
}

export function getSafeRedirectPath(redirectUrl: string | null, role?: UserRole): string {
  const fallback = getDefaultDashboardByRole(role);
  if (!redirectUrl) return fallback;

  const trimmed = redirectUrl.trim();
  if (!isPathAllowedForRole(trimmed, role)) {
    return fallback;
  }

  return trimmed;
}
