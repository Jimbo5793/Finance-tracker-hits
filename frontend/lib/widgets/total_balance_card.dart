import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/total_breakdown.dart';
import '../models/wallet_total.dart';
import '../utils/money.dart';
import 'secondary_button.dart';
import 'wallet_card.dart';

/// Colours of the bar and the dots, one per wallet (they repeat after five).
const _segmentColors = [
  Color(0xFF193D32),
  Color(0xFF6FB08A),
  Color(0xFFA8D5BA),
  Color(0xFF2E7D4F),
  Color(0xFFB7C9C1),
];

Color _segmentColor(int index) => _segmentColors[index % _segmentColors.length];

class _CardShell extends StatelessWidget {
  final Widget child;
  const _CardShell({required this.child});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(28),
      decoration: BoxDecoration(
        color: AppColors.successBanner,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: child,
    );
  }
}

/// Shown while the total is loading.
class TotalBalanceCardLoading extends StatelessWidget {
  const TotalBalanceCardLoading({super.key});

  @override
  Widget build(BuildContext context) {
    return const _CardShell(
      child: Row(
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
            AppStrings.loadingTotal,
            style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
          ),
        ],
      ),
    );
  }
}

/// Shown when the total could not be loaded (the wallets below still work).
class TotalBalanceCardError extends StatelessWidget {
  final VoidCallback onRetry;
  const TotalBalanceCardError({super.key, required this.onRetry});

  @override
  Widget build(BuildContext context) {
    return _CardShell(
      child: Row(
        children: [
          const Icon(Icons.cloud_off_outlined, size: 20, color: AppColors.errorIcon),
          const SizedBox(width: 12),
          const Expanded(
            child: Text(
              AppStrings.totalLoadFailed,
              style: TextStyle(fontSize: 14, color: AppColors.textPrimary),
            ),
          ),
          const SizedBox(width: 12),
          SecondaryButton(
            label: AppStrings.retry,
            icon: Icons.refresh,
            onPressed: onRetry,
          ),
        ],
      ),
    );
  }
}

/// The total balance of all wallets in the main currency, with the part of
/// each wallet next to it. When [WalletTotal.total] is null, no number is shown
/// at all: the card says which wallets could not be converted.
class TotalBalanceCard extends StatelessWidget {
  final WalletTotal total;
  final int walletCount;

  /// "€" for EUR; null leaves the symbol out of the "main currency" pill.
  final String? symbol;
  final TotalBreakdown? breakdown;

  const TotalBalanceCard({
    super.key,
    required this.total,
    required this.walletCount,
    this.symbol,
    this.breakdown,
  });

