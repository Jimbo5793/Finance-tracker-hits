import '../models/wallet.dart';
import 'settings_repository.dart';

/// One wallet in the "By wallet" part of the total card.
class BreakdownItem {
  final Wallet wallet;

  /// The balance in the main currency (the wallet's own balance when it is
  /// held in the main currency).
  final double converted;

  /// 0..1: this wallet's part of the sum of all converted balances (absolute
  /// values, so a wallet below 0 still gets a part).
  final double share;

  const BreakdownItem({
    required this.wallet,
    required this.converted,
    required this.share,
  });
}

class TotalBreakdown {
  final String currency;
  final List<BreakdownItem> items;

  /// "1 [currency] = [rate] [rateCurrency]" on [rateDate]. Only filled when
  /// the wallets use exactly one other currency; with several there is no
  /// single rate to show.
  final String? rateCurrency;
  final double? rate;
  final DateTime? rateDate;

  const TotalBreakdown({
    required this.currency,
    required this.items,
    this.rateCurrency,
    this.rate,
    this.rateDate,
  });
}

/// Builds the "By wallet" part from the wallets and today's rates. Every
/// foreign wallet is converted by the backend itself (GET /exchange-rates/convert
/// with the wallet's balance), so the amounts follow its rounding. Returns null
/// when anything cannot be converted: the card then shows only the total.
/// Never throws.
Future<TotalBreakdown?> buildTotalBreakdown(
  SettingsRepository settings,
  String main,
  List<Wallet> wallets,
) async {
  try {
    final foreign = {for (final w in wallets) w.currency}..remove(main);

    final converted = await Future.wait([
      for (final w in wallets) _convert(settings, w, main),
    ]);
    if (converted.any((c) => c == null)) return null;
    final values = [for (final c in converted) c!];

    final rate = foreign.length == 1
        ? await settings.getRate(main, foreign.first)
        : null;

    final sum = values.fold<double>(0, (s, v) => s + v.abs());
    return TotalBreakdown(
      currency: main,
      items: [
        for (var i = 0; i < wallets.length; i++)
          BreakdownItem(
            wallet: wallets[i],
            converted: values[i],
            share: sum == 0 ? 0 : values[i].abs() / sum,
          ),
      ],
      rateCurrency: rate == null ? null : foreign.first,
      rate: rate?.rate,
      rateDate: rate?.rateDate,
    );
  } catch (_) {
    return null;
  }
}

Future<double?> _convert(
  SettingsRepository settings,
  Wallet wallet,
  String main,
) async {
  if (wallet.currency == main) return wallet.balance;
  if (wallet.balance == 0) return 0;

  // The backend converts positive amounts; the sign is put back afterwards.
  final preview = await settings.getRate(
    wallet.currency,
    main,
    amount: wallet.balance.abs(),
  );
  if (preview == null) return null;
  return wallet.balance < 0 ? -preview.convertedAmount : preview.convertedAmount;
}
