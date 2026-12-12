using FinancialApp.DB.Entities;

namespace FinancialApp.DAL.Repositories;

public interface ICategoryRepository
{
    /// <summary>
    /// Main categories of one user in the user's order, with their subcategories sorted by name (case-insensitive).
    /// A null kind means all kinds.
    /// </summary>
    Task<IReadOnlyList<Category>> GetByUserAsync(int userId, string? kind, CancellationToken ct = default);
    
    Task<Category?> GetForUserAsync(int categoryId, int userId, CancellationToken ct = default);
    Task<Subcategory?> GetSubcategoryForUserAsync(int subcategoryId, int userId, CancellationToken ct = default);

    /// <summary>True if the user has a main category of this kind with this name. Case-insensitive.</summary>
    Task<bool> NameExistsAsync(int userId, string kind, string name, CancellationToken ct = default);
    Task<bool> SubcategoryNameExistsAsync(int parentId, string name, CancellationToken ct = default);

    /// <summary>
    /// Saves the category and its audit log entry in one transaction.
    /// Throws <see cref="CategoryNameTakenException"/> if the user already has a category of this kind with this name.
    /// </summary>
    Task CreateWithAuditAsync(Category category, CancellationToken ct = default);
    /// <summary>
    /// Saves the new name and icon with an audit log entry holding the old and the new values, in one transaction.
    /// Throws <see cref="CategoryNameTakenException"/> if the user already has a category of this kind with this name.
    /// </summary>
    Task UpdateWithAuditAsync(Category old, string name, string icon, CancellationToken ct = default);

    /// <summary>
    /// Puts the listed categories (all of them the user's, each once) in this order, in the places they already take
    /// in the list, with an audit log entry, in one transaction. The other categories keep their places.
    /// </summary>
    Task ReorderWithAuditAsync(int userId, IReadOnlyList<int> categoryIds, CancellationToken ct = default);

    /// <summary>How many operations use the category, and how many subcategories it has.</summary>
    Task<(int Operations, int Subcategories)> CountUsesAsync(int categoryId, CancellationToken ct = default);

    /// <summary>
    /// Deletes the category (and with it its planned amounts) and writes an audit log entry, in one transaction, but only
    /// while nothing uses it (checked in the same transaction). False, and nothing changed, when it is used or gone.
    /// </summary>
    Task<bool> DeleteWithAuditAsync(Category category, CancellationToken ct = default);

    Task CreateSubcategoryWithAuditAsync(Subcategory subcategory, int userId, CancellationToken ct = default);
}