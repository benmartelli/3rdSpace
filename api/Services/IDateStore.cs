using MessageApi.Models;

namespace MessageApi.Services;

public interface IDateStore
{
    Task<IReadOnlyList<EventDate>> GetAllAsync(CancellationToken cancellationToken);
}
