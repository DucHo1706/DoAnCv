import { useCallback, useEffect, useMemo, useState } from "react";
import { message } from "antd";
import dayjs, { type Dayjs } from "dayjs";
import { jobService, type JobDto } from "../../../services/jobService";
import { formatJobDate, resolveJobLifecycle, type JobLifecycleStatus } from "../../../../../utils/jobLifecycle";
import { exportToCsv, removeVietnameseTones } from "../../../../../utils/exportUtils";
import { useRealtimeResourceRefresh } from "../../../../../hooks/useRealtimeRefresh";

export type JobStatus = "approved" | "pending" | "closed" | "rejected" | "archived" | "flagged";

export type JobTableItem = {
  id: string;
  title: string;
  field: string;
  location: string;
  status: JobStatus;
  isExpired: boolean;
  activityState: "active" | "expired" | "not-open" | "closed";
  lifecycleStatus: JobLifecycleStatus;
  deadline?: string | null;
  daysSincePosted: number;
  daysRemaining: number | null;
  totalApplications: number;
  unreadCount: number;
  reviewedCount: number;
  interviewCount: number;
  offerCount: number;
  rejectedCount: number;
  highFitCount: number;
  raw: JobDto;
};

function computeDaysSincePosted(createdAt?: string | null): number {
  if (!createdAt) return 0;
  return Math.max(0, dayjs().startOf("day").diff(dayjs(createdAt).startOf("day"), "day"));
}

function computeDaysRemaining(deadline?: string | null): number | null {
  if (!deadline) return null;
  return dayjs(deadline).startOf("day").diff(dayjs().startOf("day"), "day");
}

