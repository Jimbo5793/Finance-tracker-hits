import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../data/operation_repository.dart';
import '../data/wallet_repository.dart';
import '../models/category.dart';
import '../models/operation.dart';
import '../models/wallet.dart';
import '../utils/money.dart';
import '../utils/operation_validators.dart';
import '../widgets/emoji_icon.dart';
import '../widgets/form_dialog.dart';
import '../widgets/form_fields.dart';
import '../widgets/primary_button.dart';
import '../widgets/success_snack_bar.dart';
import '../widgets/wallet_card.dart';

/// What the form records. The name is also what the backend expects in "type".
enum OperationKind { income, expense, transfer }

/// Opens the record form for [kind]. Completes with the new operation, or null if cancelled.
/// With [chooseWallet] the user picks the wallet ([initialWallet] is preselected).
/// Without it the form is for [initialWallet] only and has no wallet field.
/// For a transfer, [initialWallet] is the "From" wallet; without [chooseWallet]
/// it is shown but cannot be changed.
/// [onAddWallet] runs after the form closes when the user has no wallets and
/// presses "Add wallet".
Future<Operation?> showRecordOperationDialog(
  BuildContext context, {
  required OperationKind kind,
  required WalletRepository wallets,
  required CategoryRepository categories,
  required OperationRepository operations,
  Wallet? initialWallet,
  bool chooseWallet = true,
  VoidCallback? onAddWallet,
}) {
  assert(chooseWallet || initialWallet != null);
  return showDialog<Operation>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => RecordOperationDialog(
      kind: kind,
      wallets: wallets,
      categories: categories,
      operations: operations,
      initialWallet: initialWallet,
      chooseWallet: chooseWallet,
      onAddWallet: onAddWallet,
    ),
  );
}

enum _Stage { loading, loadFailed, noWallets, form }

class RecordOperationDialog extends StatefulWidget {
  final OperationKind kind;
  final WalletRepository wallets;
  final CategoryRepository categories;
  final OperationRepository operations;
  final Wallet? initialWallet;
  final bool chooseWallet;
  final VoidCallback? onAddWallet;

  const RecordOperationDialog({
    super.key,
    required this.kind,
    required this.wallets,
    required this.categories,
    required this.operations,
    this.initialWallet,
    this.chooseWallet = true,
    this.onAddWallet,
  });

  @override
  State<RecordOperationDialog> createState() => _RecordOperationDialogState();
}

class _RecordOperationDialogState extends State<RecordOperationDialog> {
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

  final _amountController = TextEditingController();
  final _commentController = TextEditingController();
  final _titleController = TextEditingController();

  _Stage _stage = _Stage.loading;
  List<Wallet> _wallets = const [];
  List<Category> _categories = const [];
  bool _categoriesFailed = false;

  Wallet? _wallet;
  Wallet? _toWallet; // transfer only
  Category _category = _noCategory;
  Subcategory _subcategory = _noSubcategory;

  // The backend only accepts days of the current month in UTC, so the picker follows UTC too.
  late final DateTime _firstDay;
  late final DateTime _lastDay;
  late DateTime _date;

  String? _walletError;
  String? _toWalletError;
  String? _amountError;
  String? _dateError;
  String? _categoryError;
  String? _subcategoryError;
  String? _commentError;
  String? _titleError;

  bool _saving = false;
  bool _saveFailed = false;

  bool get _income => widget.kind == OperationKind.income;
  bool get _transfer => widget.kind == OperationKind.transfer;
  String get _title => _transfer
      ? AppStrings.recordTransfer
      : _income
      ? AppStrings.recordIncome
      : AppStrings.recordExpense;
  String get _subtitle => _transfer
      ? '' // the design has no subtitle on the transfer form
      : _income
      ? AppStrings.recordIncomeSubtitle
      : AppStrings.recordExpenseSubtitle;
  String get _amountHelper => _transfer
      ? AppStrings.helperAmountTransfer
      : _income
      ? AppStrings.helperAmountIncome
      : AppStrings.helperAmount;
  String get _noWalletsMessage => _transfer
      ? (_wallets.isEmpty
            ? AppStrings.noWalletsForTransfer
            : AppStrings.needTwoWalletsForTransfer)
      : _income
      ? AppStrings.noWalletsForIncome
      : AppStrings.noWalletsForExpense;

  /// Wallets the money can go to: every wallet except the "From" one.
  List<Wallet> get _toOptions =>
      _wallets.where((w) => w.id != _wallet?.id).toList();

  /// Both wallets chosen and their currencies differ.
  bool get _currencyMismatch =>
      _transfer &&
      _wallet != null &&
      _toWallet != null &&
      _wallet!.currency != _toWallet!.currency;

