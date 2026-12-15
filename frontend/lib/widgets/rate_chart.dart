import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../utils/rate_stats.dart';

/// One point of the chart: a day (daily view) or a month (monthly view).
class ChartPoint {
  final DateTime date;
  final double value;

  /// First line of the tooltip: "14 Dec 2026" or "Dec (so far)".
  final String title;

  const ChartPoint({
    required this.date,
    required this.value,
    required this.title,
  });
}

/// Line chart of rates over time. The x axis is time: the first month of the
/// range is at the left edge and [end] at the right edge, so a day without a
/// rate is simply a gap. Hover to see a point; without hover the last one shows.
class RateChart extends StatefulWidget {
  /// Oldest first, not empty.
  final List<ChartPoint> points;

  /// Every month of the shown range, oldest first: they label the x axis.
  final List<DateTime> rangeMonths;

  /// The date at the right edge (today for days, the last month for months).
  final DateTime end;

  /// Daily view has hundreds of points, so only the shown one gets a marker.
  final bool showMarkers;

  /// First day of the current month, UTC: its label is bold.
  final DateTime currentMonth;

  /// Code of the currency the values are in (RUB), shown in the tooltip.
  final String currency;

  const RateChart({
    super.key,
    required this.points,
    required this.rangeMonths,
    required this.end,
    required this.showMarkers,
    required this.currentMonth,
    required this.currency,
  });

  @override
  State<RateChart> createState() => _RateChartState();
}

class _RateChartState extends State<RateChart> {
  static const _height = 240.0;
  int? _hover;

  List<double> _ticks() {
    var lo = widget.points.first.value;
    var hi = lo;
    for (final p in widget.points) {
      if (p.value < lo) lo = p.value;
      if (p.value > hi) hi = p.value;
    }
    return niceTicks(lo, hi);
  }

  @override
  void didUpdateWidget(RateChart old) {
    super.didUpdateWidget(old);
    _hover = null;
  }

  @override
  Widget build(BuildContext context) {
    final ticks = _ticks();
    return LayoutBuilder(
      builder: (context, constraints) {
        final size = Size(constraints.maxWidth, _height);
        final geometry = _Geometry(
          size,
          widget.points,
          widget.rangeMonths.first,
          widget.end,
          ticks,
        );
        return MouseRegion(
          onHover: (e) {
            final i = geometry.nearest(e.localPosition.dx);
            if (i != _hover) setState(() => _hover = i);
          },
          onExit: (_) => setState(() => _hover = null),
          child: CustomPaint(
            size: size,
            painter: _ChartPainter(
              geometry: geometry,
              rangeMonths: widget.rangeMonths,
              currentMonth: widget.currentMonth,
              currency: widget.currency,
              showMarkers: widget.showMarkers,
              active: _hover ?? widget.points.length - 1,
            ),
          ),
        );
      },
    );
  }
}

class _Geometry {
  static const left = 44.0;
  static const right = 12.0;
  static const top = 12.0;
  static const bottom = 28.0;
  static const inset = 12.0;

  final Size size;
  final List<ChartPoint> points;
  final DateTime start;
  final DateTime end;
  final List<double> ticks;

  _Geometry(this.size, this.points, this.start, this.end, this.ticks);

  double get plotLeft => left;
  double get plotRight => size.width - right;
  double get plotTop => top;
  double get plotBottom => size.height - bottom;
  double get lo => ticks.first;
  double get hi => ticks.last;

  double xForDate(DateTime d) {
    final a = plotLeft + inset;
    final b = plotRight - inset;
    final span = end.difference(start).inDays;
    if (span <= 0) return (a + b) / 2;
    final f = (d.difference(start).inDays / span).clamp(0.0, 1.0).toDouble();
    return a + (b - a) * f;
  }

  double yForValue(double v) =>
      plotBottom - (v - lo) / (hi - lo) * (plotBottom - plotTop);

  Offset pointFor(ChartPoint p) => Offset(xForDate(p.date), yForValue(p.value));

  /// Index of the point closest to [x].
  int? nearest(double x) {
    int? best;
    var bestDistance = double.infinity;
    for (var i = 0; i < points.length; i++) {
      final d = (xForDate(points[i].date) - x).abs();
      if (d < bestDistance) {
        bestDistance = d;
        best = i;
      }
    }
    return best;
  }
}

