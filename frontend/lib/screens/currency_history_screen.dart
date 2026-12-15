import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/primary_currency_defaulter.dart';
import '../data/rate_history_repository.dart';
import '../data/settings_repository.dart';
import '../data/wallet_repository.dart';
import '../models/currency.dart';
import '../models/rate_history.dart';
import '../models/wallet.dart';
import '../utils/rate_stats.dart';
import '../widgets/form_fields.dart';
import '../widgets/rate_chart.dart';

enum _Load { loading, ok, failed }

/// Settings > Currency history (US58): how the rate of the main currency
/// moved, month by month. Outside the shell, like the Settings screen.
class CurrencyHistoryScreen extends StatefulWidget {
  final SettingsRepository settings;
  final WalletRepository wallets;
  final RateHistoryRepository history;
  final VoidCallback onLogOut;

  const CurrencyHistoryScreen({
    super.key,
    required this.settings,
    required this.wallets,
    required this.history,
    required this.onLogOut,
  });

  @override
  State<CurrencyHistoryScreen> createState() => _CurrencyHistoryScreenState();
}

class _CurrencyHistoryScreenState extends State<CurrencyHistoryScreen> {
  // what the page needs before it can ask for rates
  _Load _boot = _Load.loading;
  String? _main;
  List<Currency> _currencies = const [];
  Currency? _target;

  // the rates
  int _range = 6; // months: 3, 6 or 12
  _Load _load = _Load.loading;
  RateStats? _stats;
  List<DateTime> _rangeMonths = const [];
  DateTime _currentMonth = DateTime.utc(2000);
  DateTime _today = DateTime.utc(2000);
  int _requestId = 0; // an answer for an old choice is thrown away
  bool _chartDaily = true; // chart: one point per day, or per month
  bool _tableDaily = true; // table: one row per day, or per month
  int _dayPage = 0; // page of the daily table, from 0
  static const _pageSize = 10;

  // "Your main currency changes": null until the backend can answer
  List<CurrencyChange>? _changes;

  @override
  void initState() {
    super.initState();
    _bootstrap();
  }

  // ---------- loading ----------

  Future<void> _bootstrap() async {
    setState(() => _boot = _Load.loading);
    try {
      final (primary, currencies, wallets) = await (
        widget.settings.getPrimaryCurrency(),
        widget.wallets.getCurrencies(),
        widget.wallets.getWallets(),
      ).wait;
      // No main currency yet: the one of the first wallet is used (as in Settings).
      final String? mainCode =
          primary ?? await defaultPrimaryCurrency(widget.settings, wallets);
      if (!mounted) return;
      setState(() {
        _currencies = currencies;
        _main = mainCode;
        _target = mainCode == null ? null : _defaultTarget(mainCode, currencies, wallets);
        _boot = _Load.ok;
      });
      if (mainCode != null) {
        _loadChanges();
        _loadHistory();
      }
    } catch (_) {
      if (!mounted) return;
      setState(() => _boot = _Load.failed);
    }
  }

  /// The rate of the main currency is shown against another one, so the first
  /// choice is a currency of the user's wallets, else the first in the list.
  Currency? _defaultTarget(
    String main,
    List<Currency> currencies,
    List<Wallet> wallets,
  ) {
    final others = currencies.where((c) => c.code != main).toList();
    for (final w in wallets) {
      final match = others.where((c) => c.code == w.currency).firstOrNull;
      if (match != null) return match;
    }
    return others.firstOrNull;
  }

  Future<void> _loadHistory() async {
    final from = _main;
    final to = _target;
    if (from == null || to == null) return;

    final id = ++_requestId;
    setState(() => _load = _Load.loading);

    // Rate dates are UTC days, so the range is worked out in UTC too.
    final now = DateTime.now().toUtc();
    final today = DateTime.utc(now.year, now.month, now.day);
    final start = DateTime.utc(today.year, today.month - (_range - 1), 1);
    final months = [
      for (var i = 0; i < _range; i++)
        DateTime.utc(start.year, start.month + i),
    ];
    try {
      final rates = await widget.history.getHistory(
        from: from,
        to: to.code,
        start: start,
        end: today,
      );
      if (!mounted || id != _requestId) return;
      setState(() {
        _stats = RateStats.from(rates);
        _rangeMonths = months;
        _today = today;
        _currentMonth = DateTime.utc(today.year, today.month);
        _dayPage = 0;
        _load = _Load.ok;
      });
    } catch (_) {
      if (!mounted || id != _requestId) return;
      setState(() => _load = _Load.failed);
    }
  }

