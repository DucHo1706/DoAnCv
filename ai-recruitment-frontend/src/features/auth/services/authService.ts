import axiosClient from "../../../core/api/axiosClient";
import { safeGetLocalStorageJson } from "../../../core/utils/safeJson";

export const authService = {
  async login(payload: { email: string; password: string }) {
    const response = await axiosClient.post("/auth/login", payload);

    if (response.data?.token) {
      localStorage.setItem("token", response.data.token);
      const { token: _omitToken, ...safeUser } = response.data;
      localStorage.setItem("user", JSON.stringify(safeUser));
      if (response.data?.expiresIn) {
        const expiryTime = Date.now() + response.data.expiresIn * 1000;
        localStorage.setItem("tokenExpiry", expiryTime.toString());
      }
    }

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
