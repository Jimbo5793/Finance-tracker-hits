import 'dart:async';

import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../data/recurring_repository.dart';
import '../data/wallet_repository.dart';
import '../models/category.dart';
import '../models/recurring_operation.dart';
import '../models/wallet.dart';
import '../utils/money.dart';
import '../utils/ordinal.dart';
import '../widgets/error_banner.dart';
import '../widgets/recurring_table.dart';
import '../widgets/state_panel.dart';
import '../widgets/success_snack_bar.dart';
import 'delete_recurring_dialog.dart';
import 'new_recurring_dialog.dart';

enum _Status { loading, error, loaded }

enum _Filter { all, income, expense }

/// The "Recurring" tab of Plannings. The page header's "+ New recurring" button
/// calls [RecurringTabState.openNew] through a GlobalKey.
class RecurringTab extends StatefulWidget {
  final RecurringRepository recurring;
  final WalletRepository wallets;
  final CategoryRepository categories;

  const RecurringTab({
    super.key,
    required this.recurring,
    required this.wallets,
    required this.categories,
  });

  @override
  State<RecurringTab> createState() => RecurringTabState();
}

class RecurringTabState extends State<RecurringTab> {
  _Status _status = _Status.loading;
  List<RecurringOperation> _items = const [];
  List<Wallet> _walletList = const [];
  Map<int, Wallet> _wallets = const {};
  List<Category> _categoryList = const [];
  Map<int, Category> _categories = const {};

  _Filter _filter = _Filter.all;
  final Set<int> _busy = {};

  /// Green banner after creating, plus the row that is highlighted with it.
  String? _banner;
  int? _highlightId;
  Timer? _bannerTimer;

