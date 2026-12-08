import axiosClient from "../../../core/api/axiosClient";

export interface JobDto {
  id: string;
  title?: string;
  rawTitle?: string;
  description: string;
  requirements: string;
  position: JobPositionDto;
  branch: BranchDto;
  category?: { id: string; name: string; parentId?: string | null } | null;
  recruiter?: { id: string; name: string; email: string } | null;
  salaryRange: string;
  isActive: boolean;
  status: string;
  isApproved: boolean;
  isRecruiting?: boolean;
  isExpired?: boolean;
  lifecycleStatus?: string | null;
  createdAt: string;
  startDate?: string | null;
  deadline?: string | null;
  maxCandidates?: number | null;
  viewCount?: number;
  jobLevel?: { id?: string; name: string } | null;
  rejectReason?: string | null;
  repostedFromJobId?: string | null;
  campaignGroupId?: string | null;
  recruitmentRound?: number;
  criteria?: JobCriterionDto[];
  daysSincePosted?: number;
  daysRemaining?: number | null;
  totalApplications?: number;
  unreadCount?: number;
  reviewedCount?: number;
  interviewCount?: number;
  offerCount?: number;
  rejectedCount?: number;
  highFitCount?: number;
  averageFitScore?: number | null;
}

export interface RecruiterCampaignSummaryDto {
  id: string;
  title?: string;
  status: string;
  lifecycleStatus: string;
  createdAt: string;
  startDate?: string | null;
  deadline?: string | null;
  daysSincePosted?: number;
  daysRemaining?: number | null;
  isExpired?: boolean;
  viewCount: number;
  recruitmentRound: number;
  position?: { id: string; name: string } | null;
  category?: { id: string; name: string; parentId?: string | null } | null;
  branch?: { id: string; name: string } | null;
  jobLevel?: { id: string; name: string } | null;
  totalApplications?: number;
  unreadCount?: number;
  reviewedCount?: number;
  interviewCount?: number;
  offerCount?: number;
  rejectedCount?: number;
  highFitCount?: number;
  averageFitScore?: number | null;
  stats?: {
    total: number;
    newApplications: number;
    unreadCount?: number;
    reviewedCount?: number;
    interviewing: number;
    interviewCount?: number;
    offers: number;
    offerCount?: number;
    hired: number;
    rejectedCount?: number;
    highFitCount?: number;
    averageFitScore?: number | null;
  };
}

export interface CategoryDto {
  id: string;
  name: string;
  parentId?: string | null;
  isActive: boolean;
}

export interface JobPositionDto {
  id: string;
  name: string;
  categoryId?: string | null;
  isActive: boolean;
}

export interface BranchDto {
  id: string;
  name: string;
  isActive: boolean;
}

export interface JobCriterionPayload {
  name: string;
  weight: number;
  criterionGroupId?: string | null;
  criterionType?: string;
  priorityLevel?: string;
  operator?: string;
  targetValue?: string | null;
  minDurationMonths?: number | null;
  evidenceSources?: string | null;
  evaluationGuidance?: string | null;
  displayOrder?: number;
}

export interface JobLevelDto {
  id: string;
  name: string;
  parentId?: string | null;
  isActive: boolean;
}

export interface JobCriterionDto extends JobCriterionPayload {
  id?: string;
  isActive?: boolean;
}

export interface CreateJobPayload {
  positionId: string;
  description: string;
  requirements: string;
  branchId: string;
  salaryRange: string;
  startDate?: string | null;
  deadline?: string | null;
  maxCandidates?: number | null;
  categoryId?: string | null;
  jobLevelId?: string | null;
  criteria: JobCriterionPayload[];
}

export interface RepostJobPayload extends CreateJobPayload {
  deadline: string;
}

export interface JobReviewResponse {
  jobInfo: JobDto;
  wordsToHighlight: string[];
  stats?: {
    applicationsCount: number;
    viewsCount: number;
    interestedCount: number;
    applyRate: number;
  };
}

