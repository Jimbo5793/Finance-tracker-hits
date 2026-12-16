import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/plan_repository.dart';
import '../models/plan.dart';
import '../utils/plan_math.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/form_dialog.dart';
import '../widgets/form_fields.dart';

/// Gives an expense category that has no limit yet a limit. Completes with the updated plan.
Future<Plan?> showAddPlanCategoryDialog(
  BuildContext context, {
  required PlanRepository plans,
  required Plan plan,
}) {
  return showDialog<Plan>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => _AddPlanCategoryDialog(plans: plans, plan: plan),
  );
}

class _AddPlanCategoryDialog extends StatefulWidget {
  final PlanRepository plans;
  final Plan plan;
  const _AddPlanCategoryDialog({required this.plans, required this.plan});

  @override
  State<_AddPlanCategoryDialog> createState() => _AddPlanCategoryDialogState();
}

class _AddPlanCategoryDialogState extends State<_AddPlanCategoryDialog> {
  final _amount = TextEditingController();
  PlanExpense? _category;
  String? _categoryError;
  String? _amountError;
  bool _saving = false;
  bool _failed = false;

  List<PlanExpense> get _options => [
    for (final e in widget.plan.expenses)
      if (e.planned == null) e,
  ];

  @override
  void dispose() {
    _amount.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_saving) return;
    final categoryError = _category == null
        ? AppStrings.errorCategoryChoose
        : null;
    final amountError = switch (amountState(_amount.text)) {
      AmountState.empty => AppStrings.errorLimitRequired,
      AmountState.invalid => AppStrings.planErrorNumbers,
      AmountState.ok => null,
    };
    setState(() {
      _failed = false;
      _categoryError = categoryError;
      _amountError = amountError;
    });
    if (categoryError != null || amountError != null) return;

    setState(() => _saving = true);
    try {
      final updated = await widget.plans.setLimit(
        widget.plan.month,
        _category!.categoryId,
        parseAmount(_amount.text)!,
      );
      if (!mounted) return;
      Navigator.of(context).pop<Plan>(updated);
    } on PlanSaveException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _amountError = e.fieldErrors['amount']?.firstOrNull ?? e.message;
        _failed = _amountError == null;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final options = _options;
    if (options.isEmpty) {
      return FormDialog(
        title: AppStrings.addToPlanTitle,
        subtitle: AppStrings.addToPlanSubtitle,
        onClose: () => Navigator.of(context).pop(),
        children: const [
          Padding(
            padding: EdgeInsets.symmetric(vertical: 24),
            child: Center(
              child: Text(
                AppStrings.noCategoriesToAdd,
                textAlign: TextAlign.center,
                style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
              ),
            ),
          ),
        ],
      );
    }

    return FormDialog(
      title: AppStrings.addToPlanTitle,
      subtitle: AppStrings.addToPlanSubtitle,
      onClose: () => Navigator.of(context).pop(),
      onSubmit: _submit,
      submitLabel: AppStrings.addToPlanButton,
      saving: _saving,
      saveFailed: _failed,
      children: [
        FormFieldBlock(
          label: AppStrings.fieldCategoryRequired,
          errorText: _categoryError,
          child: AppDropdownField<PlanExpense>(
            value: _category,
            options: options,
            hint: AppStrings.hintCategorySelect,
            hasError: _categoryError != null,
            labelOf: (c) => c.name,
            optionBuilder: (c) => Row(
              children: [
                EmojiIcon(emoji: c.icon, size: 18),
                const SizedBox(width: 12),
                Flexible(child: Text(c.name, overflow: TextOverflow.ellipsis)),
              ],
            ),
            onChanged: _saving
                ? null
                : (c) => setState(() {
                    _category = c;
                    _categoryError = null;
                  }),
          ),
        ),
        const SizedBox(height: 20),
        FormFieldBlock(
          label: AppStrings.fieldLimit,
          errorText: _amountError,
          child: AppTextField(
            controller: _amount,
            hint: AppStrings.planAmountHint,
            hasError: _amountError != null,
            enabled: !_saving,
            suffixText: widget.plan.currency,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            onChanged: (_) {
              if (_amountError != null) setState(() => _amountError = null);
            },
            onSubmitted: (_) => _submit(),
          ),
        ),
      ],
    );
  }
}
