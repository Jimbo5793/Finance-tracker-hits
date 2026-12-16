import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/recurring_repository.dart';
import '../models/recurring_operation.dart';
import '../widgets/error_banner.dart';
import '../widgets/success_snack_bar.dart';

/// Completes with true when the schedule is gone (deleted now, or the backend
/// says it no longer exists).
Future<bool?> showDeleteRecurringDialog(
  BuildContext context, {
  required RecurringOperation item,
  required RecurringRepository recurring,
}) {
  return showDialog<bool>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => _DeleteRecurringDialog(item: item, recurring: recurring),
  );
}

class _DeleteRecurringDialog extends StatefulWidget {
  final RecurringOperation item;
  final RecurringRepository recurring;
  const _DeleteRecurringDialog({required this.item, required this.recurring});

  @override
  State<_DeleteRecurringDialog> createState() => _DeleteRecurringDialogState();
}

class _DeleteRecurringDialogState extends State<_DeleteRecurringDialog> {
  bool _deleting = false;
  String? _message;

  Future<void> _delete() async {
    if (_deleting) return;
    setState(() {
      _deleting = true;
      _message = null;
    });
    try {
      await widget.recurring.delete(widget.item.id);
      if (!mounted) return;
      showSuccessSnackBar(
        context,
        AppStrings.recurringDeleted(widget.item.title),
      );
      Navigator.of(context).pop(true);
    } on RecurringChangeException catch (e) {
      if (!mounted) return;
      if (e.isNotFound) {
        // Already gone (deleted somewhere else): the list only has to drop it.
        Navigator.of(context).pop(true);
        return;
      }
      setState(() {
        _deleting = false;
        _message = e.message ?? AppStrings.deleteFailed;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    const padding = EdgeInsets.symmetric(horizontal: 22);
    const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
    final shape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(8),
    );

    return PopScope(
      canPop: !_deleting,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 480,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(32, 24, 24, 28),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: Padding(
                        padding: const EdgeInsets.only(top: 8),
                        child: Text(
                          AppStrings.deleteRecurringTitle(widget.item.title),
                          style: const TextStyle(
                            fontSize: 24,
                            fontWeight: FontWeight.w500,
                            color: AppColors.textPrimary,
                          ),
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: _deleting
                          ? null
                          : () => Navigator.of(context).pop(false),
                      icon: const Icon(Icons.close, size: 20),
                      color: AppColors.textSecondary,
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                const Padding(
                  padding: EdgeInsets.only(right: 8),
                  child: Text(
                    AppStrings.deleteRecurringMessage,
                    style: TextStyle(
                      fontSize: 14,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ),
                if (_message != null) ...[
                  const SizedBox(height: 20),
                  ErrorBanner(message: _message!),
                ],
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
                Padding(
                  padding: const EdgeInsets.only(right: 8),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      OutlinedButton(
                        onPressed: _deleting
                            ? null
                            : () => Navigator.of(context).pop(false),
                        style: OutlinedButton.styleFrom(
                          foregroundColor: AppColors.textPrimary,
                          backgroundColor: AppColors.surface,
                          disabledBackgroundColor: AppColors.buttonDisabled,
                          disabledForegroundColor: AppColors.buttonDisabledText,
                          side: BorderSide(
                            color: _deleting
                                ? AppColors.buttonDisabled
                                : AppColors.fieldBorder,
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
                        onPressed: _deleting ? null : _delete,
                        style: FilledButton.styleFrom(
                          backgroundColor: AppColors.expense,
                          foregroundColor: AppColors.onPrimary,
                          disabledBackgroundColor: AppColors.buttonDisabled,
                          disabledForegroundColor: AppColors.buttonDisabledText,
                          minimumSize: const Size(0, 46),
                          padding: padding,
                          textStyle: textStyle,
                          shape: shape,
                        ),
                        child: _deleting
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
                                  Text(AppStrings.deleting),
                                ],
                              )
                            : Text(
                                _message != null
                                    ? AppStrings.tryAgain
                                    : AppStrings.deleteButton,
                              ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