  @override
  void initState() {
    super.initState();
    final now = DateTime.now().toUtc();
    _firstDay = DateTime(now.year, now.month, 1);
    _lastDay = DateTime(now.year, now.month + 1, 0);
    _date = DateTime(now.year, now.month, now.day); // today
    _load();
  }

  @override
  void dispose() {
    _amountController.dispose();
    _commentController.dispose();
    _titleController.dispose();
    super.dispose();
  }

  Future<List<Category>> _fetchCategories() async {
    if (_transfer) return const []; // transfers have no category
    try {
      return await widget.categories.getCategories(kind: widget.kind.name);
    } on CategoryLoadException {
      // The category is optional, so this must not block the form.
      _categoriesFailed = true;
      return const [];
    }
  }

  Future<void> _load() async {
    setState(() {
      _stage = _Stage.loading;
      _categoriesFailed = false;
    });
    try {
      // A form for one wallet already has it, so only the categories are loaded.
      // A transfer always needs the full list, for the "To" field.
      final fixed = (widget.chooseWallet || _transfer)
          ? null
          : widget.initialWallet;
      final results = await Future.wait<Object>([
        fixed != null
            ? Future.value(<Wallet>[fixed])
            : widget.wallets.getWallets(),
        _fetchCategories(),
      ]);
      if (!mounted) return;

      final wallets = results[0] as List<Wallet>;
      setState(() {
        _wallets = wallets;
        _categories = results[1] as List<Category>;
        // Preselect only when opened from a wallet. Otherwise the user must choose.
        _wallet = wallets
            .where((w) => w.id == widget.initialWallet?.id)
            .firstOrNull;
        _toWallet = null;
        final needed = _transfer ? 2 : 1;
        _stage = wallets.length < needed ? _Stage.noWallets : _Stage.form;
      });
    } on WalletLoadException {
      if (!mounted) return;
      setState(() => _stage = _Stage.loadFailed);
    }
  }

