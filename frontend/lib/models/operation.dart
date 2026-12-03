class Operation {
  final int id;
  final int walletId;
  final String type;
  final String title;
  final double amount;
  final DateTime date;
  final int? categoryId;
  final int? subcategoryId;
  final bool? mandatory;
  final String? comment;
  final double? taxAmount;

  /// Transfers only. [toAmount], [exchangeRate] and [rateDate] are set only when
  /// the two wallets have different currencies.
  final int? toWalletId;
  final double? toAmount;
  final double? exchangeRate;
  final DateTime? rateDate;

  const Operation({
    required this.id,
    required this.walletId,
    required this.type,
    required this.title,
    required this.amount,
    required this.date,
    this.categoryId,
    this.subcategoryId,
    this.mandatory,
    this.comment,
    this.taxAmount,
    this.toWalletId,
    this.toAmount,
    this.exchangeRate,
    this.rateDate,
  });

  bool get isIncome => type.toLowerCase() == 'income';
  bool get isTransfer => type.toLowerCase() == 'transfer';

  factory Operation.fromJson(Map<String, dynamic> json) => Operation(
    id: (json['id'] as num).toInt(),
    walletId: (json['walletId'] as num).toInt(),
    type: json['type'] as String,
    title: (json['title'] as String?) ?? '',
    amount: (json['amount'] as num).toDouble(),
    date: DateTime.parse(json['date'] as String), // "yyyy-MM-dd"
    categoryId: (json['categoryId'] as num?)?.toInt(),
    subcategoryId: (json['subcategoryId'] as num?)?.toInt(),
    mandatory: json['mandatory'] as bool?,
    comment: json['comment'] as String?,
    taxAmount: (json['taxAmount'] as num?)?.toDouble(),
    toWalletId: (json['toWalletId'] as num?)?.toInt(),
    toAmount: (json['toAmount'] as num?)?.toDouble(),
    exchangeRate: (json['exchangeRate'] as num?)?.toDouble(),
    rateDate: json['rateDate'] == null
        ? null
        : DateTime.tryParse(json['rateDate'] as String),
  );
}