export function useJobManagement() {
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [cloningJobId, setCloningJobId] = useState<string | null>(null);
  const [jobs, setJobs] = useState<JobDto[]>([]);

  const [searchQuery, setSearchQuery] = useState("");
  const [filterStatus, setFilterStatus] = useState<string>();
  const [filterCategory, setFilterCategory] = useState<string>();
  const [filterActivity, setFilterActivity] = useState<string>();
  const [filterJobLevel, setFilterJobLevel] = useState<string>();
  const [filterBranch, setFilterBranch] = useState<string>();
  const [filterPosition, setFilterPosition] = useState<string>();
  const [filterRound, setFilterRound] = useState<number>();
  const [deadlineRange, setDeadlineRange] = useState<[Dayjs | null, Dayjs | null] | null>(null);
  const [sortKey, setSortKey] = useState("newest");

  const fetchJobs = useCallback(async (background = false) => {
    try {
      if (!background) setLoading(true);
      setError(null);
      const data: any = await jobService.getMyJobs();
      setJobs(Array.isArray(data) ? data : data?.$values || []);
    } catch {
      setError("Không tải được danh sách tin tuyển dụng. Vui lòng thử lại.");
    } finally {
      if (!background) setLoading(false);
    }
  }, []);

  useEffect(() => {
    void fetchJobs();
  }, [fetchJobs]);

  useRealtimeResourceRefresh(["jobs", "applications"], () => fetchJobs(true));

  const tableData: JobTableItem[] = useMemo(() => jobs.map((job) => {
    let status: JobStatus = "pending";
    if (job.status === "Published") status = "approved";
    else if (job.status === "Closed") status = "closed";
    else if (job.status === "Rejected") status = "rejected";
    else if (job.status === "Archived") status = "archived";
    else if (job.status === "Flagged") status = "flagged";

    const lifecycleStatus = resolveJobLifecycle(job);
    const daysRemaining = job.daysRemaining ?? computeDaysRemaining(job.deadline);
    const isExpired = job.isExpired ?? (lifecycleStatus === "Expired" || (daysRemaining != null && daysRemaining < 0));
    const activityState: JobTableItem["activityState"] =
      isExpired
        ? "expired"
        : lifecycleStatus === "Recruiting"
          ? "active"
          : status === "closed" || status === "archived" || status === "rejected"
            ? "closed"
            : "not-open";

    return {
      id: job.id,
      title: job.position?.name || "Chưa cập nhật",
      field: job.category?.name || "Chưa cập nhật",
      location: job.branch?.name || "Toàn quốc",
      status,
      isExpired,
      activityState,
      lifecycleStatus,
      deadline: job.deadline,
      daysSincePosted: job.daysSincePosted ?? computeDaysSincePosted(job.createdAt),
      daysRemaining,
      totalApplications: job.totalApplications ?? 0,
      unreadCount: job.unreadCount ?? 0,
      reviewedCount: job.reviewedCount ?? 0,
      interviewCount: job.interviewCount ?? 0,
      offerCount: job.offerCount ?? 0,
      rejectedCount: job.rejectedCount ?? 0,
      highFitCount: job.highFitCount ?? 0,
      raw: job,
    };
  }), [jobs]);

  const kpiSummary = useMemo(() => {
    return tableData.reduce(
      (acc, item) => {
        acc.totalJobs += 1;
        if (item.lifecycleStatus === "Recruiting") acc.recruitingJobs += 1;
        acc.totalApplications += item.totalApplications;
        acc.totalUnread += item.unreadCount;
        acc.totalInterview += item.interviewCount;
        return acc;
      },
      { totalJobs: 0, recruitingJobs: 0, totalApplications: 0, totalUnread: 0, totalInterview: 0 },
    );
  }, [tableData]);

  const hasActiveFilters = Boolean(
    searchQuery || filterStatus || filterCategory || filterActivity || filterJobLevel ||
    filterBranch || filterPosition || filterRound || deadlineRange,
  );

  const handleResetFilters = () => {
    setSearchQuery("");
    setFilterStatus(undefined);
    setFilterCategory(undefined);
    setFilterActivity(undefined);
    setFilterJobLevel(undefined);
    setFilterBranch(undefined);
    setFilterPosition(undefined);
    setFilterRound(undefined);
    setDeadlineRange(null);
    setSortKey("newest");
  };

  const sortedUnique = (values: string[]) => Array.from(new Set(values)).sort((a, b) => a.localeCompare(b, "vi"));
  const categoryOptions = useMemo(() => sortedUnique(tableData.map((i) => i.field)), [tableData]);
  const jobLevelOptions = useMemo(
    () => sortedUnique(tableData.map((i) => i.raw?.jobLevel?.name).filter((n): n is string => Boolean(n))),
    [tableData],
  );
  const branchOptions = useMemo(() => sortedUnique(tableData.map((i) => i.location)), [tableData]);
  const positionOptions = useMemo(() => sortedUnique(tableData.map((i) => i.title)), [tableData]);
  const roundOptions = useMemo(
    () => Array.from(new Set(tableData.map((i) => i.raw.recruitmentRound || 1))).sort((a, b) => a - b),
    [tableData],
  );

  const filteredTableData = useMemo(() => {
    const query = removeVietnameseTones(searchQuery.trim());
    const filtered = tableData.filter((item) => {
      const searchableText = removeVietnameseTones([
        item.title, item.field, item.location, item.raw.jobLevel?.name,
      ].filter(Boolean).join(" "));
      const matchesSearch = !query || searchableText.includes(query);
      const matchesStatus = filterStatus ? item.status === filterStatus : true;
      const matchesCategory = filterCategory ? item.field === filterCategory : true;
      const matchesJobLevel = filterJobLevel ? item.raw?.jobLevel?.name === filterJobLevel : true;
      const matchesBranch = filterBranch ? item.location === filterBranch : true;
      const matchesPosition = filterPosition ? item.title === filterPosition : true;
      const matchesRound = filterRound ? (item.raw.recruitmentRound || 1) === filterRound : true;
      const deadline = item.deadline ? dayjs(item.deadline) : null;
      const matchesDeadline = !deadlineRange || !deadlineRange[0] || !deadlineRange[1] ||
        Boolean(deadline && !deadline.isBefore(deadlineRange[0], "day") && !deadline.isAfter(deadlineRange[1], "day"));

      let matchesActivity = true;
      if (filterActivity === "active") matchesActivity = item.activityState === "active";
      else if (filterActivity === "expired") matchesActivity = item.activityState === "expired";
      else if (filterActivity === "scheduled") matchesActivity = item.lifecycleStatus === "Scheduled";
      else if (filterActivity === "closed") matchesActivity = item.activityState === "closed";

      return matchesSearch && matchesStatus && matchesCategory && matchesActivity && matchesJobLevel &&
        matchesBranch && matchesPosition && matchesRound && matchesDeadline;
    });

    return [...filtered].sort((left, right) => {
      if (sortKey === "oldest") return dayjs(left.raw.createdAt).valueOf() - dayjs(right.raw.createdAt).valueOf();
      if (sortKey === "deadline") return dayjs(left.deadline).valueOf() - dayjs(right.deadline).valueOf();
      if (sortKey === "most_applications") return right.totalApplications - left.totalApplications;
      if (sortKey === "most_unread") return right.unreadCount - left.unreadCount;
      if (sortKey === "title") return left.title.localeCompare(right.title, "vi");
      return dayjs(right.raw.createdAt).valueOf() - dayjs(left.raw.createdAt).valueOf();
    });
  }, [
    deadlineRange, filterActivity, filterBranch, filterCategory, filterJobLevel,
    filterPosition, filterRound, filterStatus, searchQuery, sortKey, tableData,
  ]);

  const handleToggleStatus = async (id: string) => {
    try {
      await jobService.toggleRecruiterJobStatus(id);
      message.success("Cập nhật trạng thái hiển thị thành công!");
      void fetchJobs(true);
    } catch (err: any) {
      message.error(err.response?.data?.message || "Lỗi khi thay đổi trạng thái!");
    }
  };

  const handleArchive = async (id: string) => {
    try {
      const response = await jobService.archiveJob(id);
      message.success(response?.message || "Đã lưu trữ tin tuyển dụng");
      void fetchJobs(true);
    } catch (err: any) {
      message.error(err.response?.data?.message || "Không thể lưu trữ tin tuyển dụng");
    }
  };

  const handleRestore = async (id: string) => {
    try {
      const response = await jobService.restoreJob(id);
      message.success(response?.message || "Đã khôi phục tin tuyển dụng");
      void fetchJobs(true);
    } catch (err: any) {
      message.error(err.response?.data?.message || "Không thể khôi phục tin tuyển dụng");
    }
  };

  const handleCloneJob = async (id: string) => {
    try {
      setCloningJobId(id);
      const response = await jobService.cloneJob(id);
      message.success(response?.message || "Đã nhân bản tin tuyển dụng thành công (Chờ duyệt).");
      void fetchJobs(true);
    } catch (err: any) {
      message.error(err.response?.data?.message || "Không thể nhân bản tin tuyển dụng.");
    } finally {
      setCloningJobId(null);
    }
  };

  const handleExportCsv = () => {
    if (filteredTableData.length === 0) {
      message.warning("Không có tin tuyển dụng nào để xuất.");
      return;
    }
    const headers = [
      "Vị trí", "Lĩnh vực", "Chi nhánh", "Trạng thái", "Ngày đăng", "Hạn nộp",
      "Tổng ứng viên", "Chưa xem", "Đã xem", "Phỏng vấn", "Offer", "Từ chối", "Phù hợp cao (AI >= 70%)",
    ];
    const rows = filteredTableData.map((item) => [
      item.title,
      item.field,
      item.location,
      item.lifecycleStatus,
      formatJobDate(item.raw.createdAt),
      formatJobDate(item.deadline),
      item.totalApplications,
      item.unreadCount,
      item.reviewedCount,
      item.interviewCount,
      item.offerCount,
      item.rejectedCount,
      item.highFitCount,
    ]);
    exportToCsv("DanhSachTinTuyenDung", headers, rows);
    message.success("Đã xuất danh sách tin tuyển dụng ra file CSV.");
  };

  return {
    loading, error, cloningJobId, fetchJobs,
    tableData, filteredTableData, kpiSummary,
    searchQuery, setSearchQuery,
    filterStatus, setFilterStatus,
    filterCategory, setFilterCategory,
    filterActivity, setFilterActivity,
    filterJobLevel, setFilterJobLevel,
    filterBranch, setFilterBranch,
    filterPosition, setFilterPosition,
    filterRound, setFilterRound,
    deadlineRange, setDeadlineRange,
    sortKey, setSortKey,
    hasActiveFilters, handleResetFilters,
    categoryOptions, jobLevelOptions, branchOptions, positionOptions, roundOptions,
    handleToggleStatus, handleArchive, handleRestore, handleCloneJob, handleExportCsv,
  };
}
