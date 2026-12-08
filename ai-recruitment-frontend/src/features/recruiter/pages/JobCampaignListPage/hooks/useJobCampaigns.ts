import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { message } from "antd";
import dayjs, { type Dayjs } from "dayjs";
import { jobService, type JobDto, type RecruiterCampaignSummaryDto } from "../../../services/jobService";
import { recruitmentService, type ApplicationDto } from "../../../services/recruitmentService";
import {
  useRealtimeNotificationRefresh,
  useRealtimeResourceRefresh,
  type RealtimeNotificationEventDetail,
} from "../../../../../hooks/useRealtimeRefresh";
import { exportToCsv, removeVietnameseTones } from "../../../../../utils/exportUtils";
import { formatJobDate, resolveJobLifecycle } from "../../../../../utils/jobLifecycle";

export type CampaignTrackingStats = {
  total: number;
  unreadCount: number;
  reviewedCount: number;
  interviewCount: number;
  offerCount: number;
  rejectedCount: number;
  highFitCount: number;
  averageFitScore: number | null;
};

export type RecruiterCampaignItem = Omit<RecruiterCampaignSummaryDto, "stats"> & {
  daysSincePosted: number;
  daysRemaining: number | null;
  isExpired: boolean;
  stats: CampaignTrackingStats;
};

type DateRange = [Dayjs | null, Dayjs | null] | null;

function asArray<T>(value: T[] | { $values?: T[] } | null | undefined): T[] {
  if (Array.isArray(value)) return value;
  return value?.$values || [];
}

function computeDaysSincePosted(createdAt?: string | null): number {
  if (!createdAt) return 0;
  const diff = dayjs().startOf("day").diff(dayjs(createdAt).startOf("day"), "day");
  return Math.max(0, diff);
}

function computeDaysRemaining(deadline?: string | null): number | null {
  if (!deadline) return null;
  return dayjs(deadline).startOf("day").diff(dayjs().startOf("day"), "day");
}

function buildCampaignsFromLegacyData(
  jobs: JobDto[],
  applications: ApplicationDto[],
): RecruiterCampaignItem[] {
  const statsByJob = new Map<string, CampaignTrackingStats & { scoreSum: number; scoreCount: number }>();
  applications.forEach((application) => {
    const stats = statsByJob.get(application.jobId) || {
      total: 0,
      unreadCount: 0,
      reviewedCount: 0,
      interviewCount: 0,
      offerCount: 0,
      rejectedCount: 0,
      highFitCount: 0,
      averageFitScore: null,
      scoreSum: 0,
      scoreCount: 0,
    };
    stats.total += 1;
    if (application.status === "Applied") stats.unreadCount += 1;
    else if (application.status === "Reviewing" || application.status === "Shortlisted") stats.reviewedCount += 1;
    else if (application.status === "Interview") stats.interviewCount += 1;
    else if (application.status === "Offer" || application.status === "Hired") stats.offerCount += 1;
    else if (application.status === "Rejected") stats.rejectedCount += 1;

    if (application.aiScore != null) {
      stats.scoreSum += application.aiScore;
      stats.scoreCount += 1;
      if (application.aiScore >= 70) stats.highFitCount += 1;
    }
    statsByJob.set(application.jobId, stats);
  });

  return jobs.map((job) => {
    const rawStats = statsByJob.get(job.id);
    const lifecycleStatus = job.lifecycleStatus || resolveJobLifecycle(job);
    const daysRemaining = job.daysRemaining ?? computeDaysRemaining(job.deadline);
    return {
      id: job.id,
      status: job.status,
      lifecycleStatus,
      createdAt: job.createdAt,
      startDate: job.startDate,
      deadline: job.deadline,
      daysSincePosted: job.daysSincePosted ?? computeDaysSincePosted(job.createdAt),
      daysRemaining,
      isExpired: job.isExpired ?? (lifecycleStatus === "Expired" || (daysRemaining != null && daysRemaining < 0)),
      viewCount: job.viewCount || 0,
      recruitmentRound: job.recruitmentRound || 1,
      position: job.position,
      category: job.category,
      branch: job.branch,
      jobLevel: job.jobLevel ? { id: job.jobLevel.id || job.jobLevel.name, name: job.jobLevel.name } : null,
      stats: {
        total: job.totalApplications ?? rawStats?.total ?? 0,
        unreadCount: job.unreadCount ?? rawStats?.unreadCount ?? 0,
        reviewedCount: job.reviewedCount ?? rawStats?.reviewedCount ?? 0,
        interviewCount: job.interviewCount ?? rawStats?.interviewCount ?? 0,
        offerCount: job.offerCount ?? rawStats?.offerCount ?? 0,
        rejectedCount: job.rejectedCount ?? rawStats?.rejectedCount ?? 0,
        highFitCount: job.highFitCount ?? rawStats?.highFitCount ?? 0,
        averageFitScore: job.averageFitScore ?? (rawStats && rawStats.scoreCount > 0 ? Math.round(rawStats.scoreSum / rawStats.scoreCount) : null),
      },
    };
  });
}

