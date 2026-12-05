namespace ChessApp.Api.UseCases.Interfaces;

public interface IGetQueueSizeUseCase
{
    Task<int> ExecuteAsync();
}
