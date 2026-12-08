using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace RecruitmentBackend.Background
{
    public sealed class AiEvaluationQueue : IAiEvaluationQueue
    {
        private const int DefaultCapacity = 100;
        private static readonly TimeSpan EnqueueTimeout = TimeSpan.FromSeconds(5);

        private readonly Channel<AiEvaluationWorkItem> _channel;
        private readonly ILogger<AiEvaluationQueue> _logger;

        public AiEvaluationQueue(ILogger<AiEvaluationQueue> logger)
        {
            _logger = logger;
            _channel = Channel.CreateBounded<AiEvaluationWorkItem>(new BoundedChannelOptions(DefaultCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = false,
                SingleWriter = false
            });
        }

        public async ValueTask<bool> EnqueueAsync(AiEvaluationWorkItem item, CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(EnqueueTimeout);

            try
            {
                await _channel.Writer.WriteAsync(item, timeoutCts.Token);
                return true;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "Hàng đợi đánh giá AI đang đầy (giới hạn {Capacity}); hồ sơ {ApplicationId} sẽ ở trạng thái chờ phục hồi/thử lại.",
                    DefaultCapacity,
                    item.ApplicationId);
                return false;
            }
        }

        public IAsyncEnumerable<AiEvaluationWorkItem> ReadAllAsync(CancellationToken cancellationToken) =>
            _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
