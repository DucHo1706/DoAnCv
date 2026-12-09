import axiosClient from "../../../core/api/axiosClient";
import { safeGetLocalStorageJson } from "../../../core/utils/safeJson";

const TRUSTED_DEVICE_KEY = "trusted_device_token";

function getDeviceDisplayName(): string {
  const ua = typeof navigator !== "undefined" ? navigator.userAgent : "";
  if (ua.includes("Edg")) return "Microsoft Edge";
  if (ua.includes("Chrome")) return "Google Chrome";
  if (ua.includes("Firefox")) return "Mozilla Firefox";
  if (ua.includes("Safari")) return "Safari";
  return "Trình duyệt web";
}

function persistAuthSession(data: any) {
  if (data?.trustedDeviceToken) {
    localStorage.setItem(TRUSTED_DEVICE_KEY, data.trustedDeviceToken);
  }
  if (data?.token) {
    localStorage.setItem("token", data.token);
    const { token: _omitToken, trustedDeviceToken: _omitDevice, ...safeUser } = data;
    localStorage.setItem("user", JSON.stringify(safeUser));
    if (data?.expiresIn) {
      const expiryTime = Date.now() + data.expiresIn * 1000;
      localStorage.setItem("tokenExpiry", expiryTime.toString());
    }
  }
}

export const authService = {
  async login(payload: { email: string; password: string }) {
    const trustedDeviceToken = localStorage.getItem(TRUSTED_DEVICE_KEY) || undefined;
    const response = await axiosClient.post("/auth/login", {
      ...payload,
      trustedDeviceToken,
      deviceName: getDeviceDisplayName(),
    });

    persistAuthSession(response.data);
    return response.data;
  },

  async verifyEmailOtp(payload: { email: string; otp: string }) {
    const response = await axiosClient.post("/auth/verify-email", payload);
    return response.data;
  },

  async resendVerificationOtp(email: string) {
    const response = await axiosClient.post("/auth/resend-verification-otp", { email });
    return response.data;
  },

  async verifyDeviceOtp(payload: { email: string; otp: string; trustDevice: boolean }) {
    const response = await axiosClient.post("/auth/verify-device-otp", {
      ...payload,
      deviceName: getDeviceDisplayName(),
    });
    persistAuthSession(response.data);
    return response.data;
  },

  clearSession() {
    localStorage.removeItem("token");
    localStorage.removeItem("user");
    localStorage.removeItem("tokenExpiry");
  },

  logout() {
    this.clearSession();
    window.location.href = "/login";
  },

  getToken() {
    const token = localStorage.getItem("token");
    const expiry = localStorage.getItem("tokenExpiry");
    if (expiry) {
      const parsedExpiry = Number.parseInt(expiry, 10);
      if (!Number.isNaN(parsedExpiry) && Date.now() > parsedExpiry) {
        this.clearSession();
        return null;
      }
    }
    return token;
  },

  getCurrentUser() {
    return safeGetLocalStorageJson<any>("user", null);
  },

  isAuthenticated() {
    return !!this.getToken() && !!this.getCurrentUser();
  },
};