  @override
  Widget build(BuildContext context) {
    final left = _left();
    final right = _right();

    return _CardShell(
      child: LayoutBuilder(
        builder: (context, box) {
          if (right == null) return left;

          if (box.maxWidth >= 860) {
            return Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SizedBox(width: 300, child: left),
                const SizedBox(width: 28),
                Expanded(
                  child: Container(
                    padding: const EdgeInsets.only(left: 28),
                    decoration: const BoxDecoration(
                      border: Border(left: BorderSide(color: AppColors.border)),
                    ),
                    child: right,
                  ),
                ),
              ],
            );
          }
          return Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [left, const SizedBox(height: 24), right],
          );
        },
      ),
    );
  }

  Widget _left() {
    final value = total.total;
    final pill = AppStrings.mainCurrencyPill(total.currency);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Wrap(
          spacing: 10,
          runSpacing: 6,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            const Text(
              AppStrings.totalBalance,
              style: TextStyle(
                fontSize: 11,
                fontWeight: FontWeight.w600,
                letterSpacing: 1.0,
                color: AppColors.textSecondary,
              ),
            ),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
              decoration: BoxDecoration(
                color: AppColors.surface,
                borderRadius: BorderRadius.circular(20),
              ),
              child: Text(
                symbol == null ? pill : '$symbol $pill',
                style: const TextStyle(fontSize: 11, color: AppColors.textPrimary),
              ),
            ),
          ],
        ),
        const SizedBox(height: 12),
        if (value == null) ..._unavailable() else ..._amount(value),
      ],
    );
  }

  List<Widget> _amount(double value) => [
    Row(
      crossAxisAlignment: CrossAxisAlignment.baseline,
      textBaseline: TextBaseline.alphabetic,
      children: [
        Flexible(
          child: Text(
            formatBalance(value),
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(
              fontSize: 48,
              fontWeight: FontWeight.w500,
              height: 1.1,
              color: value < 0 ? AppColors.expense : AppColors.textPrimary,
            ),
          ),
        ),
        const SizedBox(width: 10),
        Text(
          total.currency,
          style: const TextStyle(fontSize: 20, color: AppColors.textSecondary),
        ),
      ],
    ),
    const SizedBox(height: 8),
    Text(
      AppStrings.acrossWallets(walletCount),
      style: const TextStyle(fontSize: 13, color: AppColors.textSecondary),
    ),
  ];

  /// No number: a wrong total is worse than none.
  List<Widget> _unavailable() {
    final names = [for (final w in total.notConverted) '${w.name} (${w.currency})'];
    return [
      const Row(
        children: [
          Icon(Icons.error_outline, size: 20, color: AppColors.errorIcon),
          SizedBox(width: 8),
          Flexible(
            child: Text(
              AppStrings.totalUnavailable,
              style: TextStyle(
                fontSize: 18,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
      const SizedBox(height: 8),
      Text(
        total.message ?? AppStrings.totalNotConverted(names.join(', ')),
        style: const TextStyle(fontSize: 13, color: AppColors.textSecondary),
      ),
    ];
  }

  Widget? _right() {
    final b = breakdown;
    if (total.total == null || b == null || b.items.isEmpty) return null;

    final rate = b.rate;
    final rateLine = (rate == null || b.rateCurrency == null || b.rateDate == null)
        ? null
        : '1 ${b.currency} = ${formatBalance(rate)} ${b.rateCurrency}'
              ' · ${DateFormat('d MMM yyyy', 'en_US').format(b.rateDate!)}';

    final shown = [
      for (var i = 0; i < b.items.length; i++)
        if (b.items[i].share > 0) i,
    ];

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            const Expanded(
              child: Text(
                AppStrings.byWallet,
                style: TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
            ),
            if (rateLine != null)
              Text(
                rateLine,
                style: const TextStyle(fontSize: 12, color: AppColors.textMuted),
              ),
          ],
        ),
        if (shown.isNotEmpty) ...[
          const SizedBox(height: 14),
          ClipRRect(
            borderRadius: BorderRadius.circular(4),
            child: Row(
              children: [
                for (var k = 0; k < shown.length; k++)
                  Expanded(
                    flex: (b.items[shown[k]].share * 1000).round().clamp(1, 1000).toInt(),
                    child: Container(
                      height: 8,
                      margin: EdgeInsets.only(right: k == shown.length - 1 ? 0 : 2),
                      color: _segmentColor(shown[k]),
                    ),
                  ),
              ],
            ),
          ),
        ],
        const SizedBox(height: 18),
        LayoutBuilder(
          builder: (context, box) {
            const gap = 32.0;
            final columns = box.maxWidth >= 520 ? 2 : 1;
            final width = (box.maxWidth - gap * (columns - 1)) / columns;
            return Wrap(
              spacing: gap,
              runSpacing: 16,
              children: [
                for (var i = 0; i < b.items.length; i++)
                  SizedBox(
                    width: width.floorToDouble(),
                    child: _WalletPart(
                      item: b.items[i],
                      main: b.currency,
                      color: _segmentColor(i),
                    ),
                  ),
              ],
            );
          },
        ),
      ],
    );
  }
}

class _WalletPart extends StatelessWidget {
  final BreakdownItem item;
  final String main;
  final Color color;
  const _WalletPart({required this.item, required this.main, required this.color});

  @override
  Widget build(BuildContext context) {
    final wallet = item.wallet;
    final inMain = wallet.currency == main;
    final raw = item.share * 100;
    final percent = raw > 0 && raw < 1 ? '<1' : raw.round().toString();

    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: 10,
          height: 10,
          margin: const EdgeInsets.only(top: 5),
          decoration: BoxDecoration(color: color, shape: BoxShape.circle),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                wallet.name,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
              const SizedBox(height: 2),
              Text(
                '${WalletCard.typeLabel(wallet.type)} · $percent%',
                style: const TextStyle(fontSize: 12, color: AppColors.textSecondary),
              ),
            ],
          ),
        ),
        const SizedBox(width: 10),
        Column(
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            Text(
              '${inMain ? '' : '≈ '}${formatBalance(item.converted)} $main',
              style: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(height: 2),
            Text(
              inMain
                  ? AppStrings.heldIn(wallet.currency)
                  : AppStrings.heldAs(formatBalance(wallet.balance), wallet.currency),
              style: const TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
          ],
        ),
      ],
    );
  }
}
