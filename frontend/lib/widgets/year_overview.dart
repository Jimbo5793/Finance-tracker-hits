import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../models/statistics.dart';
import '../utils/money.dart';
import 'stats_common.dart';

const double _tileWidth = 196;
const double _tileGap = 16;

Color _resultColor(double v) => v > 0
    ? AppColors.income
    : v < 0
    ? AppColors.expense
    : AppColors.textPrimary;

/// "Year overview": twelve month tiles you can scroll, and the year to date.
/// The tile of the month shown above is marked "Viewing"; tapping a tile
/// switches the whole page to that month.
class YearOverviewSection extends StatefulWidget {
  final StatLoad<YearOverview> load;
  final DateTime selected; // first day of the month on screen
  final VoidCallback onRetry;
  final ValueChanged<DateTime> onSelect;

  const YearOverviewSection({
    super.key,
    required this.load,
    required this.selected,
    required this.onRetry,
    required this.onSelect,
  });

  @override
  State<YearOverviewSection> createState() => _YearOverviewSectionState();
}

class _YearOverviewSectionState extends State<YearOverviewSection> {
  final ScrollController _scroll = ScrollController();

  @override
  void initState() {
    super.initState();
    _scrollToSelected();
  }

  @override
  void didUpdateWidget(covariant YearOverviewSection old) {
    super.didUpdateWidget(old);
    if (old.selected != widget.selected ||
        old.load.status != widget.load.status) {
      _scrollToSelected();
    }
  }

  @override
  void dispose() {
    _scroll.dispose();
    super.dispose();
  }

  void _scrollToSelected() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || !_scroll.hasClients) return;
      final target = ((widget.selected.month - 1) - 2) * (_tileWidth + _tileGap);
      _scroll.animateTo(
        target.clamp(0.0, _scroll.position.maxScrollExtent).toDouble(),
        duration: const Duration(milliseconds: 250),
        curve: Curves.easeOut,
      );
    });
  }

  void _nudge(int direction) {
    if (!_scroll.hasClients) return;
    final target = _scroll.offset + direction * 3 * (_tileWidth + _tileGap);
    _scroll.animateTo(
      target.clamp(0.0, _scroll.position.maxScrollExtent).toDouble(),
      duration: const Duration(milliseconds: 250),
      curve: Curves.easeOut,
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            const Text(
              AppStrings.statsYearOverview,
              style: TextStyle(
                fontSize: 22,
                fontWeight: FontWeight.w500,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(width: 10),
            Text(
              '${widget.selected.year}',
              style: const TextStyle(fontSize: 14, color: AppColors.textMuted),
            ),
            const Spacer(),
            StatSquareButton(
              icon: Icons.chevron_left,
              size: 36,
              onPressed: () => _nudge(-1),
            ),
            const SizedBox(width: 8),
            StatSquareButton(
              icon: Icons.chevron_right,
              size: 36,
              onPressed: () => _nudge(1),
            ),
          ],
        ),
        const SizedBox(height: 16),
        StatCard(child: _content()),
      ],
    );
  }

  Widget _content() {
    switch (widget.load.status) {
      case StatStatus.loading:
        return const StatLoading();
      case StatStatus.error:
        return StatError(message: widget.load.message, onRetry: widget.onRetry);
      case StatStatus.ready:
        return _ready(widget.load.data!);
    }
  }

  Widget _ready(YearOverview d) {
    final byMonth = {for (final m in d.months) m.month: m};
    var maxValue = 0.0;
    for (final m in d.months) {
      if (m.income > maxValue) maxValue = m.income;
      if (m.expenses > maxValue) maxValue = m.expenses;
    }
    final now = DateTime.now();
    final nowMonth = DateTime(now.year, now.month);

    final tiles = <Widget>[];
    for (var i = 1; i <= 12; i++) {
      final month = DateTime(widget.selected.year, i);
      final key = '${month.year.toString().padLeft(4, '0')}-'
          '${i.toString().padLeft(2, '0')}';
      final data = byMonth[key];
      tiles.add(
        _MonthTile(
          month: month,
          income: data?.income ?? 0,
          expenses: data?.expenses ?? 0,
          result: data?.result ?? 0,
          currency: d.currency,
          maxValue: maxValue,
          viewing: month == widget.selected,
          inProgress: month == nowMonth,
          future: month.isAfter(nowMonth),
          onTap: () => widget.onSelect(month),
        ),
      );
      if (i < 12) tiles.add(const SizedBox(width: _tileGap));
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SingleChildScrollView(
          controller: _scroll,
          scrollDirection: Axis.horizontal,
          child: Row(children: tiles),
        ),
        const SizedBox(height: 24),
        const Divider(height: 1, color: AppColors.border),
        const SizedBox(height: 24),
        _Totals(data: d),
      ],
    );
  }
}

