import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/operation_repository.dart';
import '../models/category.dart';
import '../models/operation.dart';
import '../utils/money.dart';
import '../utils/operation_validators.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/error_banner.dart';
import '../widgets/form_dialog.dart';
import '../widgets/form_fields.dart';
import '../widgets/success_snack_bar.dart';

Future<bool?> showOperationDetailsDialog(
  BuildContext context, {
  required Operation operation,
  required String currency,
  required List<Category> categories,
  required OperationRepository operations,
  bool startEditing = false, // <- add
}) {
  return showDialog<bool>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => OperationDetailsDialog(
      operation: operation,
      currency: currency,
      categories: categories,
      operations: operations,
      startEditing: startEditing,
    ),
  );
}

class OperationDetailsDialog extends StatefulWidget {
  final Operation operation;
  final String currency;
  final List<Category> categories;
  final OperationRepository operations;
  final bool startEditing;

  const OperationDetailsDialog({
    super.key,
    required this.operation,
    required this.currency,
    required this.categories,
    required this.operations,
    this.startEditing = false,
  });

  @override
  State<OperationDetailsDialog> createState() => _OperationDetailsDialogState();
}

class _OperationDetailsDialogState extends State<OperationDetailsDialog> {
  /// First entry of each list. Means "send nothing".
  static const _noCategory = Category(
    id: -1,
    name: AppStrings.noCategory,
    icon: '',
    kind: 'expense',
  );
  static const _noSubcategory = Subcategory(
    id: -1,
    parentId: -1,
    name: AppStrings.noSubcategory,
  );

  late final _titleController = TextEditingController(
    text: widget.operation.title,
  );
  late final _commentController = TextEditingController(
    text: widget.operation.comment ?? '',
  );
  late final _amountController = TextEditingController(
    text: widget.operation.amount.toStringAsFixed(2),
  );

  /// Only the categories of this operation's kind.
  late final List<Category> _ofKind = [
    for (final c in widget.categories)
      if (c.kind == widget.operation.type.toLowerCase()) c,
  ];
  late Category _category =
      _ofKind.where((c) => c.id == widget.operation.categoryId).firstOrNull ??
      _noCategory;
  late Subcategory _subcategory =
      _category.subcategories
          .where((s) => s.id == widget.operation.subcategoryId)
          .firstOrNull ??
      _noSubcategory;
  late DateTime _date = widget.operation.date;
  late bool _mandatory = widget.operation.mandatory == true;

  // The backend only accepts days of the current month in UTC.
  late final DateTime _firstDay;
  late final DateTime _lastDay;

  late bool _editing = widget.startEditing;
  bool _saving = false;
  bool _saveFailed = false;

  /// True when the backend said the operation is gone or locked: the list is stale.
  bool _stale = false;

  /// A sentence from the backend that fits no field (409, 404, ...).
  String? _message;

  String? _titleError;
  String? _amountError;
  String? _dateError;
  String? _categoryError;
  String? _subcategoryError;
  String? _commentError;

