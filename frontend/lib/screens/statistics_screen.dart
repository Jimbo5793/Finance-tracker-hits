import 'dart:async';

import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/statistics_repository.dart';
import '../models/statistics.dart';
import '../utils/money.dart';
import '../widgets/app_shell.dart';
import '../widgets/category_breakdown_card.dart';
import '../widgets/stats_common.dart';
import '../widgets/year_overview.dart';

/// Statistics: the monthly summary (US19), spending by category (US41), income
/// by category and the year overview. Every section loads on its own.
class StatisticsScreen extends StatefulWidget {
  final StatisticsRepository repository;

  final String? initialMonth;
  const StatisticsScreen({
    super.key,
    required this.repository,
    this.initialMonth,
  });

  @override
  State<StatisticsScreen> createState() => _StatisticsScreenState();
}

class _StatisticsScreenState extends State<StatisticsScreen> {
  late DateTime _month; // first day of the month on screen

  StatLoad<MonthSummary> _summary = const StatLoad.loading();
  StatLoad<CategoryBreakdown> _spending = const StatLoad.loading();
  StatLoad<CategoryBreakdown> _income = const StatLoad.loading();
  StatLoad<YearOverview> _year = const StatLoad.loading();

  /// A slow answer for a month the user already left must not show up.
  int _monthGen = 0;
  int _yearGen = 0;

  @override
  void initState() {
    super.initState();
    final now = DateTime.now();
    final given = widget.initialMonth;
    _month = given != null
        ? DateTime(
            int.parse(given.substring(0, 4)),
            int.parse(given.substring(5)),
          )
        : DateTime(now.year, now.month);
    _loadSummary(markLoading: false);
    _loadSpending(markLoading: false);
    _loadIncome(markLoading: false);
    _loadYear(markLoading: false);
  }

  Future<void> _run<T>(
    bool Function() current,
    Future<T> Function() call,
    void Function(StatLoad<T>) put,
  ) async {
    try {
      final data = await call();
      if (!mounted || !current()) return;
      setState(() => put(StatLoad<T>.ready(data)));
    } on StatisticsException catch (e) {
      if (!mounted || !current()) return;
      setState(() => put(StatLoad<T>.error(e.message)));
    }
  }

  void _loadSummary({bool markLoading = true}) {
    final gen = _monthGen;
    final month = _month;
    if (markLoading) setState(() => _summary = const StatLoad.loading());
    unawaited(
      _run(
        () => gen == _monthGen,
        () => widget.repository.getSummary(month),
        (v) => _summary = v,
      ),
    );
  }

  void _loadSpending({bool markLoading = true}) {
    final gen = _monthGen;
    final month = _month;
    if (markLoading) setState(() => _spending = const StatLoad.loading());
    unawaited(
      _run(
        () => gen == _monthGen,
        () => widget.repository.getSpending(month),
        (v) => _spending = v,
      ),
    );
  }

  void _loadIncome({bool markLoading = true}) {
    final gen = _monthGen;
    final month = _month;
    if (markLoading) setState(() => _income = const StatLoad.loading());
    unawaited(
      _run(
        () => gen == _monthGen,
        () => widget.repository.getIncome(month),
        (v) => _income = v,
      ),
    );
  }

  void _loadYear({bool markLoading = true}) {
    final gen = ++_yearGen;
    final year = _month.year;
    if (markLoading) setState(() => _year = const StatLoad.loading());
    unawaited(
      _run(
        () => gen == _yearGen,
        () => widget.repository.getYear(year),
        (v) => _year = v,
      ),
    );
  }

  void _goTo(DateTime month) {
    final target = DateTime(month.year, month.month);
    if (target == _month) return;
    final yearChanged = target.year != _month.year;
    _monthGen++;
    setState(() => _month = target);
    _loadSummary();
    _loadSpending();
    _loadIncome();
    if (yearChanged) _loadYear();
  }

  void _shift(int delta) => _goTo(DateTime(_month.year, _month.month + delta));