class _MonthTile extends StatelessWidget {
  final DateTime month;
  final double income;
  final double expenses;
  final double result;
  final String currency;
  final double maxValue;
  final bool viewing;
  final bool inProgress;
  final bool future;
  final VoidCallback onTap;

  const _MonthTile({
    required this.month,
    required this.income,
    required this.expenses,
    required this.result,
    required this.currency,
    required this.maxValue,
    required this.viewing,
    required this.inProgress,
    required this.future,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final tile = Container(
      width: _tileWidth,
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: viewing ? AppColors.successBanner : AppColors.summaryTile,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(
          color: viewing ? AppColors.primary : AppColors.border,
          width: viewing ? 2 : 1,
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            height: 22,
            child: Row(
              children: [
                Text(
                  DateFormat('MMMM', 'en_US').format(month),
                  style: const TextStyle(
                    fontSize: 13,
                    color: AppColors.textSecondary,
                  ),
                ),
                const Spacer(),
                if (viewing)
                  const _Pill(
                    AppStrings.statsViewing,
                    background: AppColors.primary,
                    color: AppColors.onPrimary,
                  )
                else if (inProgress)
                  const _Pill(
                    AppStrings.statsInProgress,
                    background: Color(0xFFFBF0D9),
                    color: Color(0xFF9A6A12),
                  ),
              ],
            ),
          ),
          const SizedBox(height: 6),
          Text.rich(
            TextSpan(
              children: [
                TextSpan(
                  text: formatSigned(result),
                  style: TextStyle(
                    fontSize: 24,
                    color: _resultColor(result),
                  ),
                ),
                TextSpan(
                  text: ' $currency',
                  style: const TextStyle(
                    fontSize: 12,
                    color: AppColors.textMuted,
                  ),
                ),
              ],
            ),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
          ),
          const SizedBox(height: 12),
          _TileLine(
            label: AppStrings.statsIncome,
            value: income,
            max: maxValue,
            color: AppColors.income,
          ),
          const SizedBox(height: 8),
          _TileLine(
            label: AppStrings.statsExpenses,
            value: expenses,
            max: maxValue,
            color: const Color(0xFF8FA096),
          ),
        ],
      ),
    );

    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        onTap: onTap,
        child: Opacity(opacity: future ? 0.55 : 1, child: tile),
      ),
    );
  }
}

class _TileLine extends StatelessWidget {
  final String label;
  final double value;
  final double max;
  final Color color;
  const _TileLine({
    required this.label,
    required this.value,
    required this.max,
    required this.color,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        Row(
          children: [
            Text(
              label,
              style: const TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
            const Spacer(),
            Text(
              formatBalance(value),
              style: const TextStyle(
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: AppColors.textPrimary,
              ),
            ),
          ],
        ),
        const SizedBox(height: 4),
        ClipRRect(
          borderRadius: BorderRadius.circular(2),
          child: LinearProgressIndicator(
            value: max > 0 ? (value / max).clamp(0.0, 1.0).toDouble() : 0,
            minHeight: 4,
            backgroundColor: AppColors.skeleton,
            valueColor: AlwaysStoppedAnimation(color),
          ),
        ),
      ],
    );
  }
}

class _Pill extends StatelessWidget {
  final String text;
  final Color background;
  final Color color;
  const _Pill(this.text, {required this.background, required this.color});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Text(text, style: TextStyle(fontSize: 11, color: color)),
    );
  }
}