  /// Quietly optional: until the backend has the endpoint the card stays hidden.
  Future<void> _loadChanges() async {
    try {
      final list = await widget.history.getCurrencyChanges();
      if (!mounted) return;
      setState(() => _changes = list);
    } catch (_) {
      // no endpoint yet, or it failed: no card
    }
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.background,
      body: Column(
        children: [
          _TopBar(onLogOut: widget.onLogOut),
          Expanded(
            child: SingleChildScrollView(
              child: Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 1088),
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(24, 40, 24, 56),
                    child: _content(),
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _content() {
    final main = _main;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Text(
          AppStrings.currencyHistory,
          style: TextStyle(
            fontSize: 40,
            fontWeight: FontWeight.w500,
            color: AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 8),
        const Text(
          AppStrings.historyIntro,
          style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
        ),
        const SizedBox(height: 24),
        if (_boot == _Load.loading)
          const _MessageCard(loading: true, title: AppStrings.historyLoading)
        else if (_boot == _Load.failed)
          _MessageCard(
            icon: Icons.error_outline,
            title: AppStrings.historyFailedTitle,
            message: AppStrings.historyFailedMessage,
            actionLabel: AppStrings.tryAgain,
            onAction: _bootstrap,
          )
        else if (main == null)
          _MessageCard(
            icon: Icons.account_balance_wallet_outlined,
            title: AppStrings.historyNoMainTitle,
            message: AppStrings.historyNoMainMessage,
            actionLabel: AppStrings.historyGoToSettings,
            onAction: () => context.go('/settings'),
          )
        else ...[
          _controls(main),
          const SizedBox(height: 24),
          _body(main),
        ],
        if (_changes != null && _changes!.isNotEmpty) ...[
          const SizedBox(height: 24),
          _changesCard(_changes!),
        ],
      ],
    );
  }

  // ---------- controls ----------

  Widget _controls(String main) {
    final others = _currencies.where((c) => c.code != main).toList();
    final picker = Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        const Text(
          AppStrings.historyShowing,
          style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
        ),
        const SizedBox(width: 12),
        SizedBox(
          width: 260,
          child: AppDropdownField<Currency>(
            value: _target,
            options: others,
            hint: AppStrings.hintCurrency,
            labelOf: (c) => AppStrings.historyPair(main, c.symbol, c.code),
            optionBuilder: (c) => Row(
              children: [
                SizedBox(
                  width: 20,
                  child: Text(
                    c.symbol,
                    style: const TextStyle(
                      fontSize: 15,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ),
                const SizedBox(width: 10),
                Text(
                  c.code,
                  style: const TextStyle(fontWeight: FontWeight.w500),
                ),
                const SizedBox(width: 10),
                Flexible(
                  child: Text(
                    c.name,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ),
              ],
            ),
            onChanged: (c) {
              if (c == null || c.code == _target?.code) return;
              setState(() => _target = c);
              _loadHistory();
            },
          ),
        ),
        const SizedBox(width: 12),
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
          decoration: BoxDecoration(
            color: AppColors.iconTile,
            borderRadius: BorderRadius.circular(12),
          ),
          child: Text(
            AppStrings.historyMainPill(main),
            style: const TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
        ),
      ],
    );

    return LayoutBuilder(
      builder: (context, c) {
        if (c.maxWidth >= 820) {
          return Row(children: [picker, const Spacer(), _rangeTabs()]);
        }
        return Wrap(
          spacing: 16,
          runSpacing: 12,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [picker, _rangeTabs()],
        );
      },
    );
  }

  Widget _rangeTabs() {
    const ranges = [3, 6, 12];
    return _Segmented(
      labels: const [AppStrings.range3, AppStrings.range6, AppStrings.range12],
      selected: ranges.indexOf(_range),
      onSelected: (i) {
        final months = ranges[i];
        if (_range == months) return;
        setState(() => _range = months);
        _loadHistory();
      },
    );
  }

  // ---------- the rates ----------

  Widget _body(String main) {
    final target = _target;
    if (target == null) {
      return const _MessageCard(
        icon: Icons.show_chart,
        title: AppStrings.historyNoOtherTitle,
        message: AppStrings.historyNoOtherMessage,
      );
    }
    if (_load == _Load.loading) {
      return const _MessageCard(loading: true, title: AppStrings.historyLoading);
    }
    final stats = _stats;
    if (_load == _Load.failed || stats == null) {
      return _MessageCard(
        icon: Icons.error_outline,
        title: AppStrings.historyFailedTitle,
        message: AppStrings.historyFailedMessage,
        actionLabel: AppStrings.tryAgain,
        actionIcon: Icons.refresh,
        onAction: _loadHistory,
      );
    }
    if (stats.isEmpty) {
      return _MessageCard(
        icon: Icons.show_chart,
        title: AppStrings.historyEmptyTitle,
        message: AppStrings.historyEmptyMessage(main, target.code),
      );
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        _summary(stats, main, target.code),
        const SizedBox(height: 24),
        _chartCard(stats, main, target.code),
        const SizedBox(height: 24),
        _ratesCard(stats, main, target.code),
      ],
    );
  }

  Color _trendColor(double v) => v > 0
      ? AppColors.income
      : v < 0
      ? AppColors.expense
      : AppColors.textSecondary;

  Widget _summary(RateStats s, String from, String to) {
    final latest = s.latest;
    final previous = s.previous;
    final decimals = rateDecimals(latest.rate);

    // 1. the latest rate
    final isToday = latest.date == _today;
    String? sinceText;
    Color sinceColor = AppColors.textSecondary;
    if (previous != null) {
      final diff = latest.rate - previous.rate;
      final yesterday = latest.date.difference(previous.date).inDays == 1;
      sinceText =
          '${formatSigned(diff, decimals)} '
          '${yesterday ? AppStrings.sinceYesterday : AppStrings.sinceDate(dayMonth(previous.date))}';
      sinceColor = _trendColor(diff);
    }
    final today = _StatCard(
      title: isToday
          ? AppStrings.historyToday(dayMonthYear(latest.date))
          : AppStrings.historyLatest(dayMonthYear(latest.date)),
      value: formatRate(latest.rate),
      unit: AppStrings.historyPer(to, from),
      caption: sinceText,
      captionColor: sinceColor,
    );

    // 2. change since the first month
    final first = s.months.first;
    final change = s.changeSinceFirst;
    final changePercent = s.changeSinceFirstPercent;
    final String? meaning = change == null
        ? null
        : change > 0
        ? AppStrings.buysMore(from, to)
        : change < 0
        ? AppStrings.buysFewer(from, to)
        : AppStrings.buysSame(from, to);
    String? sinceCaption;
    if (change == null) {
      sinceCaption = AppStrings.needTwoMonths;
    } else {
      final sign = change < 0 ? '−' : (change > 0 ? '+' : '');
      final percentText = changePercent == null
          ? ''
          : '$sign${formatPercent(changePercent)} · ';
      sinceCaption = '$percentText$meaning';
    }
    final since = _StatCard(
      title: AppStrings.changeSince(monthLong(first.month)),
      value: change == null ? '—' : formatSigned(change, decimals),
      unit: change == null ? null : to,
      caption: sinceCaption,
      captionColor: change == null
          ? AppColors.textSecondary
          : _trendColor(change),
    );

    // 3. lowest and highest day
    final low = s.lowest;
    final high = s.highest;
    final range = _StatCard(
      title: AppStrings.lowestHighest,
      value: '${formatRate(low.rate)} – ${formatRate(high.rate)}',
      unit: to,
      caption: AppStrings.lowHigh(dayMonth(low.date), dayMonth(high.date)),
      captionColor: AppColors.textSecondary,
    );

    return LayoutBuilder(
      builder: (context, c) {
        final cards = [today, since, range];
        if (c.maxWidth >= 760) {
          return IntrinsicHeight(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (var i = 0; i < cards.length; i++) ...[
                  if (i > 0) const SizedBox(width: 24),
                  Expanded(child: cards[i]),
                ],
              ],
            ),
          );
        }
        return Column(
          children: [
            for (var i = 0; i < cards.length; i++) ...[
              if (i > 0) const SizedBox(height: 16),
              cards[i],
            ],
          ],
        );
      },
    );
  }

  /// "Jul – Dec 2026", or with both years when the range crosses New Year.
  String _period() {
    final a = _rangeMonths.first;
    final b = _rangeMonths.last;
    return a.year == b.year
        ? '${monthShort(a)} – ${monthShort(b)} ${b.year}'
        : '${monthShort(a)} ${a.year} – ${monthShort(b)} ${b.year}';
  }

  Widget _chartCard(RateStats s, String from, String to) {
    final points = _chartDaily
        ? [
            for (final r in s.daily)
              ChartPoint(
                date: r.date,
                value: r.rate,
                title: dayMonthYear(r.date),
              ),
          ]
        : [
            for (final m in s.months)
              ChartPoint(
                date: m.month,
                value: m.average,
                title: m.month == _currentMonth
                    ? '${monthShort(m.month)} (${AppStrings.soFar})'
                    : monthShort(m.month),
              ),
          ];
    return _Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(24, 20, 24, 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Wrap(
              alignment: WrapAlignment.spaceBetween,
              crossAxisAlignment: WrapCrossAlignment.center,
              runSpacing: 12,
              spacing: 16,
              children: [
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      AppStrings.chartTitle(from, to),
                      style: const TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      AppStrings.chartSubtitle(
                        _chartDaily
                            ? AppStrings.dailyRate
                            : AppStrings.monthlyAverage,
                        _period(),
                      ),
                      style: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
                _Segmented(
                  labels: const [AppStrings.viewDaily, AppStrings.viewMonthly],
                  selected: _chartDaily ? 0 : 1,
                  onSelected: (i) => setState(() => _chartDaily = i == 0),
                ),
              ],
            ),
            const SizedBox(height: 16),
            RateChart(
              key: ValueKey(_chartDaily),
              points: points,
              rangeMonths: _rangeMonths,
              end: _chartDaily ? _today : _rangeMonths.last,
              showMarkers: !_chartDaily,
              currentMonth: _currentMonth,
              currency: to,
            ),
          ],
        ),
      ),
    );
  }

  /// One card for both tables: the switch picks days or months.
  Widget _ratesCard(RateStats s, String from, String to) {
    const headStyle = TextStyle(
      fontSize: 11,
      letterSpacing: 0.4,
      color: AppColors.textMuted,
    );
    const bodyStyle = TextStyle(fontSize: 14, color: AppColors.textPrimary);
    const mutedStyle = TextStyle(fontSize: 14, color: AppColors.textSecondary);
    const boldStyle = TextStyle(
      fontSize: 14,
      fontWeight: FontWeight.w600,
      color: AppColors.textPrimary,
    );
    Widget cell(
      Widget child,
      int flex, {
      Alignment align = Alignment.centerRight,
    }) => Expanded(flex: flex, child: Align(alignment: align, child: child));
    Widget head(List<Widget> cells) => Container(
      color: AppColors.summaryTile,
      padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 12),
      child: Row(children: cells),
    );
    Widget row(List<Widget> cells) => Column(
      children: [
        const Divider(height: 1, color: AppColors.border),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
          child: Row(children: cells),
        ),
      ],
    );

    final List<Widget> rows;
    final Widget header;
    Widget? footer;
    if (_tableDaily) {
      final days = s.daily.reversed.toList(); // newest first
      final pages = (days.length + _pageSize - 1) ~/ _pageSize;
      final page = _dayPage < pages ? _dayPage : pages - 1;
      final first = page * _pageSize;
      final last = first + _pageSize < days.length
          ? first + _pageSize
          : days.length;
      // Against the day before it that has a rate (days[i + 1] is older).
      double? change(int i) {
        if (i + 1 >= days.length || days[i + 1].rate == 0) return null;
        return (days[i].rate - days[i + 1].rate) / days[i + 1].rate * 100;
      }

      header = head([
        cell(
          const Text(AppStrings.colDate, style: headStyle),
          3,
          align: Alignment.centerLeft,
        ),
        cell(const Text(AppStrings.colRate, style: headStyle), 3),
        cell(const Text(AppStrings.colChange, style: headStyle), 2),
      ]);
      rows = [
        for (var i = first; i < last; i++)
          row([
            cell(
              Text(dayFull(days[i].date), style: bodyStyle),
              3,
              align: Alignment.centerLeft,
            ),
            cell(Text('${formatRate(days[i].rate)} $to', style: boldStyle), 3),
            cell(_changePill(change(i)), 2),
          ]),
      ];
      if (pages > 1) {
        footer = _Pager(
          label: AppStrings.showingRows(first + 1, last, days.length),
          page: page,
          pages: pages,
          onPage: (p) => setState(() => _dayPage = p),
        );
      }
    } else {
      header = head([
        cell(
          const Text(AppStrings.colMonth, style: headStyle),
          3,
          align: Alignment.centerLeft,
        ),
        cell(const Text(AppStrings.colAverage, style: headStyle), 2),
        cell(const Text(AppStrings.colHigh, style: headStyle), 2),
        cell(const Text(AppStrings.colLow, style: headStyle), 2),
        cell(const Text(AppStrings.colChange, style: headStyle), 2),
      ]);
      rows = [
        for (final m in s.months.reversed)
          row([
            cell(
              Text(
                m.month == _currentMonth
                    ? '${monthYear(m.month)} (${AppStrings.soFar})'
                    : monthYear(m.month),
                style: bodyStyle,
              ),
              3,
              align: Alignment.centerLeft,
            ),
            cell(Text('${formatRate(m.average)} $to', style: boldStyle), 2),
            cell(Text(formatRate(m.high), style: mutedStyle), 2),
            cell(Text(formatRate(m.low), style: mutedStyle), 2),
            cell(_changePill(m.changePercent), 2),
          ]),
      ];
    }

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(24, 20, 24, 16),
            child: Wrap(
              alignment: WrapAlignment.spaceBetween,
              crossAxisAlignment: WrapCrossAlignment.center,
              runSpacing: 12,
              spacing: 16,
              children: [
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      _tableDaily
                          ? AppStrings.dailyRates
                          : AppStrings.monthlyRates,
                      style: const TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      _tableDaily
                          ? AppStrings.dailyRatesSub(from, to)
                          : AppStrings.monthlyRatesSub(from, to),
                      style: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
                _Segmented(
                  labels: const [AppStrings.viewDaily, AppStrings.viewMonthly],
                  selected: _tableDaily ? 0 : 1,
                  onSelected: (i) => setState(() {
                    _tableDaily = i == 0;
                    _dayPage = 0;
                  }),
                ),
              ],
            ),
          ),
          LayoutBuilder(
            builder: (context, c) {
              final table = Column(children: [header, ...rows]);
              if (c.maxWidth >= 600) return table;
              return SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: SizedBox(width: 600, child: table),
              );
            },
          ),
          ?footer,
        ],
      ),
    );
  }
  Widget _changePill(double? percent) {
    if (percent == null) {
      return const Text(
        '—',
        style: TextStyle(fontSize: 14, color: AppColors.textMuted),
      );
    }
    final rounded = double.parse(percent.abs().toStringAsFixed(2));
    final up = percent > 0 && rounded != 0;
    final down = percent < 0 && rounded != 0;
    final color = up
        ? AppColors.income
        : down
        ? AppColors.expense
        : AppColors.textSecondary;
    final background = up
        ? AppColors.incomeTile
        : down
        ? AppColors.expenseTile
        : AppColors.chipBackground;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Text(
        '${up ? '▲ ' : down ? '▼ ' : ''}${formatPercent(percent)}',
        style: TextStyle(
          fontSize: 12,
          fontWeight: FontWeight.w600,
          color: color,
        ),
      ),
    );
  }

  // ---------- main currency changes ----------

  Widget _changesCard(List<CurrencyChange> changes) {
    String symbolOf(String code) =>
        _currencies.where((c) => c.code == code).firstOrNull?.symbol ?? code;

    return _Card(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Padding(
            padding: EdgeInsets.fromLTRB(24, 20, 24, 16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  AppStrings.currencyChangesTitle,
                  style: TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
                SizedBox(height: 4),
                Text(
                  AppStrings.currencyChangesSubtitle,
                  style: TextStyle(
                    fontSize: 13,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ),
          for (var i = 0; i < changes.length; i++) ...[
            const Divider(height: 1, color: AppColors.border),
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
              child: Row(
                children: [
                  Container(
                    width: 36,
                    height: 36,
                    alignment: Alignment.center,
                    decoration: const BoxDecoration(
                      color: AppColors.iconTile,
                      shape: BoxShape.circle,
                    ),
                    child: Text(
                      symbolOf(changes[i].currency),
                      style: const TextStyle(
                        fontSize: 15,
                        color: AppColors.iconTileIcon,
                      ),
                    ),
                  ),
                  const SizedBox(width: 16),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          changes[i].previous == null
                              ? AppStrings.mainSetTo(changes[i].currency)
                              : AppStrings.mainChangedTo(
                                  changes[i].currency,
                                  changes[i].previous!,
                                ),
                          style: const TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w600,
                            color: AppColors.textPrimary,
                          ),
                        ),
                        const SizedBox(height: 2),
                        Text(
                          dayMonthYear(changes[i].changedAt),
                          style: const TextStyle(
                            fontSize: 13,
                            color: AppColors.textSecondary,
                          ),
                        ),
                      ],
                    ),
                  ),
                  if (i == 0)
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 10,
                        vertical: 4,
                      ),
                      decoration: BoxDecoration(
                        color: AppColors.successBanner,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: const Text(
                        AppStrings.currentBadge,
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w600,
                          color: AppColors.income,
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ],
          Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
            decoration: const BoxDecoration(
              color: AppColors.summaryTile,
              border: Border(top: BorderSide(color: AppColors.border)),
              borderRadius: BorderRadius.vertical(bottom: Radius.circular(16)),
            ),
            child: Wrap(
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                const Text(
                  AppStrings.wantToSwitch,
                  style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
                ),
                MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () => context.go('/settings'),
                    child: const Text(
                      AppStrings.settingsCurrencyLink,
                      style: TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        color: AppColors.income,
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

// ---------- pieces ----------

class _TopBar extends StatelessWidget {
  final VoidCallback onLogOut;
  const _TopBar({required this.onLogOut});

  @override
  Widget build(BuildContext context) {
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(8));
    return Container(
      height: 90,
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 56),
      decoration: const BoxDecoration(
        border: Border(bottom: BorderSide(color: AppColors.border)),
      ),
      child: Row(
        children: [
          OutlinedButton.icon(
            onPressed: () => context.go('/settings'),
            icon: const Icon(Icons.arrow_back, size: 16),
            label: const Text(AppStrings.backToSettings),
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.textPrimary,
              backgroundColor: AppColors.surface,
              side: const BorderSide(color: AppColors.fieldBorder),
              minimumSize: const Size(0, 42),
              padding: const EdgeInsets.symmetric(horizontal: 16),
              shape: shape,
              textStyle: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w500,
              ),
            ),
          ),
          const SizedBox(width: 16),
          Container(width: 1, height: 24, color: AppColors.border),
          const SizedBox(width: 16),
          MouseRegion(
            cursor: SystemMouseCursors.click,
            child: GestureDetector(
              onTap: () => context.go('/settings'),
              child: const Text(
                AppStrings.navSettings,
                style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
              ),
            ),
          ),
          const Padding(
            padding: EdgeInsets.symmetric(horizontal: 8),
            child: Text(
              '›',
              style: TextStyle(fontSize: 13, color: AppColors.textMuted),
            ),
          ),
          const Text(
            AppStrings.currencyHistory,
            style: TextStyle(fontSize: 13, color: AppColors.textPrimary),
          ),
          const Spacer(),
          OutlinedButton(
            onPressed: onLogOut,
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.textPrimary,
              side: const BorderSide(color: AppColors.fieldBorder),
              minimumSize: const Size(0, 42),
              padding: const EdgeInsets.symmetric(horizontal: 18),
              shape: shape,
              textStyle: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w500,
              ),
            ),
            child: const Text(AppStrings.logOut),
          ),
        ],
      ),
    );
  }
}

