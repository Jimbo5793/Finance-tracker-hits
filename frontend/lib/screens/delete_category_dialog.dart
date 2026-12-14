import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../models/category.dart';

/// Completes with true when the category is gone (deleted, or it was already
/// deleted somewhere else), null when the user cancelled.
Future<bool?> showDeleteCategoryDialog(
  BuildContext context, {
  required CategoryRepository repository,
  required Category category,
}) {
  return showDialog<bool>(
    context: context,
    barrierColor: AppColors.scrim,
    barrierDismissible: false,
    builder: (_) => DeleteCategoryDialog(repository: repository, category: category),
  );
}

/// A category with operations is refused by the backend (409). The red box then
/// shows the backend's sentence ("... has 3 operations") and nothing is deleted.
class DeleteCategoryDialog extends StatefulWidget {
  final CategoryRepository repository;
  final Category category;
  const DeleteCategoryDialog({
    super.key,
    required this.repository,
    required this.category,
  });

  @override
  State<DeleteCategoryDialog> createState() => _DeleteCategoryDialogState();
}

class _DeleteCategoryDialogState extends State<DeleteCategoryDialog> {
  bool _deleting = false;

  /// The reason in the red box: the 409 sentence, or a general failure line.
  String? _refusal;

  /// False after a 409: asking again would give the same answer.
  bool _canRetry = true;

  Future<void> _delete() async {
    if (_deleting) return;
    setState(() {
      _deleting = true;
      _refusal = null;
    });
    try {
      await widget.repository.deleteCategory(widget.category.id);
      if (!mounted) return;
      Navigator.of(context).pop<bool>(true);
    } on CategoryChangeException catch (e) {
      if (!mounted) return;
      if (e.isNotFound) {
        Navigator.of(context).pop<bool>(true); // already gone: the list should lose it too
        return;
      }
      setState(() {
        _deleting = false;
        if (e.isConflict) {
          _refusal = e.message ?? AppStrings.categoryInUse;
          _canRetry = false;
        } else {
          _refusal = AppStrings.deleteCategoryFailed;
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final category = widget.category;
    return PopScope(
      canPop: !_deleting,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 520),
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(32, 28, 32, 28),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        AppStrings.deleteCategoryTitle,
                        style: TextStyle(
                          fontSize: 24,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: _deleting ? null : () => Navigator.of(context).pop(),
                      icon: const Icon(Icons.close, size: 20, color: AppColors.textPrimary),
                    ),
                  ],
                ),
                const SizedBox(height: 4),
                Text(
                  AppStrings.deleteCategoryMessage(
                    category.name,
                    category.subcategories.length,
                  ),
                  style: const TextStyle(fontSize: 14, color: AppColors.textSecondary),
                ),
                if (_refusal != null) ...[
                  const SizedBox(height: 18),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(16),
                    decoration: BoxDecoration(
                      color: AppColors.errorBannerBackground,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      _refusal!,
                      style: const TextStyle(
                        fontSize: 14,
                        height: 1.35,
                        color: AppColors.errorText,
                      ),
                    ),
                  ),
                ],
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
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

    return Row(
      mainAxisAlignment: MainAxisAlignment.end,
      children: [
        OutlinedButton(
          onPressed: _deleting ? null : () => Navigator.of(context).pop(),
          style: OutlinedButton.styleFrom(
            foregroundColor: AppColors.textPrimary,
            side: const BorderSide(color: AppColors.fieldBorder),
            minimumSize: const Size(0, 42),
            padding: const EdgeInsets.symmetric(horizontal: 18),
            textStyle: textStyle,
            shape: shape,
          ),
          child: Text(_canRetry ? AppStrings.cancel : AppStrings.closeAction),
        ),
        if (_canRetry) ...[
          const SizedBox(width: 10),
          FilledButton(
            onPressed: _deleting ? null : _delete,
            style: FilledButton.styleFrom(
              backgroundColor: AppColors.expense,
              foregroundColor: Colors.white,
              disabledBackgroundColor: AppColors.buttonDisabled,
              disabledForegroundColor: AppColors.buttonDisabledText,
              minimumSize: const Size(0, 42),
              padding: const EdgeInsets.symmetric(horizontal: 18),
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
                : const Text(AppStrings.deleteCategoryAction),
          ),
        ],
      ],
    );
  }
}
