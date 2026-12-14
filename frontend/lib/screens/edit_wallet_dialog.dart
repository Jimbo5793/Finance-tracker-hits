import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/operation_repository.dart';
import '../data/wallet_repository.dart';
import '../models/currency.dart';
import '../models/wallet.dart';
import '../utils/wallet_validators.dart';
import '../widgets/form_fields.dart';
import '../widgets/wallet_card.dart';

/// Opens with showDialog<Wallet>. Pops the saved wallet, or null on cancel
/// (also when nothing was changed).
///
/// The name can always change. The currency and the starting balance can only
/// change while the wallet has no operations; after that they are shown fixed,
/// with the reason. The type is shown but fixed.
class EditWalletDialog extends StatefulWidget {
  final WalletRepository repository;
  final OperationRepository operations;
  final Wallet wallet;

  const EditWalletDialog({
    super.key,
    required this.repository,
    required this.operations,
    required this.wallet,
  });

  @override
  State<EditWalletDialog> createState() => _EditWalletDialogState();
}

class _EditWalletDialogState extends State<EditWalletDialog> {
  late final TextEditingController _nameController;
  late final TextEditingController _typeController;
  late final TextEditingController _fixedCurrencyController;
  late final TextEditingController _balanceController;

  Currency? _currency;
  List<Currency>? _currencies;

  /// Why the currency / the starting balance cannot change, or null while they can.
  String? _currencyLock;
  String? _balanceLock;

  /// The starting balance on screen at the start. Without the backend's
  /// startingBalance it is the balance, which is the same while there are
  /// no operations (and with operations the field is locked anyway).
  late final double? _originalBalance;

