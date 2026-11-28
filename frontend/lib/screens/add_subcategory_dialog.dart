import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../models/category.dart';
import '../widgets/form_fields.dart';

/// Completes with the new subcategory, or null if the user cancelled.
Future<Subcategory?> showAddSubcategoryDialog(
  BuildContext context, {
  required CategoryRepository repository,
  required Category parent,
}) {
  return showDialog<Subcategory>(
    context: context,
    barrierColor: AppColors.scrim,
    barrierDismissible: false,
    builder: (_) => AddSubcategoryDialog(repository: repository, parent: parent),
  );
}

class AddSubcategoryDialog extends StatefulWidget {
  final CategoryRepository repository;
  final Category parent;

  const AddSubcategoryDialog({
    super.key,
    required this.repository,
    required this.parent,
  });

  @override
  State<AddSubcategoryDialog> createState() => _AddSubcategoryDialogState();
}

class _AddSubcategoryDialogState extends State<AddSubcategoryDialog> {
  static const _maxNameLength = 30;

  final _name = TextEditingController();
  bool _mandatory = false;

  String? _nameError;
  bool _saving = false;
  bool _saveFailed = false;

  /// Only the subcategories of an expense category can be mandatory.
  bool get _isExpense => widget.parent.kind == 'expense';

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  /// The subcategory of this parent with the same name (any letter case), if there is one.
  Subcategory? _sameNameAs(String raw) {
    final name = raw.trim().toLowerCase();
    if (name.isEmpty) return null;
    for (final s in widget.parent.subcategories) {
      if (s.name.toLowerCase() == name) return s;
    }
    return null;
  }

  String? _validate(String raw) {
    final name = raw.trim();
    if (name.isEmpty) return AppStrings.errorSubcategoryNameEmpty;
    if (name.length > _maxNameLength) return AppStrings.errorCategoryNameTooLong;
    final taken = _sameNameAs(name);
    if (taken != null) {
      return AppStrings.subcategoryNameTaken(taken.name, widget.parent.name);
    }
    return null;
  }

  /// Shows "This name is available." while typing. Checked here against the list
  /// that is already on screen, so no request is needed.
  bool get _nameAvailable {
    final name = _name.text.trim();
    return name.isNotEmpty &&
        name.length <= _maxNameLength &&
        _sameNameAs(name) == null;
  }

  Future<void> _save() async {
    if (_saving) return; // blocks double clicks
    final error = _validate(_name.text);
    if (error != null) {
      setState(() {
        _nameError = error;
        _saveFailed = false;
      });
      return; // no request
    }

    setState(() {
      _saving = true;
      _saveFailed = false;
    });
    try {
      final created = await widget.repository.createSubcategory(
        parentId: widget.parent.id,
        name: _name.text.trim(),
        mandatory: _isExpense ? _mandatory : null,
      );
      if (!mounted) return;
      Navigator.of(context).pop(created);
    } on CreateSubcategoryException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _nameError = e.fieldErrors['name']?.first;
        // Anything the form has no place for (no connection, server error) becomes the banner.
        _saveFailed = _nameError == null;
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
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                _header(),
                const SizedBox(height: 24),
                _field(),
                if (_isExpense) ...[const SizedBox(height: 14), _mandatoryBox()],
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

  Widget _header() {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                AppStrings.addSubcategoryTitle,
                style: TextStyle(
                  fontSize: 26,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                AppStrings.addSubcategorySubtitle(widget.parent.name),
                style: const TextStyle(
                  fontSize: 14,
                  color: AppColors.textSecondary,
                ),
              ),
            ],
          ),
        ),
        IconButton(
          onPressed: _saving ? null : () => Navigator.of(context).pop(),
          icon: const Icon(Icons.close, size: 20),
          color: AppColors.textPrimary,
        ),
      ],
    );
  }

  Widget _field() {
    final error = _nameError;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Text(
          AppStrings.fieldSubcategoryName,
          style: TextStyle(fontSize: 16, color: AppColors.textPrimary),
        ),
        const SizedBox(height: 8),
        AppTextField(
          controller: _name,
          hint: AppStrings.hintSubcategoryName,
          hasError: error != null,
          enabled: !_saving,
          onChanged: (_) => setState(() {
            _nameError = null;
            _saveFailed = false;
          }),
          onSubmitted: (_) => _save(),
        ),
        const SizedBox(height: 10),
        if (error != null)
          Text(
            error,
            style: const TextStyle(fontSize: 14, color: AppColors.errorText),
          )
        else ...[
          const Text(
            AppStrings.helperSubcategoryName,
            style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
          ),
          if (_nameAvailable)
            const Padding(
              padding: EdgeInsets.only(top: 6),
              child: Text(
                AppStrings.nameAvailable,
                style: TextStyle(fontSize: 14, color: AppColors.income),
              ),
            ),
        ],
      ],
    );
  }

  Widget _mandatoryBox() {
    return InkWell(
      borderRadius: BorderRadius.circular(6),
      onTap: _saving ? null : () => setState(() => _mandatory = !_mandatory),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 2),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Checkbox(
              value: _mandatory,
              activeColor: AppColors.primary,
              onChanged: _saving
                  ? null
                  : (v) => setState(() => _mandatory = v ?? false),
            ),
            const Text(
              AppStrings.markSubcategoryMandatory,
              style: TextStyle(fontSize: 14, color: AppColors.textPrimary),
            ),
          ],
        ),
      ),
    );
  }

  Widget _footer() {
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(8));
    return Row(
      children: [
        Expanded(
          child: _saveFailed
              ? Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 12,
                    vertical: 10,
                  ),
                  decoration: BoxDecoration(
                    color: AppColors.errorBannerBackground,
                    borderRadius: BorderRadius.circular(8),
                    border: Border.all(color: AppColors.errorBorder),
                  ),
                  child: const Text(
                    AppStrings.saveFailed,
                    style: TextStyle(fontSize: 13, color: AppColors.errorText),
                  ),
                )
              : const SizedBox.shrink(),
        ),
        const SizedBox(width: 12),
        OutlinedButton(
          onPressed: _saving ? null : () => Navigator.of(context).pop(),
          style: OutlinedButton.styleFrom(
            foregroundColor: AppColors.textPrimary,
            side: const BorderSide(color: AppColors.fieldBorder),
            minimumSize: const Size(0, 46),
            padding: const EdgeInsets.symmetric(horizontal: 22),
            textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w500),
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
            minimumSize: const Size(0, 46),
            padding: const EdgeInsets.symmetric(horizontal: 22),
            textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
            shape: shape,
          ),
          child: Text(
            _saving
                ? AppStrings.saving
                : (_saveFailed
                      ? AppStrings.tryAgain
                      : AppStrings.addSubcategoryButton),
          ),
        ),
      ],
    );
  }
}
