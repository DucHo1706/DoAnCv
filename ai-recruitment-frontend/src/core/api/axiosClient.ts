import axios from "axios";

declare module "axios" {
  export interface AxiosRequestConfig {
    skipAuthRedirect?: boolean;
  }
}

const getBaseApiUrl = () => {
  if (import.meta.env.VITE_API_URL) return import.meta.env.VITE_API_URL;
  return "/api";
};

const axiosClient = axios.create({
  baseURL: getBaseApiUrl(),
  headers: {
    "Content-Type": "application/json",
  },
});

axiosClient.interceptors.request.use(
  (config) => {
    const token = localStorage.getItem("token");
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => {
    return Promise.reject(error);
  }
);

// ✅ IMPROVED: Proper error handling
axiosClient.interceptors.response.use(
  (response) => response,
  (error) => {
    // Handle 401 Unauthorized - Token expired or invalid
    if (error?.response?.status === 401) {
      const hadToken = Boolean(localStorage.getItem("token"));
      if (hadToken) {
        console.warn("Token expired or invalid. Logging out...");
      }

      // Clear stored authentication data
      localStorage.removeItem("token");
      localStorage.removeItem("user");
      localStorage.removeItem("tokenExpiry");

      // Một số trang công khai chỉ thử tải thêm dữ liệu cá nhân nếu có token.
      // Token cũ hoặc khách vãng lai không được phép bị ép rời khỏi trang công khai.
      const currentPath = window.location.pathname;
      const isPublicGuestRoute =
        currentPath === "/" ||
        currentPath === "/about" ||
        currentPath === "/jobs" ||
        currentPath === "/candidate/cv-analysis" ||
        (currentPath.startsWith("/jobs/") && !currentPath.endsWith("/cv-analysis"));

      if (error?.config?.skipAuthRedirect === true || (!hadToken && isPublicGuestRoute)) {
        return Promise.reject(error);
      }

      // Redirect to login page with original redirect path (tránh reload vô hạn khi đang ở trang auth)
      if (currentPath !== "/login" && currentPath !== "/register" && currentPath !== "/forgot-password") {
        window.location.href = `/login?redirect=${encodeURIComponent(currentPath + window.location.search)}`;
      }

      return Promise.reject(new Error("Authentication expired. Please login again."));
    }

    // Handle 403 Forbidden - User doesn't have permission
    if (error?.response?.status === 403) {
      console.warn("Access forbidden. You don't have permission for this action.");
      return Promise.reject(
        new Error("Access forbidden. You don't have permission for this action.")
      );
    }

    return Promise.reject(error);
  }
);

export default axiosClient;