  /// Red line when a pause / resume fails.
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _bannerTimer?.cancel();
    super.dispose();
  }

  Future<List<Category>> _loadCategories() async {
    try {
      return await widget.categories.getCategories();
    } on CategoryLoadException {
      // Only used for the chips, so the list still works without them.
      return const [];
    }
  }

  Future<void> _load() async {
    setState(() {
      _status = _Status.loading;
      _banner = null;
      _highlightId = null;
      _error = null;
    });
    try {
      final results = await Future.wait<Object>([
        widget.recurring.getAll(),
        widget.wallets.getWallets(),
        _loadCategories(),
      ]);
      if (!mounted) return;
      final wallets = results[1] as List<Wallet>;
      final categories = results[2] as List<Category>;
      setState(() {
        _items = results[0] as List<RecurringOperation>;
        _walletList = wallets;
        _wallets = {for (final w in wallets) w.id: w};
        _categoryList = categories;
        _categories = {for (final c in categories) c.id: c};
        _status = _Status.loaded;
      });
    } on RecurringLoadException {
      if (!mounted) return;
      setState(() => _status = _Status.error);
    } on WalletLoadException {
      if (!mounted) return;
      setState(() => _status = _Status.error);
    }
  }

  // ---------- actions ----------

  Future<void> openNew() async {
    if (_status != _Status.loaded) return;
    final created = await showNewRecurringDialog(
      context,
      recurring: widget.recurring,
      wallets: _walletList,
      categories: _categoryList,
    );
    if (created == null || !mounted) return;

    final currency = _wallets[created.walletId]?.currency ?? '';
    final amount = '${formatBalance(created.amount)} $currency'.trim();
    final next = created.nextRunOn;
    setState(() {
      _items = [..._items, created];
      _filter = _Filter.all; // so the new row cannot be hidden by the filter
      _error = null;
    });
    _showBanner(
      next == null
          ? AppStrings.recurringScheduledNoDate(created.title)
          : AppStrings.recurringScheduled(
              created.title,
              amount,
              DateFormat('EEE, d MMM yyyy').format(next),
            ),
      highlight: created.id,
    );
  }

  void _showBanner(String text, {int? highlight}) {
    setState(() {
      _banner = text;
      _highlightId = highlight;
    });
    _bannerTimer?.cancel();
    _bannerTimer = Timer(const Duration(seconds: 6), () {
      if (mounted) {
        setState(() {
          _banner = null;
          _highlightId = null;
        });
      }
    });
  }

  Future<void> _toggle(RecurringOperation item, bool active) async {
    if (_busy.contains(item.id)) return;
    setState(() {
      _busy.add(item.id);
      _error = null;
      _banner = null;
      _highlightId = null;
    });
    try {
      final updated = await widget.recurring.setActive(item.id, active);
      if (!mounted) return;
      setState(() {
        _busy.remove(item.id);
        _items = [for (final i in _items) i.id == updated.id ? updated : i];
      });
    } on RecurringChangeException catch (e) {
      if (!mounted) return;
      setState(() {
        _busy.remove(item.id);
        if (e.isNotFound) {
          _items = _items.where((i) => i.id != item.id).toList();
          _error = e.message ?? AppStrings.recurringGone;
        } else {
          _error = e.message ?? AppStrings.recurringUpdateFailed;
        }
      });
    }
  }

  Future<void> _delete(RecurringOperation item) async {
    final gone = await showDeleteRecurringDialog(
      context,
      item: item,
      recurring: widget.recurring,
    );
    if (gone != true || !mounted) return;
    setState(() {
      _items = _items.where((i) => i.id != item.id).toList();
      _banner = null;
      _highlightId = null;
      _error = null;
    });
  }

  /// Small menu at the click position. Only Delete: there is no edit endpoint.
  Future<void> _openMenu(RecurringOperation item, Offset at) async {
    final overlay =
        Navigator.of(context).overlay!.context.findRenderObject() as RenderBox;
    final local = overlay.globalToLocal(at);

    final picked = await showMenu<bool>(
      context: context,
      position: RelativeRect.fromRect(
        local & Size.zero,
        Offset.zero & overlay.size,
      ),
      color: AppColors.surface,
      surfaceTintColor: Colors.transparent,
      elevation: 6,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: AppColors.border),
      ),
      items: const [
        PopupMenuItem<bool>(
          value: true,
          child: Row(
            children: [
              Icon(Icons.delete_outline, size: 18, color: AppColors.expense),
              SizedBox(width: 12),
              Text(
                AppStrings.menuDelete,
                style: TextStyle(fontSize: 14, color: AppColors.expense),
              ),
            ],
          ),
        ),
      ],
    );
    if (picked == true && mounted) _delete(item);
  }

  // ---------- numbers for the three cards ----------

  List<RecurringOperation> _running(bool income) => [
    for (final r in _items)
      if (r.isRunning && r.isIncome == income) r,
  ];

  /// Sum per currency, because a schedule has no currency of its own: it is the wallet's.
  Map<String, double> _monthly(List<RecurringOperation> list) {
    final totals = <String, double>{};
    for (final r in list) {
      final currency = _wallets[r.walletId]?.currency ?? '';
      totals[currency] = (totals[currency] ?? 0) + r.amount;
    }
    return totals;
  }

  RecurringOperation? get _nextUp {
    RecurringOperation? best;
    for (final r in _items) {
      if (!r.isRunning) continue;
      if (best == null || r.nextRunOn!.isBefore(best.nextRunOn!)) best = r;
    }
    return best;
  }

  int _daysUntil(DateTime date) {
    final now = DateTime.now().toUtc();
    final today = DateTime.utc(now.year, now.month, now.day);
    return DateTime.utc(
      date.year,
      date.month,
      date.day,
    ).difference(today).inDays;
  }

  String _countText(List<RecurringOperation> running, bool income) {
    if (running.isEmpty) return AppStrings.recurringNoneActive;
    final paused = _items
        .where((r) => !r.active && r.isIncome == income)
        .length;
    final parts = [
      if (running.length == 1)
        '${AppStrings.recurringActiveCount(1)} · ${AppStrings.recurringOnDay(running.first.title, ordinal(running.first.day))}'
      else
        AppStrings.recurringActiveCount(running.length),
      if (paused > 0) AppStrings.recurringPausedCount(paused),
    ];
    return parts.join(' · ');
  }

  List<String> _moneyLines(Map<String, double> totals, {required bool income}) {
    if (totals.isEmpty) return [formatBalance(0)];
    return [
      for (final e in totals.entries)
        '${formatSigned(income ? e.value : -e.value)} ${e.key}'.trim(),
    ];
  }

  List<RecurringOperation> get _visible => [
    for (final r in _items)
      if (_filter == _Filter.all ||
          (_filter == _Filter.income && r.isIncome) ||
          (_filter == _Filter.expense && !r.isIncome))
        r,
  ];

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    switch (_status) {
      case _Status.loading:
        return const Padding(
          padding: EdgeInsets.symmetric(vertical: 72),
          child: Center(
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                SizedBox(
                  width: 14,
                  height: 14,
                  child: CircularProgressIndicator(
                    strokeWidth: 1.5,
                    color: AppColors.textMuted,
                  ),
                ),
                SizedBox(width: 10),
                Text(
                  AppStrings.recurringLoading,
                  style: TextStyle(
                    fontSize: 13,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ),
        );

      case _Status.error:
        return StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.recurringLoadFailed,
          message: AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: _load,
        );

      case _Status.loaded:
        if (_items.isEmpty) {
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              if (_error != null) ...[
                ErrorBanner(message: _error!),
                const SizedBox(height: 24),
              ],
              StatePanel(
                icon: Icons.repeat,
                tileColor: AppColors.iconTile,
                iconColor: AppColors.iconTileIcon,
                title: AppStrings.recurringEmptyTitle,
                message: AppStrings.recurringEmptyMessage,
                buttonLabel: AppStrings.newRecurringOperation,
                buttonIcon: Icons.add,
                onPressed: openNew,
              ),
            ],
          );
        }
        return _content();
    }
  }

  Widget _content() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (_banner != null) ...[
          _Notice(message: _banner!),
          const SizedBox(height: 24),
        ],
        if (_error != null) ...[
          ErrorBanner(message: _error!),
          const SizedBox(height: 24),
        ],
        _cards(),
        const SizedBox(height: 24),
        _panel(),
      ],
    );
  }

  Widget _cards() {
    final incomeRunning = _running(true);
    final expenseRunning = _running(false);
    final next = _nextUp;

    final income = _SummaryCard(
      label: AppStrings.recurringIncomeCard,
      lines: _moneyLines(_monthly(incomeRunning), income: true),
      color: AppColors.income,
      sub: _countText(incomeRunning, true),
    );
    final expense = _SummaryCard(
      label: AppStrings.recurringExpenseCard,
      lines: _moneyLines(_monthly(expenseRunning), income: false),
      color: AppColors.expense,
      sub: _countText(expenseRunning, false),
    );

    final _SummaryCard nextCard;
    if (next == null) {
      nextCard = const _SummaryCard(
        label: AppStrings.recurringNextUpLabel,
        lines: ['—'],
        color: AppColors.textPrimary,
        sub: AppStrings.recurringNothingScheduled,
        tinted: true,
      );
    } else {
      final wallet = _wallets[next.walletId];
      final date = next.nextRunOn!;
      nextCard = _SummaryCard(
        label: AppStrings.recurringNextUp(next.title),
        lines: [
          '${formatSigned(next.isIncome ? next.amount : -next.amount)} ${wallet?.currency ?? ''}'
              .trim(),
        ],
        color: next.isIncome ? AppColors.income : AppColors.expense,
        sub: [
          DateFormat('EEE, d MMM yyyy').format(date),
          AppStrings.recurringIn(_daysUntil(date)),
          if (wallet != null) wallet.name,
        ].join(' · '),
        tinted: true,
      );
    }

    return LayoutBuilder(
      builder: (context, box) {
        if (box.maxWidth < 900) {
          return Column(
            children: [
              income,
              const SizedBox(height: 16),
              expense,
              const SizedBox(height: 16),
              nextCard,
            ],
          );
        }
        return IntrinsicHeight(
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Expanded(child: income),
              const SizedBox(width: 16),
              Expanded(child: expense),
              const SizedBox(width: 16),
              Expanded(child: nextCard),
            ],
          ),
        );
      },
    );
  }

  Widget _panel() {
    final rows = _visible;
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
            padding: const EdgeInsets.symmetric(horizontal: 28, vertical: 24),
            child: Wrap(
              alignment: WrapAlignment.spaceBetween,
              crossAxisAlignment: WrapCrossAlignment.center,
              spacing: 16,
              runSpacing: 12,
              children: [
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      AppStrings.scheduledOperations,
                      style: TextStyle(
                        fontSize: 22,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      AppStrings.scheduledSubtitle(_items.length),
                      style: const TextStyle(
                        fontSize: 14,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
                _filterToggle(),
              ],
            ),
          ),
          const Divider(height: 1, color: AppColors.border),
          if (rows.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 56),
              child: Center(
                child: Text(
                  AppStrings.recurringNoMatch,
                  style: TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            )
          else
            RecurringTable(
              items: rows,
              wallets: _wallets,
              categories: _categories,
              highlightId: _highlightId,
              busy: _busy,
              onToggle: _toggle,
              onRowTap: _openMenu,
            ),
        ],
      ),
    );
  }

  Widget _filterToggle() {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.segmentedBackground,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          _segment(AppStrings.filterAll, _Filter.all),
          _segment(AppStrings.income, _Filter.income),
          _segment(AppStrings.expenses, _Filter.expense),
        ],
      ),
    );
  }

  Widget _segment(String label, _Filter filter) {
    final selected = _filter == filter;
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => setState(() => _filter = filter),
        child: Container(
          height: 36,
          padding: const EdgeInsets.symmetric(horizontal: 16),
          alignment: Alignment.center,
          decoration: selected
              ? BoxDecoration(
                  color: AppColors.surface,
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: AppColors.border),
                )
              : null,
          child: Text(
            label,
            style: TextStyle(
              fontSize: 14,
              fontWeight: selected ? FontWeight.w600 : FontWeight.w400,
              color: selected ? AppColors.textPrimary : AppColors.textSecondary,
            ),
          ),
        ),
      ),
    );
  }
}

class _SummaryCard extends StatelessWidget {
  final String label;
  final List<String> lines;
  final Color color;
  final String sub;
  final bool tinted;

  const _SummaryCard({
    required this.label,
    required this.lines,
    required this.color,
    required this.sub,
    this.tinted = false,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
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
          Text(
            label,
            style: const TextStyle(
              fontSize: 13,
              color: AppColors.textSecondary,
            ),
          ),
          const SizedBox(height: 10),
          for (final line in lines)
            Text(
              line,
              style: TextStyle(
                fontSize: 26,
                fontWeight: FontWeight.w600,
                color: color,
              ),
            ),
          const SizedBox(height: 6),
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

class _Notice extends StatelessWidget {
  final String message;
  const _Notice({required this.message});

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
