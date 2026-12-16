import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../models/category.dart';
import '../models/recurring_operation.dart';
import '../models/wallet.dart';
import '../utils/money.dart';
import '../utils/ordinal.dart';
import 'emoji_icon.dart';

/// The rows of the "Scheduled operations" panel (header + rows, no card around it).
class RecurringTable extends StatelessWidget {
  final List<RecurringOperation> items;
  final Map<int, Wallet> wallets;
  final Map<int, Category> categories;
  final int? highlightId;

  /// Ids with a pause / resume request running: their switch is disabled.
  final Set<int> busy;
  final void Function(RecurringOperation item, bool active) onToggle;
  final void Function(RecurringOperation item, Offset at) onRowTap;

  const RecurringTable({
    super.key,
    required this.items,
    required this.wallets,
    required this.categories,
    required this.busy,
    required this.onToggle,
    required this.onRowTap,
    this.highlightId,
  });

  static final _dateFormat = DateFormat('d MMM yyyy');

  static const _flexName = 28;
  static const _flexCategory = 16;
  static const _flexWallet = 12;
  static const _flexRepeats = 15;
  static const _flexNext = 11;
  static const _flexAmount = 15;
  static const _flexStatus = 14;

  String _subtitle(RecurringOperation r) {
    if (!r.active) return AppStrings.recurringPaused;
    if (r.isFinished) return AppStrings.recurringFinished;
    if (r.endsOn != null) {
      return AppStrings.recurringEnds(_dateFormat.format(r.endsOn!));
    }
    if (r.maxRuns != null) {
      return AppStrings.recurringPayments(r.runsDone, r.maxRuns!);
    }
    return AppStrings.recurringNoEnd;
  }

