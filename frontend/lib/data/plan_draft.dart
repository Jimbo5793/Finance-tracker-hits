import 'package:flutter/material.dart';

import '../core/strings.dart';
import '../models/plan.dart';
import '../models/recurring_operation.dart';
import '../utils/money.dart';
import '../utils/plan_math.dart';

class DraftCategory {
  final int id;
  final String name;
  final String icon;
  final TextEditingController controller = TextEditingController();

  /// False once the user removed it with the ×. It is then left out when saving.
  bool included = true;

  DraftCategory({required this.id, required this.name, required this.icon});
}

/// The plan while the user is still filling it in. Nothing here is on the server.
class PlanDraft extends ChangeNotifier {
  final String month;
  final String currency;
  final List<DraftCategory> income;
  final List<DraftCategory> expenses;
  final TextEditingController savings = TextEditingController();

  /// Running recurring expenses that count in the plan, per category (same currency as the plan).
  final Map<int, List<RecurringOperation>> recurring;

  /// Running recurring incomes that count in the plan, per category (same currency as the plan).
  final Map<int, List<RecurringOperation>> recurringIncome;

  /// True for a new plan. A saved plan keeps its own amounts.
  final bool prefillIncome;

  /// True when the saved plan already had a goal (clearing it needs its own request).
  final bool hadSavingsTarget;

  /// [structure] gives the categories. [seed] (the plan being edited, or the
  /// previous month's plan) gives the starting amounts; without it every
  /// category starts in the plan, empty.
  PlanDraft({
    required Plan structure,
    Plan? seed,
    required this.recurring,
    this.recurringIncome = const {},
    this.prefillIncome = false,
  }) : month = structure.month,
       currency = structure.currency,
       hadSavingsTarget = structure.savingsTarget != null,
       income = [
         for (final c in structure.income)
           DraftCategory(id: c.categoryId, name: c.name, icon: c.icon),
       ],
       expenses = [
         for (final c in structure.expenses)
           DraftCategory(id: c.categoryId, name: c.name, icon: c.icon),
       ] {
    _fill(income, {
      for (final c in seed?.income ?? const <PlanIncome>[])
        if (c.expected != null) c.categoryId: c.expected!,
    }, seed != null);
    _fill(expenses, {
      for (final c in seed?.expenses ?? const <PlanExpense>[])
        if (c.planned != null) c.categoryId: c.planned!,
    }, seed != null);

    if (prefillIncome) {
      for (final c in income) {
        final list = recurringIncome[c.id];
        if (list == null || list.isEmpty) continue;
        if (c.controller.text.trim().isNotEmpty) continue; // copied amounts win
        c.included = true;
        c.controller.text = amountText(
          r2(list.fold(0.0, (a, r) => a + r.amount)),
        );
      }
    }

    final target = seed?.savingsTarget;
    if (target != null) savings.text = amountText(target);

    for (final c in [...income, ...expenses]) {
      c.controller.addListener(notifyListeners);
    }
    savings.addListener(notifyListeners);
  }

  static void _fill(
    List<DraftCategory> list,
    Map<int, double> amounts,
    bool hasSeed,
  ) {
    if (!hasSeed || amounts.isEmpty) return; // everything stays in, empty
    for (final c in list) {
      final v = amounts[c.id];
      c.included = v != null;
      if (v != null) c.controller.text = amountText(v);
    }
  }

  /// For changes that are not a text edit (a category added or removed).
  void refresh() => notifyListeners();

  @override
  void dispose() {
    for (final c in [...income, ...expenses]) {
      c.controller.dispose();
    }
    savings.dispose();
    super.dispose();
  }

  // ---------- numbers ----------

  Iterable<DraftCategory> get incomeRows => income.where((c) => c.included);
  Iterable<DraftCategory> get limitRows => expenses.where((c) => c.included);

  double? _sum(Iterable<DraftCategory> rows) {
    var total = 0.0;
    var any = false;
    for (final c in rows) {
      final v = parseAmount(c.controller.text);
      if (v == null) continue;
      total += v;
      any = true;
    }
    return any ? r2(total) : null;
  }

  double? get expected => _sum(incomeRows);
  double? get savingsAmount => parseAmount(savings.text);
  double? get planned => _sum(limitRows);

  double? get available {
    final e = expected;
    return e == null ? null : r2(e - (savingsAmount ?? 0));
  }

  double? get left {
    final a = available;
    final p = planned;
    return (a == null || p == null) ? null : r2(a - p);
  }

  double get over {
    final l = left;
    return (l != null && l < 0) ? -l : 0;
  }

  bool get hasInput =>
      savings.text.trim().isNotEmpty ||
      [...income, ...expenses].any((c) => c.controller.text.trim().isNotEmpty);

  // ---------- recurring ----------

  List<RecurringOperation> recurringOf(int categoryId) =>
      recurring[categoryId] ?? const [];

  List<RecurringOperation> recurringIncomeOf(int categoryId) =>
      recurringIncome[categoryId] ?? const [];

  double floorOf(int categoryId) =>
      r2(recurringOf(categoryId).fold(0.0, (a, r) => a + r.amount));

  int get recurringCount =>
      recurring.values.fold(0, (a, list) => a + list.length);

  // ---------- errors ----------

  String? incomeError(DraftCategory c) {
    switch (amountState(c.controller.text)) {
      case AmountState.empty:
        return AppStrings.planErrorIncomeEmpty;
      case AmountState.invalid:
        return AppStrings.planErrorNumbers;
      case AmountState.ok:
        return null;
    }
  }

  String? limitError(DraftCategory c) {
    switch (amountState(c.controller.text)) {
      case AmountState.empty:
        return AppStrings.planErrorLimitEmpty;
      case AmountState.invalid:
        return AppStrings.planErrorNumbers;
      case AmountState.ok:
        final floor = floorOf(c.id);
        if (floor > 0 && parseAmount(c.controller.text)! < floor) {
          final list = recurringOf(c.id);
          final what = list.length == 1
              ? 'your recurring ${list.first.title}'
              : 'your recurring payments';
          return AppStrings.planErrorBelowRecurring(
            what,
            formatBalance(floor),
            currency,
          );
        }
        return null;
    }
  }

  /// Only when something is typed: an empty goal means "no goal".
  String? get savingsError {
    if (savings.text.trim().isEmpty) return null;
    final v = parseAmount(savings.text);
    if (v == null) return AppStrings.planErrorNumbers;
    if (v > (expected ?? 0)) {
      return AppStrings.planSavingsOverIncome(
        formatBalance(expected ?? 0),
        currency,
      );
    }
    return null;
  }

  // ---------- what gets saved ----------

  Map<int, double> get incomeMap => {
    for (final c in incomeRows) c.id: parseAmount(c.controller.text)!,
  };

  Map<int, double> get limitsMap => {
    for (final c in limitRows) c.id: parseAmount(c.controller.text)!,
  };
}
