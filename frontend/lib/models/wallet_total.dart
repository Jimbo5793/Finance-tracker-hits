/// A wallet the backend could not convert to the main currency (no rate).
class NotConvertedWallet {
  final int id;
  final String name;
  final String currency;
  const NotConvertedWallet({
    required this.id,
    required this.name,
    required this.currency,
  });

  factory NotConvertedWallet.fromJson(Map<String, dynamic> json) =>
      NotConvertedWallet(
        id: (json['id'] as num).toInt(),
        name: json['name'] as String,
        currency: json['currency'] as String,
      );
}

/// Answer of GET /wallets/total. [total] is null when some wallet has no rate:
/// [notConverted] names those wallets and [message] says why. A total that
/// leaves a wallet out is never sent.
class WalletTotal {
  final String currency;
  final double? total;
  final List<NotConvertedWallet> notConverted;
  final String? message;

  const WalletTotal({
    required this.currency,
    required this.total,
    required this.notConverted,
    required this.message,
  });

  factory WalletTotal.fromJson(Map<String, dynamic> json) => WalletTotal(
    currency: json['currency'] as String,
    total: (json['total'] as num?)?.toDouble(),
    notConverted: [
      for (final e in (json['notConverted'] as List<dynamic>? ?? const []))
        NotConvertedWallet.fromJson(e as Map<String, dynamic>),
    ],
    message: json['message'] as String?,
  );
}
