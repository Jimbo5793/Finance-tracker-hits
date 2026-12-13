using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IRecurringOperationService
{
    Task<ServiceResult<RecurringOperationDto>> CreateAsync(
        int userId, CreateRecurringOperationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<RecurringOperationDto>> GetAllAsync(int userId, CancellationToken ct = default);
    Task<ServiceResult<RecurringOperationDto>> SetActiveAsync(
        int userId, int id, SetRecurringActiveRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(int userId, int id, CancellationToken ct = default);
}