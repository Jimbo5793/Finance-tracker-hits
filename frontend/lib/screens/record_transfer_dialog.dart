import 'dart:async';

import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/operation_repository.dart';
import '../data/wallet_repository.dart';
import '../models/conversion_preview.dart';
import '../models/operation.dart';
import '../models/wallet.dart';
import '../utils/money.dart';
import '../utils/operation_validators.dart';
import '../widgets/form_dialog.dart';
import '../widgets/form_fields.dart';
import '../widgets/primary_button.dart';
import '../widgets/success_snack_bar.dart';
import '../widgets/wallet_card.dart';

/// Opens the transfer form. The money leaves [fromWallet]; the user picks the wallet
/// it goes to. Completes with the new operation, or null if cancelled.
/// [onAddWallet] runs after the form closes when there is no other wallet to
/// send to and the user presses "Add wallet".
Future<Operation?> showRecordTransferDialog(
  BuildContext context, {
  required WalletRepository wallets,
  required OperationRepository operations,
  required Wallet fromWallet,
  VoidCallback? onAddWallet,
}) {
  return showDialog<Operation>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => RecordTransferDialog(
      wallets: wallets,
      operations: operations,
      fromWallet: fromWallet,
      onAddWallet: onAddWallet,
    ),
  );
}

enum _Stage { loading, loadFailed, noOtherWallet, form }

/// Where the conversion preview of a different-currency transfer stands.
enum _Preview { idle, loading, ready, noRate, failed }

class RecordTransferDialog extends StatefulWidget {
  final WalletRepository wallets;
  final OperationRepository operations;
  final Wallet fromWallet;
  final VoidCallback? onAddWallet;

  const RecordTransferDialog({
    super.key,
    required this.wallets,
    required this.operations,
    required this.fromWallet,
    this.onAddWallet,
  });

  @override
  State<RecordTransferDialog> createState() => _RecordTransferDialogState();
}

class _RecordTransferDialogState extends State<RecordTransferDialog> {
  static const _previewDelay = Duration(milliseconds: 500);

  final _amountController = TextEditingController();

  _Stage _stage = _Stage.loading;

  /// Every wallet except the one the money leaves.
  List<Wallet> _targets = const [];
  Wallet? _toWallet;

  // The backend only accepts days of the current month in UTC, so "today" follows UTC.
  late final DateTime _date;

  String? _toWalletError;
  String? _amountError;

  bool _saving = false;
  bool _saveFailed = false;

  // Conversion preview (different-currency transfers only).
  Timer? _previewTimer;
  int _previewSeq = 0; // answers of older requests are ignored
  _Preview _preview = _Preview.idle;
  ConversionPreview? _previewData;
  String? _previewMessage;

  Wallet get _from => widget.fromWallet;

  /// Both wallets chosen and their currencies differ.
  bool get _currencyMismatch =>
      _toWallet != null && _toWallet!.currency != _from.currency;

