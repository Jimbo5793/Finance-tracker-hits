import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/plan_repository.dart';
import '../data/recurring_repository.dart';
import '../models/plan.dart';
import '../models/recurring_operation.dart';
import '../utils/money.dart';
import '../utils/plan_math.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/primary_button.dart';
import '../widgets/state_panel.dart';
import '../widgets/stats_common.dart';
import 'add_plan_category_dialog.dart';

enum _Status { loading, error, ready }

class _Past {
  final String month;
  final Plan plan;
  const _Past(this.month, this.plan);
}

class MonthlyPlanTab extends StatefulWidget {
  final PlanRepository plans;
  final RecurringRepository recurring;

  /// The Monthly plan / Plan vs actual / Recurring switcher, drawn by the page.
  final Widget tabStrip;

  /// True right after the wizard saved a plan.
  final bool justSaved;

  const MonthlyPlanTab({
    super.key,
    required this.plans,
    required this.recurring,
    required this.tabStrip,
    this.justSaved = false,
  });

  @override
  State<MonthlyPlanTab> createState() => _MonthlyPlanTabState();
}

class _MonthlyPlanTabState extends State<MonthlyPlanTab> {
  // The backend counts months in UTC.
  late final DateTime _today;
  late final String _month;

  _Status _status = _Status.loading;
  String? _message;
  Plan? _plan;
  Plan? _prev;
  List<RecurringOperation> _recurring = const [];
  List<_Past> _past = const [];

  bool _savedBanner = false;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _today = DateTime(now.year, now.month, now.day);
    _month = DateFormat('yyyy-MM').format(_today);
    if (widget.justSaved) {
      _savedBanner = true;
      _timer = Timer(const Duration(seconds: 8), () {
        if (mounted) setState(() => _savedBanner = false);
      });
    }
    _load();
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  DateTime get _first => DateTime(_today.year, _today.month);
  String get _monthName => DateFormat('MMMM').format(_first);
  String get _monthYear => DateFormat('MMMM yyyy').format(_first);
  int get _lastDay => DateTime(_today.year, _today.month + 1, 0).day;
  DateTime get _prevFirst => DateTime(_today.year, _today.month - 1);
  String get _prevName => DateFormat('MMMM').format(_prevFirst);
  String get _prevMonth => DateFormat('yyyy-MM').format(_prevFirst);

  Future<T> _soft<T>(Future<T> f, T fallback) async {
    try {
      return await f;
    } catch (_) {
      return fallback;
    }
  }

  Future<void> _load() async {
    setState(() {
      _status = _Status.loading;
      _message = null;
    });
    try {
      final plan = await widget.plans.getPlan(_month);
      Plan? prev;
      var recurring = const <RecurringOperation>[];
      var past = const <_Past>[];
      if (plan.hasPlan) {
        recurring = await _soft<List<RecurringOperation>>(
          widget.recurring.getAll(),
          const [],
        );
      } else {
        prev = await _soft<Plan?>(_loadPrev(), null);
        past = await _soft<List<_Past>>(_loadPast(), const []);
      }
      if (!mounted) return;
      setState(() {
        _plan = plan;
        _prev = prev;
        _recurring = recurring;
        _past = past;
        _status = _Status.ready;
      });
    } on PlanLoadException catch (e) {
      if (!mounted) return;
      setState(() {
        _message = e.message;
        _status = _Status.error;
      });
    }
  }

  Future<Plan?> _loadPrev() async {
    final p = await widget.plans.getPlan(_prevMonth);
    return p.hasPlan ? p : null;
  }

  /// The latest months before this one that have a plan. Each one is asked for
  /// separately, because the list does not carry what was spent.
  Future<List<_Past>> _loadPast() async {
    final list = await widget.plans.getPlans();
    final months = [
      for (final p in list)
        if (p.month.compareTo(_month) < 0) p.month,
    ].take(6).toList();
    final plans = await Future.wait([
      for (final m in months) _soft<Plan?>(widget.plans.getPlan(m), null),
    ]);
    return [
      for (var i = 0; i < months.length; i++)
        if (plans[i] != null) _Past(months[i], plans[i]!),
    ];
  }

