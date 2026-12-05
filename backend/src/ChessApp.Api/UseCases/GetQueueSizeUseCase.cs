using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.UseCases.Interfaces;

namespace ChessApp.Api.UseCases;

public sealed class GetQueueSizeUseCase : IGetQueueSizeUseCase
{
    private readonly IQueueGateway _queue;

    public GetQueueSizeUseCase(IQueueGateway queue)
    {
        _queue = queue;
    }

    public Task<int> ExecuteAsync() => _queue.CountAsync();
}