function normalizeCampaigns(data: RecruiterCampaignSummaryDto[]): RecruiterCampaignItem[] {
  return data.map((campaign) => {
    const s = campaign.stats;
    const daysRemaining = campaign.daysRemaining ?? computeDaysRemaining(campaign.deadline);
    const isExpired = campaign.isExpired ?? (campaign.lifecycleStatus === "Expired" || (daysRemaining != null && daysRemaining < 0));
    return {
      ...campaign,
      daysSincePosted: campaign.daysSincePosted ?? computeDaysSincePosted(campaign.createdAt),
      daysRemaining,
      isExpired,
      stats: {
        total: campaign.totalApplications ?? s?.total ?? 0,
        unreadCount: campaign.unreadCount ?? s?.unreadCount ?? s?.newApplications ?? 0,
        reviewedCount: campaign.reviewedCount ?? s?.reviewedCount ?? 0,
        interviewCount: campaign.interviewCount ?? s?.interviewCount ?? s?.interviewing ?? 0,
        offerCount: campaign.offerCount ?? s?.offerCount ?? ((s?.offers ?? 0) + (s?.hired ?? 0)),
        rejectedCount: campaign.rejectedCount ?? s?.rejectedCount ?? 0,
        highFitCount: campaign.highFitCount ?? s?.highFitCount ?? 0,
        averageFitScore: campaign.averageFitScore ?? s?.averageFitScore ?? null,
      },
    };
  });
}