  /// Save waits for a usable preview: not while it loads, has no rate, or failed.
  bool get _submitBlocked =>
      _currencyMismatch &&
      (_preview == _Preview.loading ||
          _preview == _Preview.noRate ||
          _preview == _Preview.failed);

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _date = DateTime(now.year, now.month, now.day); // today
    _load();
  }

  @override
  void dispose() {
    _previewTimer?.cancel();
    _amountController.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _stage = _Stage.loading);
    try {
      final wallets = await widget.wallets.getWallets();
      if (!mounted) return;
      setState(() {
        _targets = wallets.where((w) => w.id != _from.id).toList();
        _toWallet = null;
        _stage = _targets.isEmpty ? _Stage.noOtherWallet : _Stage.form;
      });
    } on WalletLoadException {
      if (!mounted) return;
      setState(() => _stage = _Stage.loadFailed);
    }
  }

  // ---------- conversion preview ----------

  /// Asks the backend for the converted amount 500 ms after the last change.
  /// Called when the amount or the destination wallet changes, and by "Retry".
  void _schedulePreview({bool immediately = false}) {
    _previewTimer?.cancel();
    final seq = ++_previewSeq;

    final amountText = _amountController.text.trim();
    if (!_currencyMismatch || OperationValidators.amount(amountText) != null) {
      // Same currency, or nothing valid to convert yet.
      setState(() {
        _preview = _Preview.idle;
        _previewData = null;
        _previewMessage = null;
      });
      return;
    }

    setState(() => _preview = _Preview.loading);
    _previewTimer = Timer(
      immediately ? Duration.zero : _previewDelay,
      () => _fetchPreview(seq),
    );
  }

  Future<void> _fetchPreview(int seq) async {
    final to = _toWallet;
    if (to == null) return;
    try {
      final data = await widget.operations.getConversionPreview(
        from: _from.currency,
        to: to.currency,
        amount: double.parse(_amountController.text.trim()),
      );
      if (!mounted || seq != _previewSeq) return;
      setState(() {
        _preview = _Preview.ready;
        _previewData = data;
      });
    } on ConversionRateException catch (e) {
      if (!mounted || seq != _previewSeq) return;
      setState(() {
        _preview = _Preview.noRate;
        _previewData = null;
        _previewMessage = e.message;
      });
    } on ConversionFailedException {
      if (!mounted || seq != _previewSeq) return;
      setState(() {
        _preview = _Preview.failed;
        _previewData = null;
      });
    }
  }

  // ---------- save ----------

  Future<void> _submit() async {
    if (_saving) return; // a second click while the request runs does nothing

    final toWalletError = _toWallet == null
        ? AppStrings.errorToWalletRequired
        : null;
    final raw = _amountController.text;
    final amountError = raw.trim().isEmpty
        ? AppStrings.errorAmountRequiredTransfer
        : OperationValidators.amount(raw);

    setState(() {
      _saveFailed = false;
      _toWalletError = toWalletError;
      _amountError = amountError;
    });

    // Nothing is sent while the form has errors.
    if (toWalletError != null || amountError != null) return;
    if (_submitBlocked) return; // Save is disabled, this is only a safeguard

    setState(() => _saving = true);

    final to = _toWallet!;
    try {
      final transfer = await widget.operations.createTransfer(
        walletId: _from.id,
        toWalletId: to.id,
        title: AppStrings.transferTitle(to.name), // the design has no title field
        amount: double.parse(raw.trim()),
        date: DateFormat('yyyy-MM-dd').format(_date), // today
      );
      if (!mounted) return;

      final sent = '${formatBalance(transfer.amount)} ${_from.currency}';
      final received = transfer.toAmount;
      showSuccessSnackBar(
        context,
        received != null && to.currency != _from.currency
            ? AppStrings.transferDoneConverted(
                sent,
                '${formatBalance(received)} ${to.currency}',
                to.name,
              )
            : AppStrings.transferDoneSame(sent, to.name),
      );
      Navigator.of(context).pop<Operation>(transfer);
    } on CreateOperationException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _applyBackendErrors(e);
      });
    }
  }

  /// Each backend error goes under its own field. Anything else (no connection,
  /// server error) becomes the general "Could not save" banner. Typed values stay.
  void _applyBackendErrors(CreateOperationException e) {
    final errors = e.fieldErrors;
    // There is no From field, so a problem with the source wallet shows under "Wallets".
    _toWalletError =
        errors['towalletid']?.firstOrNull ?? errors['walletid']?.firstOrNull;
    _amountError = errors['amount']?.firstOrNull;
    _saveFailed = _toWalletError == null && _amountError == null;
  }

  void _close() => Navigator.of(context).pop();

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    switch (_stage) {
      case _Stage.loading:
        return _frame([
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 40),
            child: Center(
              child: Row(
                mainAxisSize: MainAxisSize.min,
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
                    AppStrings.loadingWallets,
                    style: TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ]);

      case _Stage.loadFailed:
        return _frame([
          _centered(
            title: AppStrings.errorTitle,
            message: AppStrings.errorMessage,
            button: PrimaryButton(
              label: AppStrings.retry,
              icon: Icons.refresh,
              onPressed: _load,
            ),
          ),
        ]);

      case _Stage.noOtherWallet:
        return _frame([
          _centered(
            title: AppStrings.emptyTitle,
            message: AppStrings.needTwoWalletsForTransfer,
            button: PrimaryButton(
              label: AppStrings.addWallet,
              icon: Icons.add,
              onPressed: () {
                Navigator.of(context).pop();
                widget.onAddWallet?.call();
              },
            ),
          ),
        ]);

      case _Stage.form:
        return _form();
    }
  }

  /// Dialog without the footer (loading and no other wallet states).
  Widget _frame(List<Widget> children) => FormDialog(
    title: AppStrings.recordTransfer,
    subtitle: '', // the design has no subtitle
    onClose: _close,
    children: children,
  );

  Widget _centered({
    required String title,
    required String message,
    required Widget button,
  }) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 24),
      child: Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              title,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontSize: 20,
                fontWeight: FontWeight.w500,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              message,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textSecondary,
              ),
            ),
            const SizedBox(height: 20),
            button,
          ],
        ),
      ),
    );
  }

  Widget _form() {
    return FormDialog(
      title: AppStrings.recordTransfer,
      subtitle: '',
      onClose: _close,
      onSubmit: _submit,
      submitLabel: AppStrings.transferButton,
      canSubmit: !_submitBlocked,
      saving: _saving,
      saveFailed: _saveFailed,
      children: [
        // 1. Destination wallet (every wallet except the one the money leaves)
        FormFieldBlock(
          label: AppStrings.fieldTransferWallets,
          errorText: _toWalletError,
          child: AppDropdownField<Wallet>(
            value: _toWallet,
            options: _targets,
            hint: AppStrings.hintTransferWallets,
            hasError: _toWalletError != null,
            labelOf: (w) => w.name,
            optionBuilder: (w) => Row(
              children: [
                Icon(
                  WalletCard.typeIcon(w.type),
                  size: 18,
                  color: AppColors.textPrimary,
                ),
                const SizedBox(width: 12),
                Flexible(child: Text(w.name, overflow: TextOverflow.ellipsis)),
                const SizedBox(width: 10),
                Text(
                  w.currency,
                  style: const TextStyle(
                    fontSize: 13,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
            onChanged: _saving
                ? null
                : (w) {
                    setState(() {
                      _toWallet = w;
                      _toWalletError = null;
                    });
                    _schedulePreview();
                  },
          ),
        ),
        if (_currencyMismatch) ...[
          const SizedBox(height: 12),
          _conversionBlock(),
        ],
        const SizedBox(height: 20),

        // 2. Amount, in the currency of the wallet the money leaves
        FormFieldBlock(
          label: AppStrings.fieldAmount,
          errorText: _amountError,
          helperText: AppStrings.helperAmountTransfer,
          child: AppTextField(
            controller: _amountController,
            hint: AppStrings.hintAmount,
            hasError: _amountError != null,
            enabled: !_saving,
            suffixText: _from.currency,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            onChanged: (_) {
              if (_amountError != null) setState(() => _amountError = null);
              _schedulePreview();
            },
            onSubmitted: (_) => _submit(),
          ),
        ),
      ],
    );
  }

  /// Different-currency transfer: the reminder, then the preview / no-rate / failure line.
  Widget _conversionBlock() {
    final to = _toWallet!.currency;

    Widget box({
      required Color background,
      required Color border,
      required List<Widget> children,
    }) => Container(
      width: double.infinity,
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: children,
      ),
    );

    const infoStyle = TextStyle(fontSize: 14, color: AppColors.textSecondary);

    final reminder = Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Icon(Icons.info_outline, size: 18, color: AppColors.textSecondary),
        const SizedBox(width: 10),
        Expanded(
          child: Text(
            AppStrings.transferDifferentCurrencies(_from.currency, to),
            style: infoStyle,
          ),
        ),
      ],
    );

    switch (_preview) {
      case _Preview.noRate:
      case _Preview.failed:
        final failed = _preview == _Preview.failed;
        return box(
          background: AppColors.errorBannerBackground,
          border: AppColors.errorBorder,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Icon(
                  Icons.error_outline,
                  size: 18,
                  color: AppColors.errorText,
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    failed
                        ? AppStrings.conversionFailed
                        : (_previewMessage ?? AppStrings.conversionFailed),
                    style: const TextStyle(
                      fontSize: 14,
                      color: AppColors.errorText,
                    ),
                  ),
                ),
              ],
            ),
            if (failed) ...[
              const SizedBox(height: 8),
              TextButton.icon(
                onPressed: () => _schedulePreview(immediately: true),
                icon: const Icon(Icons.refresh, size: 16),
                label: const Text(AppStrings.retry),
                style: TextButton.styleFrom(
                  foregroundColor: AppColors.errorText,
                  padding: EdgeInsets.zero,
                  minimumSize: const Size(0, 32),
                ),
              ),
            ],
          ],
        );

      case _Preview.idle:
      case _Preview.loading:
      case _Preview.ready:
        final data = _previewData;
        return box(
          background: AppColors.summaryTile,
          border: AppColors.border,
          children: [
            reminder,
            if (_preview == _Preview.loading) ...[
              const SizedBox(height: 10),
              const Row(
                children: [
                  SizedBox(
                    width: 12,
                    height: 12,
                    child: CircularProgressIndicator(
                      strokeWidth: 1.5,
                      color: AppColors.textMuted,
                    ),
                  ),
                  SizedBox(width: 8),
                  Text(AppStrings.conversionLoading, style: infoStyle),
                ],
              ),
            ],
            if (_preview == _Preview.ready && data != null) ...[
              const SizedBox(height: 10),
              Text(
                AppStrings.conversionPreview(
                  '${formatBalance(data.amount)} ${data.from}',
                  '${formatBalance(data.convertedAmount)} ${data.to}',
                ),
                style: const TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
              const SizedBox(height: 2),
              Text(
                AppStrings.conversionRate(
                  data.rate.toStringAsFixed(4),
                  DateFormat('d MMM yyyy').format(data.rateDate),
                ),
                style: infoStyle,
              ),
            ],
          ],
        );
    }
  }
}