  Future<void> _addCategory(Plan plan) async {
    final updated = await showAddPlanCategoryDialog(
      context,
      plans: widget.plans,
      plan: plan,
    );
    if (updated != null && mounted) setState(() => _plan = updated);
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    final plan = _status == _Status.ready ? _plan : null;
    final hasPlan = plan != null && plan.hasPlan;
    final range = '${DateFormat('MMM').format(_first)} 1–$_lastDay';
    final subtitle = hasPlan
        ? AppStrings.planSubtitle(_monthName) +
              (_savedBanner ? AppStrings.planSavedJustNow : '')
        : AppStrings.planSubtitleNone;
    final switcherSub = _status != _Status.ready
        ? range
        : (hasPlan
              ? AppStrings.planRangeDay(range, _today.day, _lastDay)
              : AppStrings.planRangeNone(range));

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const SizedBox(height: 16),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    AppStrings.planningsTitle,
                    style: TextStyle(
                      fontSize: 36,
                      fontWeight: FontWeight.w500,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 6),
                  Text(
                    subtitle,
                    style: const TextStyle(
                      fontSize: 15,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
            if (hasPlan && !plan.closed) ...[
              OutlinedButton.icon(
                onPressed: () => context.go('/plannings/plan?mode=edit'),
                icon: const Icon(Icons.edit_outlined, size: 16),
                label: const Text(AppStrings.editPlan),
                style: OutlinedButton.styleFrom(
                  foregroundColor: AppColors.textPrimary,
                  side: const BorderSide(color: AppColors.fieldBorder),
                  minimumSize: const Size(0, 44),
                  padding: const EdgeInsets.symmetric(horizontal: 18),
                  textStyle: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w500,
                  ),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(8),
                  ),
                ),
              ),
              const SizedBox(width: 16),
            ],
            _MonthSwitcher(title: _monthYear, subtitle: switcherSub),
          ],
        ),
        if (_savedBanner && hasPlan) ...[
          const SizedBox(height: 24),
          _SavedBanner(message: AppStrings.planSavedBanner(_monthName)),
        ],
        const SizedBox(height: 28),
        widget.tabStrip,
        const SizedBox(height: 24),
        _body(),
      ],
    );
  }

  Widget _body() {
    switch (_status) {
      case _Status.loading:
        return const Padding(
          padding: EdgeInsets.symmetric(vertical: 72),
          child: Center(
            child: CircularProgressIndicator(
              strokeWidth: 2,
              color: AppColors.textMuted,
            ),
          ),
        );
      case _Status.error:
        return StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.planLoadFailed,
          message: _message ?? AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: _load,
        );
      case _Status.ready:
        final plan = _plan!;
        return plan.hasPlan ? _overview(plan) : _noPlan(plan);
    }
  }

  // ---------- no plan yet ----------

  Widget _noPlan(Plan plan) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: double.infinity,
          padding: const EdgeInsets.symmetric(vertical: 48, horizontal: 24),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: AppColors.border),
          ),
          child: Column(
            children: [
              Container(
                width: 72,
                height: 72,
                decoration: BoxDecoration(
                  color: AppColors.iconTile,
                  borderRadius: BorderRadius.circular(20),
                ),
                child: const Icon(
                  Icons.edit_calendar_outlined,
                  size: 30,
                  color: AppColors.iconTileIcon,
                ),
              ),
              const SizedBox(height: 28),
              Wrap(
                spacing: 12,
                runSpacing: 12,
                alignment: WrapAlignment.center,
                children: [
                  PrimaryButton(
                    label: AppStrings.createPlan(_monthName),
                    icon: Icons.add,
                    onPressed: () => context.go('/plannings/plan?mode=create'),
                  ),
                  if (_prev != null)
                    OutlinedButton.icon(
                      onPressed: () => context.go('/plannings/plan?mode=copy'),
                      icon: const Icon(Icons.refresh, size: 16),
                      label: Text(AppStrings.startFromPrevious(_prevName)),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: AppColors.textPrimary,
                        side: const BorderSide(color: AppColors.fieldBorder),
                        minimumSize: const Size(0, 46),
                        padding: const EdgeInsets.symmetric(horizontal: 20),
                        textStyle: const TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w500,
                        ),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(8),
                        ),
                      ),
                    ),
                ],
              ),
            ],
          ),
        ),
        if (_past.isNotEmpty) ...[const SizedBox(height: 28), _pastPanel()],
      ],
    );
  }

  Widget _pastPanel() {
    return Container(
      width: double.infinity,
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Padding(
            padding: EdgeInsets.all(24),
            child: Text(
              AppStrings.pastPlans,
              style: TextStyle(
                fontSize: 20,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
          ),
          for (final p in _past) ...[
            const Divider(height: 1, color: AppColors.border),
            _pastRow(p),
          ],
        ],
      ),
    );
  }

  Widget _pastRow(_Past p) {
    final plan = p.plan;
    final cur = plan.currency;
    final goal = plan.savingsTarget;
    final saved = plan.result;
    final reached = goal != null && saved != null && saved >= goal;
    final month = DateFormat('MMMM yyyy').format(
      DateTime(
        int.parse(p.month.substring(0, 4)),
        int.parse(p.month.substring(5)),
      ),
    );
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  month,
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  AppStrings.pastSpent(
                    plan.spent == null ? '—' : formatBalance(plan.spent!),
                    formatBalance(plan.plannedSpending),
                  ),
                  style: const TextStyle(
                    fontSize: 13,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ),
          if (saved != null)
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(
                  AppStrings.pastSaved(formatBalance(saved), cur),
                  style: TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w500,
                    color: goal == null
                        ? AppColors.textPrimary
                        : (reached ? AppColors.income : AppColors.expense),
                  ),
                ),
                if (goal != null)
                  Text(
                    AppStrings.pastGoal(formatBalance(goal)),
                    style: const TextStyle(
                      fontSize: 12.5,
                      color: AppColors.textSecondary,
                    ),
                  ),
              ],
            ),
          if (goal != null && saved != null) ...[
            const SizedBox(width: 14),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 5),
              decoration: BoxDecoration(
                color: reached
                    ? AppColors.successBanner
                    : AppColors.errorBannerBackground,
                borderRadius: BorderRadius.circular(999),
              ),
              child: Text(
                reached ? AppStrings.goalReached : AppStrings.goalMissed,
                style: TextStyle(
                  fontSize: 12.5,
                  color: reached ? AppColors.income : AppColors.expense,
                ),
              ),
            ),
          ],
          const SizedBox(width: 18),
          // Opens the month in US36. Nothing happens yet.
          const MouseRegion(
            cursor: SystemMouseCursors.click,
            child: Text(
              '${AppStrings.viewPlan} ›',
              style: TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
    );
  }

  // ---------- the saved plan ----------

  int _pct(double part, double whole) =>
      whole <= 0 ? 0 : (part / whole * 100).round();

  Widget _overview(Plan plan) {
    final cur = plan.currency;
    final planned = plan.expenses.where((e) => e.planned != null).toList();
    final incomeRows = plan.income.where((i) => i.expected != null).toList();

    final plannedTotal = plan.plannedSpending;
    final spentPlanned = r2(planned.fold(0.0, (a, e) => a + (e.spent ?? 0)));
    final leftToSpend = r2(plannedTotal - spentPlanned);
    final received = r2(incomeRows.fold(0.0, (a, i) => a + (i.received ?? 0)));
    final expected = plan.expectedIncome;
    final goal = plan.savingsTarget;

    final daysLeft = _lastDay - _today.day;
    final leftSub = leftToSpend <= 0
        ? AppStrings.planNothingLeft
        : (daysLeft > 0
              ? AppStrings.planPerDay(
                  formatBalance(r2(leftToSpend / daysLeft)),
                  cur,
                  daysLeft,
                )
              : AppStrings.planLastDay);

    final cards = [
      _StatCard(
        icon: Icons.south_west,
        iconColor: AppColors.income,
        iconBg: AppColors.incomeTile,
        label: AppStrings.planExpectedIncomeCard,
        value: formatBalance(expected),
        currency: cur,
        progress: expected > 0 ? received / expected : 0,
        progressColor: AppColors.income,
        sub: AppStrings.planReceivedSoFar(formatBalance(received)),
      ),
      _StatCard(
        icon: Icons.savings_outlined,
        iconColor: AppColors.expense,
        iconBg: AppColors.expenseTile,
        label: AppStrings.sumSavingsGoal.replaceFirst('− ', ''),
        value: goal == null ? '—' : formatBalance(goal),
        currency: goal == null ? '' : cur,
        progress: (goal != null && expected > 0) ? goal / expected : 0,
        progressColor: AppColors.primary,
        sub: goal == null
            ? AppStrings.planNoGoal
            : AppStrings.planPctOfIncome(_pct(goal, expected)),
      ),
      _StatCard(
        icon: Icons.north_east,
        iconColor: AppColors.expense,
        iconBg: AppColors.expenseTile,
        label: AppStrings.planPlannedSpendingCard,
        value: formatBalance(plannedTotal),
        currency: cur,
        progress: plannedTotal > 0 ? spentPlanned / plannedTotal : 0,
        progressColor: AppColors.textMuted,
        sub: AppStrings.planSpentAmount(formatBalance(spentPlanned)),
      ),
      _StatCard(
        icon: Icons.check,
        iconColor: AppColors.income,
        iconBg: AppColors.surface,
        label: AppStrings.planLeftToSpend,
        value: formatBalance(leftToSpend),
        currency: cur,
        sub: leftSub,
        tinted: true,
      ),
    ];

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        LayoutBuilder(
          builder: (context, box) {
            if (box.maxWidth < 1000) {
              return Wrap(
                spacing: 16,
                runSpacing: 16,
                children: [
                  for (final c in cards)
                    SizedBox(width: (box.maxWidth - 16) / 2, child: c),
                ],
              );
            }
            return IntrinsicHeight(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  for (var i = 0; i < cards.length; i++) ...[
                    if (i > 0) const SizedBox(width: 16),
                    Expanded(child: cards[i]),
                  ],
                ],
              ),
            );
          },
        ),
        const SizedBox(height: 24),
        LayoutBuilder(
          builder: (context, box) {
            final spending = _spendingPanel(
              plan,
              planned,
              spentPlanned,
              leftToSpend,
            );
            final side = Column(
              children: [
                _incomePanel(plan, incomeRows, received, expected),
                const SizedBox(height: 24),
                _goalCard(plan),
              ],
            );
            if (box.maxWidth < 1000) {
              return Column(
                children: [spending, const SizedBox(height: 24), side],
              );
            }
            return Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(flex: 62, child: spending),
                const SizedBox(width: 24),
                Expanded(flex: 38, child: side),
              ],
            );
          },
        ),
      ],
    );
  }

  Widget _chip(String icon, String name) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: AppColors.chipBackground,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          EmojiIcon(emoji: icon, size: 14),
          const SizedBox(width: 6),
          Flexible(
            child: Text(
              name,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 13,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _spendingPanel(
    Plan plan,
    List<PlanExpense> rows,
    double spentPlanned,
    double leftToSpend,
  ) {
    const head = TextStyle(
      fontSize: 12,
      fontWeight: FontWeight.w600,
      letterSpacing: 0.8,
      color: AppColors.textSecondary,
    );
    final over = rows.where((e) => (e.over ?? 0) > 0).length;

    Widget cell(int flex, Widget child) => Expanded(flex: flex, child: child);
    Widget num(String text, {Color? color, bool bold = false}) => Text(
      text,
      textAlign: TextAlign.right,
      style: TextStyle(
        fontSize: 15,
        fontWeight: bold ? FontWeight.w600 : FontWeight.w400,
        color: color ?? AppColors.textPrimary,
      ),
    );

    Widget progress(double spent, double planned, {bool isOver = false}) {
      return Row(
        children: [
          Expanded(
            child: _Bar(
              value: planned <= 0 ? 0 : spent / planned,
              color: isOver ? AppColors.expense : AppColors.income,
              height: 6,
            ),
          ),
          SizedBox(
            width: 44,
            child: Text(
              '${_pct(spent, planned)}%',
              textAlign: TextAlign.right,
              style: TextStyle(
                fontSize: 12.5,
                color: isOver ? AppColors.expense : AppColors.textSecondary,
              ),
            ),
          ),
        ],
      );
    }

    return Container(
      width: double.infinity,
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.all(24),
            child: Row(
              children: [
                const Expanded(
                  child: Text(
                    AppStrings.spendingPlan,
                    style: TextStyle(
                      fontSize: 22,
                      fontWeight: FontWeight.w600,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ),
                if (over > 0)
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 12,
                      vertical: 5,
                    ),
                    decoration: BoxDecoration(
                      color: AppColors.draftBackground,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Icon(
                          Icons.warning_amber_rounded,
                          size: 14,
                          color: AppColors.draftText,
                        ),
                        const SizedBox(width: 5),
                        Text(
                          AppStrings.categoriesOver(over),
                          style: const TextStyle(
                            fontSize: 12.5,
                            color: AppColors.draftText,
                          ),
                        ),
                      ],
                    ),
                  ),
              ],
            ),
          ),
          const Divider(height: 1, color: AppColors.border),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 12),
            child: Row(
              children: [
                cell(30, const Text(AppStrings.colCategory, style: head)),
                cell(
                  16,
                  const Text(
                    AppStrings.colPlanned,
                    style: head,
                    textAlign: TextAlign.right,
                  ),
                ),
                cell(
                  16,
                  const Text(
                    AppStrings.colSpent,
                    style: head,
                    textAlign: TextAlign.right,
                  ),
                ),
                cell(
                  24,
                  const Padding(
                    padding: EdgeInsets.only(left: 16),
                    child: Text(AppStrings.colProgress, style: head),
                  ),
                ),
                cell(
                  14,
                  const Text(
                    AppStrings.colLeft,
                    style: head,
                    textAlign: TextAlign.right,
                  ),
                ),
              ],
            ),
          ),
          for (final e in rows) ...[
            const Divider(height: 1, color: AppColors.border),
            Builder(
              builder: (context) {
                final planned = e.planned ?? 0;
                final spent = e.spent ?? 0;
                final isOver = (e.over ?? 0) > 0;
                final diff = r2(planned - spent);
                return Container(
                  color: isOver ? AppColors.overRowBackground : null,
                  padding: const EdgeInsets.symmetric(
                    horizontal: 24,
                    vertical: 12,
                  ),
                  child: Row(
                    children: [
                      cell(
                        30,
                        Align(
                          alignment: Alignment.centerLeft,
                          child: _chip(e.icon, e.name),
                        ),
                      ),
                      cell(16, num(formatBalance(planned))),
                      cell(
                        16,
                        num(
                          formatBalance(spent),
                          color: AppColors.textSecondary,
                        ),
                      ),
                      cell(
                        24,
                        Padding(
                          padding: const EdgeInsets.only(left: 16),
                          child: progress(spent, planned, isOver: isOver),
                        ),
                      ),
                      cell(
                        14,
                        num(
                          formatBalance(diff),
                          bold: true,
                          color: diff < 0 ? AppColors.expense : null,
                        ),
                      ),
                    ],
                  ),
                );
              },
            ),
          ],
          const Divider(height: 1, color: AppColors.border),
          Container(
            color: AppColors.summaryTile,
            padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
            child: Row(
              children: [
                cell(
                  30,
                  const Text(
                    AppStrings.totalPlanned,
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w600,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ),
                cell(16, num(formatBalance(plan.plannedSpending), bold: true)),
                cell(16, num(formatBalance(spentPlanned), bold: true)),
                cell(
                  24,
                  Padding(
                    padding: const EdgeInsets.only(left: 16),
                    child: Align(
                      alignment: Alignment.centerRight,
                      child: Text(
                        '${_pct(spentPlanned, plan.plannedSpending)}%',
                        style: const TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ),
                  ),
                ),
                cell(14, num(formatBalance(leftToSpend), bold: true)),
              ],
            ),
          ),
          if (!plan.closed)
            Align(
              alignment: Alignment.centerLeft,
              child: Padding(
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 6,
                ),
                child: TextButton(
                  onPressed: () => _addCategory(plan),
                  style: TextButton.styleFrom(
                    foregroundColor: AppColors.income,
                  ),
                  child: const Text(AppStrings.addCategoryToPlan),
                ),
              ),
            ),
        ],
      ),
    );
  }

  String? _nextPayment(int categoryId) {
    DateTime? best;
    for (final r in _recurring) {
      if (!r.isIncome || !r.isRunning || r.categoryId != categoryId) continue;
      if (best == null || r.nextRunOn!.isBefore(best)) best = r.nextRunOn;
    }
    return best == null
        ? null
        : AppStrings.nextPayment(DateFormat('d MMM').format(best));
  }

  Widget _incomePanel(
    Plan plan,
    List<PlanIncome> rows,
    double received,
    double expected,
  ) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            AppStrings.planExpectedIncomeCard,
            style: TextStyle(
              fontSize: 22,
              fontWeight: FontWeight.w600,
              color: AppColors.textPrimary,
            ),
          ),
          const SizedBox(height: 2),
          const Text(
            AppStrings.planIncomePanelSub,
            style: TextStyle(fontSize: 13.5, color: AppColors.textSecondary),
          ),
          const SizedBox(height: 18),
          for (final i in rows) ...[
            Row(
              children: [
                Flexible(child: _chip(i.icon, i.name)),
                const Spacer(),
                Text(
                  formatBalance(i.received ?? 0),
                  style: const TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w600,
                    color: AppColors.income,
                  ),
                ),
                Text(
                  ' / ${formatBalance(i.expected ?? 0)}',
                  style: const TextStyle(
                    fontSize: 13.5,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 8),
            _Bar(
              value: (i.expected ?? 0) <= 0
                  ? 0
                  : (i.received ?? 0) / i.expected!,
              color: AppColors.income,
              height: 6,
            ),
            if (_nextPayment(i.categoryId) != null)
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: Text(
                  _nextPayment(i.categoryId)!,
                  style: const TextStyle(
                    fontSize: 12.5,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            const SizedBox(height: 16),
          ],
          const Divider(height: 1, color: AppColors.border),
          const SizedBox(height: 14),
          Row(
            children: [
              const Expanded(
                child: Text(
                  AppStrings.totalExpected,
                  style: TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              Text(
                '${formatBalance(received)} / ${formatBalance(expected)}',
                style: const TextStyle(
                  fontSize: 15,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  /// "On track" unless the month's spending is already above what is available
  /// (income minus the goal), which means the goal is being eaten into.
  Widget _goalCard(Plan plan) {
    final goal = plan.savingsTarget;
    final offTrack = plan.spent != null && plan.spent! > plan.availableToSpend;
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.successBanner,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.successBorder),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  AppStrings.planSavingsLabel,
                  style: TextStyle(
                    fontSize: 20,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              if (goal != null)
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 12,
                    vertical: 4,
                  ),
                  decoration: BoxDecoration(
                    color: offTrack
                        ? AppColors.errorBannerBackground
                        : const Color(0xFFD6EBDD),
                    borderRadius: BorderRadius.circular(999),
                  ),
                  child: Text(
                    offTrack ? AppStrings.goalOffTrack : AppStrings.goalOnTrack,
                    style: TextStyle(
                      fontSize: 12.5,
                      color: offTrack ? AppColors.expense : AppColors.income,
                    ),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 10),
          if (goal == null)
            const Text(
              AppStrings.planNoGoal,
              style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
            )
          else
            Row(
              crossAxisAlignment: CrossAxisAlignment.baseline,
              textBaseline: TextBaseline.alphabetic,
              children: [
                Text(
                  formatBalance(goal),
                  style: const TextStyle(
                    fontSize: 32,
                    fontWeight: FontWeight.w500,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(width: 6),
                Text(
                  plan.currency,
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
        ],
      ),
    );
  }
}

// ======================= small widgets =======================

class _MonthSwitcher extends StatelessWidget {
  final String title;
  final String subtitle;
  const _MonthSwitcher({required this.title, required this.subtitle});

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        // Both arrows come to life with US36. Nothing happens yet.
        StatSquareButton(icon: Icons.chevron_left, onPressed: () {}),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: Column(
            children: [
              Text(
                title,
                style: const TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
              const SizedBox(height: 2),
              Text(
                subtitle,
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.textSecondary,
                ),
              ),
            ],
          ),
        ),
        StatSquareButton(icon: Icons.chevron_right, onPressed: () {}),
      ],
    );
  }
}

class _SavedBanner extends StatelessWidget {
  final String message;
  const _SavedBanner({required this.message});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 16),
      decoration: BoxDecoration(
        color: AppColors.successBanner,
        borderRadius: BorderRadius.circular(8),
      ),
      child: Row(
        children: [
          const Icon(
            Icons.check_circle_outline,
            size: 18,
            color: AppColors.textPrimary,
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              message,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _Bar extends StatelessWidget {
  final double value;
  final Color color;
  final double height;
  const _Bar({required this.value, required this.color, this.height = 6});

  @override
  Widget build(BuildContext context) {
    final v = value.isNaN ? 0.0 : value.clamp(0.0, 1.0);
    return SizedBox(
      height: height,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(height),
        child: Stack(
          children: [
            Container(color: AppColors.planRemaining),
            FractionallySizedBox(
              alignment: Alignment.centerLeft,
              widthFactor: v,
              child: Container(color: color),
            ),
          ],
        ),
      ),
    );
  }
}

class _StatCard extends StatelessWidget {
  final IconData icon;
  final Color iconColor;
  final Color iconBg;
  final String label;
  final String value;
  final String currency;
  final double? progress;
  final Color progressColor;
  final String sub;
  final bool tinted;

  const _StatCard({
    required this.icon,
    required this.iconColor,
    required this.iconBg,
    required this.label,
    required this.value,
    required this.currency,
    this.progress,
    this.progressColor = AppColors.income,
    required this.sub,
    this.tinted = false,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(22),
      decoration: BoxDecoration(
        color: tinted ? AppColors.successBanner : AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(
          color: tinted ? AppColors.successBorder : AppColors.border,
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 28,
                height: 28,
                decoration: BoxDecoration(
                  color: iconBg,
                  borderRadius: BorderRadius.circular(8),
                ),
                child: Icon(icon, size: 15, color: iconColor),
              ),
              const SizedBox(width: 10),
              Flexible(
                child: Text(
                  label,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    fontSize: 13.5,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 14),
          Row(
            crossAxisAlignment: CrossAxisAlignment.baseline,
            textBaseline: TextBaseline.alphabetic,
            children: [
              Flexible(
                child: Text(
                  value,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    fontSize: 30,
                    fontWeight: FontWeight.w500,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              if (currency.isNotEmpty) ...[
                const SizedBox(width: 6),
                Text(
                  currency,
                  style: const TextStyle(
                    fontSize: 13.5,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ],
          ),
          if (progress != null) ...[
            const SizedBox(height: 12),
            _Bar(value: progress!, color: progressColor, height: 6),
          ],
          const SizedBox(height: 12),
          Text(
            sub,
            style: const TextStyle(
              fontSize: 13,
              color: AppColors.textSecondary,
            ),
          ),
        ],
      ),
    );
  }
}
