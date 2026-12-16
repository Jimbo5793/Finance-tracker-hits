double? _d(Object? v) => (v as num?)?.toDouble();

class PlanExpense {
  final int categoryId;
  final String name;
  final String icon;
  final double? planned;
  final double? spent;
  final double? left;
  final double? over;

  const PlanExpense({
    required this.categoryId,
    required this.name,
    required this.icon,
    this.planned,
    this.spent,
    this.left,
    this.over,
  });

  factory PlanExpense.fromJson(Map<String, dynamic> json) => PlanExpense(
    categoryId: (json['categoryId'] as num).toInt(),
    name: json['name'] as String,
    icon: json['icon'] as String,
    planned: _d(json['planned']),
    spent: _d(json['spent']),
    left: _d(json['left']),
    over: _d(json['over']),
  );
}

class PlanIncome {
  final int categoryId;
  final String name;
  final String icon;
  final double? expected;
  final double? received;

  const PlanIncome({
    required this.categoryId,
    required this.name,
    required this.icon,
    this.expected,
    this.received,
  });

  factory PlanIncome.fromJson(Map<String, dynamic> json) => PlanIncome(
    categoryId: (json['categoryId'] as num).toInt(),
    name: json['name'] as String,
    icon: json['icon'] as String,
    expected: _d(json['expected']),
    received: _d(json['received']),
  );
}

/// The plan of one month (GET /plans/{month}), always in the main currency.
/// Every category of the user is listed; [planned] / [expected] are null when not set.
class Plan {
  final String month; // "yyyy-MM"
  final String currency;
  final bool closed;
  final bool hasPlan;
  final List<PlanExpense> expenses;
  final List<PlanIncome> income;
  final double expectedIncome;
  final double? savingsTarget;
  final double availableToSpend;
  final double plannedSpending;
  final String? warning;
  final double? spent;
  final double? received;
  final double? result;
  final String? notice;
  final bool confirmed;

  const Plan({
    required this.month,
    required this.currency,
    required this.closed,
    required this.hasPlan,
    required this.expenses,
    required this.income,
    required this.expectedIncome,
    this.savingsTarget,
    required this.availableToSpend,
    required this.plannedSpending,
    this.warning,
    this.spent,
    this.received,
    this.result,
    this.notice,
    required this.confirmed,
  });

  factory Plan.fromJson(Map<String, dynamic> json) => Plan(
    month: json['month'] as String,
    currency: json['currency'] as String,
    closed: (json['closed'] as bool?) ?? false,
    hasPlan: (json['hasPlan'] as bool?) ?? false,
    expenses: [
      for (final e in (json['expenses'] as List<dynamic>? ?? const []))
        PlanExpense.fromJson(e as Map<String, dynamic>),
    ],
    income: [
      for (final e in (json['income'] as List<dynamic>? ?? const []))
        PlanIncome.fromJson(e as Map<String, dynamic>),
    ],
    expectedIncome: _d(json['expectedIncome']) ?? 0,
    savingsTarget: _d(json['savingsTarget']),
    availableToSpend: _d(json['availableToSpend']) ?? 0,
    plannedSpending: _d(json['plannedSpending']) ?? 0,
    warning: json['warning'] as String?,
    spent: _d(json['spent']),
    received: _d(json['received']),
    result: _d(json['result']),
    notice: json['notice'] as String?,
    confirmed: (json['confirmed'] as bool?) ?? false,
  );
}

/// One entry of GET /plans (only the months that have a plan).
class PlanListItem {
  final String month;
  const PlanListItem(this.month);
  factory PlanListItem.fromJson(Map<String, dynamic> json) =>
      PlanListItem(json['month'] as String);
}
