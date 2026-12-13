import '../models/wallet.dart';
import 'settings_repository.dart';

/// A user without a main currency gets 409 from plans and totals. Until they
/// choose one in Settings, the currency of their first (oldest) wallet is used.
///
/// Returns the main currency after the call, or null when there is none (no
/// wallets yet, or the backend could not be reached). Never throws.
Future<String?> defaultPrimaryCurrency(
  SettingsRepository settings,
  List<Wallet> wallets,
) async {
  try {
    final current = await settings.getPrimaryCurrency();
    if (current != null || wallets.isEmpty) return current;

    // Wallet ids grow with the creation order.
    final first = wallets.reduce((a, b) => a.id <= b.id ? a : b);
    return await settings.setPrimaryCurrency(first.currency);
  } catch (_) {
    return null; // tried again the next time the wallets are loaded
  }
}
