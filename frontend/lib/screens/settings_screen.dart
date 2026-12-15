import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/primary_currency_defaulter.dart';
import '../data/settings_repository.dart';
import '../data/wallet_repository.dart';
import '../models/currency.dart';
import '../models/wallet.dart';
import '../widgets/currency_picker.dart';
import '../widgets/error_banner.dart';
import 'change_currency_dialog.dart';

enum _Section { account, currency, notifications, security, danger }

/// Settings. Only the Currency card works for now: the other cards are drawn
/// as in the design but cannot be used until their endpoints exist.
class SettingsScreen extends StatefulWidget {
  final SettingsRepository settings;
  final WalletRepository wallets;
  final VoidCallback onLogOut;

  const SettingsScreen({
    super.key,
    required this.settings,
    required this.wallets,
    required this.onLogOut,
  });

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  final Map<_Section, GlobalKey> _keys = {
    for (final s in _Section.values) s: GlobalKey(),
  };
  _Section _active = _Section.currency;

  bool _loading = true;
  bool _failed = false;
  List<Currency> _currencies = const [];
  List<Wallet> _wallets = const [];
  String? _primary;
  UserProfile? _profile;

  /// Green line at the top after a change, with Undo while there is something to undo.
  String? _banner;
  String? _undoTo;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _failed = false;
    });
    try {
      final (primary, currencies, wallets) = await (
        widget.settings.getPrimaryCurrency(),
        widget.wallets.getCurrencies(),
        widget.wallets.getWallets(),
      ).wait;
      // No main currency yet: the one of the first wallet is used.
      final current =
          primary ?? await defaultPrimaryCurrency(widget.settings, wallets);
      final profile = await widget.settings.getProfile();
      if (!mounted) return;
      setState(() {
        _currencies = currencies;
        _wallets = wallets;
        _primary = current;
        _profile = profile;
        _loading = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _failed = true;
      });
    }
  }

  Map<String, String> get _badges {
    final byCurrency = <String, List<Wallet>>{};
    for (final w in _wallets) {
      byCurrency.putIfAbsent(w.currency, () => []).add(w);
    }
    return {
      for (final e in byCurrency.entries)
        e.key: e.value.length == 1
            ? e.value.first.name
            : AppStrings.walletCount(e.value.length),
    };
  }

  Future<void> _pick(Currency to) async {
    final from = _primary;
    if (to.code == from) return;

    if (from == null) {
      // Nothing to convert yet: no question, no Undo.
      try {
        await widget.settings.setPrimaryCurrency(to.code);
        if (!mounted) return;
        setState(() {
          _primary = to.code;
          _undoTo = null;
          _banner = AppStrings.currencySet(to.code);
        });
      } on SettingsException {
        _showSaveFailed();
      }
      return;
    }

    final fromCurrency = _currencies.firstWhere(
      (c) => c.code == from,
      orElse: () => Currency(code: from, name: from, symbol: from),
    );
    final wallet =
        _wallets.where((w) => w.currency == from).firstOrNull ??
        _wallets.firstOrNull;

    final done = await showChangeCurrencyDialog(
      context,
      settings: widget.settings,
      from: fromCurrency,
      to: to,
      wallet: wallet,
    );
    if (done != true || !mounted) return;
    setState(() {
      _primary = to.code;
      _undoTo = from;
      _banner = AppStrings.currencyChanged(to.code);
    });
  }

  Future<void> _undo() async {
    final back = _undoTo;
    if (back == null) return;
    try {
      await widget.settings.setPrimaryCurrency(back);
      if (!mounted) return;
      setState(() {
        _primary = back;
        _undoTo = null;
        _banner = AppStrings.currencyChangedBack(back);
      });
    } on SettingsException {
      _showSaveFailed();
    }
  }

  void _showSaveFailed() {
    if (!mounted) return;
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(const SnackBar(content: Text(AppStrings.saveFailed)));
  }

  void _goTo(_Section s) {
    setState(() => _active = s);
    final ctx = _keys[s]!.currentContext;
    if (ctx != null) {
      Scrollable.ensureVisible(
        ctx,
        duration: const Duration(milliseconds: 250),
        curve: Curves.easeOut,
        alignment: 0.02,
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.background,
      body: Column(
        children: [
          _TopBar(onLogOut: widget.onLogOut),
          Expanded(
            child: SingleChildScrollView(
              child: Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 1040),
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(24, 40, 24, 56),
                    child: _content(),
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _content() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Text(
          AppStrings.settingsTitle,
          style: TextStyle(
            fontSize: 40,
            fontWeight: FontWeight.w500,
            color: AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 28),
        if (_banner != null) ...[
          _SuccessBanner(message: _banner!, onUndo: _undoTo == null ? null : _undo),
          const SizedBox(height: 24),
        ],
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            SizedBox(width: 220, child: _nav()),
            const SizedBox(width: 48),
            Expanded(
              child: Column(
                children: [
                  if (_profile != null) _accountCard(_profile!),
                  _currencyCard(),
                  _notificationsCard(),
                  _securityCard(),
                  _dangerCard(),
                ],
              ),
            ),
          ],
        ),
      ],
    );
  }

  // ---------- left list ----------

  Widget _nav() {
    Widget item(_Section s, String label, {Color? color}) {
      final active = _active == s;
      return MouseRegion(
        cursor: SystemMouseCursors.click,
        child: GestureDetector(
          onTap: () => _goTo(s),
          child: Container(
            height: 40,
            width: double.infinity,
            margin: const EdgeInsets.only(bottom: 4),
            padding: const EdgeInsets.symmetric(horizontal: 14),
            alignment: Alignment.centerLeft,
            decoration: BoxDecoration(
              color: active ? AppColors.menuSelected : Colors.transparent,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Text(
              label,
              style: TextStyle(
                fontSize: 14,
                fontWeight: active ? FontWeight.w600 : FontWeight.w400,
                color:
                    color ??
                    (active ? AppColors.textPrimary : AppColors.textSecondary),
              ),
            ),
          ),
        ),
      );
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Padding(
          padding: EdgeInsets.only(bottom: 12),
          child: Text(
            AppStrings.onThisPage,
            style: TextStyle(
              fontSize: 11,
              letterSpacing: 0.4,
              color: AppColors.textMuted,
            ),
          ),
        ),
        if (_profile != null)
          item(_Section.account, AppStrings.settingsAccount),
        item(_Section.currency, AppStrings.settingsCurrency),
        item(_Section.notifications, AppStrings.settingsNotifications),
        item(_Section.security, AppStrings.settingsSecurity),
        item(
          _Section.danger,
          AppStrings.settingsDanger,
          color: AppColors.errorText,
        ),
      ],
    );
  }

  // ---------- cards ----------

  Widget _accountCard(UserProfile profile) {
    final initials = profile.username.isEmpty
        ? '?'
        : profile.username.substring(0, profile.username.length >= 2 ? 2 : 1).toUpperCase();
    return _Card(
      key: _keys[_Section.account],
      title: AppStrings.settingsAccount,
      subtitle: AppStrings.settingsAccountSubtitle,
      rows: [
        _SettingRow(
          leading: Container(
            width: 44,
            height: 44,
            alignment: Alignment.center,
            decoration: const BoxDecoration(
              color: AppColors.primary,
              shape: BoxShape.circle,
            ),
            child: Text(
              initials,
              style: const TextStyle(
                fontSize: 13,
                color: AppColors.onPrimary,
              ),
            ),
          ),
          label: profile.username,
          subtitle: profile.email,
          trailing: const _DisabledButton(AppStrings.editProfile),
        ),
      ],
    );
  }

  Widget _currencyCard() {
    final List<Widget> rows;
    if (_loading) {
      rows = const [
        Padding(
          padding: EdgeInsets.all(24),
          child: Row(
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
                AppStrings.settingsLoading,
                style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
              ),
            ],
          ),
        ),
      ];
    } else if (_failed) {
      rows = [
        Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const ErrorBanner(message: AppStrings.settingsLoadFailed),
              const SizedBox(height: 16),
              OutlinedButton(
                onPressed: _load,
                child: const Text(AppStrings.retry),
              ),
            ],
          ),
        ),
      ];
    } else {
      rows = [
        _SettingRow(
          label: AppStrings.mainCurrency,
          trailing: SizedBox(
            width: 280,
            child: CurrencyPicker(
              currencies: _currencies,
              walletBadges: _badges,
              selected: _primary,
              onSelected: _pick,
            ),
          ),
        ),
        _SettingRow(
          label: AppStrings.currencyHistory,
          subtitle: AppStrings.currencyHistoryNote,
          trailing: OutlinedButton(
            onPressed: () => context.go('/settings/currency-history'),
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.textPrimary,
              side: const BorderSide(color: AppColors.fieldBorder),
              minimumSize: const Size(0, 40),
              padding: const EdgeInsets.symmetric(horizontal: 16),
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
              textStyle: const TextStyle(fontSize: 13, fontWeight: FontWeight.w500),
            ),
            child: const Text(AppStrings.viewCurrencyHistory),
          ),
        ),
      ];
    }
    return _Card(
      key: _keys[_Section.currency],
      title: AppStrings.settingsCurrency,
      subtitle: AppStrings.settingsCurrencySubtitle,
      rows: rows,
    );
  }

  Widget _notificationsCard() {
    Widget row(String label, String subtitle) => _SettingRow(
      label: label,
      subtitle: subtitle,
      trailing: const Switch(value: false, onChanged: null),
    );
    return _Card(
      key: _keys[_Section.notifications],
      title: AppStrings.settingsNotifications,
      subtitle: AppStrings.settingsNotificationsSubtitle,
      rows: [
        row(AppStrings.notifyPlan, AppStrings.notifyPlanNote),
        row(AppStrings.notifyLimit, AppStrings.notifyLimitNote),
        row(AppStrings.notifyRecurring, AppStrings.notifyRecurringNote),
      ],
    );
  }

  Widget _securityCard() {
    return _Card(
      key: _keys[_Section.security],
      title: AppStrings.settingsSecurity,
      subtitle: AppStrings.settingsSecuritySubtitle,
      rows: const [
        _SettingRow(
          label: AppStrings.password,
          trailing: _DisabledButton(AppStrings.changePassword),
        ),
        _SettingRow(
          label: AppStrings.activeSessions,
          trailing: _DisabledButton(AppStrings.logOutAllDevices),
        ),
      ],
    );
  }

  Widget _dangerCard() {
    return _Card(
      key: _keys[_Section.danger],
      title: AppStrings.settingsDanger,
      subtitle: AppStrings.settingsDangerSubtitle,
      rows: const [
        _SettingRow(
          label: AppStrings.deleteAccount,
          subtitle: AppStrings.deleteAccountNote,
          trailing: _DisabledButton(AppStrings.deleteAccount),
        ),
      ],
    );
  }
}

