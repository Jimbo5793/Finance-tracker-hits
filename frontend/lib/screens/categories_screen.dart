import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../data/wallet_repository.dart';
import '../models/category.dart';
import '../widgets/app_shell.dart';
import '../widgets/category_row_menu.dart';
import '../widgets/state_panel.dart';
import '../widgets/success_snack_bar.dart';
import 'add_subcategory_dialog.dart';
import 'create_category_dialog.dart';
import 'delete_category_dialog.dart';
import 'edit_category_dialog.dart';

enum _Status { loading, error, loaded }

/// "Manage Categories": the parent categories with their subcategories under them.
/// Reached from the wallet page, so [walletId] is only used for the way back.
class CategoriesScreen extends StatefulWidget {
  final int walletId;
  final WalletRepository walletRepository;
  final CategoryRepository categoryRepository;
  final ShellController shell;

  const CategoriesScreen({
    super.key,
    required this.walletId,
    required this.walletRepository,
    required this.categoryRepository,
    required this.shell,
  });

  @override
  State<CategoriesScreen> createState() => _CategoriesScreenState();
}

class _CategoriesScreenState extends State<CategoriesScreen> {
  _Status _status = _Status.loading;
  List<Category> _categories = const [];

  /// Ids of the categories whose subcategories are shown.
  final Set<int> _expanded = {};

  /// True while a new order is being saved. Dragging is off until it is answered.
  bool _savingOrder = false;

  /// Shown above the list when the new order could not be saved.
  String? _orderError;
  Timer? _orderErrorTimer;

  @override
  void initState() {
    super.initState();
    _load();
    _loadWalletName();
  }

  @override
  void dispose() {
    _orderErrorTimer?.cancel();
    super.dispose();
  }

  /// The top bar shows the wallet name. A browser reload loses it, so ask for it again.
  Future<void> _loadWalletName() async {
    try {
      final wallets = await widget.walletRepository.getWallets();
      for (final w in wallets) {
        if (w.id == widget.walletId) widget.shell.setWalletName(w.id, w.name);
      }
    } catch (_) {
      // Only the breadcrumb is affected.
    }
  }

  /// [showSpinner] false: refresh after saving, the list on screen stays until the new one arrives.
  Future<void> _load({bool showSpinner = true}) async {
    if (showSpinner) setState(() => _status = _Status.loading);
    try {
      final categories = await widget.categoryRepository.getCategories();
      if (!mounted) return;
      setState(() {
        _categories = categories;
        _status = _Status.loaded;
      });
    } on CategoryLoadException {
      if (!mounted) return;
      if (_status != _Status.loaded) setState(() => _status = _Status.error);
    }
  }

  Future<void> _addCategory() async {
    final created = await showCreateCategoryDialog(
      context,
      repository: widget.categoryRepository,
    );
    if (created != true || !mounted) return;
    showSuccessSnackBar(context, AppStrings.categoryCreatedBanner);
    _load(showSpinner: false);
  }

  Future<void> _addSubcategory(Category parent) async {
    final created = await showAddSubcategoryDialog(
      context,
      repository: widget.categoryRepository,
      parent: parent,
    );
    if (created == null || !mounted) return;
    showSuccessSnackBar(
      context,
      AppStrings.subcategoryAdded(created.name, parent.name),
    );
    setState(() => _expanded.add(parent.id)); // show the new one
    _load(showSpinner: false);
  }

  Future<void> _editCategory(Category c) async {
    final newName = await showEditCategoryDialog(
      context,
      repository: widget.categoryRepository,
      category: c,
    );
    if (newName == null || !mounted) return;
    showSuccessSnackBar(context, AppStrings.categoryUpdated(newName));
    _load(showSpinner: false);
  }

  Future<void> _deleteCategory(Category c) async {
    final gone = await showDeleteCategoryDialog(
      context,
      repository: widget.categoryRepository,
      category: c,
    );
    if (gone != true || !mounted) return;
    showSuccessSnackBar(context, AppStrings.categoryDeleted(c.name));
    setState(() {
      _expanded.remove(c.id);
      _categories = [
        for (final other in _categories)
          if (other.id != c.id) other,
      ];
    });
    _load(showSpinner: false); // confirm with the server's list
  }