/// Pill with two or three choices, like the 3 / 6 / 12 months switch of the design.
class _Segmented extends StatelessWidget {
  final List<String> labels;
  final int selected;
  final ValueChanged<int> onSelected;

  const _Segmented({
    required this.labels,
    required this.selected,
    required this.onSelected,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.segmentedBackground,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          for (var i = 0; i < labels.length; i++)
            MouseRegion(
              cursor: SystemMouseCursors.click,
              child: GestureDetector(
                onTap: () => onSelected(i),
                child: Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 16,
                    vertical: 8,
                  ),
                  decoration: BoxDecoration(
                    color: i == selected
                        ? AppColors.surface
                        : Colors.transparent,
                    borderRadius: BorderRadius.circular(8),
                  ),
                  child: Text(
                    labels[i],
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: i == selected
                          ? FontWeight.w600
                          : FontWeight.w400,
                      color: i == selected
                          ? AppColors.textPrimary
                          : AppColors.textSecondary,
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

/// "Showing 1–10 of 183" and « 1 2 3 … 19 » under a long table.
class _Pager extends StatelessWidget {
  final String label;
  final int page; // from 0
  final int pages;
  final ValueChanged<int> onPage;

  const _Pager({
    required this.label,
    required this.page,
    required this.pages,
    required this.onPage,
  });

  /// Page numbers to show; -1 is a gap ("…").
  List<int> _items() {
    if (pages <= 7) return [for (var i = 0; i < pages; i++) i];
    final keep = <int>{0, pages - 1, page - 1, page, page + 1};
    if (page <= 2) keep.addAll([1, 2, 3]);
    if (page >= pages - 3) keep.addAll([pages - 4, pages - 3, pages - 2]);
    final sorted = keep.where((i) => i >= 0 && i < pages).toList()..sort();
    final items = <int>[];
    for (var i = 0; i < sorted.length; i++) {
      if (i > 0 && sorted[i] - sorted[i - 1] > 1) items.add(-1);
      items.add(sorted[i]);
    }
    return items;
  }

  Widget _box(Widget child, {bool selected = false, VoidCallback? onTap}) {
    return MouseRegion(
      cursor: onTap == null ? MouseCursor.defer : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: onTap,
        child: Container(
          constraints: const BoxConstraints(minWidth: 32),
          height: 32,
          padding: const EdgeInsets.symmetric(horizontal: 8),
          alignment: Alignment.center,
          decoration: BoxDecoration(
            color: selected ? AppColors.primary : Colors.transparent,
            borderRadius: BorderRadius.circular(8),
          ),
          child: child,
        ),
      ),
    );
  }

  Widget _arrow(IconData icon, int target) {
    final enabled = target >= 0 && target < pages;
    return _box(
      Icon(
        icon,
        size: 20,
        color: enabled ? AppColors.textPrimary : AppColors.border,
      ),
      onTap: enabled ? () => onPage(target) : null,
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        const Divider(height: 1, color: AppColors.border),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 12),
          child: Wrap(
            alignment: WrapAlignment.spaceBetween,
            crossAxisAlignment: WrapCrossAlignment.center,
            runSpacing: 8,
            spacing: 16,
            children: [
              Text(
                label,
                style: const TextStyle(
                  fontSize: 13,
                  color: AppColors.textSecondary,
                ),
              ),
              Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  _arrow(Icons.chevron_left, page - 1),
                  for (final i in _items())
                    if (i < 0)
                      _box(
                        const Text(
                          '…',
                          style: TextStyle(
                            fontSize: 13,
                            color: AppColors.textMuted,
                          ),
                        ),
                      )
                    else
                      _box(
                        Text(
                          '${i + 1}',
                          style: TextStyle(
                            fontSize: 13,
                            fontWeight: i == page
                                ? FontWeight.w600
                                : FontWeight.w400,
                            color: i == page
                                ? AppColors.onPrimary
                                : AppColors.textPrimary,
                          ),
                        ),
                        selected: i == page,
                        onTap: i == page ? null : () => onPage(i),
                      ),
                  _arrow(Icons.chevron_right, page + 1),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _Card extends StatelessWidget {
  final Widget child;
  const _Card({required this.child});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
      ),
      child: child,
    );
  }
}

class _StatCard extends StatelessWidget {
  final String title;
  final String value;
  final String? unit;
  final String? caption;
  final Color captionColor;

  const _StatCard({
    required this.title,
    required this.value,
    this.unit,
    this.caption,
    this.captionColor = AppColors.textSecondary,
  });

  @override
  Widget build(BuildContext context) {
    return _Card(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: ConstrainedBox(
          // the three cards keep one height even when one has no caption
          constraints: const BoxConstraints(minHeight: 100),
          child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              title,
              style: const TextStyle(fontSize: 13, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 8),
            Wrap(
              crossAxisAlignment: WrapCrossAlignment.end,
              spacing: 6,
              children: [
                Text(
                  value,
                  style: const TextStyle(
                    fontSize: 28,
                    fontWeight: FontWeight.w500,
                    color: AppColors.textPrimary,
                  ),
                ),
                if (unit != null)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 4),
                    child: Text(
                      unit!,
                      style: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ),
              ],
            ),
            if (caption != null) ...[
              const SizedBox(height: 8),
              Text(
                caption!,
                style: TextStyle(fontSize: 12, color: captionColor),
              ),
            ],
          ],
          ),
        ),
      ),
    );
  }
}

/// Loading, error, empty and "no main currency" all use this card.
class _MessageCard extends StatelessWidget {
  final bool loading;
  final IconData? icon;
  final String title;
  final String? message;
  final String? actionLabel;
  final IconData? actionIcon;
  final VoidCallback? onAction;