// ---------- pieces ----------

class _TopBar extends StatelessWidget {
  final VoidCallback onLogOut;
  const _TopBar({required this.onLogOut});

  @override
  Widget build(BuildContext context) {
    final buttonShape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(8),
    );
    return Container(
      height: 90,
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 56),
      decoration: const BoxDecoration(
        border: Border(bottom: BorderSide(color: AppColors.border)),
      ),
      child: Row(
        children: [
          OutlinedButton.icon(
            onPressed: () => context.go('/wallets'),
            icon: const Icon(Icons.arrow_back, size: 16),
            label: const Text(AppStrings.backToWalletsButton),
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.textPrimary,
              backgroundColor: AppColors.surface,
              side: const BorderSide(color: AppColors.fieldBorder),
              minimumSize: const Size(0, 42),
              padding: const EdgeInsets.symmetric(horizontal: 16),
              shape: buttonShape,
              textStyle: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w500,
              ),
            ),
          ),
          const SizedBox(width: 16),
          Container(width: 1, height: 24, color: AppColors.border),
          const SizedBox(width: 16),
          const Text(
            AppStrings.navSettings,
            style: TextStyle(fontSize: 13, color: AppColors.textPrimary),
          ),
          const Spacer(),
          OutlinedButton(
            onPressed: onLogOut,
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.textPrimary,
              side: const BorderSide(color: AppColors.fieldBorder),
              minimumSize: const Size(0, 42),
              padding: const EdgeInsets.symmetric(horizontal: 18),
              shape: buttonShape,
              textStyle: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w500,
              ),
            ),
            child: const Text(AppStrings.logOut),
          ),
        ],
      ),
    );
  }
}