  /// The new order is shown at once. If the backend does not accept it, the old
  /// order comes back and a message says so.
  Future<void> _reorder(int oldIndex, int newIndex) async {
    if (_savingOrder) return;
    if (newIndex > oldIndex) newIndex -= 1; // Flutter counts the gap left by the dragged row
    if (newIndex == oldIndex) return;

    final before = _categories;
    final next = List<Category>.of(before);
    next.insert(newIndex, next.removeAt(oldIndex));
    setState(() {
      _categories = next;
      _savingOrder = true;
      _orderError = null;
    });

    try {
      await widget.categoryRepository.reorderCategories([
        for (final c in next) c.id,
      ]);
      if (!mounted) return;
      setState(() => _savingOrder = false);
    } on CategoryChangeException catch (e) {
      if (!mounted) return;
      setState(() {
        _categories = before;
        _savingOrder = false;
      });
      _showOrderError(AppStrings.categoriesReorderFailed);
      // 400: the list on screen no longer matches the server (e.g. a category
      // was changed in another tab), so load it again.
      if (e.statusCode == 400) _load(showSpinner: false);
    }
  }

  void _showOrderError(String text) {
    setState(() => _orderError = text);
    _orderErrorTimer?.cancel();
    _orderErrorTimer = Timer(const Duration(seconds: 6), () {
      if (mounted) setState(() => _orderError = null);
    });
  }

  void _toggle(int id) => setState(() {
    if (!_expanded.remove(id)) _expanded.add(id);
  });