export const jobService = {
  async getJobs() {
    const response = await axiosClient.get<JobDto[]>("/jobs");
    return response.data;
  },

  async getPublishedJobCount(): Promise<number> {
    const response = await axiosClient.get<{ totalCount?: number; TotalCount?: number }>(
      "/jobs/published",
      { params: { pageIndex: 1, pageSize: 1 } }
    );
    return Number(response.data?.totalCount ?? response.data?.TotalCount ?? 0);
  },

  async getMyJobs() {
    const response = await axiosClient.get<JobDto[]>("/jobs/my-jobs");
    return response.data;
  },

  async getCategories() {
    const response = await axiosClient.get<CategoryDto[]>("/categories");
    return response.data;
  },

  async getJobPositions() {
    const response = await axiosClient.get<JobPositionDto[]>("/jobpositions");
    return response.data;
  },

  async getBranches() {
    const response = await axiosClient.get<BranchDto[]>("/branches");
    return response.data;
  },

  async createJob(payload: CreateJobPayload) {
    const response = await axiosClient.post("/jobs", payload);
    return response.data;
  },

  async getMyCampaigns() {
    const response = await axiosClient.get<RecruiterCampaignSummaryDto[]>("/jobs/my-campaigns");
    return response.data;
  },

  async getJobLevels() {
    const response = await axiosClient.get<JobLevelDto[]>("/joblevels");
    return response.data;
  },

  async updateJob(id: string, payload: CreateJobPayload) {
    const response = await axiosClient.put(`/jobs/${id}`, payload);
    return response.data;
  },

  async repostJob(id: string, payload: RepostJobPayload) {
    const response = await axiosClient.post(`/jobs/${id}/repost`, payload);
    return response.data;
  },

  async cloneJob(id: string) {
    const response = await axiosClient.post(`/jobs/${id}/clone`);
    return response.data;
  },

  async archiveJob(id: string) {
    const response = await axiosClient.put(`/jobs/${id}/archive`);
    return response.data;
  },

  async restoreJob(id: string) {
    const response = await axiosClient.put(`/jobs/${id}/restore`);
    return response.data;
  },

  async getJobReview(id: string) {
    const response = await axiosClient.get<JobReviewResponse>(`/jobs/${id}/review`);
    return response.data;
  },

  async approveJob(id: string) {
    const response = await axiosClient.post(`/jobs/${id}/approve`);
    return response.data;
  },

  async rejectJob(id: string, reason: string) {
    const response = await axiosClient.post(`/jobs/${id}/reject`, { reason });
    return response.data;
  },

  async bulkApproveJobs(jobIds: string[]) {
    const response = await axiosClient.post("/jobs/bulk-approve", { jobIds });
    return response.data;
  },

  async flagJob(id: string, reason: string) {
    const response = await axiosClient.post(`/jobs/${id}/flag`, { reason });
    return response.data;
  },

  async unflagJob(id: string) {
    const response = await axiosClient.post(`/jobs/${id}/unflag`);
    return response.data;
  },

  async getPendingJobs() {
    const response = await axiosClient.get<JobDto[]>("/jobs/pending");
    return response.data;
  },

  async getAdminJobs() {
    const response = await axiosClient.get<JobDto[]>("/jobs/admin/all");
    return response.data;
  },

  async toggleJobStatus(id: string) {
    const response = await axiosClient.put(`/jobs/${id}/toggle-status`);
    return response.data;
  },

  async toggleRecruiterJobStatus(id: string) {
    const response = await axiosClient.put(`/jobs/${id}/toggle-status-recruiter`);
    return response.data;
  },

  async deleteJob(id: string) {
    const response = await axiosClient.delete(`/jobs/${id}`);
    return response.data;
  },
};

export interface BranchPayload {
  name: string;
}

export const branchService = {
  async getBranches() {
    const response = await axiosClient.get<BranchDto[]>("/branches");
    return response.data;
  },

  async createBranch(payload: BranchPayload) {
    const response = await axiosClient.post<BranchDto>("/branches", payload);
    return response.data;
  },

  async updateBranch(id: string, payload: BranchPayload) {
    const response = await axiosClient.put<BranchDto>(`/branches/${id}`, payload);
    return response.data;
  },

  async toggleBranchStatus(id: string) {
    const response = await axiosClient.put(`/branches/${id}/toggle-status`);
    return response.data;
  },
};

export interface CategoryPayload {
  name: string;
}

export const categoryService = {
  async getCategories() {
    const response = await axiosClient.get<CategoryDto[]>("/categories");
    return response.data;
  },

  async createCategory(payload: CategoryPayload) {
    const response = await axiosClient.post<CategoryDto>("/categories", payload);
    return response.data;
  },

  async updateCategory(id: string, payload: CategoryPayload) {
    const response = await axiosClient.put<CategoryDto>(`/categories/${id}`, payload);
    return response.data;
  },

  async deleteCategory(id: string) {
    const response = await axiosClient.delete(`/categories/${id}`);
    return response.data;
  },

  async toggleCategoryStatus(id: string) {
    const response = await axiosClient.put(`/categories/${id}/toggle-status`);
    return response.data;
  },
};

export interface JobPositionPayload {
  name: string;
}

export const jobPositionService = {
  async getJobPositions() {
    const response = await axiosClient.get<JobPositionDto[]>("/jobpositions");
    return response.data;
  },

  async createJobPosition(payload: JobPositionPayload) {
    const response = await axiosClient.post<JobPositionDto>("/jobpositions", payload);
    return response.data;
  },

  async updateJobPosition(id: string, payload: JobPositionPayload) {
    const response = await axiosClient.put<JobPositionDto>(`/jobpositions/${id}`, payload);
    return response.data;
  },

  async toggleJobPositionStatus(id: string) {
    const response = await axiosClient.put(`/jobpositions/${id}/toggle-status`);
    return response.data;
  },
};
