import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/settings_repository.dart';
import '../models/conversion_preview.dart';
import '../models/currency.dart';
import '../models/wallet.dart';
import '../widgets/error_banner.dart';

/// Lines of the "what changes" list that depend on what the backend really does.
/// Switch one off here if it turns out not to be true.
const _showPlanLine = true; // shown only when the user has a plan this month
const _showPastMonthsLine = true; // waiting for the backend to confirm it

/// "Change main currency to RUB?" Completes with true once the new currency is saved.
Future<bool?> showChangeCurrencyDialog(
  BuildContext context, {
  required SettingsRepository settings,
  required Currency from,
  required Currency to,
  Wallet? wallet,
}) {
  return showDialog<bool>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => ChangeCurrencyDialog(
      settings: settings,
      from: from,
      to: to,
      wallet: wallet,
    ),
  );
}

class ChangeCurrencyDialog extends StatefulWidget {
  final SettingsRepository settings;
  final Currency from;
  final Currency to;

  /// A wallet in the old currency, for the "Wallets keep their own currency" line.
  final Wallet? wallet;

  const ChangeCurrencyDialog({
    super.key,
    required this.settings,
    required this.from,
    required this.to,
    this.wallet,
  });

  @override
  State<ChangeCurrencyDialog> createState() => _ChangeCurrencyDialogState();
}

class _ChangeCurrencyDialogState extends State<ChangeCurrencyDialog> {
  ConversionPreview? _rate;
  bool _rateLoading = true;
  bool _hasPlan = false;
  bool _saving = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _loadInfo();
  }

  Future<void> _loadInfo() async {
    final rateFuture = widget.settings
        .getRate(widget.from.code, widget.to.code)
        .then<ConversionPreview?>((r) => r, onError: (_) => null);
    final planFuture = widget.settings.hasCurrentPlan();
    final rate = await rateFuture;
    final plan = await planFuture;
    if (!mounted) return;
    setState(() {
      _rate = rate;
      _hasPlan = plan;
      _rateLoading = false;
    });
  }

  Future<void> _confirm() async {
    if (_saving) return; // a second click while the request runs does nothing
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      await widget.settings.setPrimaryCurrency(widget.to.code);
      if (!mounted) return;
      Navigator.of(context).pop(true);
    } on SettingsException {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = AppStrings.saveFailed;
      });
    }
  }

  static String _rateText(double rate) =>
      rate >= 1 ? rate.toStringAsFixed(2) : rate.toStringAsFixed(4);

  @override
  Widget build(BuildContext context) {
    final to = widget.to.code;
    final wallet = widget.wallet;

    return PopScope(
      canPop: !_saving,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 560,
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: Text(
                        AppStrings.changeCurrencyTitle(to),
                        style: const TextStyle(
                          fontSize: 26,
                          fontWeight: FontWeight.w500,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      tooltip: AppStrings.cancel,
                      onPressed: _saving
                          ? null
                          : () => Navigator.of(context).pop(false),
                      icon: const Icon(
                        Icons.close,
                        size: 20,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Text(
                  AppStrings.changeCurrencySubtitle(to),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
                const SizedBox(height: 20),
                _rateBox(),
                const SizedBox(height: 20),
                _Bullet(Icons.bar_chart, AppStrings.totalsShownIn(to)),
                if (_showPlanLine && _hasPlan)
                  _Bullet(Icons.event_note, AppStrings.planConverted(to)),
                _Bullet(
                  Icons.account_balance_wallet_outlined,
                  wallet == null
                      ? AppStrings.walletsKeepCurrencyShort
                      : AppStrings.walletsKeepCurrency(
                          wallet.name,
                          wallet.currency,
                        ),
                ),
                if (_showPastMonthsLine)
                  const _Bullet(Icons.history, AppStrings.pastMonthsRate),
                if (_error != null) ...[
                  const SizedBox(height: 20),
                  ErrorBanner(message: _error!),
                ],
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
                Row(
                  mainAxisAlignment: MainAxisAlignment.end,
                  children: [
                    OutlinedButton(
                      onPressed: _saving
                          ? null
                          : () => Navigator.of(context).pop(false),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: AppColors.textPrimary,
                        backgroundColor: AppColors.surface,
                        side: const BorderSide(color: AppColors.fieldBorder),
                        minimumSize: const Size(0, 46),
                        padding: const EdgeInsets.symmetric(horizontal: 22),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(8),
                        ),
                        textStyle: const TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      child: const Text(AppStrings.cancel),
                    ),
                    const SizedBox(width: 10),
                    FilledButton(
                      onPressed: _saving ? null : _confirm,
                      style: FilledButton.styleFrom(
                        backgroundColor: AppColors.primary,
                        foregroundColor: AppColors.onPrimary,
                        disabledBackgroundColor: AppColors.buttonDisabled,
                        disabledForegroundColor: AppColors.buttonDisabledText,
                        minimumSize: const Size(0, 46),
                        padding: const EdgeInsets.symmetric(horizontal: 22),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(8),
                        ),
                        textStyle: const TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      child: Text(
                        _saving
                            ? AppStrings.changing
                            : (_error != null
                                  ? AppStrings.tryAgain
                                  : AppStrings.changeTo(to)),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _rateBox() {
    final rate = _rate;
    Widget content;
    if (_rateLoading) {
      content = const Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          SizedBox(
            width: 14,
            height: 14,
            child: CircularProgressIndicator(
              strokeWidth: 1.5,
              color: AppColors.textMuted,
            ),
          ),
          SizedBox(width: 10),
          Text(
            AppStrings.conversionLoading,
            style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
          ),
        ],
      );
    } else if (rate == null) {
      content = const Center(
        child: Text(
          AppStrings.conversionFailed,
          style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
        ),
      );
    } else {
      final today = DateTime.now().toUtc();
      final isToday =
          rate.rateDate.year == today.year &&
          rate.rateDate.month == today.month &&
          rate.rateDate.day == today.day;
      content = Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          _Chip('${widget.from.symbol} 1 ${widget.from.code}'),
          const Padding(
            padding: EdgeInsets.symmetric(horizontal: 12),
            child: Text('=', style: TextStyle(color: AppColors.textSecondary)),
          ),
          _Chip(
            '${widget.to.symbol} ${_rateText(rate.rate)} ${widget.to.code}',
          ),
          const SizedBox(width: 12),
          Text(
            isToday
                ? AppStrings.todaysRate
                : AppStrings.rateOfDay(
                    DateFormat('d MMM yyyy').format(rate.rateDate),
                  ),
            style: const TextStyle(fontSize: 12, color: AppColors.textMuted),
          ),
        ],
      );
    }
    return Container(
      height: 64,
      width: double.infinity,
      decoration: BoxDecoration(
        color: AppColors.summaryTile,
        borderRadius: BorderRadius.circular(12),
      ),
      child: content,
    );
  }
}

class _Chip extends StatelessWidget {
  final String text;
  const _Chip(this.text);

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
      ),
      child: Text(
        text,
        style: const TextStyle(
          fontSize: 14,
          fontWeight: FontWeight.w500,
          color: AppColors.textPrimary,
        ),
      ),
    );
  }
}

class _Bullet extends StatelessWidget {
  final IconData icon;
  final String text;
  const _Bullet(this.icon, this.text);

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, size: 16, color: AppColors.textSecondary),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              text,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
    );
  }
}
