import { useEffect, useState } from "react";
import {
  ClockCircleOutlined,
  EyeOutlined,
  FileTextOutlined,
  FilterOutlined,
  ReloadOutlined,
  RiseOutlined,
  TeamOutlined,
  UserAddOutlined,
} from "@ant-design/icons";
import { Badge, Button, Card, Col, Row, Skeleton, Space, Typography } from "antd";
import PageContainer from "../../../../components/common/PageContainer";
import StatCard from "../../../../components/common/StatCard";
import { useRecruiterDashboard } from "./hooks/useRecruiterDashboard";
import { appTheme } from "../../../../constants/theme";

import DashboardFilterBar from "./components/DashboardFilterBar";
import RecruitmentPipelineFunnel from "./components/RecruitmentPipelineFunnel";
import SkillHorizontalBarChart from "./components/SkillHorizontalBarChart";
import FitScoreDistributionChart from "./components/FitScoreDistributionChart";
import TopCandidateLeaderboard from "./components/TopCandidateLeaderboard";
import AutoSliderAnalytics from "./components/AutoSliderAnalytics";
import ApplicationTrendChart from "./components/ApplicationTrendChart";
import UpcomingInterviewsWidget from "./components/UpcomingInterviewsWidget";

const { Text } = Typography;

const flatCardStyle: React.CSSProperties = {
  borderRadius: appTheme.radius.md,
  boxShadow: appTheme.shadow.card,
  border: `1px solid ${appTheme.colors.border}`,
  background: appTheme.colors.surface,
};

