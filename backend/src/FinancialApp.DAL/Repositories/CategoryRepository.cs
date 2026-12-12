using System.Text.Json;
using FinancialApp.DB;
using FinancialApp.DB.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinancialApp.DAL.Repositories;

public class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> GetByUserAsync(int userId, string? kind, CancellationToken ct = default) =>
        await db.Categories.AsNoTracking()
            .Include(c => c.Subcategories.OrderBy(s => s.Name)) // citext, so "apple" comes before "Banana"
            .Where(c => c.UserId == userId && (kind == null || c.Kind == kind))
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);

    public Task<Category?> GetForUserAsync(int categoryId, int userId, CancellationToken ct = default) =>
        db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, ct);

    public Task<Subcategory?> GetSubcategoryForUserAsync(int subcategoryId, int userId, CancellationToken ct = default) =>
        db.Subcategories.AsNoTracking()
            .Include(s => s.Parent)
            .FirstOrDefaultAsync(s => s.Id == subcategoryId && s.Parent!.UserId == userId, ct);

    // name is citext, so these comparisons are case-insensitive in the database
    public Task<bool> NameExistsAsync(int userId, string kind, string name, CancellationToken ct = default) =>
        db.Categories.AnyAsync(c => c.UserId == userId && c.Kind == kind && c.Name == name, ct);

    public Task<bool> SubcategoryNameExistsAsync(int parentId, string name, CancellationToken ct = default) =>
        db.Subcategories.AnyAsync(s => s.ParentId == parentId && s.Name == name, ct);

    public async Task CreateWithAuditAsync(Category category, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // A new category goes to the end of the user's list.
        category.SortOrder = (await db.Categories.Where(c => c.UserId == category.UserId).MaxAsync(c => (int?)c.SortOrder, ct) ?? 0) + 1;
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: "ux_categories_user_kind_name"
                                          })
        {
            throw new CategoryNameTakenException(category.Name, category.Kind, e);
        }

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = category.UserId,
            Action = AuditActions.CategoryCreated,
            EntityType = "category",
            EntityId = category.Id,
            Data = JsonSerializer.Serialize(new
            {
                category.Name,
                category.Icon,
                category.Kind,
            }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task UpdateWithAuditAsync(Category old, string name, string icon, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var row = await db.Categories.SingleAsync(c => c.Id == old.Id, ct);
        row.Name = name;
        row.Icon = icon;

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = old.UserId,
            Action = AuditActions.CategoryUpdated,
            EntityType = "category",
            EntityId = old.Id,
            Data = JsonSerializer.Serialize(new
            {
                Old = new { old.Name, old.Icon },
                New = new { Name = name, Icon = icon },
            }, JsonSerializerOptions.Web),
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: "ux_categories_user_kind_name"
                                          })
        {
            throw new CategoryNameTakenException(name, old.Kind, e);
        }

        await tx.CommitAsync(ct);
    }

    public async Task ReorderWithAuditAsync(int userId, IReadOnlyList<int> categoryIds, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var rows = await db.Categories.Where(c => c.UserId == userId && categoryIds.Contains(c.Id)).ToListAsync(ct);
        // The listed categories take the places they already have, in the sent order; the others keep theirs.
        var places = rows.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).Select(c => c.SortOrder).ToList();
        var byId = rows.ToDictionary(c => c.Id);
        for (var i = 0; i < categoryIds.Count; i++)
            byId[categoryIds[i]].SortOrder = places[i];

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.CategoriesReordered,
            EntityType = "category",
            EntityId = categoryIds[0],
            Data = JsonSerializer.Serialize(new { CategoryIds = categoryIds }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }

    public async Task<(int Operations, int Subcategories)> CountUsesAsync(int categoryId, CancellationToken ct = default) =>
        (await db.Operations.CountAsync(o => o.CategoryId == categoryId, ct),
         await db.Subcategories.CountAsync(s => s.ParentId == categoryId, ct));

    public async Task<bool> DeleteWithAuditAsync(Category category, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Locks the category row, so nothing can start using it between the check and the delete.
        var locked = await db.Categories.FromSqlInterpolated($"SELECT * FROM categories WHERE id = {category.Id} FOR UPDATE")
            .AsNoTracking().AnyAsync(ct);
        if (!locked || await CountUsesAsync(category.Id, ct) != (0, 0))
            return false;

        // Its plan items go with it (ON DELETE CASCADE).
        await db.Categories.Where(c => c.Id == category.Id).ExecuteDeleteAsync(ct);
        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = category.UserId,
            Action = AuditActions.CategoryDeleted,
            EntityType = "category",
            EntityId = category.Id,
            Data = JsonSerializer.Serialize(new { category.Name, category.Icon, category.Kind }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    public async Task CreateSubcategoryWithAuditAsync(Subcategory subcategory, int userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Subcategories.Add(subcategory);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
                                          {
                                              SqlState: PostgresErrorCodes.UniqueViolation,
                                              ConstraintName: "ux_subcategories_parent_name"
                                          })
        {
            throw new SubcategoryNameTakenException(subcategory.Name, e);
        }

        db.AuditLog.Add(new AuditLogEntry
        {
            UserId = userId,
            Action = AuditActions.SubcategoryCreated,
            EntityType = "subcategory",
            EntityId = subcategory.Id,
            Data = JsonSerializer.Serialize(new
            {
                subcategory.Name,
                subcategory.ParentId,
                Mandatory = subcategory.IsMandatory,
            }, JsonSerializerOptions.Web),
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
    }
}