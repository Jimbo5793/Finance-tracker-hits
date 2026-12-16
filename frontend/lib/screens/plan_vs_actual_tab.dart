import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/plan_repository.dart';
import '../models/plan.dart';
import '../utils/money.dart';
import '../utils/plan_math.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/plan_month_switcher.dart';
import '../widgets/primary_button.dart';
import '../widgets/state_panel.dart';

enum _Status { loading, error, ready }

enum _Tone { good, bad, neutral }

/// "−11.90" with a real minus, as in the designs.
String _money(double v) => v < 0 ? '−${formatBalance(-v)}' : formatBalance(v);

String _signed(double v) {
  if (v > 0.004) return '+${formatBalance(v)}';
  if (v < -0.004) return '−${formatBalance(-v)}';
  return formatBalance(0);
}

int _pct(double part, double whole) =>
    whole <= 0 ? 0 : (part / whole * 100).round();

class _CatRow {
  final String? icon; // null: no category
  final String name;
  final double planned;
  final double spent;
  const _CatRow({
    required this.icon,
    required this.name,
    required this.planned,
    required this.spent,
  });

  bool get over => spent > planned + 0.004;
}

class PlanVsActualTab extends StatefulWidget {
  final PlanRepository plans;

  /// "yyyy-MM" of the month to show. Null shows the current month.
  final String? month;

  /// The Monthly plan / Plan vs actual / Recurring switcher, drawn by the page.
  final Widget tabStrip;

  const PlanVsActualTab({
    super.key,
    required this.plans,
    required this.tabStrip,
    this.month,
  });

  @override
  State<PlanVsActualTab> createState() => _PlanVsActualTabState();
}

class _PlanVsActualTabState extends State<PlanVsActualTab> {
  static final _key = DateFormat('yyyy-MM');
  static final _validMonth = RegExp(r'^\d{4}-(0[1-9]|1[0-2])$');

  // The backend counts months in UTC.
  late final DateTime _today;
  late final DateTime _currentFirst;
  late final DateTime _viewFirst;
  late final String _month;

