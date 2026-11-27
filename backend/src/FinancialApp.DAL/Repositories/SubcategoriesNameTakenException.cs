namespace FinancialApp.DAL.Repositories;

public class SubcategoryNameTakenException(string name, Exception inner)
    : Exception($"A subcategory called \"{name}\" already exists in this category.", inner);