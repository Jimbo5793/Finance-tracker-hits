import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/wallet_repository.dart';
import '../models/currency.dart';
import '../models/wallet.dart';
import '../models/wallet_total.dart';
import '../widgets/app_shell.dart';
import '../widgets/primary_button.dart';
import '../widgets/state_panel.dart';
import '../widgets/total_balance_card.dart';
import '../widgets/wallet_card.dart';
import '../widgets/wallet_card_skeleton.dart';
import '../data/category_repository.dart';
import '../data/operation_repository.dart';
import '../data/primary_currency_defaulter.dart';
import '../data/settings_repository.dart';
import '../data/total_breakdown.dart';
import '../widgets/secondary_button.dart';
import 'record_expense_dialog.dart';
import 'record_income_dialog.dart';
import 'create_wallet_dialog.dart';
import 'delete_wallet_dialog.dart';
import 'edit_wallet_dialog.dart';

enum _LoadState { loading, error, empty, loaded }

/// The total card loads after the wallets and never blocks them.
/// hidden: no main currency (the total endpoint answers 409), or nothing loaded yet.
enum _TotalState { hidden, loading, error, loaded }

class WalletsScreen extends StatefulWidget {
  final WalletRepository repository;
  final OperationRepository operationRepository;
  final CategoryRepository categoryRepository;

  /// Used to give a user without a main currency the one of their first
  /// wallet, and for the "By wallet" part of the total card. Without it the
  /// total card still works, but has neither.
  final SettingsRepository? settings;

  const WalletsScreen({
    super.key,
    required this.repository,
    required this.operationRepository,
    required this.categoryRepository,
    this.settings,
  });

  @override
  State<WalletsScreen> createState() => _WalletsScreenState();
}

class _WalletsScreenState extends State<WalletsScreen> {
  _LoadState _state = _LoadState.loading;
  List<Wallet> _wallets = const [];

  _TotalState _totalState = _TotalState.hidden;
  WalletTotal? _total;
  TotalBreakdown? _breakdown;
  String? _symbol;
  List<Currency>? _currencies;

  /// Only the newest total request may change the screen.
  int _totalRequest = 0;