export function useJobCampaigns() {
  const [campaigns, setCampaigns] = useState<RecruiterCampaignItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [cloningJobId, setCloningJobId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const requestInFlightRef = useRef(false);
  const lastFetchedAtRef = useRef(0);

  const [jobSearchQuery, setJobSearchQuery] = useState("");
  const [jobCategoryFilter, setJobCategoryFilter] = useState<string | null>(null);
  const [jobStatusFilter, setJobStatusFilter] = useState<string | null>(null);
  const [jobBranchFilter, setJobBranchFilter] = useState<string | null>(null);
  const [jobLevelFilter, setJobLevelFilter] = useState<string | null>(null);
  const [jobPositionFilter, setJobPositionFilter] = useState<string | null>(null);
  const [jobRoundFilter, setJobRoundFilter] = useState<number | null>(null);
  const [jobCvFilter, setJobCvFilter] = useState<string | null>(null);
  const [jobDeadlineRange, setJobDeadlineRange] = useState<DateRange>(null);
  const [jobSortKey, setJobSortKey] = useState("newest");
  const [jobCurrentPage, setJobCurrentPage] = useState(1);

  const fetchData = useCallback(async (background = false) => {
    if (requestInFlightRef.current) return;
    requestInFlightRef.current = true;
    try {
      if (background) setRefreshing(true);
      else setLoading(true);
      setError(null);

      try {
        const campaignData = asArray(await jobService.getMyCampaigns());
        setCampaigns(normalizeCampaigns(campaignData));
      } catch (campaignError: any) {
        const status = campaignError?.response?.status;
        if (status !== 404 && status !== 405) throw campaignError;

        const [applicationData, jobData] = await Promise.all([
          recruitmentService.getHrApplications(false),
          jobService.getMyJobs(),
        ]);
        setCampaigns(buildCampaignsFromLegacyData(asArray(jobData), asArray(applicationData)));
      }
      lastFetchedAtRef.current = Date.now();
    } catch (fetchError) {
      console.error(fetchError);
      setError("Không thể tải danh sách chiến dịch tuyển dụng. Vui lòng kiểm tra kết nối mạng và thử lại.");
    } finally {
      requestInFlightRef.current = false;
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void fetchData(false);
  }, [fetchData]);

  useRealtimeResourceRefresh(["jobs", "applications"], () => fetchData(true));
  useRealtimeNotificationRefresh(
    () => fetchData(true),
    (detail: RealtimeNotificationEventDetail) =>
      Boolean(detail?.redirectUrl?.startsWith("/recruiter/applications")),
  );

  useEffect(() => {
    const refreshWhenReturning = () => {
      if (Date.now() - lastFetchedAtRef.current > 30_000) void fetchData(true);
    };
    window.addEventListener("focus", refreshWhenReturning);
    return () => window.removeEventListener("focus", refreshWhenReturning);
  }, [fetchData]);

  const kpiSummary = useMemo(() => {
    return campaigns.reduce(
      (acc, item) => {
        acc.totalJobs += 1;
        if (item.lifecycleStatus === "Recruiting") acc.recruitingJobs += 1;
        acc.totalApplications += item.stats.total;
        acc.totalUnread += item.stats.unreadCount;
        acc.totalInterview += item.stats.interviewCount;
        return acc;
      },
      { totalJobs: 0, recruitingJobs: 0, totalApplications: 0, totalUnread: 0, totalInterview: 0 },
    );
  }, [campaigns]);

  const uniqueValues = useCallback((selector: (job: RecruiterCampaignItem) => string | undefined) => {
    return Array.from(new Set(campaigns.map(selector).filter((value): value is string => Boolean(value))))
      .sort((left, right) => left.localeCompare(right, "vi"));
  }, [campaigns]);

  const jobCategories = useMemo(() => uniqueValues((job) => job.category?.name), [uniqueValues]);
  const jobBranches = useMemo(() => uniqueValues((job) => job.branch?.name), [uniqueValues]);
  const jobLevels = useMemo(() => uniqueValues((job) => job.jobLevel?.name), [uniqueValues]);
  const jobPositions = useMemo(() => uniqueValues((job) => job.position?.name), [uniqueValues]);
  const jobRounds = useMemo(
    () => Array.from(new Set(campaigns.map((job) => job.recruitmentRound || 1))).sort((a, b) => a - b),
    [campaigns],
  );

  const filteredAndSortedJobs = useMemo(() => {
    const query = removeVietnameseTones(jobSearchQuery.trim());
    const result = campaigns.filter((job) => {
      const searchableText = removeVietnameseTones([
        job.position?.name,
        job.category?.name,
        job.branch?.name,
        job.jobLevel?.name,
      ].filter(Boolean).join(" "));
      const matchesSearch = query === "" || searchableText.includes(query);
      const matchesCategory = !jobCategoryFilter || job.category?.name === jobCategoryFilter;
      const matchesStatus = !jobStatusFilter || job.lifecycleStatus === jobStatusFilter;
      const matchesBranch = !jobBranchFilter || job.branch?.name === jobBranchFilter;
      const matchesLevel = !jobLevelFilter || job.jobLevel?.name === jobLevelFilter;
      const matchesPosition = !jobPositionFilter || job.position?.name === jobPositionFilter;
      const matchesRound = !jobRoundFilter || job.recruitmentRound === jobRoundFilter;
      const matchesCvState = !jobCvFilter ||
        (jobCvFilter === "has-new" && job.stats.unreadCount > 0) ||
        (jobCvFilter === "has-high-fit" && job.stats.highFitCount > 0) ||
        (jobCvFilter === "has-applications" && job.stats.total > 0) ||
        (jobCvFilter === "no-applications" && job.stats.total === 0);
      const deadline = job.deadline ? dayjs(job.deadline) : null;
      const matchesDeadline = !jobDeadlineRange || !jobDeadlineRange[0] || !jobDeadlineRange[1] ||
        Boolean(deadline && !deadline.isBefore(jobDeadlineRange[0], "day") && !deadline.isAfter(jobDeadlineRange[1], "day"));

      return matchesSearch && matchesCategory && matchesStatus && matchesBranch && matchesLevel &&
        matchesPosition && matchesRound && matchesCvState && matchesDeadline;
    });

    return [...result].sort((left, right) => {
      if (jobSortKey === "new_cvs") return right.stats.unreadCount - left.stats.unreadCount;
      if (jobSortKey === "high_fit") return right.stats.highFitCount - left.stats.highFitCount;
      if (jobSortKey === "most_viewed") return right.viewCount - left.viewCount;
      if (jobSortKey === "most_applications") return right.stats.total - left.stats.total;
      if (jobSortKey === "deadline") return dayjs(left.deadline).valueOf() - dayjs(right.deadline).valueOf();
      if (jobSortKey === "title") return (left.position?.name || "").localeCompare(right.position?.name || "", "vi");
      const leftDate = dayjs(left.createdAt).valueOf();
      const rightDate = dayjs(right.createdAt).valueOf();
      return jobSortKey === "oldest" ? leftDate - rightDate : rightDate - leftDate;
    });
  }, [
    campaigns, jobBranchFilter, jobCategoryFilter, jobCvFilter, jobDeadlineRange,
    jobLevelFilter, jobPositionFilter, jobRoundFilter, jobSearchQuery, jobSortKey, jobStatusFilter,
  ]);

  useEffect(() => {
    const lastPage = Math.max(1, Math.ceil(filteredAndSortedJobs.length / 6));
    if (jobCurrentPage > lastPage) setJobCurrentPage(lastPage);
  }, [filteredAndSortedJobs.length, jobCurrentPage]);

  const paginatedJobs = useMemo(() => {
    const start = (jobCurrentPage - 1) * 6;
    return filteredAndSortedJobs.slice(start, start + 6);
  }, [filteredAndSortedJobs, jobCurrentPage]);

  const handleResetJobFilters = () => {
    setJobSearchQuery("");
    setJobCategoryFilter(null);
    setJobStatusFilter(null);
    setJobBranchFilter(null);
    setJobLevelFilter(null);
    setJobPositionFilter(null);
    setJobRoundFilter(null);
    setJobCvFilter(null);
    setJobDeadlineRange(null);
    setJobSortKey("newest");
    setJobCurrentPage(1);
  };

  const handleCloneJob = async (jobId: string) => {
    try {
      setCloningJobId(jobId);
      const res = await jobService.cloneJob(jobId);
      message.success(res?.message || "Đã nhân bản tin tuyển dụng thành công (Chờ duyệt).");
      void fetchData(true);
    } catch (err: any) {
      message.error(err?.response?.data?.message || "Không thể nhân bản tin tuyển dụng.");
    } finally {
      setCloningJobId(null);
    }
  };

  const handleExportCsv = () => {
    if (filteredAndSortedJobs.length === 0) {
      message.warning("Không có dữ liệu chiến dịch để xuất.");
      return;
    }
    const headers = [
      "Vị trí", "Lĩnh vực", "Chi nhánh", "Cấp bậc", "Trạng thái", "Ngày đăng",
      "Hạn nộp", "Tổng ứng viên", "Chưa xem", "Đã xem", "Phỏng vấn", "Offer",
      "Từ chối", "Phù hợp cao (AI >= 70%)",
    ];
    const rows = filteredAndSortedJobs.map((job) => [
      job.position?.name || "",
      job.category?.name || "",
      job.branch?.name || "",
      job.jobLevel?.name || "",
      job.lifecycleStatus || job.status,
      formatJobDate(job.createdAt),
      formatJobDate(job.deadline),
      job.stats.total,
      job.stats.unreadCount,
      job.stats.reviewedCount,
      job.stats.interviewCount,
      job.stats.offerCount,
      job.stats.rejectedCount,
      job.stats.highFitCount,
    ]);
    exportToCsv("DanhSachChienDichTuyenDung", headers, rows);
    message.success("Đã xuất danh sách chiến dịch ra file CSV.");
  };

  return {
    loading, refreshing, cloningJobId, error, refetch: () => fetchData(false),
    kpiSummary,
    jobSearchQuery, setJobSearchQuery,
    jobCategoryFilter, setJobCategoryFilter,
    jobStatusFilter, setJobStatusFilter,
    jobBranchFilter, setJobBranchFilter,
    jobLevelFilter, setJobLevelFilter,
    jobPositionFilter, setJobPositionFilter,
    jobRoundFilter, setJobRoundFilter,
    jobCvFilter, setJobCvFilter,
    jobDeadlineRange, setJobDeadlineRange,
    jobSortKey, setJobSortKey,
    jobCurrentPage, setJobCurrentPage,
    jobCategories, jobBranches, jobLevels, jobPositions, jobRounds,
    totalCampaigns: campaigns.length,
    filteredAndSortedJobs, paginatedJobs,
    handleResetJobFilters, handleCloneJob, handleExportCsv,
  };
}
