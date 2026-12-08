import axiosClient from "../../../core/api/axiosClient";

export interface SystemSettings {
  minFitScoreThreshold: number;
  ocrErrorNoticeThreshold: number;
  jobDefaultDurationDays: number;
  autoApproveRecruiters: boolean;
  systemMaintenanceMode: boolean;
}

export interface SystemHealthStatus {
  database: { healthy: boolean; detail: string };
  pythonAi: { healthy: boolean; detail: string };
  aiQueue: {
    totalApplications: number;
    evaluatedCount: number;
    failedOrMissingCount: number;
  };
  checkedAt: string;
}

export const systemSettingsService = {
  async getSettings(): Promise<SystemSettings> {
    const response = await axiosClient.get<SystemSettings>("/SystemSettings");
    return response.data;
  },

  async updateSettings(settings: SystemSettings) {
    const response = await axiosClient.put("/SystemSettings", settings);
    return response.data;
  },

  async getHealth(): Promise<SystemHealthStatus> {
    const response = await axiosClient.get<SystemHealthStatus>("/SystemSettings/health");
    return response.data;
  },

  async retryFailedAi() {
    const response = await axiosClient.post<{ message: string; queuedCount: number }>(
      "/SystemSettings/retry-failed-ai",
    );
    return response.data;
  },

  async broadcast(payload: { targetRole: string; title: string; message: string }) {
    const response = await axiosClient.post<{ message: string; recipientCount: number }>(
      "/SystemSettings/broadcast",
      payload,
    );
    return response.data;
  },

  async getMlStatus() {
    const response = await axiosClient.get<any>("/SystemSettings/ml-status");
    return response.data;
  },

  async trainHireModel() {
    const response = await axiosClient.post<any>("/SystemSettings/train-hire-model");
    return response.data;
  },
};