  /// The green line under the header ("created", "saved", "deleted") and the
  /// card that is highlighted with it.
  String? _notice;
  int? _highlightId;
  Timer? _bannerTimer;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _bannerTimer?.cancel();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _state = _LoadState.loading;
      _notice = null;
      _highlightId = null;
    });
    try {
      final wallets = await widget.repository.getWallets();
      if (!mounted) return;
      setState(() {
        _wallets = wallets;
        _state = wallets.isEmpty ? _LoadState.empty : _LoadState.loaded;
      });
      unawaited(_loadTotal());
    } on WalletLoadException {
      if (!mounted) return;
      setState(() => _state = _LoadState.error);
    }
  }

  /// A user without a main currency first gets the one of their first wallet,
  /// then the total is asked for. A failed total does not touch the wallets.
  Future<void> _loadTotal() async {
    final request = ++_totalRequest;
    final wallets = _wallets;
    final settings = widget.settings;

    setState(() => _totalState = _TotalState.loading);
    try {
      if (settings != null) await defaultPrimaryCurrency(settings, wallets);

      final total = await widget.repository.getTotal();
      if (!mounted || request != _totalRequest) return;
      if (total == null) {
        setState(() => _totalState = _TotalState.hidden);
        return;
      }

      TotalBreakdown? breakdown;
      if (settings != null && total.total != null && wallets.isNotEmpty) {
        breakdown = await buildTotalBreakdown(settings, total.currency, wallets);
      }
      final symbol = await _symbolOf(total.currency);
      if (!mounted || request != _totalRequest) return;

      setState(() {
        _total = total;
        _breakdown = breakdown;
        _symbol = symbol;
        _totalState = _TotalState.loaded;
      });
    } on WalletTotalException {
      if (!mounted || request != _totalRequest) return;
      setState(() => _totalState = _TotalState.error);
    }
  }

  /// "€" for EUR. Null when the currencies cannot be loaded: the card just
  /// leaves the symbol out.
  Future<String?> _symbolOf(String code) async {
    try {
      _currencies ??= await widget.repository.getCurrencies();
      for (final c in _currencies!) {
        if (c.code == code) return c.symbol;
      }
    } catch (_) {}
    return null;
  }

  Future<void> _recordExpense() async {
    final recorded = await showRecordExpenseDialog(
      context,
      wallets: widget.repository,
      categories: widget.categoryRepository,
      operations: widget.operationRepository,
      onAddWallet: _openCreateForm, // shown to a user with no wallets
    );
    // Balances changed, so reload the cards.
    if (recorded != null && mounted) _load();
  }
  
  Future<void> _recordIncome() async {
    final recorded = await showRecordIncomeDialog(
      context,
      wallets: widget.repository,
      categories: widget.categoryRepository,
      operations: widget.operationRepository,
      onAddWallet: _openCreateForm, // shown to a user with no wallets
    );
    // Balances changed, so reload the cards.
    if (recorded != null && mounted) _load();
  }

  Future<void> _openCreateForm() async {
    final created = await showDialog<Wallet>(
      context: context,
      barrierDismissible: false,
      barrierColor: AppColors.scrim,
      builder: (_) => CreateWalletDialog(repository: widget.repository),
    );
    if (created == null || !mounted) return; // cancelled

    // If the list never loaded, reload it so the old wallets are not hidden.
    if (_state != _LoadState.loaded && _state != _LoadState.empty) {
      _load();
      return;
    }

    setState(() {
      _wallets = [..._wallets, created]; // backend lists oldest first
      _state = _LoadState.loaded;
    });
    _showNotice(AppStrings.walletCreated(created.name), highlight: created.id);
    unawaited(_loadTotal()); // the new wallet is part of the total
  }

  void _showNotice(String text, {int? highlight}) {
    setState(() {
      _notice = text;
      _highlightId = highlight;
    });
    _bannerTimer?.cancel();
    _bannerTimer = Timer(const Duration(seconds: 6), () {
      if (mounted) {
        setState(() {
          _notice = null;
          _highlightId = null;
        });
      }
    });
  }

  Future<void> _editWallet(Wallet wallet) async {
    final saved = await showDialog<Wallet>(
      context: context,
      barrierDismissible: false,
      barrierColor: AppColors.scrim,
      builder: (_) => EditWalletDialog(
        repository: widget.repository,
        operations: widget.operationRepository,
        wallet: wallet,
      ),
    );
    if (saved == null || !mounted) return; // cancelled, or nothing changed

    setState(() {
      _wallets = [for (final w in _wallets) w.id == saved.id ? saved : w];
    });
    _showNotice(AppStrings.changesSaved, highlight: saved.id);
    unawaited(_loadTotal()); // a changed currency changes the total
  }

  Future<void> _deleteWallet(Wallet wallet) async {
    final deleted = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      barrierColor: AppColors.scrim,
      builder: (_) =>
          DeleteWalletDialog(repository: widget.repository, wallet: wallet),
    );
    if (deleted != true || !mounted) return;

    final left = _wallets.where((w) => w.id != wallet.id).toList();
    setState(() {
      _wallets = left;
      _state = left.isEmpty ? _LoadState.empty : _LoadState.loaded;
    });
    _showNotice(AppStrings.walletDeleted(wallet.name));
    unawaited(_loadTotal());
  }

  @override
  Widget build(BuildContext context) {
    return PageBody(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SizedBox(height: 16),
          _Header(
            onAddWallet: _openCreateForm,
            onRecordExpense: _recordExpense,
            onRecordIncome: _recordIncome,
          ),
          const SizedBox(height: 32),
          _body(),
        ],
      ),
    );
  }

  /// The total card, or null when there is nothing to show (no main currency).
  Widget? _totalCard() {
    switch (_totalState) {
      case _TotalState.hidden:
        return null;
      case _TotalState.loading:
        return const TotalBalanceCardLoading();
      case _TotalState.error:
        return TotalBalanceCardError(onRetry: _loadTotal);
      case _TotalState.loaded:
        return TotalBalanceCard(
          total: _total!,
          walletCount: _wallets.length,
          symbol: _symbol,
          breakdown: _breakdown,
        );
    }
  }

  Widget _body() {
    switch (_state) {
      case _LoadState.loading:
        return const _LoadingView();
      case _LoadState.error:
        return StatePanel(
          icon: Icons.cloud_off_outlined,
          tileColor: AppColors.errorTile,
          iconColor: AppColors.errorIcon,
          title: AppStrings.errorTitle,
          message: AppStrings.errorMessage,
          buttonLabel: AppStrings.retry,
          buttonIcon: Icons.refresh,
          onPressed: _load,
        );
      case _LoadState.empty:
        // No wallets: the total is 0 in the main currency, not an error.
        final emptyCard = _totalCard();
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (_notice != null) ...[
              _SuccessBanner(message: _notice!),
              const SizedBox(height: 24),
            ],
            if (emptyCard != null) ...[emptyCard, const SizedBox(height: 24)],
            StatePanel(
              icon: Icons.account_balance_wallet_outlined,
              tileColor: AppColors.iconTile,
              iconColor: AppColors.iconTileIcon,
              title: AppStrings.emptyTitle,
              message: AppStrings.emptyMessage,
              buttonLabel: AppStrings.addWallet,
              buttonIcon: Icons.add,
              onPressed: _openCreateForm,
            ),
          ],
        );
      case _LoadState.loaded:
        final loadedCard = _totalCard();
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (_notice != null) ...[
              _SuccessBanner(message: _notice!),
              const SizedBox(height: 24),
            ],
            // The total comes first, above the wallets (the design has it below).
            if (loadedCard != null) ...[loadedCard, const SizedBox(height: 24)],
            _WalletGrid(
              wallets: _wallets,
              highlightId: _highlightId,
              onEdit: _editWallet,
              onDelete: _deleteWallet,
            ),
          ],
        );
    }
  }
}