  String? _nameError;
  String? _currencyError;
  String? _balanceError;
  String? _generalError;

  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _nameController = TextEditingController(text: widget.wallet.name);
    _typeController = TextEditingController(
      text: WalletCard.typeLabel(widget.wallet.type),
    );
    _fixedCurrencyController = TextEditingController(
      text: widget.wallet.currency,
    );
    _originalBalance =
        widget.wallet.startingBalance ?? widget.wallet.balance;
    _balanceController = TextEditingController(
      text: _originalBalance!.toStringAsFixed(2),
    );
    _loadCurrencies();
    _loadLock();
  }

  @override
  void dispose() {
    _nameController.dispose();
    _typeController.dispose();
    _fixedCurrencyController.dispose();
    _balanceController.dispose();
    super.dispose();
  }

  Future<void> _loadCurrencies() async {
    try {
      final list = await widget.repository.getCurrencies();
      if (!mounted) return;
      setState(() {
        _currencies = list;
        for (final c in list) {
          if (c.code == widget.wallet.currency) _currency = c;
        }
      });
    } on CurrencyLoadException {
      // The currency simply stays as it is.
    }
  }

  /// A wallet with operations keeps its currency and starting balance. If the
  /// operations cannot be loaded the fields stay open, and the backend still
  /// refuses (409) on save.
  Future<void> _loadLock() async {
    try {
      final operations = await widget.operations.getOperations(widget.wallet.id);
      if (!mounted || operations.isEmpty) return;
      final n = operations.length;
      setState(() {
        _currencyLock = AppStrings.walletCurrencyLocked(n);
        _balanceLock = AppStrings.walletBalanceLocked(n);
        // The balance of a wallet with operations is not its starting balance.
        if (widget.wallet.startingBalance == null) _balanceController.clear();
      });
    } catch (_) {}
  }

  bool get _currencyOpen =>
      _currencyLock == null && _currencies != null && _currency != null;

  bool get _balanceOpen => _balanceLock == null;

  Future<void> _submit() async {
    if (_saving) return;

    final name = _nameController.text.trim();
    final nameError = name.isEmpty
        ? AppStrings.errorNameRequired
        : WalletValidators.name(name);
    final balanceError =
        _balanceOpen ? WalletValidators.balance(_balanceController.text) : null;
    setState(() {
      _generalError = null;
      _currencyError = null;
      _nameError = nameError;
      _balanceError = balanceError;
    });
    if (nameError != null || balanceError != null) return;

    final newName = name != widget.wallet.name ? name : null;
    final newCurrency = _currencyOpen && _currency!.code != widget.wallet.currency
        ? _currency!.code
        : null;

    double? newBalance;
    if (_balanceOpen) {
      final entered = double.parse(_balanceController.text.trim());
      if (_originalBalance == null ||
          (entered - _originalBalance!).abs() >= 0.005) {
        newBalance = entered;
      }
    }

    if (newName == null && newCurrency == null && newBalance == null) {
      Navigator.of(context).pop(); // nothing to save
      return;
    }

    setState(() => _saving = true);
    try {
      final saved = await widget.repository.updateWallet(
        widget.wallet.id,
        name: newName,
        currency: newCurrency,
        startingBalance: newBalance,
      );
      if (!mounted) return;
      Navigator.of(context).pop<Wallet>(saved);
    } on WalletChangeException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        if (e.isConflict) {
          // The backend refuses: say why, and put the old values back. The
          // reason is the same for both fields (the wallet has operations).
          final reason = e.message;
          _currencyLock = newCurrency != null && reason != null
              ? reason
              : AppStrings.walletCurrencyLockedGeneric;
          _balanceLock = newBalance != null && reason != null
              ? reason
              : AppStrings.walletBalanceLockedGeneric;
          for (final c in _currencies ?? const <Currency>[]) {
            if (c.code == widget.wallet.currency) _currency = c;
          }
          _balanceController.text = _originalBalance!.toStringAsFixed(2);
        } else if (e.isNotFound) {
          _generalError = e.message ?? AppStrings.walletGone;
        } else {
          _nameError = e.fieldErrors['name']?.firstOrNull;
          _currencyError = e.fieldErrors['currency']?.firstOrNull;
          _balanceError = e.fieldErrors['startingbalance']?.firstOrNull;
          if (_nameError == null &&
              _currencyError == null &&
              _balanceError == null) {
            _generalError = AppStrings.saveFailed;
          }
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return PopScope(
      canPop: !_saving,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 580,
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                _header(),
                const SizedBox(height: 24),
                if (_generalError != null) ...[
                  _errorBanner(_generalError!),
                  const SizedBox(height: 24),
                ],

                // Type: shown, not editable.
                FormFieldBlock(
                  label: AppStrings.fieldType,
                  child: AppTextField(
                    controller: _typeController,
                    hint: '',
                    enabled: false,
                  ),
                ),
                const SizedBox(height: 20),

                FormFieldBlock(
                  label: AppStrings.fieldNameRequired,
                  errorText: _nameError,
                  helperText: AppStrings.helperNameEdit,
                  child: AppTextField(
                    controller: _nameController,
                    hint: AppStrings.hintName,
                    hasError: _nameError != null,
                    enabled: !_saving,
                    onChanged: (_) {
                      if (_nameError != null) setState(() => _nameError = null);
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                const SizedBox(height: 20),

                FormFieldBlock(
                  label: AppStrings.fieldCurrency,
                  errorText: _currencyError,
                  helperText: _currencyLock,
                  child: _currencyField(),
                ),
                const SizedBox(height: 20),

                FormFieldBlock(
                  label: AppStrings.fieldStartingBalance,
                  errorText: _balanceError,
                  helperText: _balanceLock ?? AppStrings.helperBalance,
                  child: AppTextField(
                    controller: _balanceController,
                    hint: AppStrings.hintBalance,
                    hasError: _balanceError != null,
                    enabled: !_saving && _balanceOpen,
                    suffixText: widget.wallet.currency,
                    keyboardType: const TextInputType.numberWithOptions(
                      decimal: true,
                    ),
                    onChanged: (_) {
                      if (_balanceError != null) {
                        setState(() => _balanceError = null);
                      }
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
                _footer(),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _currencyField() {
    if (!_currencyOpen) {
      // Fixed: the current code in a greyed field.
      return AppTextField(
        controller: _fixedCurrencyController,
        hint: '',
        enabled: false,
      );
    }
    return AppDropdownField<Currency>(
      value: _currency,
      options: _currencies!,
      hint: AppStrings.hintCurrency,
      hasError: _currencyError != null,
      labelOf: (c) => c.code,
      optionBuilder: (c) => Row(
        children: [
          SizedBox(
            width: 20,
            child: Text(
              c.symbol,
              style: const TextStyle(fontSize: 15, color: AppColors.textPrimary),
            ),
          ),
          const SizedBox(width: 10),
          Text(c.code, style: const TextStyle(fontWeight: FontWeight.w500)),
          const SizedBox(width: 10),
          Flexible(
            child: Text(
              c.name,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 13,
                color: AppColors.textSecondary,
              ),
            ),
          ),
        ],
      ),
      onChanged: _saving
          ? null
          : (v) => setState(() {
              _currency = v;
              _currencyError = null;
            }),
    );
  }

  Widget _header() {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        const Expanded(
          child: Text(
            AppStrings.editWalletTitle,
            style: TextStyle(
              fontSize: 28,
              fontWeight: FontWeight.w500,
              color: AppColors.textPrimary,
            ),
          ),
        ),
        IconButton(
          onPressed: _saving ? null : () => Navigator.of(context).pop(),
          icon: const Icon(Icons.close, size: 20),
          color: AppColors.textSecondary,
        ),
      ],
    );
  }

  Widget _errorBanner(String text) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: AppColors.errorBannerBackground,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: AppColors.errorBorder),
      ),
      child: Row(
        children: [
          const Icon(Icons.error_outline, size: 18, color: AppColors.errorText),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              text,
              style: const TextStyle(fontSize: 14, color: AppColors.errorText),
            ),
          ),
        ],
      ),
    );
  }

  Widget _footer() {
    const padding = EdgeInsets.symmetric(horizontal: 22);
    const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(8));

    return Row(
      children: [
        OutlinedButton(
          onPressed: _saving ? null : () => Navigator.of(context).pop(),
          style: OutlinedButton.styleFrom(
            foregroundColor: AppColors.textPrimary,
            backgroundColor: AppColors.surface,
            disabledBackgroundColor: AppColors.buttonDisabled,
            disabledForegroundColor: AppColors.buttonDisabledText,
            side: BorderSide(
              color: _saving ? AppColors.buttonDisabled : AppColors.fieldBorder,
            ),
            minimumSize: const Size(0, 46),
            padding: padding,
            textStyle: textStyle,
            shape: shape,
          ),
          child: const Text(AppStrings.cancel),
        ),
        const SizedBox(width: 10),
        FilledButton(
          onPressed: _saving ? null : _submit,
          style: FilledButton.styleFrom(
            backgroundColor: AppColors.primary,
            foregroundColor: AppColors.onPrimary,
            disabledBackgroundColor: AppColors.buttonDisabled,
            disabledForegroundColor: AppColors.buttonDisabledText,
            minimumSize: const Size(0, 46),
            padding: padding,
            textStyle: textStyle,
            shape: shape,
          ),
          child: _saving
              ? const Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    SizedBox(
                      width: 16,
                      height: 16,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: AppColors.buttonDisabledText,
                      ),
                    ),
                    SizedBox(width: 8),
                    Text(AppStrings.saving),
                  ],
                )
              : const Text(AppStrings.save),
        ),
      ],
    );
  }
}