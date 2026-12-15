/// One day of GET /exchange-rates/history: how much of "to" one unit of "from" was worth.
class DailyRate {
  /// Midnight UTC of the rate's day.
  final DateTime date;
  final double rate;

  const DailyRate({required this.date, required this.rate});

  factory DailyRate.fromJson(Map<String, dynamic> json) {
    final d = DateTime.parse(json['date'] as String);
    return DailyRate(
      date: DateTime.utc(d.year, d.month, d.day),
      rate: (json['rate'] as num).toDouble(),
    );
  }
}

/// One entry of "Your main currency changes". PROPOSED contract, the backend
/// has no such endpoint yet: GET /users/me/primary-currency/history, newest
/// first: [{ "currency": "EUR", "previous": "RUB" or null, "changedAt": "2026-03-12T10:00:00Z" }].
class CurrencyChange {
  final String currency;

  /// The main currency before this change. Null when it was set for the first time.
  final String? previous;
  final DateTime changedAt;

  const CurrencyChange({
    required this.currency,
    required this.previous,
    required this.changedAt,
  });

  factory CurrencyChange.fromJson(Map<String, dynamic> json) => CurrencyChange(
    currency: json['currency'] as String,
    previous: json['previous'] as String?,
    changedAt: DateTime.parse(json['changedAt'] as String).toLocal(),
  );
}
