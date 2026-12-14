import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../models/category.dart';
import '../utils/category_validators.dart';
import '../widgets/form_fields.dart';

/// Completes with the new name when it was saved, null when the user cancelled
/// or did not change anything (then no request is sent).
Future<String?> showEditCategoryDialog(
  BuildContext context, {
  required CategoryRepository repository,
  required Category category,
}) {
  return showDialog<String>(
    context: context,
    barrierColor: AppColors.scrim,
    barrierDismissible: false,
    builder: (_) => EditCategoryDialog(repository: repository, category: category),
  );
}

class EditCategoryDialog extends StatefulWidget {
  final CategoryRepository repository;
  final Category category;
  const EditCategoryDialog({
    super.key,
    required this.repository,
    required this.category,
  });

  @override
  State<EditCategoryDialog> createState() => _EditCategoryDialogState();
}

class _EditCategoryDialogState extends State<EditCategoryDialog> {
  late final _name = TextEditingController(text: widget.category.name);
  String? _nameError;

  /// A line for everything that has no field: no connection, 404, server error.
  String? _failure;
  bool _saving = false;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (_saving) return; // blocks double clicks
    final error = validateCategoryName(_name.text);
    if (error != null) {
      setState(() {
        _nameError = error;
        _failure = null;
      });
      return; // no request
    }

    final name = _name.text.trim();
    if (name == widget.category.name) {
      Navigator.of(context).pop(); // nothing changed
      return;
    }

    setState(() {
      _saving = true;
      _failure = null;
    });
    try {
      await widget.repository.updateCategory(widget.category.id, name: name);
      if (!mounted) return;
      Navigator.of(context).pop(name);
    } on CategoryChangeException catch (e) {
      if (!mounted) return;
      final nameError = e.fieldErrors['name']?.first;
      setState(() {
        _saving = false;
        _nameError = nameError;
        _failure = nameError != null
            ? null
            : (e.isNotFound ? AppStrings.categoryGone : AppStrings.saveFailed);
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
                        AppStrings.editCategoryTitle,
                        style: TextStyle(
                          fontSize: 24,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: _saving ? null : () => Navigator.of(context).pop(),
                      icon: const Icon(Icons.close, size: 20, color: AppColors.textPrimary),
                    ),
                  ],
                ),
                const Text(
                  AppStrings.editCategorySubtitle,
                  style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
                ),
                const SizedBox(height: 24),
                FormFieldBlock(
                  label: AppStrings.fieldCategoryNameEdit,
                  errorText: _nameError,
                  helperText: AppStrings.helperEditCategory,
                  child: AppTextField(
                    controller: _name,
                    hint: AppStrings.hintCategoryName,
                    hasError: _nameError != null,
                    enabled: !_saving,
                    onChanged: (_) {
                      if (_nameError != null || _failure != null) {
                        setState(() {
                          _nameError = null;
                          _failure = null;
                        });
                      }
                    },
                    onSubmitted: (_) => _save(),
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

  Widget _footer() {
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(8));
    return Row(
      children: [
        Expanded(
          child: _failure == null
              ? const SizedBox.shrink()
              : Container(
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                  decoration: BoxDecoration(
                    color: AppColors.errorBannerBackground,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: AppColors.errorBorder),
                  ),
                  child: Text(
                    _failure!,
                    style: const TextStyle(fontSize: 13, color: AppColors.errorText),
                  ),
                ),
        ),
        const SizedBox(width: 12),
        OutlinedButton(
          onPressed: _saving ? null : () => Navigator.of(context).pop(),
          style: OutlinedButton.styleFrom(
            foregroundColor: AppColors.textPrimary,
            side: const BorderSide(color: AppColors.fieldBorder),
            minimumSize: const Size(0, 42),
            padding: const EdgeInsets.symmetric(horizontal: 18),
            textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
            shape: shape,
          ),
          child: const Text(AppStrings.cancel),
        ),
        const SizedBox(width: 10),
        FilledButton(
          onPressed: _saving ? null : _save,
          style: FilledButton.styleFrom(
            backgroundColor: AppColors.primary,
            foregroundColor: AppColors.onPrimary,
            disabledBackgroundColor: AppColors.buttonDisabled,
            disabledForegroundColor: AppColors.buttonDisabledText,
            minimumSize: const Size(0, 42),
            padding: const EdgeInsets.symmetric(horizontal: 18),
            textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
            shape: shape,
          ),
          child: Text(_saving ? AppStrings.saving : AppStrings.saveChanges),
        ),
      ],
    );
  }
}
