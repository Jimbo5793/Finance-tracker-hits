import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/wallet_repository.dart';
import '../models/wallet.dart';

/// Opens with showDialog<bool>. Pops true when the wallet is gone (deleted, or
/// it was already deleted somewhere else), null when the user cancelled.
///
/// A wallet with operations is refused by the backend (409). The dialog then
/// shows the backend's sentence ("... 3 operations") and nothing is deleted.
class DeleteWalletDialog extends StatefulWidget {
  final WalletRepository repository;
  final Wallet wallet;

  const DeleteWalletDialog({
    super.key,
    required this.repository,
    required this.wallet,
  });

  @override
  State<DeleteWalletDialog> createState() => _DeleteWalletDialogState();
}

class _DeleteWalletDialogState extends State<DeleteWalletDialog> {
  bool _deleting = false;

  /// Why the wallet cannot be deleted (409) or the general failure line.
  String? _refusal;
  bool _canRetry = true;

  Future<void> _delete() async {
    if (_deleting) return;
    setState(() {
      _deleting = true;
      _refusal = null;
    });
    try {
      await widget.repository.deleteWallet(widget.wallet.id);
      if (!mounted) return;
      Navigator.of(context).pop<bool>(true);
    } on WalletChangeException catch (e) {
      if (!mounted) return;
      if (e.isNotFound) {
        // Already gone: the list should lose it as well.
        Navigator.of(context).pop<bool>(true);
        return;
      }
      setState(() {
        _deleting = false;
        if (e.isConflict) {
          _refusal = e.message ?? AppStrings.walletHasOperations;
          _canRetry = false; // trying again would give the same answer
        } else {
          _refusal = AppStrings.deleteWalletFailed;
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return PopScope(
      canPop: !_deleting,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 580,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(40, 40, 40, 36),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Container(
                  width: 78,
                  height: 78,
                  decoration: BoxDecoration(
                    shape: BoxShape.circle,
                    border: Border.all(color: AppColors.expense, width: 3),
                  ),
                  child: const Icon(
                    Icons.priority_high,
                    size: 40,
                    color: AppColors.expense,
                  ),
                ),
                const SizedBox(height: 12),
                const Text(
                  AppStrings.deleteWalletTitle,
                  style: TextStyle(
                    fontSize: 34,
                    fontWeight: FontWeight.w500,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 12),
                Text(
                  _refusal ?? AppStrings.deleteWalletMessage,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontSize: 18,
                    height: 1.35,
                    color: _refusal == null
                        ? AppColors.textSecondary
                        : AppColors.errorText,
                  ),
                ),
                const SizedBox(height: 32),
                _buttons(),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _buttons() {
    const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(8));

    final cancel = OutlinedButton(
      onPressed: _deleting ? null : () => Navigator.of(context).pop(),
      style: OutlinedButton.styleFrom(
        foregroundColor: AppColors.textPrimary,
        backgroundColor: AppColors.surface,
        side: const BorderSide(color: AppColors.fieldBorder),
        minimumSize: const Size(0, 46),
        textStyle: textStyle,
        shape: shape,
      ),
      child: Text(_canRetry ? AppStrings.cancel : AppStrings.closeAction),
    );

    if (!_canRetry) {
      return SizedBox(width: 200, child: cancel);
    }

    return Row(
      children: [
        Expanded(child: cancel),
        const SizedBox(width: 24),
        Expanded(
          child: FilledButton(
            onPressed: _deleting ? null : _delete,
            style: FilledButton.styleFrom(
              backgroundColor: AppColors.expense,
              foregroundColor: Colors.white,
              disabledBackgroundColor: AppColors.buttonDisabled,
              disabledForegroundColor: AppColors.buttonDisabledText,
              minimumSize: const Size(0, 46),
              textStyle: textStyle,
              shape: shape,
            ),
            child: _deleting
                ? const SizedBox(
                    width: 16,
                    height: 16,
                    child: CircularProgressIndicator(
                      strokeWidth: 2,
                      color: AppColors.buttonDisabledText,
                    ),
                  )
                : const Text(AppStrings.deleteAction),
          ),
        ),
      ],
    );
  }
}