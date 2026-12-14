import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../models/statistics.dart';
import '../utils/money.dart';
import 'emoji_icon.dart';
import 'stats_common.dart';

const expensePalette = [
  Color(0xFFB03A2E),
  Color(0xFFCC6A4E),
  Color(0xFFE0967A),
  Color(0xFFC98A2B),
  Color(0xFFE3B85C),
  Color(0xFF9AA39E),
  Color(0xFFC5CBC7),
];

const incomePalette = [
  Color(0xFF2E7D4F),
  Color(0xFF6FAF8A),
  Color(0xFFA8D5BA),
  Color(0xFFCDE5D6),
];

Color _colorAt(List<Color> palette, int i) => palette[i % palette.length];

String _percent(double share) {
  final p = share * 100;
  if (p > 0 && p < 0.1) return '<0.1';
  return p.toStringAsFixed(1);
}

/// "Expenses by category" / "Income by category": a title, a segmented bar and
/// one row per category. Expense rows open to show their subcategories.
class CategoryBreakdownCard extends StatelessWidget {
  final String title;
  final String emptyText;
  final CategoryBreakdown data;
  final List<Color> palette;

  /// Expenses are shown with a minus, income with a plus.
  final bool negative;
  final bool expandable;

  const CategoryBreakdownCard({
    super.key,
    required this.title,
    required this.emptyText,
    required this.data,
    required this.palette,
    required this.negative,
    this.expandable = false,
  });

  @override
  Widget build(BuildContext context) {
    final cats = data.categories;
    final subtitle = [
      '${formatBalance(data.total)} ${data.currency}',
      if (cats.isNotEmpty) AppStrings.statsCategories(cats.length),
      if (cats.isNotEmpty && data.transactions != null)
        AppStrings.statsTransactions(data.transactions!),
    ].join(' · ');

    return StatCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            title,
            style: const TextStyle(
              fontSize: 18,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
          const SizedBox(height: 4),
          Text(
            subtitle,
            style: const TextStyle(fontSize: 13, color: AppColors.textSecondary),
          ),
          const SizedBox(height: 16),
          if (cats.isEmpty)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 24),
              child: Text(
                emptyText,
                style: const TextStyle(
                  fontSize: 14,
                  color: AppColors.textSecondary,
                ),
              ),
            )
          else ...[
            _SegmentBar(categories: cats, total: data.total, palette: palette),
            const SizedBox(height: 4),
            for (var i = 0; i < cats.length; i++)
              _CategoryRow(
                category: cats[i],
                color: _colorAt(palette, i),
                share: data.total > 0 ? cats[i].total / data.total : 0,
                currency: data.currency,
                negative: negative,
                expandable: expandable,
                isLast: i == cats.length - 1,
              ),
          ],
        ],
      ),
    );
  }
}

class _SegmentBar extends StatelessWidget {
  final List<CategoryAmount> categories;
  final double total;
  final List<Color> palette;
  const _SegmentBar({
    required this.categories,
    required this.total,
    required this.palette,
  });

  @override
  Widget build(BuildContext context) {
    final parts = <Widget>[];
    for (var i = 0; i < categories.length; i++) {
      final share = total > 0 ? categories[i].total / total : 0.0;
      if (share <= 0) continue;
      if (parts.isNotEmpty) parts.add(const SizedBox(width: 2));
      parts.add(
        Expanded(
          flex: (share * 1000).round().clamp(1, 1000).toInt(),
          child: Container(height: 10, color: _colorAt(palette, i)),
        ),
      );
    }
    if (parts.isEmpty) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(5),
        child: Row(children: parts),
      ),
    );
  }
}

class _CategoryRow extends StatefulWidget {
  final CategoryAmount category;
  final Color color;
  final double share;
  final String currency;
  final bool negative;
  final bool expandable;
  final bool isLast;

  const _CategoryRow({
    required this.category,
    required this.color,
    required this.share,
    required this.currency,
    required this.negative,
    required this.expandable,
    required this.isLast,
  });

  @override
  State<_CategoryRow> createState() => _CategoryRowState();
}

class _CategoryRowState extends State<_CategoryRow> {
  bool _open = false;

  String _amount(double value) =>
      '${formatSigned(widget.negative ? -value : value)} ${widget.currency}';

  @override
  Widget build(BuildContext context) {
    final c = widget.category;
    final hasSubs = widget.expandable && c.subcategories.isNotEmpty;
    final amountColor = widget.negative ? AppColors.expense : AppColors.income;
    final detail = [
      '${_percent(widget.share)}%',
      if (c.transactions != null) AppStrings.statsTransactions(c.transactions!),
    ].join(' · ');

    return Column(
      children: [
        const Divider(height: 1, color: AppColors.border),
        InkWell(
          onTap: hasSubs ? () => setState(() => _open = !_open) : null,
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 12),
            child: Column(
              children: [
                Row(
                  children: [
                    Container(
                      width: 10,
                      height: 10,
                      decoration: BoxDecoration(
                        color: widget.color,
                        shape: BoxShape.circle,
                      ),
                    ),
                    const SizedBox(width: 12),
                    Flexible(child: _Chip(name: c.name, icon: c.icon)),
                    if (hasSubs) ...[
                      const SizedBox(width: 4),
                      Icon(
                        _open ? Icons.expand_less : Icons.expand_more,
                        size: 18,
                        color: AppColors.textMuted,
                      ),
                    ],
                    const SizedBox(width: 12),
                    const Spacer(),
                    Text(
                      _amount(c.total),
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w600,
                        color: amountColor,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(3),
                        child: LinearProgressIndicator(
                          value: widget.share.clamp(0.0, 1.0).toDouble(),
                          minHeight: 6,
                          backgroundColor: AppColors.skeleton,
                          valueColor: AlwaysStoppedAnimation(widget.color),
                        ),
                      ),
                    ),
                    const SizedBox(width: 16),
                    Text(
                      detail,
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
        if (_open)
          for (final s in c.subcategories)
            Padding(
              padding: const EdgeInsets.fromLTRB(22, 0, 0, 10),
              child: Row(
                children: [
                  Expanded(
                    child: Text(
                      s.name,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ),
                  if (s.transactions != null) ...[
                    Text(
                      AppStrings.statsTransactions(s.transactions!),
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textMuted,
                      ),
                    ),
                    const SizedBox(width: 16),
                  ],
                  Text(
                    _amount(s.total),
                    style: TextStyle(fontSize: 13, color: amountColor),
                  ),
                ],
              ),
            ),
      ],
    );
  }
}

class _Chip extends StatelessWidget {
  final String name;
  final String? icon;
  const _Chip({required this.name, required this.icon});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: AppColors.chipBackground,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (icon != null && icon!.isNotEmpty) ...[
            EmojiIcon(emoji: icon!, size: 14),
            const SizedBox(width: 6),
          ],
          Flexible(
            child: Text(
              name,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 13, color: AppColors.textPrimary),
            ),
          ),
        ],
      ),
    );
  }
}