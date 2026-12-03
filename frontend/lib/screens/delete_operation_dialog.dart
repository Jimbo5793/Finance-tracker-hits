import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/operation_repository.dart';
import '../models/operation.dart';
import '../widgets/error_banner.dart';
import '../widgets/success_snack_bar.dart';

/// "Delete transaction?" with Cancel / Delete. Completes with true when the
/// operation is gone (deleted now, or the backend says it no longer exists).
Future<bool?> showDeleteOperationDialog(
  BuildContext context, {
  required Operation operation,
  required OperationRepository operations,
}) {
  return showDialog<bool>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) =>
        DeleteOperationDialog(operation: operation, operations: operations),
  );
}

class DeleteOperationDialog extends StatefulWidget {
  final Operation operation;
  final OperationRepository operations;

  const DeleteOperationDialog({
    super.key,
    required this.operation,
    required this.operations,
  });

  @override
  State<DeleteOperationDialog> createState() => _DeleteOperationDialogState();
}

class _DeleteOperationDialogState extends State<DeleteOperationDialog> {
  bool _deleting = false;
  String? _message;

  Future<void> _delete() async {
    if (_deleting) return; // a second click while the request runs does nothing
    setState(() {
      _deleting = true;
      _message = null;
    });
    try {
      await widget.operations.deleteOperation(widget.operation.id);
      if (!mounted) return;
      showSuccessSnackBar(context, AppStrings.operationDeleted);
      Navigator.of(context).pop(true);
    } on OperationChangeException catch (e) {
      if (!mounted) return;
      if (e.statusCode == 404) {
        // Already gone (deleted somewhere else): the list only has to refresh.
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
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: 56,
                  height: 56,
                  decoration: BoxDecoration(
                    color: AppColors.errorTile,
                    borderRadius: BorderRadius.circular(16),
                  ),
                  child: const Icon(
                    Icons.delete_outline,
                    size: 26,
                    color: AppColors.errorIcon,
                  ),
                ),
                const SizedBox(height: 20),
                const Text(
                  AppStrings.deleteTitle,
                  style: TextStyle(
                    fontSize: 24,
                    fontWeight: FontWeight.w500,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  AppStrings.deleteMessage(widget.operation.title),
                  style: const TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                  ),
                ),
                if (_message != null) ...[
                  const SizedBox(height: 20),
                  ErrorBanner(message: _message!),
                ],
                const SizedBox(height: 28),
                Row(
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
              ],
            ),
          ),
        ),
      ),
    );
  }
}