  const _MessageCard({
    this.loading = false,
    this.icon,
    required this.title,
    this.message,
    this.actionLabel,
    this.actionIcon,
    this.onAction,
  });

  @override
  Widget build(BuildContext context) {
    final isError = icon == Icons.error_outline;
    return _Card(
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 48),
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 520),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (loading)
                  const SizedBox(
                    width: 20,
                    height: 20,
                    child: CircularProgressIndicator(
                      strokeWidth: 2,
                      color: AppColors.textMuted,
                    ),
                  )
                else if (icon != null)
                  Container(
                    width: 56,
                    height: 56,
                    decoration: BoxDecoration(
                      color: isError ? AppColors.errorTile : AppColors.iconTile,
                      shape: BoxShape.circle,
                    ),
                    child: Icon(
                      icon,
                      size: 26,
                      color: isError
                          ? AppColors.errorIcon
                          : AppColors.iconTileIcon,
                    ),
                  ),
                const SizedBox(height: 16),
                Text(
                  title,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontSize: loading ? 14 : 20,
                    fontWeight: loading ? FontWeight.w400 : FontWeight.w600,
                    color: loading
                        ? AppColors.textSecondary
                        : AppColors.textPrimary,
                  ),
                ),
                if (message != null) ...[
                  const SizedBox(height: 8),
                  Text(
                    message!,
                    textAlign: TextAlign.center,
                    style: const TextStyle(
                      fontSize: 14,
                      height: 1.5,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
                if (actionLabel != null && onAction != null) ...[
                  const SizedBox(height: 20),
                  FilledButton.icon(
                    onPressed: onAction,
                    icon: Icon(actionIcon ?? Icons.arrow_forward, size: 16),
                    label: Text(actionLabel!),
                    style: FilledButton.styleFrom(
                      backgroundColor: AppColors.primary,
                      foregroundColor: AppColors.onPrimary,
                      minimumSize: const Size(0, 44),
                      padding: const EdgeInsets.symmetric(horizontal: 20),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(8),
                      ),
                      textStyle: const TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