  @override
  Widget build(BuildContext context) {
    return PageBody(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SizedBox(height: 16),
          _Header(
            month: _month,
            onPrevious: () => _shift(-1),
            onNext: () => _shift(1),
          ),
          const SizedBox(height: 32),
          const _SectionTitle(AppStrings.statsMonthlySummary),
          const SizedBox(height: 16),
          _summaryCards(),
          const SizedBox(height: 40),
          const _SectionTitle(AppStrings.statsCategoryBreakdown),
          const SizedBox(height: 16),
          _breakdown(),
          const SizedBox(height: 40),
          YearOverviewSection(
            load: _year,
            selected: _month,
            onRetry: _loadYear,
            onSelect: _goTo,
          ),
        ],
      ),
    );
  }

  Widget _summaryCards() {
    switch (_summary.status) {
      case StatStatus.loading:
        return const StatCard(child: StatLoading());
      case StatStatus.error:
        return StatCard(
          child: StatError(message: _summary.message, onRetry: _loadSummary),
        );
      case StatStatus.ready:
        final s = _summary.data!;
        final cards = [
          _SummaryCard(
            icon: Icons.south_west,
            label: AppStrings.statsIncome,
            text: '${formatBalance(s.income)} ${s.currency}',
          ),
          _SummaryCard(
            icon: Icons.north_east,
            label: AppStrings.statsExpenses,
            text: '${formatBalance(s.expenses)} ${s.currency}',
          ),
          _SummaryCard(
            icon: Icons.pie_chart_outline,
            label: AppStrings.statsResult,
            text: '${formatSigned(s.result)} ${s.currency}',
            // A loss is a result too: the sign is always shown.
            tint: s.result < 0
                ? AppColors.errorBannerBackground
                : AppColors.successBanner,
            valueColor: s.result > 0
                ? AppColors.income
                : s.result < 0
                ? AppColors.expense
                : AppColors.textPrimary,
          ),
        ];
        return LayoutBuilder(
          builder: (context, constraints) {
            if (constraints.maxWidth < 760) {
              return Column(
                children: [
                  for (final c in cards) ...[c, const SizedBox(height: 16)],
                ],
              );
            }
            return Row(
              children: [
                for (var i = 0; i < cards.length; i++) ...[
                  if (i > 0) const SizedBox(width: 24),
                  Expanded(child: cards[i]),
                ],
              ],
            );
          },
        );
    }
  }

  Widget _breakdown() {
    final expenses = _breakdownCard(
      load: _spending,
      retry: _loadSpending,
      title: AppStrings.statsExpensesByCategory,
      empty: AppStrings.statsNoExpenses,
      palette: expensePalette,
      negative: true,
      expandable: true,
    );
    final income = _breakdownCard(
      load: _income,
      retry: _loadIncome,
      title: AppStrings.statsIncomeByCategory,
      empty: AppStrings.statsNoIncome,
      palette: incomePalette,
      negative: false,
      expandable: false,
    );

    return LayoutBuilder(
      builder: (context, constraints) {
        if (constraints.maxWidth < 960) {
          return Column(
            children: [expenses, const SizedBox(height: 24), income],
          );
        }
        return Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(flex: 3, child: expenses),
            const SizedBox(width: 24),
            Expanded(flex: 2, child: income),
          ],
        );
      },
    );
  }

  Widget _breakdownCard({
    required StatLoad<CategoryBreakdown> load,
    required VoidCallback retry,
    required String title,
    required String empty,
    required List<Color> palette,
    required bool negative,
    required bool expandable,
  }) {
    switch (load.status) {
      case StatStatus.loading:
        return const StatCard(child: StatLoading());
      case StatStatus.error:
        return StatCard(
          child: StatError(message: load.message, onRetry: retry),
        );
      case StatStatus.ready:
        return CategoryBreakdownCard(
          title: title,
          emptyText: empty,
          data: load.data!,
          palette: palette,
          negative: negative,
          expandable: expandable,
        );
    }
  }
}

class _Header extends StatelessWidget {
  final DateTime month;
  final VoidCallback onPrevious;
  final VoidCallback onNext;
  const _Header({
    required this.month,
    required this.onPrevious,
    required this.onNext,
  });

  @override
  Widget build(BuildContext context) {
    final last = DateTime(month.year, month.month + 1, 0);
    final range = '${DateFormat('MMM d', 'en_US').format(month)}–${last.day}';

    return Row(
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        const Expanded(
          child: Text(
            AppStrings.statsTitle,
            style: TextStyle(
              fontSize: 36,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
        ),
        StatSquareButton(icon: Icons.chevron_left, onPressed: onPrevious),
        const SizedBox(width: 16),
        Column(
          children: [
            Text(
              DateFormat('MMMM yyyy', 'en_US').format(month),
              style: const TextStyle(
                fontSize: 16,
                fontWeight: FontWeight.w500,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(height: 2),
            Text(
              range,
              style: const TextStyle(
                fontSize: 13,
                color: AppColors.textSecondary,
              ),
            ),
          ],
        ),
        const SizedBox(width: 16),
        StatSquareButton(icon: Icons.chevron_right, onPressed: onNext),
      ],
    );
  }
}

class _SectionTitle extends StatelessWidget {
  final String text;
  const _SectionTitle(this.text);

  @override
  Widget build(BuildContext context) {
    return Text(
      text,
      style: const TextStyle(
        fontSize: 22,
        fontWeight: FontWeight.w500,
        color: AppColors.textPrimary,
      ),
    );
  }
}

class _SummaryCard extends StatelessWidget {
  final IconData icon;
  final String label;
  final String text;
  final Color tint;
  final Color valueColor;

  const _SummaryCard({
    required this.icon,
    required this.label,
    required this.text,
    this.tint = AppColors.surface,
    this.valueColor = AppColors.textPrimary,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(vertical: 28, horizontal: 16),
      decoration: BoxDecoration(
        color: tint,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        children: [
          Icon(icon, size: 32, color: AppColors.textPrimary),
          const SizedBox(height: 14),
          Text(
            label,
            style: const TextStyle(fontSize: 15, color: AppColors.textPrimary),
          ),
          const SizedBox(height: 8),
          FittedBox(
            fit: BoxFit.scaleDown,
            child: Text(
              text,
              maxLines: 1,
              style: TextStyle(fontSize: 32, color: valueColor),
            ),
          ),
        ],
      ),
    );
  }
}
