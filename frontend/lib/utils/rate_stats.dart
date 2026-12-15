import 'dart:math';

import 'package:intl/intl.dart';

import '../models/rate_history.dart';

/// The numbers of one calendar month, worked out from its daily rates.
class MonthStat {
  /// First day of the month, UTC.
  final DateTime month;
  final double average;
  final double high;
  final double low;
  final int days;

  /// Against the month before it that has data. Null for the oldest month.
  final double? changePercent;

  const MonthStat({
    required this.month,
    required this.average,
    required this.high,
    required this.low,
    required this.days,
    required this.changePercent,
  });
}

/// Everything the history screen shows, calculated on the device from the
/// daily list (the backend sends no monthly numbers).
class RateStats {
  /// Oldest first.
  final List<DailyRate> daily;

  /// Only months that have at least one rate, oldest first.
  final List<MonthStat> months;

  const RateStats._(this.daily, this.months);

  factory RateStats.from(List<DailyRate> rates) {
    final daily = [...rates]..sort((a, b) => a.date.compareTo(b.date));
    final groups = <DateTime, List<DailyRate>>{};
    for (final r in daily) {
      groups
          .putIfAbsent(DateTime.utc(r.date.year, r.date.month), () => [])
          .add(r);
    }
    final keys = groups.keys.toList()..sort();
    final months = <MonthStat>[];
    double? previousAverage;
    for (final key in keys) {
      final list = groups[key]!;
      final values = [for (final r in list) r.rate];
      final average = values.reduce((a, b) => a + b) / values.length;
      months.add(
        MonthStat(
          month: key,
          average: average,
          high: values.reduce(max),
          low: values.reduce(min),
          days: values.length,
          changePercent: previousAverage == null || previousAverage == 0
              ? null
              : (average - previousAverage) / previousAverage * 100,
        ),
      );
      previousAverage = average;
    }
    return RateStats._(daily, months);
  }

  bool get isEmpty => daily.isEmpty;

  DailyRate get latest => daily.last;
  DailyRate? get previous =>
      daily.length >= 2 ? daily[daily.length - 2] : null;

  DailyRate get lowest => daily.reduce((a, b) => b.rate < a.rate ? b : a);
  DailyRate get highest => daily.reduce((a, b) => b.rate > a.rate ? b : a);

  /// Last month average minus first month average. Null with fewer than two months.
  double? get changeSinceFirst =>
      months.length < 2 ? null : months.last.average - months.first.average;

  double? get changeSinceFirstPercent =>
      months.length < 2 || months.first.average == 0
      ? null
      : changeSinceFirst! / months.first.average * 100;
}

// ---------- number and date text ----------

/// Rates of strong currencies need more decimals (1 JPY is about 0.0065 USD).
int rateDecimals(double v) {
  final a = v.abs();
  if (a >= 1) return 2;
  if (a >= 0.01) return 4;
  return 6;
}

String fixed(double v, int decimals) =>
    NumberFormat(
      decimals > 0 ? '#,##0.${'0' * decimals}' : '#,##0',
    ).format(v);

String formatRate(double v) => fixed(v, rateDecimals(v));

/// "+0.55" / "−0.55" (a real minus sign, like the design).
String formatSigned(double v, int decimals) {
  final text = fixed(v.abs(), decimals);
  if (v > 0 && double.parse(text.replaceAll(',', '')) != 0) return '+$text';
  if (v < 0 && double.parse(text.replaceAll(',', '')) != 0) return '−$text';
  return text;
}

String formatPercent(double v) => '${v.abs().toStringAsFixed(2)}%';

String dayMonth(DateTime d) => DateFormat('d MMM').format(d);
String dayMonthYear(DateTime d) => DateFormat('d MMM yyyy').format(d);
String monthLong(DateTime d) => DateFormat('MMMM').format(d);
String monthYear(DateTime d) => DateFormat('MMMM yyyy').format(d);
String monthShort(DateTime d) => DateFormat('MMM').format(d);
String dayFull(DateTime d) => DateFormat('EEE, d MMM yyyy').format(d);

// ---------- chart axis ----------

/// Round tick values that cover [min]..[max], e.g. 92, 94, 96, 98.
List<double> niceTicks(double min, double max, {int count = 4}) {
  if (min == max) {
    final d = min == 0 ? 1.0 : min.abs() * 0.01;
    min -= d;
    max += d;
  } else {
    final pad = (max - min) * 0.05;
    min -= pad;
    max += pad;
  }
  final raw = (max - min) / (count - 1);
  final mag = pow(10, (log(raw) / ln10).floor()).toDouble();
  final norm = raw / mag;
  final step =
      (norm <= 1
          ? 1.0
          : norm <= 2
          ? 2.0
          : norm <= 2.5
          ? 2.5
          : norm <= 5
          ? 5.0
          : 10.0) *
      mag;
  final lo = (min / step).floor() * step;
  final hi = (max / step).ceil() * step;
  final ticks = <double>[];
  for (var v = lo; v <= hi + step / 1000; v += step) {
    ticks.add(v);
  }
  return ticks;
}

/// How many decimals the tick labels need so that every label is exact.
int axisDecimals(double step) {
  var d = 0;
  while (d < 8) {
    final scaled = step * pow(10, d);
    if ((scaled - scaled.round()).abs() < 1e-9) break;
    d++;
  }
  return d;
}
