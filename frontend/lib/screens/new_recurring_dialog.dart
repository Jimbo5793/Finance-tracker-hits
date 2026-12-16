import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/recurring_repository.dart';
import '../models/category.dart';
import '../models/recurring_operation.dart';
import '../models/wallet.dart';
import '../utils/ordinal.dart';
import '../utils/recurring_validators.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/form_dialog.dart';
import '../widgets/form_fields.dart';
import '../widgets/wallet_card.dart';

/// Completes with the new schedule, or null if cancelled.
Future<RecurringOperation?> showNewRecurringDialog(
  BuildContext context, {
  required RecurringRepository recurring,
  required List<Wallet> wallets,
  required List<Category> categories,
}) {
  return showDialog<RecurringOperation>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => NewRecurringDialog(
      recurring: recurring,
      wallets: wallets,
      categories: categories,
    ),
  );
}

enum _Ends { never, onDate, after }

class NewRecurringDialog extends StatefulWidget {
  final RecurringRepository recurring;
  final List<Wallet> wallets;
  final List<Category> categories;

  const NewRecurringDialog({
    super.key,
    required this.recurring,
    required this.wallets,
    required this.categories,
  });

  @override
  State<NewRecurringDialog> createState() => _NewRecurringDialogState();
}

class _NewRecurringDialogState extends State<NewRecurringDialog> {
  static final _apiDate = DateFormat('yyyy-MM-dd');

  final _titleController = TextEditingController();
  final _amountController = TextEditingController();
  final _paymentsController = TextEditingController();

  bool _income = false;
  Wallet? _wallet;
  Category? _category;
  Subcategory? _subcategory;
  int? _day;
  _Ends _ends = _Ends.never;
  DateTime? _endsOn;
  bool _countInPlan = true;

  // The backend counts "today" in UTC, so the picker does too.
  late final DateTime _today;
  late final DateTime _lastDay;
  late DateTime _startsOn;

  String? _titleError;
  String? _amountError;
  String? _walletError;
  String? _categoryError;
  String? _subcategoryError;
  String? _dayError;
  String? _startError;
  String? _endError;
  String? _paymentsError;