  Future<void> _pickDate() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _date,
      firstDate: _firstDay, // days of other months cannot be picked
      lastDate: _lastDay,
    );
    if (picked == null) return;
    setState(() {
      _date = DateTime(picked.year, picked.month, picked.day);
      _dateError = null;
    });
  }

  Future<void> _submit() async {
    if (_saving) return; // a second click while the request runs does nothing

    final walletError = OperationValidators.wallet(_wallet);
    final toWalletError = _transfer && _toWallet == null
        ? AppStrings.errorToWalletRequired
        : null;
    var amountError = OperationValidators.amount(_amountController.text);
    if (_transfer && _amountController.text.trim().isEmpty) {
      amountError = AppStrings.errorAmountRequiredTransfer;
    }
    // The transfer form has no title field, so there is nothing to check.
    final titleError = _transfer
        ? null
        : OperationValidators.title(_titleController.text);

    setState(() {
      _saveFailed = false;
      _walletError = walletError;
      _toWalletError = toWalletError;
      _amountError = amountError;
      _dateError = null;
      _categoryError = null;
      _subcategoryError = null;
      _commentError = null;
      _titleError = titleError;
    });

    // Nothing is sent while the form has errors.
    if (walletError != null ||
        toWalletError != null ||
        amountError != null ||
        titleError != null) {
      return;
    }
    if (_currencyMismatch) return; // Save is disabled, this is only a safeguard

    setState(() => _saving = true);

    final wallet = _wallet!;
    final comment = _commentController.text.trim(); // empty for transfers
    try {
      if (_transfer) {
        final to = _toWallet!;
        final transfer = await widget.operations.createTransfer(
          walletId: wallet.id,
          toWalletId: to.id,
          title: AppStrings.transferTitle(to.name), // no title field in the design
          amount: double.parse(_amountController.text.trim()),
          date: DateFormat('yyyy-MM-dd').format(_date), // today
        );
        if (!mounted) return;
        showSuccessSnackBar(context, AppStrings.transferDone);
        Navigator.of(context).pop<Operation>(transfer);
        return;
      }

      final operation = await widget.operations.createOperation(
        walletId: wallet.id,
        type: widget.kind.name,
        title: _titleController.text.trim(),
        amount: double.parse(_amountController.text.trim()),
        date: DateFormat('yyyy-MM-dd').format(_date),
        categoryId: _category.id == _noCategory.id ? null : _category.id,
        subcategoryId: _subcategory.id == _noSubcategory.id
            ? null
            : _subcategory.id,
        comment: comment.isEmpty ? null : comment,
      );
      if (!mounted) return;
      showSuccessSnackBar(
        context,
        _income
            ? AppStrings.incomeCreated
            : AppStrings.expenseRecorded(
                '${formatBalance(operation.amount)} ${wallet.currency}',
                wallet.name,
              ),
      );
      Navigator.of(context).pop<Operation>(operation);
    } on CreateOperationException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _applyBackendErrors(e);
      });
    }
  }

  /// Each backend error goes under its own field. Anything else (no connection,
  /// server error) becomes the general "Could not save" banner. Typed values stay.
  void _applyBackendErrors(CreateOperationException e) {
    final errors = e.fieldErrors;
    _walletError = errors['walletid']?.firstOrNull;
    _toWalletError = errors['towalletid']?.firstOrNull;
    if (_transfer && _walletError != null) {
      // No From field, so a problem with the source wallet is shown under the only wallet field.
      _toWalletError ??= _walletError;
      _walletError = null;
    }
    _amountError = errors['amount']?.firstOrNull;
    _dateError = errors['date']?.firstOrNull;
    _categoryError = errors['categoryid']?.firstOrNull;
    _subcategoryError = errors['subcategoryid']?.firstOrNull;
    _commentError = errors['comment']?.firstOrNull;
    _titleError = errors['title']?.firstOrNull;
    // With no wallet field, a wallet error has nowhere to show, so it becomes the banner.
    // (A transfer always shows its From field.)
    final walletShown = widget.chooseWallet && !_transfer && _walletError != null;
    _saveFailed =
        !walletShown &&
        _toWalletError == null &&
        _amountError == null &&
        _dateError == null &&
        _categoryError == null &&
        _subcategoryError == null &&
        _commentError == null &&
        _titleError == null;
  }

  void _close() => Navigator.of(context).pop();

  @override
  Widget build(BuildContext context) {
    switch (_stage) {
      case _Stage.loading:
        return _frame([
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 40),
            child: Center(
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  SizedBox(
                    width: 14,
                    height: 14,
                    child: CircularProgressIndicator(
                      strokeWidth: 1.5,
                      color: AppColors.textMuted,
                    ),
                  ),
                  SizedBox(width: 10),
                  Text(
                    AppStrings.loadingWallets,
                    style: TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ]);

      case _Stage.loadFailed:
        return _frame([
          _centered(
            title: AppStrings.errorTitle,
            message: AppStrings.errorMessage,
            button: PrimaryButton(
              label: AppStrings.retry,
              icon: Icons.refresh,
              onPressed: _load,
            ),
          ),
        ]);

      case _Stage.noWallets:
        return _frame([
          _centered(
            title: AppStrings.emptyTitle,
            message: _noWalletsMessage,
            button: PrimaryButton(
              label: AppStrings.addWallet,
              icon: Icons.add,
              onPressed: () {
                Navigator.of(context).pop();
                widget.onAddWallet?.call();
              },
            ),
          ),
        ]);

      case _Stage.form:
        return _form();
    }
  }

  /// Dialog without the Save footer (loading and no wallets states).
  Widget _frame(List<Widget> children) => FormDialog(
    title: _title,
    subtitle: _subtitle,
    onClose: _close,
    children: children,
  );

  Widget _centered({
    required String title,
    required String message,
    required Widget button,
  }) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 24),
      child: Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              title,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontSize: 20,
                fontWeight: FontWeight.w500,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              message,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textSecondary,
              ),
            ),
            const SizedBox(height: 20),
            button,
          ],
        ),
      ),
    );
  }

  /// Shown when the two wallets have different currencies. Save stays disabled.
  /// (US29 replaces this with the conversion preview.)
  Widget _currencyNotice() {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: AppColors.errorBannerBackground,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: AppColors.errorBorder),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Icon(Icons.info_outline, size: 18, color: AppColors.errorText),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              AppStrings.transferDifferentCurrencies(
                _wallet!.currency,
                _toWallet!.currency,
              ),
              style: const TextStyle(fontSize: 14, color: AppColors.errorText),
            ),
          ),
        ],
      ),
    );
  }

  Widget _form() {
    return FormDialog(
      title: _title,
      subtitle: _subtitle,
      onClose: _close,
      onSubmit: _submit,
      canSubmit: !_currencyMismatch,
      submitLabel: _transfer ? AppStrings.transferButton : null,
      saving: _saving,
      saveFailed: _saveFailed,
      children: [
        // 1. Wallet (only when the user has to choose one). A transfer always
        //    shows it as "From"; it is locked when the form was opened from a wallet.
        // (A transfer has no From field: the money leaves the wallet it was opened from.)
        if (widget.chooseWallet && !_transfer) ...[
          FormFieldBlock(
            label: AppStrings.fieldWallet,
            errorText: _walletError,
            child: AppDropdownField<Wallet>(
              value: _wallet,
              options: _wallets,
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
                  Flexible(child: Text(w.name, overflow: TextOverflow.ellipsis)),
                  const SizedBox(width: 10),
                  Text(
                    w.currency,
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
              onChanged: _saving
                  ? null
                  : (w) => setState(() {
                      _wallet = w;
                      _walletError = null;
                      // The "To" wallet cannot be the same as "From".
                      if (_toWallet?.id == w?.id) _toWallet = null;
                    }),
            ),
          ),
          const SizedBox(height: 20),
        ],

        // 1b. To wallet (transfer only)
        if (_transfer) ...[
          FormFieldBlock(
            label: AppStrings.fieldTransferWallets,
            errorText: _toWalletError,
            child: AppDropdownField<Wallet>(
              value: _toWallet,
              options: _toOptions,
              hint: AppStrings.hintTransferWallets,
              hasError: _toWalletError != null,
              labelOf: (w) => w.name,
              optionBuilder: (w) => Row(
                children: [
                  Icon(
                    WalletCard.typeIcon(w.type),
                    size: 18,
                    color: AppColors.textPrimary,
                  ),
                  const SizedBox(width: 12),
                  Flexible(child: Text(w.name, overflow: TextOverflow.ellipsis)),
                  const SizedBox(width: 10),
                  Text(
                    w.currency,
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
              onChanged: _saving
                  ? null
                  : (w) => setState(() {
                      _toWallet = w;
                      _toWalletError = null;
                    }),
            ),
          ),
          if (_currencyMismatch) ...[
            const SizedBox(height: 12),
            _currencyNotice(),
          ],
          const SizedBox(height: 20),
        ],

        // 2. Title (not on the transfer form)
        if (!_transfer) ...[
        FormFieldBlock(
          label: AppStrings.fieldTitle,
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
        const SizedBox(height: 20),
        ],

        // 3. Amount
        FormFieldBlock(
          label: AppStrings.fieldAmount,
          errorText: _amountError,
          helperText: _amountHelper,
          child: AppTextField(
            controller: _amountController,
            hint: AppStrings.hintAmount,
            hasError: _amountError != null,
            enabled: !_saving,
            suffixText: _wallet?.currency,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            onChanged: (_) {
              if (_amountError != null) setState(() => _amountError = null);
            },
            onSubmitted: (_) => _submit(),
          ),
        ),
        const SizedBox(height: 20),

        // 4. Date (today by default). Not on the transfer form.
        if (!_transfer) ...[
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
        const SizedBox(height: 20),
        ],

        // 5. Category (optional, only of this kind). Not for transfers.
        if (!_transfer) ...[
        FormFieldBlock(
          label: AppStrings.fieldCategory,
          errorText: _categoryError,
          helperText: _categoriesFailed ? AppStrings.categoriesFailed : null,
          child: AppDropdownField<Category>(
            value: _category,
            options: [_noCategory, ..._categories],
            hint: AppStrings.noCategory,
            hasError: _categoryError != null,
            labelOf: (c) => c.name,
            optionBuilder: (c) => Row(
              children: [
                if (c.id != _noCategory.id) ...[
                  EmojiIcon(emoji: c.icon, size: 18),
                  const SizedBox(width: 12),
                ],
                Flexible(child: Text(c.name, overflow: TextOverflow.ellipsis)),
              ],
            ),
            onChanged: _saving
                ? null
                : (c) => setState(() {
                    _category = c ?? _noCategory;
                    _subcategory = _noSubcategory; // belongs to the old category
                    _categoryError = null;
                    _subcategoryError = null;
                  }),
          ),
        ),
        const SizedBox(height: 20),

        // 5b. Subcategory (optional). Only when the chosen category has some.
        if (_category.subcategories.isNotEmpty) ...[
          FormFieldBlock(
            label: AppStrings.fieldSubcategory,
            errorText: _subcategoryError,
            child: AppDropdownField<Subcategory>(
              value: _subcategory,
              options: [_noSubcategory, ..._category.subcategories],
              hint: AppStrings.noSubcategory,
              hasError: _subcategoryError != null,
              labelOf: (s) => s.name,
              optionBuilder: (s) => Row(
                children: [
                  Flexible(child: Text(s.name, overflow: TextOverflow.ellipsis)),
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
                    }),
            ),
          ),
          const SizedBox(height: 20),
        ],
        ],

        // 6. Comment (optional). Not on the transfer form.
        if (!_transfer)
        FormFieldBlock(
          label: AppStrings.fieldComment,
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
      ],
    );
  }
}