class _Card extends StatelessWidget {
  final String title;
  final String? subtitle;
  final List<Widget> rows;

  const _Card({super.key, required this.title, this.subtitle, required this.rows});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      margin: const EdgeInsets.only(bottom: 24),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(24, 20, 24, 16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  style: const TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
                if (subtitle != null) ...[
                  const SizedBox(height: 4),
                  Text(
                    subtitle!,
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ],
            ),
          ),
          for (final r in rows) ...[
            const Divider(height: 1, color: AppColors.border),
            r,
          ],
        ],
      ),
    );
  }
}

class _SettingRow extends StatelessWidget {
  final Widget? leading;
  final String label;
  final String? subtitle;
  final Widget trailing;

  const _SettingRow({
    this.leading,
    required this.label,
    this.subtitle,
    required this.trailing,
  });

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 16),
      child: Row(
        children: [
          if (leading != null) ...[leading!, const SizedBox(width: 16)],
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  label,
                  style: const TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
                if (subtitle != null) ...[
                  const SizedBox(height: 2),
                  Text(
                    subtitle!,
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ],
            ),
          ),
          const SizedBox(width: 16),
          trailing,
        ],
      ),
    );
  }
}

/// A button of the design that has no backend yet: visible, but cannot be pressed.
class _DisabledButton extends StatelessWidget {
  final String label;
  const _DisabledButton(this.label);

  @override
  Widget build(BuildContext context) {
    return OutlinedButton(
      onPressed: null,
      style: OutlinedButton.styleFrom(
        disabledForegroundColor: AppColors.buttonDisabledText,
        side: const BorderSide(color: AppColors.buttonDisabled),
        minimumSize: const Size(0, 40),
        padding: const EdgeInsets.symmetric(horizontal: 16),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
        textStyle: const TextStyle(fontSize: 13, fontWeight: FontWeight.w500),
      ),
      child: Text(label),
    );
  }
}

class _SuccessBanner extends StatelessWidget {
  final String message;
  final VoidCallback? onUndo;
  const _SuccessBanner({required this.message, required this.onUndo});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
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
          const SizedBox(width: 12),
          Expanded(
            child: Text(
              message,
              style: const TextStyle(fontSize: 14, color: AppColors.textPrimary),
            ),
          ),
          if (onUndo != null)
            TextButton(
              onPressed: onUndo,
              style: TextButton.styleFrom(foregroundColor: AppColors.income),
              child: const Text(
                AppStrings.undo,
                style: TextStyle(fontWeight: FontWeight.w600),
              ),
            ),
        ],
      ),
    );
  }
}
