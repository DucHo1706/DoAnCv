import { useCallback, useEffect, useMemo, useState } from "react";
import axiosClient from "../../../../core/api/axiosClient";
import { HomeHeroSection } from "./components/HomeHeroSection";
import { HomeFeaturedJobsSection, type HomePublicJob } from "./components/HomeFeaturedJobsSection";
import { HomeCvToolsSection } from "./components/HomeCvToolsSection";
import { HomeAboutAndEmployerSection } from "./components/HomeAboutAndEmployerSection";

export default function HomePage() {
  const [jobs, setJobs] = useState<HomePublicJob[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [keyword, setKeyword] = useState("");
  const [selectedBranch, setSelectedBranch] = useState("");
  const [selectedCategory, setSelectedCategory] = useState("");

  const fetchPublishedJobs = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const response = await axiosClient.get("/jobs/published", {
        params: { pageIndex: 1, pageSize: 36 },
      });
      const data = response.data;
      const list = Array.isArray(data)
        ? data
        : data?.items ?? data?.$values ?? data?.data ?? [];
      const normalized: HomePublicJob[] = (Array.isArray(list) ? list : []).map((raw: any) => ({
        ...raw,
        id: raw.id ?? raw.jobId ?? raw.jobID,
        title: raw.title || raw.positionName,
        positionName: raw.positionName || raw.title,
        branchName: raw.branchName || raw.location || raw.branch?.name || "",
        categoryName:
          raw.categoryName ||
          (typeof raw.category === "string" ? raw.category : raw.category?.name) ||
          "",
        jobLevelName:
          raw.jobLevelName ||
          (typeof raw.jobLevel === "string" ? raw.jobLevel : raw.jobLevel?.name) ||
          "",
        salaryRange: raw.salaryRange || raw.salary || "",
      }));
      setJobs(normalized);
    } catch {
      setError("Không thể tải danh sách việc làm lúc này. Vui lòng thử lại sau.");
      setJobs([]);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void fetchPublishedJobs();
  }, [fetchPublishedJobs]);

  const branches = useMemo(() => {
    return Array.from(
      new Set(jobs.map((j) => j.branchName).filter((b): b is string => Boolean(b && b.trim())))
    ).sort();
  }, [jobs]);

  const categories = useMemo(() => {
    const counts = new Map<string, number>();
    for (const job of jobs) {
      const name = job.categoryName?.trim();
      if (!name) continue;
      counts.set(name, (counts.get(name) ?? 0) + 1);
    }
    return Array.from(counts.entries())
      .map(([name, count]) => ({ name, count }))
      .sort((a, b) => b.count - a.count);
  }, [jobs]);

  const filteredJobs = useMemo(() => {
    const q = keyword.trim().toLowerCase();
    return jobs.filter((job) => {
      if (selectedBranch && job.branchName !== selectedBranch) return false;
      if (selectedCategory && job.categoryName !== selectedCategory) return false;
      if (!q) return true;
      const haystack = `${job.positionName ?? ""} ${job.title ?? ""} ${job.categoryName ?? ""} ${job.branchName ?? ""} ${job.jobLevelName ?? ""}`.toLowerCase();
      return haystack.includes(q);
    });
  }, [jobs, keyword, selectedBranch, selectedCategory]);

  const handleSubmitSearch = () => {
    document.getElementById("home-jobs")?.scrollIntoView({ behavior: "smooth" });
  };

  return (
    <div>
      <HomeHeroSection
        keyword={keyword}
        onKeywordChange={setKeyword}
        selectedBranch={selectedBranch}
        onBranchChange={setSelectedBranch}
        selectedCategory={selectedCategory}
        onCategoryChange={setSelectedCategory}
        branches={branches}
        categories={categories}
        totalJobs={jobs.length}
        onSubmitSearch={handleSubmitSearch}
      />

      <HomeFeaturedJobsSection
        jobs={filteredJobs}
        loading={loading}
        error={error}
        branches={branches}
        selectedBranch={selectedBranch}
        onBranchChange={setSelectedBranch}
        selectedCategory={selectedCategory}
        onClearFilters={() => {
          setSelectedCategory("");
          setSelectedBranch("");
          setKeyword("");
        }}
        onRetry={() => void fetchPublishedJobs()}
      />

      <HomeCvToolsSection />
      <HomeAboutAndEmployerSection />
    </div>
  );
}
