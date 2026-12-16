class RecurringOperation {
  final int id;
  final int walletId;
  final String type;
  final String title;
  final double amount;
  final int? categoryId;
  final int? subcategoryId;
  final bool? mandatory;
  final String? comment;

  /// Day of the month, 1-31. Past the end of a short month it runs on the last day.
  final int day;
  final DateTime startsOn;
  final DateTime? endsOn;
  final int? maxRuns;
  final bool countInPlan;
  final bool active;

  /// Null when paused, finished, or past [endsOn].
  final DateTime? nextRunOn;
  final DateTime? lastRunOn;
  final int runsDone;

  const RecurringOperation({
    required this.id,
    required this.walletId,
    required this.type,
    required this.title,
    required this.amount,
    this.categoryId,
    this.subcategoryId,
    this.mandatory,
    this.comment,
    required this.day,
    required this.startsOn,
    this.endsOn,
    this.maxRuns,
    required this.countInPlan,
    required this.active,
    this.nextRunOn,
    this.lastRunOn,
    required this.runsDone,
  });

  bool get isIncome => type.toLowerCase() == 'income';

  /// Switched on and still has a payment coming.
  bool get isRunning => active && nextRunOn != null;

  /// Switched on, but all payments are done (or the end date passed).
  bool get isFinished => active && nextRunOn == null;

  static DateTime? _date(Object? value) =>
      value == null ? null : DateTime.tryParse(value as String);

  factory RecurringOperation.fromJson(Map<String, dynamic> json) =>
      RecurringOperation(
        id: (json['id'] as num).toInt(),
        walletId: (json['walletId'] as num).toInt(),
        type: json['type'] as String,
        title: (json['title'] as String?) ?? '',
        amount: (json['amount'] as num).toDouble(),
        categoryId: (json['categoryId'] as num?)?.toInt(),
        subcategoryId: (json['subcategoryId'] as num?)?.toInt(),
        mandatory: json['mandatory'] as bool?,
        comment: json['comment'] as String?,
        day: (json['day'] as num).toInt(),
        startsOn: DateTime.parse(json['startsOn'] as String),
        endsOn: _date(json['endsOn']),
        maxRuns: (json['maxRuns'] as num?)?.toInt(),
        countInPlan: (json['countInPlan'] as bool?) ?? true,
        active: (json['active'] as bool?) ?? true,
        nextRunOn: _date(json['nextRunOn']),
        lastRunOn: _date(json['lastRunOn']),
        runsDone: (json['runsDone'] as num?)?.toInt() ?? 0,
      );
}