  bool _saving = false;
  bool _saveFailed = false;

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _today = DateTime(now.year, now.month, now.day);
    _lastDay = DateTime(now.year + 20, now.month, now.day);
    _startsOn = _today;
  }

  @override
  void dispose() {
    _titleController.dispose();
    _amountController.dispose();
    _paymentsController.dispose();
    super.dispose();
  }

  List<Category> get _categoryOptions => [
    for (final c in widget.categories)
      if (c.kind.toLowerCase() == (_income ? 'income' : 'expense')) c,
  ];

  Future<void> _pickStart() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _startsOn,
      firstDate: _today,
      lastDate: _lastDay,
    );
    if (picked == null) return;
    setState(() {
      _startsOn = DateTime(picked.year, picked.month, picked.day);
      _startError = null;
      // An end date before the new start would be refused, so clear it.
      if (_endsOn != null && _endsOn!.isBefore(_startsOn)) _endsOn = null;
    });
  }

  Future<void> _pickEnd() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _endsOn ?? _startsOn,
      firstDate: _startsOn,
      lastDate: _lastDay,
    );
    if (picked == null) return;
    setState(() {
      _endsOn = DateTime(picked.year, picked.month, picked.day);
      _endError = null;
    });
  }

  Future<void> _submit() async {
    if (_saving) return;

    final titleError = RecurringValidators.title(_titleController.text);
    final amountError = RecurringValidators.amount(_amountController.text);
    final walletError = RecurringValidators.wallet(_wallet);
    final categoryError = RecurringValidators.category(_category);
    final subcategoryError = RecurringValidators.subcategory(
      _category,
      _subcategory,
    );
    final dayError = RecurringValidators.day(_day);
    final endError = (_ends == _Ends.onDate && _endsOn == null)
        ? AppStrings.errorEndDateRequired
        : null;
    final paymentsError = _ends == _Ends.after
        ? RecurringValidators.payments(_paymentsController.text)
        : null;

    setState(() {
      _saveFailed = false;
      _titleError = titleError;
      _amountError = amountError;
      _walletError = walletError;
      _categoryError = categoryError;
      _subcategoryError = subcategoryError;
      _dayError = dayError;
      _startError = null;
      _endError = endError;
      _paymentsError = paymentsError;
    });

    if ([
      titleError,
      amountError,
      walletError,
      categoryError,
      subcategoryError,
      dayError,
      endError,
      paymentsError,
    ].any((e) => e != null)) {
      return;
    }

    setState(() => _saving = true);
    try {
      final created = await widget.recurring.create(
        walletId: _wallet!.id,
        type: _income ? 'income' : 'expense',
        title: _titleController.text.trim(),
        amount: double.parse(_amountController.text.trim()),
        day: _day!,
        startsOn: _apiDate.format(_startsOn),
        endsOn: _ends == _Ends.onDate ? _apiDate.format(_endsOn!) : null,
        maxRuns: _ends == _Ends.after
            ? int.parse(_paymentsController.text.trim())
            : null,
        categoryId: _category!.id,
        subcategoryId: _subcategory?.id,
        countInPlan: _countInPlan,
      );
      if (!mounted) return;
      Navigator.of(context).pop<RecurringOperation>(created);
    } on CreateRecurringException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _applyBackendErrors(e);
      });
    }
  }

  /// Each backend error goes under its own field. Anything else becomes the
  /// general "Could not save" banner. Typed values stay.
  void _applyBackendErrors(CreateRecurringException e) {
    final errors = e.fieldErrors;
    _titleError = errors['title']?.firstOrNull;
    _amountError = errors['amount']?.firstOrNull;
    _walletError = errors['walletid']?.firstOrNull;
    _categoryError = errors['categoryid']?.firstOrNull;
    _subcategoryError = errors['subcategoryid']?.firstOrNull;
    _dayError = errors['day']?.firstOrNull;
    _startError = errors['startson']?.firstOrNull;
    _endError = errors['endson']?.firstOrNull;
    _paymentsError = errors['maxruns']?.firstOrNull;
    _saveFailed = [
      _titleError,
      _amountError,
      _walletError,
      _categoryError,
      _subcategoryError,
      _dayError,
      _startError,
      _endError,
      _paymentsError,
    ].every((m) => m == null);
  }

  void _close() => Navigator.of(context).pop();

  @override
  Widget build(BuildContext context) {
    if (widget.wallets.isEmpty) {
      return FormDialog(
        title: AppStrings.newRecurringTitle,
        subtitle: AppStrings.newRecurringSubtitle,
        onClose: _close,
        children: const [
          Padding(
            padding: EdgeInsets.symmetric(vertical: 24),
            child: Center(
              child: Text(
                AppStrings.noWalletsForRecurring,
                textAlign: TextAlign.center,
                style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
              ),
            ),
          ),
        ],
      );
    }

    final options = _categoryOptions;
    return FormDialog(
      title: AppStrings.newRecurringTitle,
      subtitle: AppStrings.newRecurringSubtitle,
      onClose: _close,
      onSubmit: _submit,
      submitLabel: AppStrings.saveRecurring,
      saving: _saving,
      saveFailed: _saveFailed,
      children: [
        // Type
        _Segmented<bool>(
          values: const [false, true],
          selected: _income,
          labelOf: (income) =>
              income ? AppStrings.kindIncome : AppStrings.kindExpense,
          onChanged: _saving
              ? null
              : (income) => setState(() {
                  if (income == _income) return;
                  _income = income;
                  // The categories of the other type do not apply any more.
                  _category = null;
                  _subcategory = null;
                  _categoryError = null;
                  _subcategoryError = null;
                }),
        ),
        const SizedBox(height: 20),

        // Name
        FormFieldBlock(
          label: AppStrings.fieldRecurringName,
          errorText: _titleError,
          child: AppTextField(
            controller: _titleController,
            hint: AppStrings.hintRecurringName,
            hasError: _titleError != null,
            enabled: !_saving,
            onChanged: (_) {
              if (_titleError != null) setState(() => _titleError = null);
            },
          ),
        ),
        const SizedBox(height: 20),

        // Amount | Wallet
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldAmount,
                errorText: _amountError,
                child: AppTextField(
                  controller: _amountController,
                  hint: AppStrings.hintAmount,
                  hasError: _amountError != null,
                  enabled: !_saving,
                  suffixText: _wallet?.currency,
                  keyboardType: const TextInputType.numberWithOptions(
                    decimal: true,
                  ),
                  onChanged: (_) {
                    if (_amountError != null) {
                      setState(() => _amountError = null);
                    }
                  },
                ),
              ),
            ),
            const SizedBox(width: 16),
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldWallet,
                errorText: _walletError,
                child: AppDropdownField<Wallet>(
                  value: _wallet,
                  options: widget.wallets,
                  hint: AppStrings.hintWallet,
                  hasError: _walletError != null,
                  labelOf: (w) => w.name,
                  optionBuilder: (w) => Row(
                    children: [
                      Icon(
                        WalletCard.typeIcon(w.type),
                        size: 18,
                        color: AppColors.textPrimary,
                      ),
                      const SizedBox(width: 12),
                      Flexible(
                        child: Text(w.name, overflow: TextOverflow.ellipsis),
                      ),
                    ],
                  ),
                  onChanged: _saving
                      ? null
                      : (w) => setState(() {
                          _wallet = w;
                          _walletError = null;
                        }),
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 20),

        // Category
        FormFieldBlock(
          label: AppStrings.fieldCategoryRequired,
          errorText: _categoryError,
          child: AppDropdownField<Category>(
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
                    _subcategory = null; // belongs to the old category
                    _categoryError = null;
                    _subcategoryError = null;
                  }),
          ),
        ),
        const SizedBox(height: 20),

        // Sub category (disabled until a category is chosen)
        FormFieldBlock(
          label: AppStrings.fieldSubCategoryRequired,
          errorText: _subcategoryError,
          child: AppDropdownField<Subcategory>(
            value: _subcategory,
            options: _category?.subcategories ?? const [],
            hint: AppStrings.hintSubCategorySelect,
            hasError: _subcategoryError != null,
            labelOf: (s) => s.name,
            optionBuilder: (s) => Text(s.name, overflow: TextOverflow.ellipsis),
            onChanged: (_saving || _category == null)
                ? null
                : (s) => setState(() {
                    _subcategory = s;
                    _subcategoryError = null;
                  }),
          ),
        ),
        const SizedBox(height: 20),

        // Repeats | On day
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldRepeats,
                child: AppDropdownField<String>(
                  value: AppStrings.repeatMonthly,
                  options: const [AppStrings.repeatMonthly],
                  hint: '',
                  labelOf: (s) => s,
                  optionBuilder: (s) => Text(s),
                  onChanged: (_) {}, // only "Monthly" exists
                ),
              ),
            ),
            const SizedBox(width: 16),
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldOnDay,
                errorText: _dayError,
                helperText: (_day != null && _day! > 28)
                    ? AppStrings.helperDayShort
                    : null,
                child: AppDropdownField<int>(
                  value: _day,
                  options: [for (var d = 1; d <= 31; d++) d],
                  hint: AppStrings.hintDay,
                  hasError: _dayError != null,
                  labelOf: (d) => AppStrings.dayOfEachMonth(ordinal(d)),
                  optionBuilder: (d) => Text(ordinal(d)),
                  onChanged: _saving
                      ? null
                      : (d) => setState(() {
                          _day = d;
                          _dayError = null;
                        }),
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 20),

        // Starts on | Ends
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldStartsOn,
                errorText: _startError,
                child: AppDateField(
                  value: _startsOn,
                  pattern: 'dd/MM/yy',
                  hasError: _startError != null,
                  onTap: _saving ? null : _pickStart,
                ),
              ),
            ),
            const SizedBox(width: 16),
            Expanded(
              child: FormFieldBlock(
                label: AppStrings.fieldEnds,
                child: _Segmented<_Ends>(
                  values: _Ends.values,
                  selected: _ends,
                  labelOf: (e) => switch (e) {
                    _Ends.never => AppStrings.endsNever,
                    _Ends.onDate => AppStrings.endsOnDate,
                    _Ends.after => AppStrings.endsAfter,
                  },
                  onChanged: _saving
                      ? null
                      : (e) => setState(() {
                          _ends = e;
                          _endError = null;
                          _paymentsError = null;
                        }),
                ),
              ),
            ),
          ],
        ),
        if (_ends == _Ends.onDate) ...[
          const SizedBox(height: 20),
          FormFieldBlock(
            label: AppStrings.fieldEndDate,
            errorText: _endError,
            child: AppDateField(
              value: _endsOn,
              hint: AppStrings.hintEndDate,
              pattern: 'dd/MM/yy',
              hasError: _endError != null,
              onTap: _saving ? null : _pickEnd,
            ),
          ),
        ],
        if (_ends == _Ends.after) ...[
          const SizedBox(height: 20),
          FormFieldBlock(
            label: AppStrings.fieldPayments,
            errorText: _paymentsError,
            child: AppTextField(
              controller: _paymentsController,
              hint: AppStrings.hintPayments,
              hasError: _paymentsError != null,
              enabled: !_saving,
              suffixText: AppStrings.suffixPayments,
              keyboardType: TextInputType.number,
              onChanged: (_) {
                if (_paymentsError != null) {
                  setState(() => _paymentsError = null);
                }
              },
            ),
          ),
        ],
        const SizedBox(height: 24),

        // Count in plan
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Switch(
              value: _countInPlan,
              activeTrackColor: AppColors.primary,
              onChanged: _saving
                  ? null
                  : (v) => setState(() => _countInPlan = v),
            ),
            const SizedBox(width: 10),
            const Expanded(
              child: Padding(
                padding: EdgeInsets.only(top: 4),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      AppStrings.countInPlan,
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    SizedBox(height: 2),
                    Text(
                      AppStrings.helperCountInPlan,
                      style: TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ],
        ),
      ],
    );
  }
}

/// Pill switcher (Expense | Income, Never | On date | After...).
class _Segmented<T> extends StatelessWidget {
  final List<T> values;
  final T selected;
  final String Function(T) labelOf;
  final ValueChanged<T>? onChanged;

  const _Segmented({
    required this.values,
    required this.selected,
    required this.labelOf,
    required this.onChanged,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.segmentedBackground,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Row(
        children: [
          for (final v in values)
            Expanded(
              child: MouseRegion(
                cursor: onChanged == null
                    ? SystemMouseCursors.basic
                    : SystemMouseCursors.click,
                child: GestureDetector(
                  behavior: HitTestBehavior.opaque,
                  onTap: onChanged == null ? null : () => onChanged!(v),
                  child: Container(
                    height: 38,
                    alignment: Alignment.center,
                    decoration: v == selected
                        ? BoxDecoration(
                            color: AppColors.surface,
                            borderRadius: BorderRadius.circular(8),
                            border: Border.all(color: AppColors.border),
                          )
                        : null,
                    child: Text(
                      labelOf(v),
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: v == selected
                            ? FontWeight.w600
                            : FontWeight.w400,
                        color: v == selected
                            ? AppColors.textPrimary
                            : AppColors.textSecondary,
                      ),
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}
