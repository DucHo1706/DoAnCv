import axiosClient from "../../../core/api/axiosClient";

export interface SkillAliasItem {
  id: number;
  alias: string;
}

export interface SkillTaxonomyItem {
  id: number;
  name: string;
  isApproved: boolean;
  aliases: SkillAliasItem[];
}

export interface DiscoveredSkillItem {
  rawSkill: string;
  occurrences: number;
  status: string;
  reason: string;
}

export interface SkillDiscoveryQueueResponse {
  generatedAtUtc: string | null;
  totalCvTransactions: number;
  pendingCount: number;
  pending: DiscoveredSkillItem[];
}

export const skillCatalogService = {
  async getAllForAdmin(): Promise<SkillTaxonomyItem[]> {
    const res = await axiosClient.get("/Skills/manage");
    return Array.isArray(res.data) ? res.data : res.data?.$values ?? [];
  },

  async createSkill(payload: {
    name: string;
    isApproved?: boolean;
    aliases?: string[];
  }): Promise<SkillTaxonomyItem> {
    const res = await axiosClient.post("/Skills", payload);
    return res.data;
  },

  async updateApproval(skillId: number, isApproved: boolean): Promise<void> {
    await axiosClient.put(`/Skills/${skillId}/approve`, { isApproved });
  },

  async deleteSkill(skillId: number): Promise<void> {
    await axiosClient.delete(`/Skills/${skillId}`);
  },

  async createAlias(skillId: number, alias: string): Promise<SkillAliasItem> {
    const res = await axiosClient.post(`/Skills/${skillId}/aliases`, { alias });
    return res.data;
  },

  async deleteAlias(skillId: number, aliasId: number): Promise<void> {
    await axiosClient.delete(`/Skills/${skillId}/aliases/${aliasId}`);
  },

  async getDiscoveryQueue(): Promise<SkillDiscoveryQueueResponse> {
    const res = await axiosClient.get("/Skills/discovery-queue");
    return {
      generatedAtUtc: res.data?.generatedAtUtc ?? null,
      totalCvTransactions: res.data?.totalCvTransactions ?? 0,
      pendingCount: res.data?.pendingCount ?? 0,
      pending: Array.isArray(res.data?.pending) ? res.data.pending : [],
    };
  },

  async collectDiscoveryQueue(): Promise<{
    message: string;
    pendingCount: number;
    queue: SkillDiscoveryQueueResponse;
  }> {
    const res = await axiosClient.post("/Skills/discovery-queue/collect");
    const q = res.data?.queue;
    return {
      message: res.data?.message || "Đã quét xong dữ liệu kỹ năng từ CV.",
      pendingCount: res.data?.pendingCount ?? 0,
      queue: {
        generatedAtUtc: q?.generatedAtUtc ?? null,
        totalCvTransactions: q?.totalCvTransactions ?? 0,
        pendingCount: q?.pendingCount ?? 0,
        pending: Array.isArray(q?.pending) ? q.pending : [],
      },
    };
  },
};