class _ChartPainter extends CustomPainter {
  final _Geometry geometry;
  final List<DateTime> rangeMonths;
  final DateTime currentMonth;
  final String currency;
  final bool showMarkers;
  final int active;

  _ChartPainter({
    required this.geometry,
    required this.rangeMonths,
    required this.currentMonth,
    required this.currency,
    required this.showMarkers,
    required this.active,
  });

  static const _line = AppColors.income;

  TextPainter _text(String text, TextStyle style) => TextPainter(
    text: TextSpan(text: text, style: style),
    textDirection: TextDirection.ltr,
  )..layout();

  bool _isCurrent(DateTime m) =>
      m.year == currentMonth.year && m.month == currentMonth.month;

  @override
  void paint(Canvas canvas, Size size) {
    final g = geometry;
    final points = g.points;
    final grid = Paint()
      ..color = AppColors.border
      ..strokeWidth = 1;

    // grid lines and y labels
    final step = g.ticks.length > 1 ? g.ticks[1] - g.ticks[0] : 1.0;
    final decimals = axisDecimals(step);
    const axisStyle = TextStyle(fontSize: 11, color: AppColors.textMuted);
    for (final t in g.ticks) {
      final y = g.yForValue(t);
      canvas.drawLine(Offset(g.plotLeft, y), Offset(g.plotRight, y), grid);
      final tp = _text(fixed(t, decimals), axisStyle);
      tp.paint(canvas, Offset(g.plotLeft - 8 - tp.width, y - tp.height / 2));
    }

    // x labels: the first day of every month of the range
    for (final m in rangeMonths) {
      final current = _isCurrent(m);
      final tp = _text(
        monthShort(m),
        TextStyle(
          fontSize: 12,
          fontWeight: current ? FontWeight.w700 : FontWeight.w400,
          color: current ? AppColors.textPrimary : AppColors.textSecondary,
        ),
      );
      tp.paint(canvas, Offset(g.xForDate(m) - tp.width / 2, g.plotBottom + 8));
    }

    final offsets = [for (final p in points) g.pointFor(p)];

    // area and line
    if (offsets.length >= 2) {
      final line = Path()..moveTo(offsets.first.dx, offsets.first.dy);
      for (final o in offsets.skip(1)) {
        line.lineTo(o.dx, o.dy);
      }
      final area = Path.from(line)
        ..lineTo(offsets.last.dx, g.plotBottom)
        ..lineTo(offsets.first.dx, g.plotBottom)
        ..close();
      canvas.drawPath(
        area,
        Paint()..color = AppColors.income.withValues(alpha: 0.08),
      );
      canvas.drawPath(
        line,
        Paint()
          ..color = _line
          ..style = PaintingStyle.stroke
          ..strokeWidth = 2
          ..strokeJoin = StrokeJoin.round,
      );
    }

    // markers
    for (var i = 0; i < offsets.length; i++) {
      final big = i == active;
      if (!showMarkers && !big) continue;
      final radius = big ? 6.0 : 4.0;
      canvas.drawCircle(offsets[i], radius, Paint()..color = AppColors.surface);
      canvas.drawCircle(
        offsets[i],
        radius,
        Paint()
          ..color = _line
          ..style = PaintingStyle.stroke
          ..strokeWidth = 2,
      );
    }

    // tooltip
    if (active >= 0 && active < points.length) {
      final p = points[active];
      final o = offsets[active];
      final t1 = _text(
        p.title,
        const TextStyle(fontSize: 11, color: Color(0xFFB7C9C1)),
      );
      final t2 = _text(
        '${formatRate(p.value)} $currency',
        const TextStyle(
          fontSize: 13,
          fontWeight: FontWeight.w600,
          color: Colors.white,
        ),
      );
      final w = (t1.width > t2.width ? t1.width : t2.width) + 20;
      final h = t1.height + t2.height + 14;
      var x = o.dx - w / 2;
      if (x + w > size.width) x = size.width - w;
      if (x < 0) x = 0;
      var y = o.dy - 14 - h;
      if (y < 0) y = o.dy + 14;
      canvas.drawRRect(
        RRect.fromRectAndRadius(
          Rect.fromLTWH(x, y, w, h),
          const Radius.circular(8),
        ),
        Paint()..color = AppColors.primary,
      );
      t1.paint(canvas, Offset(x + 10, y + 6));
      t2.paint(canvas, Offset(x + 10, y + 6 + t1.height + 2));
    }
  }

  @override
  bool shouldRepaint(_ChartPainter old) => true;
}