  _Status _status = _Status.loading;
  String? _message;
  Plan? _plan;
  List<String> _planMonths = const [];

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _today = DateTime(now.year, now.month, now.day);
    _currentFirst = DateTime(_today.year, _today.month);
    final given = widget.month;
    _viewFirst = (given != null && _validMonth.hasMatch(given))
        ? DateTime(
            int.parse(given.substring(0, 4)),
            int.parse(given.substring(5)),
          )
        : _currentFirst;
    _month = _key.format(_viewFirst);
    _load();
  }

  bool get _isPast => _viewFirst.isBefore(_currentFirst);
  bool get _isFuture => _viewFirst.isAfter(_currentFirst);

  String get _monthName => DateFormat('MMMM').format(_viewFirst);
  String get _monthYear => DateFormat('MMMM yyyy').format(_viewFirst);
  int get _lastDay => DateTime(_viewFirst.year, _viewFirst.month + 1, 0).day;
  DateTime get _prevFirst => DateTime(_viewFirst.year, _viewFirst.month - 1);

  /// Back stops at the oldest month that has a plan.
  DateTime? get _prevTarget {
    if (_planMonths.isEmpty) return null;
    return _month.compareTo(_planMonths.last) <= 0 ? null : _prevFirst;
  }

  /// Forward stops one year after the current month.
  DateTime? get _nextTarget {
    final limit = DateTime(_currentFirst.year, _currentFirst.month + 12);
    final next = DateTime(_viewFirst.year, _viewFirst.month + 1);
    return next.isAfter(limit) ? null : next;
  }

  void _open(DateTime first) =>
      context.go('/plannings?month=${_key.format(first)}&tab=actual');

  Future<void> _load() async {
    setState(() {
      _status = _Status.loading;
      _message = null;
    });
    try {
      final plan = await widget.plans.getPlan(_month);
      var planMonths = const <String>[];
      try {
        planMonths = [for (final p in await widget.plans.getPlans()) p.month];
      } catch (_) {}
      if (!mounted) return;
      setState(() {
        _plan = plan;
        _planMonths = planMonths;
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

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    final range = '${DateFormat('MMM').format(_viewFirst)} 1–$_lastDay';
    final switcherSub = _isPast
        ? AppStrings.pvaRangeClosed(range)
        : (_isFuture
              ? AppStrings.planRangeUpcoming(range)
              : AppStrings.planRangeDay(range, _today.day, _lastDay));

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const SizedBox(height: 16),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    AppStrings.planningsTitle,
                    style: TextStyle(
                      fontSize: 36,
                      fontWeight: FontWeight.w500,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  SizedBox(height: 6),
                  Text(
                    AppStrings.pvaSubtitle,
                    style: TextStyle(
                      fontSize: 15,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
            PlanMonthSwitcher(
              title: _monthYear,
              subtitle: switcherSub,
              onPrev: _prevTarget == null ? null : () => _open(_prevTarget!),
              onNext: _nextTarget == null ? null : () => _open(_nextTarget!),
              onTitle: () => context.go('/plannings/months'),
            ),
          ],
        ),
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
        if (!plan.hasPlan) return _noPlan(plan);
        if (plan.spent == null && plan.received == null) return _notice(plan);
        return _overview(plan);
    }
  }

  BoxDecoration get _panel => BoxDecoration(
    color: AppColors.surface,
    borderRadius: BorderRadius.circular(20),
    border: Border.all(color: AppColors.border),
  );

  Widget _notice(Plan plan) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: _panel,
      child: Row(
        children: [
          const Icon(Icons.info_outline, size: 20, color: AppColors.errorIcon),
          const SizedBox(width: 12),
          Expanded(
            child: Text(
              plan.notice ?? AppStrings.pvaNoRates,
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

  // ---------- no plan ----------

  Widget _noPlan(Plan plan) {
    final cur = plan.currency;
    String fig(double? v) => v == null ? '—' : '${_money(v)} $cur';

    Widget tile(String label, String value, Color color) => Container(
      padding: const EdgeInsets.symmetric(horizontal: 28, vertical: 14),
      decoration: BoxDecoration(
        color: AppColors.summaryTile,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Column(
        children: [
          Text(
            label,
            style: const TextStyle(
              fontSize: 13,
              color: AppColors.textSecondary,
            ),
          ),
          const SizedBox(height: 4),
          Text(
            value,
            style: TextStyle(
              fontSize: 22,
              fontWeight: FontWeight.w500,
              color: color,
            ),
          ),
        ],
      ),
    );

    final currentName = DateFormat('MMMM').format(_currentFirst);
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(vertical: 48, horizontal: 24),
      decoration: _panel,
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
              Icons.bar_chart_rounded,
              size: 30,
              color: AppColors.iconTileIcon,
            ),
          ),
          const SizedBox(height: 20),
          Text(
            AppStrings.pvaNoPlanTitle(_monthYear),
            style: const TextStyle(
              fontSize: 26,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
          if (!_isFuture) ...[
            const SizedBox(height: 20),
            Wrap(
              spacing: 16,
              runSpacing: 12,
              alignment: WrapAlignment.center,
              children: [
                tile(
                  AppStrings.pvaIncome,
                  fig(plan.received),
                  AppColors.income,
                ),
                tile(AppStrings.pvaSpent, fig(plan.spent), AppColors.expense),
                tile(
                  AppStrings.pvaSaved,
                  fig(plan.result),
                  AppColors.textPrimary,
                ),
              ],
            ),
          ],
          const SizedBox(height: 24),
          Wrap(
            spacing: 12,
            runSpacing: 12,
            alignment: WrapAlignment.center,
            children: [
              if (!_isFuture)
                OutlinedButton(
                  onPressed: () => context.go('/statistics?month=$_month'),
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
                  child: Text(AppStrings.pvaViewStats(_monthName)),
                ),
              if (_isPast)
                PrimaryButton(
                  label: AppStrings.pvaGoToPlan(currentName),
                  icon: Icons.arrow_forward,
                  onPressed: () => context.go(
                    '/plannings?month=${_key.format(_currentFirst)}',
                  ),
                )
              else
                PrimaryButton(
                  label: AppStrings.createPlan(_monthName),
                  icon: Icons.add,
                  onPressed: () =>
                      context.go('/plannings/plan?mode=create&month=$_month'),
                ),
            ],
          ),
        ],
      ),
    );
  }

  // ---------- the comparison ----------

  /// "Freelance brought 50.00 more; gifts 50.00 less."
  String _incomeNote(Plan plan) {
    final items = <(String, double)>[];
    var counted = 0.0;
    for (final i in plan.income) {
      final rec = i.received ?? 0;
      counted += rec;
      final d = r2(rec - (i.expected ?? 0));
      if (d.abs() > 0.004) items.add((i.name, d));
    }
    final other = r2((plan.received ?? 0) - counted);
    if (other > 0.004) items.add((AppStrings.pvaOtherIncome, other));
    if (items.isEmpty) return AppStrings.pvaIncomeAsExpected;

    final parts = <String>[];
    for (var k = 0; k < items.length && k < 3; k++) {
      final (name, d) = items[k];
      final shown = k == 0 || name.isEmpty
          ? name
          : name[0].toLowerCase() + name.substring(1);
      final amount = formatBalance(d.abs());
      parts.add(
        d > 0
            ? AppStrings.pvaIncomeBrought(shown, amount)
            : AppStrings.pvaIncomeShort(shown, amount),
      );
    }
    return '${parts.join('; ')}.';
  }

  Widget _overview(Plan plan) {
    final closed = plan.closed;
    final cur = plan.currency;

    // Income
    final expected = plan.expectedIncome;
    final received = plan.received ?? 0;
    final incDiff = r2(received - expected);
    final String incChip;
    final _Tone incTone;
    if (incDiff.abs() < 0.005) {
      incChip = AppStrings.pvaOnPlan;
      incTone = _Tone.neutral;
    } else if (incDiff > 0) {
      incChip = AppStrings.pvaAmountMore(formatBalance(incDiff));
      incTone = _Tone.good;
    } else if (closed) {
      incChip = AppStrings.pvaAmountLess(formatBalance(-incDiff));
      incTone = _Tone.bad;
    } else {
      incChip = AppStrings.pvaAmountToGo(formatBalance(-incDiff));
      incTone = _Tone.neutral;
    }

    // Spending
    final planned = plan.plannedSpending;
    final spent = plan.spent ?? 0;
    final spDiff = r2(spent - planned);
    final String spChip;
    final _Tone spTone;
    if (spDiff.abs() < 0.005) {
      spChip = AppStrings.pvaOnPlan;
      spTone = _Tone.neutral;
    } else if (spDiff < 0) {
      spChip = closed
          ? AppStrings.pvaAmountUnder(formatBalance(-spDiff))
          : AppStrings.pvaAmountLeft(formatBalance(-spDiff));
      spTone = _Tone.good;
    } else {
      spChip = AppStrings.pvaAmountOver(formatBalance(spDiff));
      spTone = _Tone.bad;
    }
    final spNote = planned <= 0
        ? AppStrings.pvaNothingPlanned
        : AppStrings.pvaUsedPct(_pct(spent, planned));

    // Savings
    final goal = plan.savingsTarget;
    final saved = plan.result ?? 0;
    String? svChip;
    var svTone = _Tone.neutral;
    String svNote = AppStrings.pvaNoGoal;
    if (goal != null) {
      final reached = saved >= goal - 0.004;
      svChip = reached
          ? AppStrings.goalReached
          : (closed ? AppStrings.goalMissed : AppStrings.pvaInProgress);
      svTone = reached ? _Tone.good : (closed ? _Tone.bad : _Tone.neutral);
      final diff = r2(saved - goal);
      final pct = goal > 0 ? math.max(0, _pct(saved, goal)) : 0;
      svNote = diff.abs() < 0.005
          ? AppStrings.pvaSavedExactly
          : (diff > 0
                ? AppStrings.pvaSavedMore(formatBalance(diff), cur, pct)
                : AppStrings.pvaSavedLess(formatBalance(-diff), cur, pct));
    }

    final cards = [
      _SumCard(
        title: AppStrings.pvaIncome,
        chip: incChip,
        tone: incTone,
        leftLabel: AppStrings.pvaExpected,
        leftValue: formatBalance(expected),
        rightLabel: AppStrings.pvaReceived,
        rightValue: formatBalance(received),
        rightColor: AppColors.income,
        planned: expected,
        actual: received,
        barColor: AppColors.income,
        note: _incomeNote(plan),
      ),
      _SumCard(
        title: AppStrings.pvaSpendingCard,
        chip: spChip,
        tone: spTone,
        leftLabel: AppStrings.pvaPlanned,
        leftValue: formatBalance(planned),
        rightLabel: AppStrings.pvaSpent,
        rightValue: formatBalance(spent),
        rightColor: spDiff > 0.004 ? AppColors.expense : AppColors.textPrimary,
        planned: planned,
        actual: spent,
        barColor: spDiff > 0.004 ? AppColors.expense : AppColors.planSpending,
        note: spNote,
      ),
      _SumCard(
        title: AppStrings.planSavingsLabel,
        chip: svChip,
        tone: svTone,
        leftLabel: AppStrings.pvaGoal,
        leftValue: goal == null ? '—' : formatBalance(goal),
        rightLabel: AppStrings.pvaSaved,
        rightValue: _money(saved),
        rightColor: AppColors.income,
        planned: goal ?? 0,
        actual: math.max(0, saved),
        barColor: AppColors.primary,
        note: svNote,
      ),
    ];

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        LayoutBuilder(
          builder: (context, box) {
            if (box.maxWidth < 900) {
              return Column(
                children: [
                  for (var i = 0; i < cards.length; i++) ...[
                    if (i > 0) const SizedBox(height: 16),
                    cards[i],
                  ],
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
        _table(plan),
      ],
    );
  }

  // ---------- spending by category ----------

  (String, _Tone) _result(_CatRow r) {
    final diff = r2(r.spent - r.planned);
    if (r.planned <= 0 && r.spent > 0.004) {
      return (AppStrings.pvaNotPlanned, _Tone.bad);
    }
    if (diff.abs() < 0.005) return (AppStrings.pvaOnPlan, _Tone.neutral);
    if (diff > 0) {
      return (AppStrings.pvaOverPct(_pct(diff, r.planned)), _Tone.bad);
    }
    return (AppStrings.pvaUnder, _Tone.good);
  }

  Widget _catChip(String? icon, String name) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: AppColors.chipBackground,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (icon != null) ...[
            EmojiIcon(emoji: icon, size: 14),
            const SizedBox(width: 6),
          ],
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

  Widget _legend(Color color, String text) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(
          width: 14,
          height: 5,
          decoration: BoxDecoration(
            color: color,
            borderRadius: BorderRadius.circular(3),
          ),
        ),
        const SizedBox(width: 6),
        Text(
          text,
          style: const TextStyle(
            fontSize: 12.5,
            color: AppColors.textSecondary,
          ),
        ),
      ],
    );
  }

  Widget _table(Plan plan) {
    final spent = plan.spent ?? 0;
    final rows = <_CatRow>[];
    for (final e in plan.expenses) {
      final p = e.planned;
      final s = e.spent ?? 0;
      if (p == null && s < 0.005) continue;
      rows.add(_CatRow(icon: e.icon, name: e.name, planned: p ?? 0, spent: s));
    }
    // Spending without a category is in the total, so it gets a line too.
    final other = r2(spent - rows.fold(0.0, (a, r) => a + r.spent));
    if (other > 0.004) {
      rows.add(
        _CatRow(
          icon: null,
          name: AppStrings.pvaOther,
          planned: 0,
          spent: other,
        ),
      );
    }

    var scale = 0.0;
    for (final r in rows) {
      scale = math.max(scale, math.max(r.planned, r.spent));
    }

    const head = TextStyle(
      fontSize: 12,
      fontWeight: FontWeight.w600,
      letterSpacing: 0.8,
      color: AppColors.textSecondary,
    );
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
    Widget pill(String text, _Tone tone) =>
        Align(alignment: Alignment.centerRight, child: _Pill(text, tone));

    final totalDiff = r2(spent - plan.plannedSpending);
    final totalPct = _pct(spent, plan.plannedSpending);

    return LayoutBuilder(
      builder: (context, box) {
        final showBars = box.maxWidth >= 760;
        final catFlex = showBars ? 22 : 40;

        return Container(
          width: double.infinity,
          clipBehavior: Clip.antiAlias,
          decoration: _panel,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Padding(
                padding: const EdgeInsets.all(24),
                child: Row(
                  children: [
                    const Expanded(
                      child: Text(
                        AppStrings.pvaByCategory,
                        style: TextStyle(
                          fontSize: 22,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    if (showBars) ...[
                      _legend(
                        AppColors.planRemaining,
                        AppStrings.pvaLegendPlanned,
                      ),
                      const SizedBox(width: 16),
                      _legend(AppColors.income, AppStrings.pvaLegendActual),
                      const SizedBox(width: 16),
                      _legend(AppColors.expense, AppStrings.pvaLegendOver),
                    ],
                  ],
                ),
              ),
              const Divider(height: 1, color: AppColors.border),
              Padding(
                padding: const EdgeInsets.symmetric(
                  horizontal: 24,
                  vertical: 12,
                ),
                child: Row(
                  children: [
                    cell(
                      catFlex,
                      const Text(AppStrings.colCategory, style: head),
                    ),
                    if (showBars)
                      cell(30, const Text(AppStrings.pvaColBars, style: head)),
                    cell(
                      12,
                      const Text(
                        AppStrings.colPlanned,
                        style: head,
                        textAlign: TextAlign.right,
                      ),
                    ),
                    cell(
                      12,
                      const Text(
                        AppStrings.pvaColActual,
                        style: head,
                        textAlign: TextAlign.right,
                      ),
                    ),
                    cell(
                      14,
                      const Text(
                        AppStrings.pvaColDifference,
                        style: head,
                        textAlign: TextAlign.right,
                      ),
                    ),
                    cell(
                      14,
                      const Text(
                        AppStrings.pvaColResult,
                        style: head,
                        textAlign: TextAlign.right,
                      ),
                    ),
                  ],
                ),
              ),
              if (rows.isEmpty) ...[
                const Divider(height: 1, color: AppColors.border),
                const Padding(
                  padding: EdgeInsets.all(24),
                  child: Text(
                    AppStrings.pvaEmptyTable,
                    style: TextStyle(
                      fontSize: 14,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ),
              ],
              for (final r in rows) ...[
                const Divider(height: 1, color: AppColors.border),
                Builder(
                  builder: (context) {
                    final diff = r2(r.spent - r.planned);
                    final (resultText, resultTone) = _result(r);
                    return Container(
                      color: r.over ? AppColors.overRowBackground : null,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 24,
                        vertical: 12,
                      ),
                      child: Row(
                        children: [
                          cell(
                            catFlex,
                            Align(
                              alignment: Alignment.centerLeft,
                              child: _catChip(r.icon, r.name),
                            ),
                          ),
                          if (showBars)
                            cell(
                              30,
                              Padding(
                                padding: const EdgeInsets.only(right: 24),
                                child: _PairBar(
                                  planned: r.planned,
                                  actual: r.spent,
                                  scale: scale,
                                  over: r.over,
                                ),
                              ),
                            ),
                          cell(12, num(formatBalance(r.planned))),
                          cell(
                            12,
                            num(
                              formatBalance(r.spent),
                              color: r.over ? AppColors.expense : null,
                            ),
                          ),
                          cell(
                            14,
                            num(
                              _signed(diff),
                              color: diff > 0.004
                                  ? AppColors.expense
                                  : (diff < -0.004 ? AppColors.income : null),
                            ),
                          ),
                          cell(14, pill(resultText, resultTone)),
                        ],
                      ),
                    );
                  },
                ),
              ],
              const Divider(height: 1, color: AppColors.border),
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 24,
                  vertical: 14,
                ),
                child: Row(
                  children: [
                    cell(
                      catFlex + (showBars ? 30 : 0),
                      const Text(
                        AppStrings.pvaTotal,
                        style: TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    cell(
                      12,
                      num(formatBalance(plan.plannedSpending), bold: true),
                    ),
                    cell(12, num(formatBalance(spent), bold: true)),
                    cell(14, num(_signed(totalDiff), bold: true)),
                    cell(
                      14,
                      plan.plannedSpending > 0
                          ? pill(
                              AppStrings.pvaUsed(totalPct),
                              totalPct > 100 ? _Tone.bad : _Tone.good,
                            )
                          : const SizedBox.shrink(),
                    ),
                  ],
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}

// ======================= small widgets =======================

class _Pill extends StatelessWidget {
  final String text;
  final _Tone tone;
  const _Pill(this.text, this.tone);

  @override
  Widget build(BuildContext context) {
    final (bg, fg) = switch (tone) {
      _Tone.good => (AppColors.successBanner, AppColors.income),
      _Tone.bad => (AppColors.errorBannerBackground, AppColors.expense),
      _Tone.neutral => (AppColors.chipBackground, AppColors.textSecondary),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Text(text, style: TextStyle(fontSize: 12.5, color: fg)),
    );
  }
}

Widget _barLine(double value, double scale, Color color, double height) {
  final f = scale <= 0 ? 0.0 : (value / scale).clamp(0.0, 1.0);
  return SizedBox(
    height: height,
    width: double.infinity,
    child: ClipRRect(
      borderRadius: BorderRadius.circular(height),
      child: Align(
        alignment: Alignment.centerLeft,
        child: FractionallySizedBox(
          widthFactor: f,
          child: Container(color: color),
        ),
      ),
    ),
  );
}

/// Planned (grey) over actual (green, or red when over the plan).
class _PairBar extends StatelessWidget {
  final double planned;
  final double actual;
  final double scale;
  final bool over;
  const _PairBar({
    required this.planned,
    required this.actual,
    required this.scale,
    required this.over,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        _barLine(planned, scale, AppColors.planRemaining, 5),
        const SizedBox(height: 3),
        _barLine(actual, scale, over ? AppColors.expense : AppColors.income, 5),
      ],
    );
  }
}

class _SumCard extends StatelessWidget {
  final String title;
  final String? chip;
  final _Tone tone;
  final String leftLabel;
  final String leftValue;
  final String rightLabel;
  final String rightValue;
  final Color rightColor;
  final double planned;
  final double actual;
  final Color barColor;
  final String note;

  const _SumCard({
    required this.title,
    required this.chip,
    required this.tone,
    required this.leftLabel,
    required this.leftValue,
    required this.rightLabel,
    required this.rightValue,
    required this.rightColor,
    required this.planned,
    required this.actual,
    required this.barColor,
    required this.note,
  });

  @override
  Widget build(BuildContext context) {
    final scale = math.max(planned, actual);
    Widget figure(String label, String value, Color color) => Expanded(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            style: const TextStyle(
              fontSize: 13,
              color: AppColors.textSecondary,
            ),
          ),
          const SizedBox(height: 4),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: Text(
              value,
              style: TextStyle(
                fontSize: 26,
                fontWeight: FontWeight.w400,
                color: color,
              ),
            ),
          ),
        ],
      ),
    );

    return Container(
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  title,
                  style: const TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              if (chip != null) _Pill(chip!, tone),
            ],
          ),
          const SizedBox(height: 16),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              figure(leftLabel, leftValue, AppColors.textSecondary),
              const SizedBox(width: 12),
              figure(rightLabel, rightValue, rightColor),
            ],
          ),
          const SizedBox(height: 16),
          _barLine(planned, scale, AppColors.planRemaining, 6),
          const SizedBox(height: 4),
          _barLine(actual, scale, barColor, 6),
          const SizedBox(height: 14),
          Text(
            note,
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
