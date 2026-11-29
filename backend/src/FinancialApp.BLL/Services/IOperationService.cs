using FinancialApp.BLL.Models;

namespace FinancialApp.BLL.Services;

public interface IOperationService
{
    Task<CreateOperationResult> CreateAsync(int userId, CreateOperationRequest request, CancellationToken ct = default);

    /// <summary>
    /// Changes an income or expense of the current month. Same rules as <see cref="CreateAsync"/>; a missing
    /// type or date keeps the operation's own value. Transfers and operations of previous months cannot be edited.
    /// </summary>
    Task<UpdateOperationResult> UpdateAsync(int userId, int id, CreateOperationRequest request, CancellationToken ct = default);

    /// <summary>
    /// Deletes an income, expense or transfer of the current month, with an audit log entry that keeps its values.
    /// Operations of previous months cannot be deleted.
    /// </summary>
    Task<DeleteOperationResult> DeleteAsync(int userId, int id, CancellationToken ct = default);

    /// <summary>One operation of the user, or null if there is none with this id.</summary>
    Task<OperationDto?> GetByIdAsync(int userId, int id, CancellationToken ct = default);

    Task<CreateOperationResult> CreateTransferAsync(int userId, CreateTransferRequest request, CancellationToken ct = default);

    Task<GetOperationsResult> GetAsync(
        int userId, string? walletId, string? type, string? limit, string? offset, CancellationToken ct = default);
}