export default function RecruiterDashboardPage() {
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [selectedCategory, setSelectedCategory] = useState<string | null>(null);
  const [selectedPosition, setSelectedPosition] = useState<string | null>(null);
  const [selectedJobLevel, setSelectedJobLevel] = useState<string | null>(null);
  const [selectedBranch, setSelectedBranch] = useState<string | null>(null);
  const [selectedJob, setSelectedJob] = useState<string | null>(null);

  const {
    loading,
    stats,
    selectedTimeRange,
    setSelectedTimeRange,
    carouselRef,
    isAutoSlide,
    activeSlide,
    handleCarouselPrevious,
    handleCarouselNext,
    handleCarouselDotClick,
    handleCarouselAfterChange,
    getFitScoreColor,
    carouselTitles,
    getTopSkillData,
    getFitScoreColumnColor,
    getExperienceData,
    getUniversityCarouselData,
    truncateText,
  } = useRecruiterDashboard({
    categoryId: selectedCategory,
    positionId: selectedPosition,
    jobLevelId: selectedJobLevel,
    branchId: selectedBranch,
    jobId: selectedJob,
  });

  const categories = Array.from(
    new Map(
      stats.jobOptions
        .filter((job) => job.categoryId)
        .map((job) => [
          job.categoryId as string,
          { value: job.categoryId as string, label: job.categoryName || "Lĩnh vực khác" },
        ])
    ).values()
  );

  const filteredJobOptions = stats.jobOptions.filter(
    (job) =>
      (!selectedCategory || job.categoryId === selectedCategory) &&
      (!selectedPosition || job.positionId === selectedPosition) &&
      (!selectedJobLevel || job.jobLevelId === selectedJobLevel) &&
      (!selectedBranch || job.branchId === selectedBranch)
  );

  const jobsForPositionOptions = stats.jobOptions.filter(
    (job) =>
      (!selectedCategory || job.categoryId === selectedCategory) &&
      (!selectedJobLevel || job.jobLevelId === selectedJobLevel) &&
      (!selectedBranch || job.branchId === selectedBranch)
  );
  const jobsForLevelOptions = stats.jobOptions.filter(
    (job) =>
      (!selectedCategory || job.categoryId === selectedCategory) &&
      (!selectedPosition || job.positionId === selectedPosition) &&
      (!selectedBranch || job.branchId === selectedBranch)
  );
  const jobsForBranchOptions = stats.jobOptions.filter(
    (job) =>
      (!selectedCategory || job.categoryId === selectedCategory) &&
      (!selectedPosition || job.positionId === selectedPosition) &&
      (!selectedJobLevel || job.jobLevelId === selectedJobLevel)
  );

  const positionOptionIds = new Set(jobsForPositionOptions.map((job) => job.positionId).filter(Boolean));
  const jobLevelOptionIds = new Set(jobsForLevelOptions.map((job) => job.jobLevelId).filter(Boolean));
  const branchOptionIds = new Set(jobsForBranchOptions.map((job) => job.branchId).filter(Boolean));
  const filteredPositionOptions = stats.positionOptions.filter((item) => positionOptionIds.has(item.id));
  const filteredJobLevelOptions = stats.jobLevelOptions.filter((item) => jobLevelOptionIds.has(item.id));
  const filteredBranchOptions = stats.branchOptions.filter((item) => branchOptionIds.has(item.id));

  useEffect(() => {
    if (selectedPosition && !filteredPositionOptions.some((item) => item.id === selectedPosition)) setSelectedPosition(null);
    if (selectedJobLevel && !filteredJobLevelOptions.some((item) => item.id === selectedJobLevel)) setSelectedJobLevel(null);
    if (selectedBranch && !filteredBranchOptions.some((item) => item.id === selectedBranch)) setSelectedBranch(null);
    if (selectedJob && !filteredJobOptions.some((item) => String(item.jobId) === selectedJob)) setSelectedJob(null);
  }, [stats.jobOptions, selectedPosition, selectedJobLevel, selectedBranch, selectedJob]);

  const clearSelectedJobWhenIncompatible = (next: {
    categoryId?: string | null;
    positionId?: string | null;
    jobLevelId?: string | null;
    branchId?: string | null;
  }) => {
    if (!selectedJob) return;
    const job = stats.jobOptions.find((item) => String(item.jobId) === String(selectedJob));
    if (!job) {
      setSelectedJob(null);
      return;
    }
    const matches =
      (!next.categoryId || job.categoryId === next.categoryId) &&
      (!next.positionId || job.positionId === next.positionId) &&
      (!next.jobLevelId || job.jobLevelId === next.jobLevelId) &&
      (!next.branchId || job.branchId === next.branchId);
    if (!matches) setSelectedJob(null);
  };

  const handleCategoryChange = (value: string | undefined) => {
    setSelectedCategory(value || null);
    setSelectedPosition(null);
    setSelectedJobLevel(null);
    setSelectedBranch(null);
    setSelectedJob(null);
  };

  const handlePositionChange = (value?: string) => {
    const nextValue = value || null;
    setSelectedPosition(nextValue);
    clearSelectedJobWhenIncompatible({
      categoryId: selectedCategory,
      positionId: nextValue,
      jobLevelId: selectedJobLevel,
      branchId: selectedBranch,
    });
  };

  const handleJobLevelChange = (value?: string) => {
    const nextValue = value || null;
    setSelectedJobLevel(nextValue);
    clearSelectedJobWhenIncompatible({
      categoryId: selectedCategory,
      positionId: selectedPosition,
      jobLevelId: nextValue,
      branchId: selectedBranch,
    });
  };

  const handleBranchChange = (value?: string) => {
    const nextValue = value || null;
    setSelectedBranch(nextValue);
    clearSelectedJobWhenIncompatible({
      categoryId: selectedCategory,
      positionId: selectedPosition,
      jobLevelId: selectedJobLevel,
      branchId: nextValue,
    });
  };

  const handleJobChange = (value?: number | string) => {
    const nextJobId = value == null ? null : String(value);
    setSelectedJob(nextJobId);
    if (!nextJobId) return;
    const job = stats.jobOptions.find((item) => String(item.jobId) === nextJobId);
    if (!job) return;
    setSelectedCategory(job.categoryId || null);
    setSelectedPosition(job.positionId || null);
    setSelectedJobLevel(job.jobLevelId || null);
    setSelectedBranch(job.branchId || null);
  };

  const activeFilterCount = [
    selectedCategory,
    selectedPosition,
    selectedJobLevel,
    selectedBranch,
    selectedJob,
  ].filter(Boolean).length;

  const handleResetFilters = () => {
    setSelectedCategory(null);
    setSelectedPosition(null);
    setSelectedJobLevel(null);
    setSelectedBranch(null);
    setSelectedJob(null);
  };

  const qm = stats.quickMetrics;

  return (
    <PageContainer
      title="Tổng quan tuyển dụng"
      subtitle="Theo dõi hiệu quả chiến dịch, chất lượng ứng viên AI và lịch phỏng vấn sắp tới"
      extra={
        <Space size={8} wrap>
          <Badge count={activeFilterCount} size="small" offset={[-4, 4]}>
            <Button
              type={filtersOpen || activeFilterCount > 0 ? "primary" : "default"}
              ghost={filtersOpen || activeFilterCount > 0}
              icon={<FilterOutlined />}
              onClick={() => setFiltersOpen((prev) => !prev)}
            >
              Bộ lọc
            </Button>
          </Badge>
          {activeFilterCount > 0 && (
            <Button icon={<ReloadOutlined />} onClick={handleResetFilters}>
              Đặt lại
            </Button>
          )}
        </Space>
      }
    >
      {filtersOpen && (
        <div style={{ marginBottom: 20 }}>
          <DashboardFilterBar
            selectedCategory={selectedCategory}
            categories={categories}
            handleCategoryChange={handleCategoryChange}
            selectedJob={selectedJob}
            handleChangeSelectedJob={handleJobChange}
            selectedPosition={selectedPosition}
            handlePositionChange={handlePositionChange}
            positionOptions={filteredPositionOptions}
            selectedJobLevel={selectedJobLevel}
            handleJobLevelChange={handleJobLevelChange}
            jobLevelOptions={filteredJobLevelOptions}
            selectedBranch={selectedBranch}
            handleBranchChange={handleBranchChange}
            branchOptions={filteredBranchOptions}
            loading={loading}
            filteredJobOptions={filteredJobOptions}
            selectedTimeRange={selectedTimeRange}
            handleTimeRangeChange={setSelectedTimeRange}
          />
        </div>
      )}

      {loading ? (
        <>
          <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
            {[0, 1, 2, 3].map((idx) => (
              <Col xs={24} sm={12} lg={6} key={idx}>
                <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                  <Skeleton active paragraph={{ rows: 2 }} />
                </Card>
              </Col>
            ))}
          </Row>
          <Row gutter={[16, 16]}>
            <Col xs={24} lg={14}>
              <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                <Skeleton active paragraph={{ rows: 6 }} />
              </Card>
            </Col>
            <Col xs={24} lg={10}>
              <Card style={flatCardStyle} styles={{ body: { padding: 20 } }}>
                <Skeleton active paragraph={{ rows: 6 }} />
              </Card>
            </Col>
          </Row>
        </>
      ) : (
        <>
          {/* Hàng 1: 4 KPI Cards phẳng */}
          <Row gutter={[16, 16]} style={{ marginBottom: 16 }}>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Tổng CV đã nhận"
                value={qm.totalApplications}
                subtitle={`${qm.newApplications} CV mới chưa đọc · +${qm.applicationsToday} hôm nay`}
                icon={<TeamOutlined />}
                accent="primary"
                index={0}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Tin đang tuyển"
                value={qm.activeJobs ?? 0}
                subtitle={`Tổng ${qm.totalJobs} · ${qm.pendingJobs ?? 0} chờ duyệt · ${qm.closedJobs ?? 0} đã đóng`}
                icon={<FileTextOutlined />}
                accent="success"
                index={1}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Điểm phù hợp TB"
                value={`${Number(qm.averageFitScore || 0).toFixed(1)}/100`}
                subtitle={`Tỷ lệ ứng tuyển ${Number(qm.applicationRate || 0).toFixed(1)}%`}
                icon={<RiseOutlined />}
                accent="info"
                index={2}
              />
            </Col>
            <Col xs={24} sm={12} lg={6}>
              <StatCard
                title="Thời gian tới PV TB"
                value={`${Number(qm.avgTimeToHireDays || 0).toFixed(1)} ngày`}
                subtitle={`${qm.totalViews ?? 0} lượt xem · ${qm.statusChangesToday} đổi trạng thái hôm nay`}
                icon={<ClockCircleOutlined />}
                accent="warning"
                index={3}
              />
            </Col>
          </Row>

          {/* Mini metric strip */}
          <Card style={{ marginBottom: 20, ...flatCardStyle }} styles={{ body: { padding: "12px 20px" } }}>
            <Row gutter={[16, 12]} align="middle">
              <Col xs={12} sm={6}>
                <Space size={8}>
                  <UserAddOutlined style={{ color: appTheme.colors.primary }} />
                  <Text type="secondary" style={{ fontSize: 13 }}>CV hôm nay:</Text>
                  <Text strong className="tabular-nums">{qm.applicationsToday}</Text>
                </Space>
              </Col>
              <Col xs={12} sm={6}>
                <Space size={8}>
                  <RiseOutlined style={{ color: appTheme.colors.success }} />
                  <Text type="secondary" style={{ fontSize: 13 }}>Đổi trạng thái:</Text>
                  <Text strong className="tabular-nums">{qm.statusChangesToday}</Text>
                </Space>
              </Col>
              <Col xs={12} sm={6}>
                <Space size={8}>
                  <EyeOutlined style={{ color: appTheme.colors.info }} />
                  <Text type="secondary" style={{ fontSize: 13 }}>Lượt xem tin:</Text>
                  <Text strong className="tabular-nums">{qm.totalViews ?? 0}</Text>
                </Space>
              </Col>
              <Col xs={12} sm={6}>
                <Space size={8}>
                  <FileTextOutlined style={{ color: appTheme.colors.error }} />
                  <Text type="secondary" style={{ fontSize: 13 }}>Tin bị từ chối:</Text>
                  <Text strong className="tabular-nums">{qm.rejectedJobs ?? 0}</Text>
                </Space>
              </Col>
            </Row>
          </Card>

          <RecruitmentPipelineFunnel funnel={(stats as any).funnel} />

          {/* Application Trend & Upcoming Interviews Row */}
          <Row gutter={[16, 16]} style={{ marginBottom: 20 }}>
            <Col xs={24} lg={14}>
              <ApplicationTrendChart trendData={(stats as any).applicationTrend || []} />
            </Col>
            <Col xs={24} lg={10}>
              <UpcomingInterviewsWidget interviews={(stats as any).upcomingInterviews || []} />
            </Col>
          </Row>

          <Row gutter={[16, 16]}>
            <Col xs={24} lg={12}>
              <Card title="Top năng lực nổi bật trong tập ứng viên" style={flatCardStyle}>
                <SkillHorizontalBarChart topSkillData={getTopSkillData()} />
              </Card>
            </Col>

            <Col xs={24} lg={12}>
              <Card title="Phân bố điểm phù hợp của ứng viên" style={flatCardStyle}>
                <FitScoreDistributionChart
                  distributionData={stats.fitScoreDistribution || []}
                  getFitScoreColumnColor={getFitScoreColumnColor}
                />
              </Card>
            </Col>
          </Row>

          <Row gutter={[16, 16]} style={{ marginTop: 20 }}>
            <Col xs={24} lg={10}>
              <Card
                title="Top 5 Ứng viên tiềm năng nhất"
                style={{ height: 400, ...flatCardStyle }}
                styles={{ body: { padding: "12px 14px", height: 344, overflow: "hidden" } }}
              >
                <TopCandidateLeaderboard
                  topCandidates={stats.topCandidates || []}
                  getFitScoreColor={getFitScoreColor}
                  truncateText={truncateText}
                />
              </Card>
            </Col>

            <Col xs={24} lg={14}>
              <AutoSliderAnalytics
                carouselRef={carouselRef}
                carouselTitles={carouselTitles}
                activeSlide={activeSlide}
                isAutoSlide={isAutoSlide}
                handleCarouselPrevious={handleCarouselPrevious}
                handleCarouselNext={handleCarouselNext}
                handleCarouselDotClick={handleCarouselDotClick}
                handleCarouselAfterChange={handleCarouselAfterChange}
                experienceData={getExperienceData()}
                degreeData={stats.degreeData || []}
                universityData={getUniversityCarouselData()}
              />
            </Col>
          </Row>
        </>
      )}
    </PageContainer>
  );
}
