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
        private static string? NormalizeCategoryId(string? categoryId)
        {
            if (string.IsNullOrWhiteSpace(categoryId) == true)
            {
                return null;
            }

            if (categoryId == "all")
            {
                return null;
            }

            return categoryId;
        }

        private static string? NormalizeFilterId(string? value)
        {
            return string.IsNullOrWhiteSpace(value) || value == "all" ? null : value;
        }

        private static bool IsDashboardJobMatched(
            AdminDashboardJobItem item,
            ISet<string>? categoryIds,
            string? positionId,
            string? jobLevelId,
            string? branchId,
            string? jobId)
        {
            return IsCategoryMatched(item.CategoryId, categoryIds)
                && IsFilterMatched(item.PositionId, positionId)
                && IsFilterMatched(item.JobLevelId, jobLevelId)
                && IsFilterMatched(item.BranchId, branchId)
                && IsFilterMatched(item.JobId, jobId);
        }

        private static bool IsDashboardApplicationMatched(
            AdminDashboardApplicationItem item,
            ISet<string>? categoryIds,
            string? positionId,
            string? jobLevelId,
            string? branchId,
            string? jobId)
        {
            return IsCategoryMatched(item.CategoryId, categoryIds)
                && IsFilterMatched(item.PositionId, positionId)
                && IsFilterMatched(item.JobLevelId, jobLevelId)
                && IsFilterMatched(item.BranchId, branchId)
                && IsFilterMatched(item.JobId, jobId);
        }

        private static bool IsFilterMatched(string? actual, string? expected)
        {
            return string.IsNullOrWhiteSpace(expected) || string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCategoryMatched(string? itemCategoryId, string? selectedCategoryId)
        {
            if (string.IsNullOrWhiteSpace(selectedCategoryId) == true)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(itemCategoryId) == true)
            {
                return false;
            }

            return itemCategoryId == selectedCategoryId;
        }

        private static bool IsCategoryMatched(string? itemCategoryId, ISet<string>? selectedCategoryIds)
        {
            return selectedCategoryIds == null
                || (!string.IsNullOrWhiteSpace(itemCategoryId) && selectedCategoryIds.Contains(itemCategoryId));
        }

        private static bool IsDateInRange(DateTime dateValue, DateTime? fromDateValue, DateTime? toDateExclusive)
        {
            if (fromDateValue.HasValue == true && dateValue < fromDateValue.Value)
            {
                return false;
            }

            if (toDateExclusive.HasValue == true && dateValue >= toDateExclusive.Value)
            {
                return false;
            }

            return true;
        }

    }
}