class _WalletGrid extends StatelessWidget {
  final List<Wallet> wallets;
  final int? highlightId;
  final ValueChanged<Wallet> onEdit;
  final ValueChanged<Wallet> onDelete;
  const _WalletGrid({
    required this.wallets,
    this.highlightId,
    required this.onEdit,
    required this.onDelete,
  });

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        const gap = 20.0;
        final columns = constraints.maxWidth >= 960
            ? 3
            : constraints.maxWidth >= 620
            ? 2
            : 1;
        final cardWidth =
            ((constraints.maxWidth - gap * (columns - 1)) / columns)
                .floorToDouble();

        return Wrap(
          spacing: gap,
          runSpacing: gap,
          children: [
            for (final w in wallets)
              WalletCard(
                wallet: w,
                width: cardWidth,
                highlighted: w.id == highlightId,
                onTap: () => context.go('/wallets/${w.id}', extra: w),
                onEdit: () => onEdit(w),
                onDelete: () => onDelete(w),
              ),
          ],
        );
      },
    );
  }
}

class _SuccessBanner extends StatelessWidget {
  final String message;
  const _SuccessBanner({required this.message});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 16),
      decoration: BoxDecoration(
        color: AppColors.successBanner,
        borderRadius: BorderRadius.circular(8),
      ),
      child: Row(
        children: [
          const Icon(
            Icons.check_circle_outline,
            size: 18,
            color: AppColors.textPrimary,
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              message,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textPrimary,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _Header extends StatelessWidget {
  final VoidCallback onAddWallet;
  final VoidCallback onRecordExpense;
  final VoidCallback onRecordIncome;
  const _Header({
    required this.onAddWallet, 
    required this.onRecordExpense,
    required this.onRecordIncome,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                AppStrings.walletsTitle,
                style: TextStyle(
                  fontSize: 36,
                  fontWeight: FontWeight.w500,
                  color: AppColors.textPrimary,
                ),
              ),
              SizedBox(height: 6),
              Text(
                AppStrings.walletsSubtitle,
                style: TextStyle(fontSize: 15, color: AppColors.textSecondary),
              ),
            ],
          ),
        ),
        // Both are always on screen, including while loading and on error.
        SecondaryButton(
          label: AppStrings.addIncome,
          icon: Icons.add,
          iconColor: AppColors.income,
          onPressed: onRecordIncome,
        ),
        const SizedBox(width: 12), 
        SecondaryButton(
          label: AppStrings.addExpense,
          icon: Icons.remove,
          iconColor: AppColors.expense,
          onPressed: onRecordExpense,
        ),
        const SizedBox(width: 12),
        PrimaryButton(
          label: AppStrings.addWallet,
          icon: Icons.add,
          onPressed: onAddWallet,
        ),
      ],
    );
  }
}

class _LoadingView extends StatelessWidget {
  const _LoadingView();

  @override
  Widget build(BuildContext context) {
    return const Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Wrap(
          spacing: 20,
          runSpacing: 20,
          children: [WalletCardSkeleton(), WalletCardSkeleton()],
        ),
        SizedBox(height: 20),
        Row(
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
              style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
            ),
          ],
        ),
      ],
    );
  }
}
