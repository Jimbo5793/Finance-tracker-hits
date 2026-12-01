/// Answer of GET /exchange-rates/convert: [amount] in [from] is [convertedAmount] in [to].
class ConversionPreview {
  final String from;
  final String to;
  final double amount;
  final double convertedAmount;
  final double rate;
  final DateTime rateDate;

  const ConversionPreview({
    required this.from,
    required this.to,
    required this.amount,
    required this.convertedAmount,
    required this.rate,
    required this.rateDate,
  });

  factory ConversionPreview.fromJson(Map<String, dynamic> json) =>
      ConversionPreview(
        from: json['from'] as String,
        to: json['to'] as String,
        amount: (json['amount'] as num).toDouble(),
        convertedAmount: (json['convertedAmount'] as num).toDouble(),
        rate: (json['rate'] as num).toDouble(),
        rateDate: DateTime.parse(json['rateDate'] as String),
      );
}
