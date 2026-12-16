enum AmountState { empty, invalid, ok }

final _pattern = RegExp(r'^\d+(\.\d{1,2})?$');

/// "2,800.00" and "2800" are fine; the commas are dropped.
String _clean(String raw) => raw.trim().replaceAll(',', '');

AmountState amountState(String raw) {
  final text = _clean(raw);
  if (text.isEmpty) return AmountState.empty;
  return _pattern.hasMatch(text) ? AmountState.ok : AmountState.invalid;
}

/// The number, or null when empty / not a valid amount.
double? parseAmount(String raw) =>
    amountState(raw) == AmountState.ok ? double.parse(_clean(raw)) : null;

/// For filling a text field: 2800 -> "2800.00".
String amountText(double v) => v.toStringAsFixed(2);

/// Rounds to cents, so sums like 0.1 + 0.2 do not leave dust.
double r2(double v) => (v * 100).roundToDouble() / 100;
