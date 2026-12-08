using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RecruitmentBackend.Background
{
    public sealed record AiEvaluationWorkItem(
        string ApplicationId,
        byte[]? CvFileBytes,
        string FileName,
        string ContentType,
        string? StructuredCvText = null);

    public interface IAiEvaluationQueue
    {
        ValueTask<bool> EnqueueAsync(AiEvaluationWorkItem item, CancellationToken cancellationToken = default);
        IAsyncEnumerable<AiEvaluationWorkItem> ReadAllAsync(CancellationToken cancellationToken);
    }
}