  String _amountText(RecurringOperation r) {
    final currency = wallets[r.walletId]?.currency ?? '';
    final signed = r.isIncome ? r.amount : -r.amount;
    return '${formatSigned(signed)} $currency'.trim();
  }

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, box) {
        final compact = box.maxWidth < 1000;
        return Column(
          children: [
            if (!compact) _header(),
            for (var i = 0; i < items.length; i++) ...[
              compact ? _compactRow(items[i]) : _row(items[i]),
              if (i < items.length - 1)
                const Divider(height: 1, color: AppColors.border),
            ],
          ],
        );
      },
    );
  }

  Widget _header() {
    const style = TextStyle(
      fontSize: 12,
      fontWeight: FontWeight.w600,
      letterSpacing: 0.8,
      color: AppColors.textSecondary,
    );
    Widget cell(int flex, String label, {TextAlign align = TextAlign.left}) =>
        Expanded(
          flex: flex,
          child: Text(label, style: style, textAlign: align),
        );
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 28, vertical: 14),
      decoration: const BoxDecoration(
        border: Border(bottom: BorderSide(color: AppColors.border)),
      ),
      child: Row(
        children: [
          cell(_flexName, AppStrings.colName),
          cell(_flexCategory, AppStrings.colCategory),
          cell(_flexWallet, AppStrings.colWallet),
          cell(_flexRepeats, AppStrings.colRepeats),
          cell(_flexNext, AppStrings.colNext),
          Expanded(
            flex: _flexAmount,
            child: const Padding(
              padding: EdgeInsets.only(right: 28),
              child: Text(
                AppStrings.colAmount,
                style: style,
                textAlign: TextAlign.right,
              ),
            ),
          ),
          cell(_flexStatus, AppStrings.colStatus),
        ],
      ),
    );
  }

  Widget _switch(RecurringOperation r) {
    return Switch(
      value: r.active,
      activeTrackColor: AppColors.primary,
      onChanged: busy.contains(r.id) ? null : (v) => onToggle(r, v),
    );
  }

  Widget _row(RecurringOperation r) {
    final wallet = wallets[r.walletId];
    final category = r.categoryId == null ? null : categories[r.categoryId];
    final dim = !r.active;
    Widget faded(Widget child) => Opacity(opacity: dim ? 0.5 : 1, child: child);

    return _HoverRow(
      highlight: r.id == highlightId,
      onTap: (at) => onRowTap(r, at),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 28, vertical: 14),
        child: Row(
          children: [
            Expanded(
              flex: _flexName,
              child: faded(
                Row(
                  children: [
                    _ArrowBadge(income: r.isIncome),
                    const SizedBox(width: 14),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            r.title,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 15,
                              fontWeight: FontWeight.w500,
                              color: AppColors.textPrimary,
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text(
                            _subtitle(r),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 12.5,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ),
            Expanded(
              flex: _flexCategory,
              child: faded(
                Align(
                  alignment: Alignment.centerLeft,
                  child: category == null
                      ? const Text(
                          '—',
                          style: TextStyle(color: AppColors.textMuted),
                        )
                      : _CategoryChip(category: category),
                ),
              ),
            ),
            Expanded(
              flex: _flexWallet,
              child: faded(
                Text(
                  wallet?.name ?? '—',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
            ),
            Expanded(
              flex: _flexRepeats,
              child: faded(
                Text(
                  AppStrings.repeatsMonthly(ordinal(r.day)),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            ),
            Expanded(
              flex: _flexNext,
              child: faded(
                Text(
                  r.nextRunOn == null ? '—' : _dateFormat.format(r.nextRunOn!),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            ),
            Expanded(
              flex: _flexAmount,
              child: faded(
                Padding(
                  padding: const EdgeInsets.only(right: 28),
                  child: Align(
                    alignment: Alignment.centerRight,
                    child: Text(
                      _amountText(r),
                      style: TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w600,
                        color: r.isIncome
                            ? AppColors.income
                            : AppColors.expense,
                      ),
                    ),
                  ),
                ),
              ),
            ),
            Expanded(
              flex: _flexStatus,
              child: Row(
                children: [
                  _switch(r),
                  const SizedBox(width: 6),
                  Flexible(
                    child: Text(
                      r.active
                          ? AppStrings.statusActive
                          : AppStrings.recurringPaused,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 13,
                        color: r.active
                            ? AppColors.textPrimary
                            : AppColors.textSecondary,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  /// Narrow screens: no columns, the details go on one line under the name.
  Widget _compactRow(RecurringOperation r) {
    final wallet = wallets[r.walletId];
    final category = r.categoryId == null ? null : categories[r.categoryId];
    final details = [
      _subtitle(r),
      if (category != null) category.name,
      if (wallet != null) wallet.name,
      AppStrings.repeatsMonthly(ordinal(r.day)),
    ].join(' · ');

    return _HoverRow(
      highlight: r.id == highlightId,
      onTap: (at) => onRowTap(r, at),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
        child: Row(
          children: [
            Opacity(
              opacity: r.active ? 1 : 0.5,
              child: _ArrowBadge(income: r.isIncome),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Opacity(
                opacity: r.active ? 1 : 0.5,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      r.title,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w500,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      details,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 12.5,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
            ),
            const SizedBox(width: 12),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Opacity(
                  opacity: r.active ? 1 : 0.5,
                  child: Text(
                    _amountText(r),
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w600,
                      color: r.isIncome ? AppColors.income : AppColors.expense,
                    ),
                  ),
                ),
                _switch(r),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _ArrowBadge extends StatelessWidget {
  final bool income;
  const _ArrowBadge({required this.income});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: 40,
      height: 40,
      decoration: BoxDecoration(
        color: income ? AppColors.incomeTile : AppColors.expenseTile,
        shape: BoxShape.circle,
      ),
      child: Icon(
        income ? Icons.south_west : Icons.north_east,
        size: 16,
        color: income ? AppColors.income : AppColors.expense,
      ),
    );
  }
}

class _CategoryChip extends StatelessWidget {
  final Category category;
  const _CategoryChip({required this.category});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: AppColors.chipBackground,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          EmojiIcon(emoji: category.icon, size: 14),
          const SizedBox(width: 5),
          Flexible(
            child: Text(
              category.name,
              maxLines: 1,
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
}

/// Green under the mouse, and green for the row that was just created.
class _HoverRow extends StatefulWidget {
  final bool highlight;
  final ValueChanged<Offset> onTap;
  final Widget child;
  const _HoverRow({
    required this.highlight,
    required this.onTap,
    required this.child,
  });

  @override
  State<_HoverRow> createState() => _HoverRowState();
}

class _HoverRowState extends State<_HoverRow> {
  bool _hover = false;

  @override
  Widget build(BuildContext context) {
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      onEnter: (_) => setState(() => _hover = true),
      onExit: (_) => setState(() => _hover = false),
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTapUp: (d) => widget.onTap(d.globalPosition),
        child: Container(
          color: widget.highlight
              ? AppColors.successBanner
              : (_hover ? AppColors.menuSelected : null),
          child: widget.child,
        ),
      ),
    );
  }
}
