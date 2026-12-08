namespace RecruitmentBackend.Constants
{
    public static class ApplicationStatuses
    {
        public const string Applied = "Applied";
        public const string Reviewing = "Reviewing";
        public const string Interview = "Interview";
        public const string Offer = "Offer";
        public const string Rejected = "Rejected";
        public const string Expired = "Expired";
        public const string Withdrawn = "Withdrawn";
        public const string Hired = "Hired";

        public static readonly List<string> AllStatuses = new List<string>
        {
            Applied,
            Reviewing,
            Interview,
            Offer,
            Rejected,
            Expired,
            Withdrawn,
            Hired
        };

        public static readonly List<string> ActiveStatuses = new List<string>
        {
            Applied,
            Reviewing,
            Interview,
            Offer
        };

        private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
        {
            [Applied] = new(StringComparer.OrdinalIgnoreCase) { Reviewing, Interview, Offer, Hired, Rejected, Expired, Withdrawn },
            [Reviewing] = new(StringComparer.OrdinalIgnoreCase) { Applied, Interview, Offer, Hired, Rejected, Expired, Withdrawn },
            [Interview] = new(StringComparer.OrdinalIgnoreCase) { Reviewing, Offer, Hired, Rejected, Withdrawn },
            [Offer] = new(StringComparer.OrdinalIgnoreCase) { Interview, Hired, Rejected, Withdrawn },
            [Hired] = new(StringComparer.OrdinalIgnoreCase) { Offer },
            [Rejected] = new(StringComparer.OrdinalIgnoreCase) { Reviewing },
            [Expired] = new(StringComparer.OrdinalIgnoreCase) { Reviewing },
            [Withdrawn] = new(StringComparer.OrdinalIgnoreCase)
        };

        public static bool CanTransition(string? fromStatus, string? toStatus)
        {
            if (string.IsNullOrWhiteSpace(toStatus) || !AllStatuses.Contains(toStatus))
                return false;
            if (string.IsNullOrWhiteSpace(fromStatus) || string.Equals(fromStatus, toStatus, StringComparison.OrdinalIgnoreCase))
                return true;
            return AllowedTransitions.TryGetValue(fromStatus, out var targets) && targets.Contains(toStatus);
        }
    }
}