class _Totals extends StatelessWidget {
  final YearOverview data;
  const _Totals({required this.data});

  @override
  Widget build(BuildContext context) {
    final maxTotal = data.totalIncome > data.totalExpenses
        ? data.totalIncome
        : data.totalExpenses;

    final bars = Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        _YtdBar(
          label: AppStrings.statsYtdIncome,
          text: '${formatBalance(data.totalIncome)} ${data.currency}',
          ratio: maxTotal > 0 ? data.totalIncome / maxTotal : 0,
          color: AppColors.income,
        ),
        const SizedBox(height: 20),
        _YtdBar(
          label: AppStrings.statsYtdExpenses,
          text: '${formatBalance(data.totalExpenses)} ${data.currency}',
          ratio: maxTotal > 0 ? data.totalExpenses / maxTotal : 0,
          color: const Color(0xFF8FA096),
        ),
      ],
    );

    final best = data.bestMonth;
    final net = Container(
      padding: const EdgeInsets.all(20),
      decoration: BoxDecoration(
        color: AppColors.summaryTile,
        borderRadius: BorderRadius.circular(14),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            AppStrings.statsNetThisYear,
            style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
          ),
          const SizedBox(height: 6),
          Text.rich(
            TextSpan(
              children: [
                TextSpan(
                  text: formatSigned(data.net),
                  style: TextStyle(fontSize: 28, color: _resultColor(data.net)),
                ),
                TextSpan(
                  text: ' ${data.currency}',
                  style: const TextStyle(fontSize: 12, color: AppColors.textMuted),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),
          _FactRow(
            AppStrings.statsPositiveMonths,
            AppStrings.statsOf(data.positiveMonths, data.countedMonths),
          ),
          const SizedBox(height: 8),
          _FactRow(
            AppStrings.statsBestMonth,
            best == null ? '—' : '${_monthName(best.month)} ${formatSigned(best.result)}',
          ),
          const SizedBox(height: 8),
          _FactRow(
            AppStrings.statsAvgSpending,
            '${formatBalance(data.averageMonthlySpending)} ${data.currency}',
          ),
        ],
      ),
    );

    return LayoutBuilder(
      builder: (context, constraints) {
        if (constraints.maxWidth < 820) {
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [bars, const SizedBox(height: 24), net],
          );
        }
        return Row(
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            Expanded(child: bars),
            const SizedBox(width: 32),
            SizedBox(width: 300, child: net),
          ],
        );
      },
    );
  }

  /// "2026-11" -> "November"
  static String _monthName(String text) {
    final month = int.tryParse(text.split('-').last);
    if (month == null || month < 1 || month > 12) return text;
    return DateFormat('MMMM', 'en_US').format(DateTime(2000, month));
  }
}

class _YtdBar extends StatelessWidget {
  final String label;
  final String text;
  final double ratio;
  final Color color;
  const _YtdBar({
    required this.label,
    required this.text,
    required this.ratio,
    required this.color,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                label,
                style: const TextStyle(fontSize: 14, color: AppColors.textPrimary),
              ),
            ),
            Text(
              text,
              style: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
          ],
        ),
        const SizedBox(height: 8),
        ClipRRect(
          borderRadius: BorderRadius.circular(4),
          child: LinearProgressIndicator(
            value: ratio.clamp(0.0, 1.0).toDouble(),
            minHeight: 8,
            backgroundColor: AppColors.skeleton,
            valueColor: AlwaysStoppedAnimation(color),
          ),
        ),
      ],
    );
  }
}

class _FactRow extends StatelessWidget {
  final String label;
  final String value;
  const _FactRow(this.label, this.value);

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Text(
            label,
            style: const TextStyle(fontSize: 12, color: AppColors.textSecondary),
          ),
        ),
        Text(
          value,
          style: const TextStyle(
            fontSize: 12,
            fontWeight: FontWeight.w600,
            color: AppColors.textPrimary,
          ),
        ),
      ],
    );
  }
}