  @override
  Widget build(BuildContext context) {
    return PageBody(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [_titleRow(), const SizedBox(height: 32), _content()],
      ),
    );
  }

  Widget _titleRow() {
    return Row(
      children: [
        const Expanded(
          child: Text(
            AppStrings.manageCategories,
            style: TextStyle(
              fontSize: 44,
              fontWeight: FontWeight.w700,
              color: AppColors.textPrimary,
            ),
          ),
        ),
        const SizedBox(width: 16),
        OutlinedButton(
          onPressed: () => context.go('/wallets/${widget.walletId}'),
          style: OutlinedButton.styleFrom(
            foregroundColor: AppColors.textPrimary,
            side: const BorderSide(color: AppColors.textPrimary),
            minimumSize: const Size(0, 42),
            padding: const EdgeInsets.symmetric(horizontal: 18),
            textStyle: const TextStyle(fontSize: 16),
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(8),
            ),
          ),
          child: const Text(AppStrings.backToWallet),
        ),
      ],
    );
  }

  Widget _content() {
    switch (_status) {
      case _Status.loading:
        return const Padding(
          padding: EdgeInsets.only(top: 24),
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
                AppStrings.categoriesLoading,
                style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
              ),
            ],
          ),
        );

      case _Status.error:
        return StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.categoriesErrorTitle,
          message: AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: () => _load(),
        );

      case _Status.loaded:
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            _card(),
            const SizedBox(height: 16),
            const Text(
              AppStrings.subcategoriesNote,
              style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
            ),
          ],
        );
    }
  }

  Widget _card() {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.fromLTRB(28, 24, 28, 12),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              const Expanded(
                child: Text(
                  AppStrings.yourCategories,
                  style: TextStyle(fontSize: 36, color: AppColors.textPrimary),
                ),
              ),
              IconButton(
                onPressed: _addCategory,
                tooltip: AppStrings.addCategory,
                iconSize: 40,
                padding: EdgeInsets.zero,
                color: AppColors.textPrimary,
                icon: const Icon(Icons.add_circle_outline),
              ),
            ],
          ),
          const SizedBox(height: 24),
          if (_orderError != null) ...[
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
              decoration: BoxDecoration(
                color: AppColors.errorBannerBackground,
                borderRadius: BorderRadius.circular(10),
                border: Border.all(color: AppColors.errorBorder),
              ),
              child: Text(
                _orderError!,
                style: const TextStyle(fontSize: 14, color: AppColors.errorText),
              ),
            ),
            const SizedBox(height: 16),
          ],
          if (_categories.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 32),
              child: Center(
                child: Text(
                  AppStrings.categoriesEmpty,
                  style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
                ),
              ),
            )
          else
            ReorderableListView.builder(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              buildDefaultDragHandles: false, // each row has its own handle
              itemCount: _categories.length,
              onReorder: _reorder,
              proxyDecorator: (child, index, animation) => Material(
                color: AppColors.surface,
                surfaceTintColor: Colors.transparent,
                elevation: 4,
                borderRadius: BorderRadius.circular(12),
                child: child,
              ),
              itemBuilder: (context, i) => _categoryRow(_categories[i], i),
            ),
        ],
      ),
    );
  }

  Widget _categoryRow(Category c, int index) {
    final open = _expanded.contains(c.id);
    return Column(
      key: ValueKey(c.id), // ReorderableListView needs a key on every item
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Divider(height: 1, color: AppColors.border),
        InkWell(
          onTap: () => _toggle(c.id),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 14),
            child: Row(
              children: [
                ReorderableDragStartListener(
                  index: index,
                  enabled: !_savingOrder,
                  child: Tooltip(
                    message: AppStrings.dragToReorder,
                    child: MouseRegion(
                      cursor: _savingOrder
                          ? SystemMouseCursors.basic
                          : SystemMouseCursors.grab,
                      child: Icon(
                        Icons.drag_indicator,
                        size: 22,
                        color: _savingOrder
                            ? AppColors.buttonDisabledText
                            : AppColors.textSecondary,
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Icon(
                  open ? Icons.keyboard_arrow_up : Icons.keyboard_arrow_down,
                  size: 24,
                  color: AppColors.textPrimary,
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        c.name,
                        style: const TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        AppStrings.subcategoryCount(c.subcategories.length),
                        style: const TextStyle(
                          fontSize: 14,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ],
                  ),
                ),
                CategoryRowMenu(
                  onEdit: () => _editCategory(c),
                  onDelete: () => _deleteCategory(c),
                ),
              ],
            ),
          ),
        ),
        if (open) _subcategoryPanel(c),
      ],
    );
  }

  Widget _subcategoryPanel(Category c) {
    // Income subcategories have no flag, so they get no label.
    final showFlag = c.kind == 'expense';
    return Container(
      margin: const EdgeInsets.fromLTRB(40, 0, 0, 12),
      padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 6),
      decoration: BoxDecoration(
        color: AppColors.summaryTile,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (var i = 0; i < c.subcategories.length; i++) ...[
            if (i > 0) const Divider(height: 1, color: AppColors.border),
            _subcategoryRow(c.subcategories[i], showFlag),
          ],
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton.icon(
              onPressed: () => _addSubcategory(c),
              icon: const Icon(Icons.add, size: 18),
              label: const Text(AppStrings.addSubcategory),
              style: TextButton.styleFrom(
                foregroundColor: AppColors.textPrimary,
                textStyle: const TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _subcategoryRow(Subcategory s, bool showFlag) {
    final mandatory = s.mandatory == true;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 14),
      child: Row(
        children: [
          Expanded(
            child: Text(
              s.name,
              style: const TextStyle(fontSize: 14, color: AppColors.textPrimary),
            ),
          ),
          if (showFlag)
            mandatory
                ? Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 10,
                      vertical: 4,
                    ),
                    decoration: BoxDecoration(
                      color: AppColors.chipBackground,
                      borderRadius: BorderRadius.circular(999),
                    ),
                    child: const Text(
                      AppStrings.mandatoryLabel,
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                  )
                : const Text(
                    AppStrings.nonMandatoryLabel,
                    style: TextStyle(
                      fontSize: 12.5,
                      color: AppColors.textSecondary,
                    ),
                  ),
        ],
      ),
    );
  }
}
