double _num(Object? v) => (v as num?)?.toDouble() ?? 0;
int? _count(Object? v) => (v as num?)?.toInt();

/// GET /statistics/summary
class MonthSummary {
  final String month; // "2026-11"
  final String currency;
  final double income;
  final double expenses;
  final double result;

  const MonthSummary({
    required this.month,
    required this.currency,
    required this.income,
    required this.expenses,
    required this.result,
  });

  factory MonthSummary.fromJson(Map<String, dynamic> j) => MonthSummary(
    month: j['month'] as String,
    currency: j['currency'] as String,
    income: _num(j['income']),
    expenses: _num(j['expenses']),
    result: _num(j['result']),
  );
}

class SubcategoryAmount {
  final String name;
  final double total;
  final int? transactions;
  const SubcategoryAmount({
    required this.name,
    required this.total,
    this.transactions,
  });

  factory SubcategoryAmount.fromJson(Map<String, dynamic> j) =>
      SubcategoryAmount(
        name: j['name'] as String,
        total: _num(j['total']),
        transactions: _count(j['transactions']),
      );
}

class CategoryAmount {
  final int? categoryId;
  final String name;
  final String? icon; // an emoji
  final double total;

  /// Null until the backend sends the counts.
  final int? transactions;
  final List<SubcategoryAmount> subcategories;

  const CategoryAmount({
    required this.categoryId,
    required this.name,
    required this.icon,
    required this.total,
    required this.transactions,
    required this.subcategories,
  });

  factory CategoryAmount.fromJson(Map<String, dynamic> j) => CategoryAmount(
    categoryId: (j['categoryId'] as num?)?.toInt(),
    name: j['name'] as String,
    icon: j['icon'] as String?,
    total: _num(j['total']),
    transactions: _count(j['transactions']),
    subcategories: [
      for (final s in (j['subcategories'] as List<dynamic>? ?? const []))
        SubcategoryAmount.fromJson(s as Map<String, dynamic>),
    ],
  );
}

/// GET /statistics/spending and GET /statistics/income share this shape.
class CategoryBreakdown {
  final String currency;
  final double total;
  final int? transactions;
  final List<CategoryAmount> categories;

  const CategoryBreakdown({
    required this.currency,
    required this.total,
    required this.transactions,
    required this.categories,
  });

  factory CategoryBreakdown.fromJson(Map<String, dynamic> j) =>
      CategoryBreakdown(
        currency: j['currency'] as String,
        total: _num(j['total']),
        transactions: _count(j['transactions']),
        categories: [
          for (final c in (j['categories'] as List<dynamic>? ?? const []))
            CategoryAmount.fromJson(c as Map<String, dynamic>),
        ],
      );
}

class YearMonth {
  final String month; // "2026-11"
  final double income;
  final double expenses;
  final double result;
  const YearMonth({
    required this.month,
    required this.income,
    required this.expenses,
    required this.result,
  });

  factory YearMonth.fromJson(Map<String, dynamic> j) => YearMonth(
    month: j['month'] as String,
    income: _num(j['income']),
    expenses: _num(j['expenses']),
    result: _num(j['result']),
  );
}

class BestMonth {
  final String month;
  final double result;
  const BestMonth({required this.month, required this.result});

  factory BestMonth.fromJson(Map<String, dynamic> j) =>
      BestMonth(month: j['month'] as String, result: _num(j['result']));
}

/// GET /statistics/year
class YearOverview {
  final int year;
  final String currency;
  final List<YearMonth> months;
  final double totalIncome;
  final double totalExpenses;
  final double net;
  final int positiveMonths;
  final int countedMonths;
  final BestMonth? bestMonth;
  final double averageMonthlySpending;

  const YearOverview({
    required this.year,
    required this.currency,
    required this.months,
    required this.totalIncome,
    required this.totalExpenses,
    required this.net,
    required this.positiveMonths,
    required this.countedMonths,
    required this.bestMonth,
    required this.averageMonthlySpending,
  });

  factory YearOverview.fromJson(Map<String, dynamic> j) => YearOverview(
    year: (j['year'] as num).toInt(),
    currency: j['currency'] as String,
    months: [
      for (final m in (j['months'] as List<dynamic>? ?? const []))
        YearMonth.fromJson(m as Map<String, dynamic>),
    ],
    totalIncome: _num(j['totalIncome']),
    totalExpenses: _num(j['totalExpenses']),
    net: _num(j['net']),
    positiveMonths: (j['positiveMonths'] as num?)?.toInt() ?? 0,
    countedMonths: (j['countedMonths'] as num?)?.toInt() ?? 0,
    bestMonth: j['bestMonth'] == null
        ? null
        : BestMonth.fromJson(j['bestMonth'] as Map<String, dynamic>),
    averageMonthlySpending: _num(j['averageMonthlySpending']),
  );
}
