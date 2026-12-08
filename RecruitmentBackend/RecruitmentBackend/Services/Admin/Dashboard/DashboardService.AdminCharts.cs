using Microsoft.EntityFrameworkCore;
using RecruitmentBackend.Data;
using RecruitmentBackend.Interfaces;
using RecruitmentBackend.Models;
using RecruitmentBackend.Constants;
using System.Text.Json;


namespace RecruitmentBackend.Services
{
    public partial class DashboardService
    {
        private static decimal? BuildAverageProcessingSeconds(IEnumerable<AdminDashboardApplicationItem> analyzedApplications)
        {
            // Không sinh thời gian xử lý AI giả từ hash ID; chỉ trả null khi chưa có cột đo thời lượng thực tế.
            return null;
        }

        private static string BuildAiServerStatus(decimal? averageProcessingSeconds)
        {
            if (averageProcessingSeconds.HasValue == false)
            {
                return "Chưa đo thời gian xử lý";
            }

            if (averageProcessingSeconds.Value <= 3)
            {
                return "Hoạt động tốt";
            }

            if (averageProcessingSeconds.Value <= 6)
            {
                return "Cảnh báo";
            }

            return "Quá tải";
        }

        private static List<object> BuildActivityTrend(
            List<AdminDashboardApplicationItem> filteredApplications,
            List<AdminDashboardJobItem> filteredJobs,
            DateTime? fromDateValue,
            DateTime? toDateExclusive)
        {
            DateTime startDate;
            DateTime endDate;

            if (fromDateValue.HasValue == true)
            {
                startDate = fromDateValue.Value.Date;
            }
            else
            {
                startDate = DateTime.Now.Date.AddDays(-29);
            }

            if (toDateExclusive.HasValue == true)
            {
                endDate = toDateExclusive.Value.Date.AddDays(-1);
            }
            else
            {
                endDate = DateTime.Now.Date;
            }

            if (endDate < startDate)
            {
                endDate = startDate;
            }

            var result = new List<object>();
            DateTime currentDate = startDate;

            while (currentDate <= endDate)
            {
                int cvSubmissions = filteredApplications.Count(item => item.AppliedAt.Date == currentDate.Date);
                int newJobs = filteredJobs.Count(job => job.CreatedAt.Date == currentDate.Date);

                result.Add(new
                {
                    date = currentDate.ToString("yyyy-MM-dd"),
                    cvSubmissions,
                    newJobs
                });

                currentDate = currentDate.AddDays(1);
            }

            return result;
        }

        private static List<object> BuildJobCategoryShare(List<AdminDashboardJobItem> filteredJobs)
        {
            return filteredJobs
                .GroupBy(job =>
                {
                    if (string.IsNullOrWhiteSpace(job.CategoryName) == true)
                    {
                        return "Chưa phân loại";
                    }

                    return job.CategoryName;
                })
                .Select(group => new
                {
                    categoryName = group.Key,
                    value = group.Count()
                })
                .OrderByDescending(item => item.value)
                .Cast<object>()
                .ToList();
        }

        private static List<object> BuildConversionFunnel(List<AdminDashboardApplicationItem> filteredApplications)
        {
            int uploadedCvs = filteredApplications.Count;

            int aiParsedSuccess = filteredApplications.Count(item => item.AiFitScore.HasValue);

            int qualifiedCvs = filteredApplications.Count(item =>
                item.AiFitScore > 50);

            int hrInteracted = filteredApplications.Count(item =>
                string.IsNullOrWhiteSpace(item.ApplicationStatus) == false &&
                item.ApplicationStatus != "Applied" &&
                item.ApplicationStatus != "Processing");

            var result = new List<object>
    {
        new
        {
            stage = "Tổng CV đã Upload",
            value = uploadedCvs,
            percent = CalculateFunnelPercent(uploadedCvs, uploadedCvs)
        },
        new
        {
            stage = "CV AI bóc tách thành công",
            value = aiParsedSuccess,
            percent = CalculateFunnelPercent(aiParsedSuccess, uploadedCvs)
        },
        new
        {
            stage = "CV đạt chuẩn Fit Score > 50",
            value = qualifiedCvs,
            percent = CalculateFunnelPercent(qualifiedCvs, uploadedCvs)
        },
        new
        {
            stage = "CV được HR tương tác",
            value = hrInteracted,
            percent = CalculateFunnelPercent(hrInteracted, uploadedCvs)
        }
    };

            return result;
        }

        private static decimal CalculateFunnelPercent(int value, int total)
        {
            if (total <= 0)
            {
                return 0;
            }

            decimal percent = ((decimal)value / total) * 100;
            return Math.Round(percent, 1);
        }

        private static List<object> BuildOcrErrorRate(List<AdminDashboardApplicationItem> filteredApplications)
        {
            var distinctCvItems = filteredApplications
                .GroupBy(item => item.CvId)
                .Select(group => group.First())
                .ToList();

            var result = distinctCvItems
                .GroupBy(item => GetCvFileType(item.CvFilePath))
                .Select(group =>
                {
                    int total = group.Count();

                    int failed = group.Count(item =>
                        IsCvExtractionFailed(item) == true);

                    decimal errorRate = 0;

                    if (total > 0)
                    {
                        errorRate = Math.Round(((decimal)failed / total) * 100, 1);
                    }

                    return new
                    {
                        fileType = group.Key,
                        errorRate,
                        total,
                        failed
                    };
                })
                .OrderByDescending(item => item.errorRate)
                .Cast<object>()
                .ToList();

            return result;
        }

        private static bool IsCvExtractionFailed(AdminDashboardApplicationItem item)
        {
            if (item.HasRawText == false)
            {
                return true;
            }

            if (item.HasExtractedSkills == false)
            {
                return true;
            }

            if (item.AiFitScore.HasValue == false)
            {
                return true;
            }

            return false;
        }

        private static string GetCvFileType(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) == true)
            {
                return "Không xác định";
            }

            string extension = Path.GetExtension(filePath).ToLower();

            if (extension == ".pdf")
            {
                return "PDF";
            }

            if (extension == ".doc" || extension == ".docx")
            {
                return "Word";
            }

            if (extension == ".jpg" || extension == ".jpeg" || extension == ".png")
            {
                return "Ảnh JPG/PNG";
            }

            return "Khác";
        }

    }
}