  bool get _income => widget.operation.isIncome;
  String get _heading =>
      _income ? AppStrings.incomeDetails : AppStrings.expenseDetails;

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _firstDay = DateTime(now.year, now.month, 1);
    _lastDay = DateTime(now.year, now.month + 1, 0);
  }

  @override
  void dispose() {
    _titleController.dispose();
    _commentController.dispose();
    _amountController.dispose();
    super.dispose();
  }

  void _close() => Navigator.of(context).pop(_stale);

  List<Widget> _spaced(List<Widget> items) => [
    for (var i = 0; i < items.length; i++) ...[
      if (i > 0) const SizedBox(height: 20),
      items[i],
    ],
  ];

  DateTime _clamp(DateTime d) =>
      d.isBefore(_firstDay) ? _firstDay : (d.isAfter(_lastDay) ? _lastDay : d);

  Future<void> _pickDate() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _clamp(_date),
      firstDate: _firstDay,
      lastDate: _lastDay,
    );
    if (picked == null) return;
    setState(() {
      _date = DateTime(picked.year, picked.month, picked.day);
      _dateError = null;
    });
  }

  // ---------- save ----------

  Future<void> _submit() async {
    if (_saving) return; // a second click while the request runs does nothing

    final titleError = OperationValidators.title(_titleController.text);
    final amountError = OperationValidators.amount(_amountController.text);
    setState(() {
      _saveFailed = false;
      _message = null;
      _titleError = titleError;
      _amountError = amountError;
      _dateError = null;
      _categoryError = null;
      _subcategoryError = null;
      _commentError = null;
    });
    // Nothing is sent while the form has errors.
    if (titleError != null || amountError != null) return;

    setState(() => _saving = true);

    final op = widget.operation;
    final comment = _commentController.text.trim();
    try {
      await widget.operations.updateOperation(
        id: op.id,
        walletId: op.walletId,
        type: op.type.toLowerCase(),
        title: _titleController.text.trim(),
        amount: double.parse(_amountController.text.trim()),
        date: DateFormat('yyyy-MM-dd').format(_date),
        categoryId: _category.id == _noCategory.id ? null : _category.id,
        subcategoryId: _subcategory.id == _noSubcategory.id
            ? null
            : _subcategory.id,
        mandatory: _income ? null : _mandatory,
        taxAmount: op.taxAmount, // not in the form, but PUT would clear it
        comment: comment.isEmpty ? null : comment,
      );
      if (!mounted) return;
      showSuccessSnackBar(context, AppStrings.operationUpdated);
      Navigator.of(context).pop(true);
    } on OperationChangeException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _applyBackendErrors(e);
      });
    }
  }

  /// Each backend error goes under its own field. A sentence that fits no field
  /// becomes the banner. Anything else (no connection, server error) becomes the
  /// general "Could not save" banner. Typed values stay.
  void _applyBackendErrors(OperationChangeException e) {
    final errors = e.fieldErrors;
    _titleError = errors['title']?.firstOrNull;
    _amountError = errors['amount']?.firstOrNull;
    _dateError = errors['date']?.firstOrNull;
    _categoryError = errors['categoryid']?.firstOrNull;
    _subcategoryError = errors['subcategoryid']?.firstOrNull;
    _commentError = errors['comment']?.firstOrNull;

    const shown = {
      'title',
      'amount',
      'date',
      'categoryid',
      'subcategoryid',
      'comment',
    };
    final other = errors.entries
        .where((x) => !shown.contains(x.key))
        .expand((x) => x.value)
        .firstOrNull;
    _message = e.message ?? other;
    _saveFailed = errors.isEmpty && e.message == null;
    if (e.statusCode == 404 || e.statusCode == 409) _stale = true;
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) => _editing ? _editForm() : _view();

  // ---------- read-only view ----------

  Widget _view() {
    final op = widget.operation;
    final hasCategory = _category.id != _noCategory.id;
    final categoryLabel = !hasCategory
        ? '—'
        : (_subcategory.id == _noSubcategory.id
              ? _category.name
              : '${_category.name} - ${_subcategory.name}');
    final comment = op.comment;

    const valueStyle = TextStyle(fontSize: 14, color: AppColors.textPrimary);

    return FormDialog(
      title: _heading,
      subtitle: '', // the design has no subtitle
      onClose: _close,
      children: _spaced([
        _readOnly(
          AppStrings.detailName,
          Text(op.title, style: valueStyle, overflow: TextOverflow.ellipsis),
        ),
        _readOnly(
          AppStrings.detailComment,
          Text(
            comment == null || comment.isEmpty ? '—' : comment,
            style: valueStyle,
            overflow: TextOverflow.ellipsis,
          ),
        ),
        _readOnly(
          AppStrings.detailCategory,
          Row(
            children: [
              if (hasCategory) ...[
                EmojiIcon(emoji: _category.icon, size: 16),
                const SizedBox(width: 8),
              ],
              Flexible(
                child: Text(
                  categoryLabel,
                  style: valueStyle,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ],
          ),
        ),
        _readOnly(
          AppStrings.fieldDate,
          Text(DateFormat('d MMM yyyy').format(op.date), style: valueStyle),
        ),
        _readOnly(
          AppStrings.fieldAmount,
          Row(
            children: [
              Expanded(
                child: Text(formatBalance(op.amount), style: valueStyle),
              ),
              Text(
                widget.currency,
                style: const TextStyle(
                  fontSize: 13,
                  color: AppColors.textSecondary,
                ),
              ),
              const SizedBox(width: 12),
            ],
          ),
        ),
        if (!_income)
          _readOnly(
            AppStrings.detailMandatory,
            Text(
              op.mandatory == true ? AppStrings.yes : AppStrings.no,
              style: valueStyle,
            ),
          ),
      ]),
    );
  }

  /// Grey box with the value and a pencil on the right.
  Widget _readOnly(String label, Widget value) {
    return FormFieldBlock(
      label: label,
      child: Container(
        height: 46,
        padding: const EdgeInsets.only(left: 14, right: 6),
        decoration: BoxDecoration(
          color: AppColors.summaryTile,
          borderRadius: BorderRadius.circular(8),
          border: Border.all(color: AppColors.border),
        ),
        child: Row(
          children: [
            Expanded(
              child: Align(alignment: Alignment.centerLeft, child: value),
            ),
            IconButton(
              onPressed: () => setState(() => _editing = true),
              tooltip: AppStrings.editTooltip,
              icon: const Icon(Icons.edit_outlined, size: 18),
              color: AppColors.textSecondary,
            ),
          ],
        ),
      ),
    );
  }

  // ---------- edit form ----------

  Widget _editForm() {
    return FormDialog(
      title: _heading,
      subtitle: '',
      onClose: _close,
      onSubmit: _submit,
      submitLabel: AppStrings.saveChanges,
      saving: _saving,
      saveFailed: _saveFailed,
      children: [
        if (_message != null) ...[
          ErrorBanner(message: _message!),
          const SizedBox(height: 20),
        ],
        ..._spaced([
          // Name
          FormFieldBlock(
            label: AppStrings.detailName,
            errorText: _titleError,
            child: AppTextField(
              controller: _titleController,
              hint: AppStrings.hintTitle,
              hasError: _titleError != null,
              enabled: !_saving,
              onChanged: (_) {
                if (_titleError != null) setState(() => _titleError = null);
              },
            ),
          ),
          // Comment
          FormFieldBlock(
            label: AppStrings.detailComment,
            errorText: _commentError,
            child: AppTextField(
              controller: _commentController,
              hint: AppStrings.hintComment,
              hasError: _commentError != null,
              enabled: !_saving,
              onChanged: (_) {
                if (_commentError != null) setState(() => _commentError = null);
              },
            ),
          ),
          // Category
          FormFieldBlock(
            label: AppStrings.detailCategory,
            errorText: _categoryError,
            child: AppDropdownField<Category>(
              value: _category,
              options: [_noCategory, ..._ofKind],
              hint: AppStrings.noCategory,
              hasError: _categoryError != null,
              labelOf: (c) => c.name,
              optionBuilder: (c) => Row(
                children: [
                  if (c.id != _noCategory.id) ...[
                    EmojiIcon(emoji: c.icon, size: 18),
                    const SizedBox(width: 12),
                  ],
                  Flexible(
                    child: Text(c.name, overflow: TextOverflow.ellipsis),
                  ),
                ],
              ),
              onChanged: _saving
                  ? null
                  : (c) => setState(() {
                      _category = c ?? _noCategory;
                      _subcategory =
                          _noSubcategory; // belongs to the old category
                      _categoryError = null;
                      _subcategoryError = null;
                    }),
            ),
          ),
          // Subcategory (only when the chosen category has some)
          if (_category.subcategories.isNotEmpty)
            FormFieldBlock(
              label: AppStrings.detailSubcategory,
              errorText: _subcategoryError,
              child: AppDropdownField<Subcategory>(
                value: _subcategory,
                options: [_noSubcategory, ..._category.subcategories],
                hint: AppStrings.noSubcategory,
                hasError: _subcategoryError != null,
                labelOf: (s) => s.name,
                optionBuilder: (s) => Row(
                  children: [
                    Flexible(
                      child: Text(s.name, overflow: TextOverflow.ellipsis),
                    ),
                    if (s.mandatory == true) ...[
                      const SizedBox(width: 10),
                      const Text(
                        AppStrings.mandatoryLabel,
                        style: TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ],
                  ],
                ),
                onChanged: _saving
                    ? null
                    : (s) => setState(() {
                        _subcategory = s ?? _noSubcategory;
                        _subcategoryError = null;
                        // Like when recording: a subcategory brings its own flag.
                        if (s != null && s.id != _noSubcategory.id) {
                          _mandatory = s.mandatory == true;
                        }
                      }),
              ),
            ),
          // Date
          FormFieldBlock(
            label: AppStrings.fieldDate,
            errorText: _dateError,
            helperText: AppStrings.helperDate,
            child: AppDateField(
              value: _date,
              hasError: _dateError != null,
              onTap: _saving ? null : _pickDate,
            ),
          ),
          // Amount
          FormFieldBlock(
            label: AppStrings.fieldAmount,
            errorText: _amountError,
            child: AppTextField(
              controller: _amountController,
              hint: AppStrings.hintAmount,
              hasError: _amountError != null,
              enabled: !_saving,
              suffixText: widget.currency,
              keyboardType: const TextInputType.numberWithOptions(
                decimal: true,
              ),
              onChanged: (_) {
                if (_amountError != null) setState(() => _amountError = null);
              },
              onSubmitted: (_) => _submit(),
            ),
          ),
          // Mandatory (expenses only)
          if (!_income)
            InkWell(
              borderRadius: BorderRadius.circular(6),
              onTap: _saving
                  ? null
                  : () => setState(() => _mandatory = !_mandatory),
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
                    AppStrings.markOperationMandatory,
                    style: TextStyle(
                      fontSize: 14,
                      color: AppColors.textPrimary,
                    ),
                  ),
                ],
              ),
            ),
        ]),
      ],
    );
  }
}
