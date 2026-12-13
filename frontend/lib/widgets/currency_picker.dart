import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../models/currency.dart';

/// The main-currency dropdown of the design: a field that opens a panel with a
/// search box, "In your wallets" and "Other currencies".
class CurrencyPicker extends StatefulWidget {
  final List<Currency> currencies;

  /// Currency code -> the small label in the open list ("Cash #1", "2 wallets").
  /// Currencies in this map are listed under "In your wallets".
  final Map<String, String> walletBadges;
  final String? selected;
  final ValueChanged<Currency> onSelected;

  const CurrencyPicker({
    super.key,
    required this.currencies,
    required this.walletBadges,
    required this.selected,
    required this.onSelected,
  });

  @override
  State<CurrencyPicker> createState() => _CurrencyPickerState();
}

class _CurrencyPickerState extends State<CurrencyPicker> {
  final _link = LayerLink();
  final _portal = OverlayPortalController();
  final _search = TextEditingController();
  bool _open = false;

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  void _toggle() {
    if (_open) {
      _close();
      return;
    }
    _search.clear();
    setState(() => _open = true);
    _portal.show();
  }

  void _close() {
    _portal.hide();
    setState(() => _open = false);
  }

  void _choose(Currency c) {
    _close();
    widget.onSelected(c);
  }

  Currency? get _current =>
      widget.currencies.where((c) => c.code == widget.selected).firstOrNull;

  @override
  Widget build(BuildContext context) {
    return CompositedTransformTarget(
      link: _link,
      child: OverlayPortal(
        controller: _portal,
        overlayChildBuilder: _panel,
        child: _field(),
      ),
    );
  }

  Widget _field() {
    final c = _current;
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: _toggle,
        child: Container(
          height: 46,
          padding: const EdgeInsets.symmetric(horizontal: 14),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(8),
            border: Border.all(
              color: _open ? AppColors.primary : AppColors.fieldBorder,
              width: _open ? 2 : 1,
            ),
          ),
          child: Row(
            children: [
              if (c != null) ...[
                SizedBox(width: 26, child: _symbol(c)),
                Text(
                  c.code,
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  child: Text(
                    c.name,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      fontSize: 14,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ),
              ] else
                const Expanded(
                  child: Text(
                    AppStrings.selectMainCurrency,
                    style: TextStyle(fontSize: 14, color: AppColors.hint),
                  ),
                ),
              Icon(
                _open ? Icons.keyboard_arrow_up : Icons.keyboard_arrow_down,
                size: 20,
                color: AppColors.textSecondary,
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _symbol(Currency c) => Text(
    c.symbol,
    style: const TextStyle(
      fontSize: 15,
      fontWeight: FontWeight.w700,
      color: AppColors.income,
    ),
  );

  Widget _panel(BuildContext context) {
    return Stack(
      children: [
        // A click anywhere outside closes the panel.
        Positioned.fill(
          child: GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTap: _close,
          ),
        ),
        CompositedTransformFollower(
          link: _link,
          showWhenUnlinked: false,
          targetAnchor: Alignment.bottomRight,
          followerAnchor: Alignment.topRight,
          offset: const Offset(0, 6),
          child: SizedBox(
            width: 340,
            child: Material(
              color: AppColors.surface,
              elevation: 8,
              shadowColor: const Color(0x3310241C),
              borderRadius: BorderRadius.circular(12),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxHeight: 380),
                child: _panelBody(),
              ),
            ),
          ),
        ),
      ],
    );
  }

  Widget _panelBody() {
    return ValueListenableBuilder<TextEditingValue>(
      valueListenable: _search,
      builder: (context, value, _) {
        final q = value.text.trim().toLowerCase();
        bool match(Currency c) =>
            q.isEmpty ||
            c.code.toLowerCase().contains(q) ||
            c.name.toLowerCase().contains(q);
        final mine = widget.currencies
            .where((c) => widget.walletBadges.containsKey(c.code) && match(c))
            .toList();
        final others = widget.currencies
            .where((c) => !widget.walletBadges.containsKey(c.code) && match(c))
            .toList();

        return Padding(
          padding: const EdgeInsets.all(6),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: _search,
                autofocus: true,
                cursorColor: AppColors.primary,
                style: const TextStyle(
                  fontSize: 13,
                  color: AppColors.textPrimary,
                ),
                decoration: InputDecoration(
                  hintText: AppStrings.searchCurrency,
                  hintStyle: const TextStyle(
                    fontSize: 13,
                    color: AppColors.hint,
                  ),
                  prefixIcon: const Icon(
                    Icons.search,
                    size: 16,
                    color: AppColors.hint,
                  ),
                  isDense: true,
                  filled: true,
                  fillColor: AppColors.searchFill,
                  contentPadding: const EdgeInsets.symmetric(vertical: 12),
                  border: OutlineInputBorder(
                    borderRadius: BorderRadius.circular(8),
                    borderSide: BorderSide.none,
                  ),
                ),
              ),
              Flexible(
                child: ListView(
                  shrinkWrap: true,
                  padding: const EdgeInsets.only(top: 6),
                  children: [
                    if (mine.isNotEmpty) ...[
                      const _GroupHeader(AppStrings.inYourWallets),
                      for (final c in mine) _option(c),
                    ],
                    if (others.isNotEmpty) ...[
                      const _GroupHeader(AppStrings.otherCurrencies),
                      for (final c in others) _option(c),
                    ],
                    if (mine.isEmpty && others.isEmpty)
                      const Padding(
                        padding: EdgeInsets.all(16),
                        child: Text(
                          AppStrings.noCurrencyFound,
                          style: TextStyle(
                            fontSize: 13,
                            color: AppColors.textSecondary,
                          ),
                        ),
                      ),
                  ],
                ),
              ),
            ],
          ),
        );
      },
    );
  }

  Widget _option(Currency c) {
    final selected = c.code == widget.selected;
    final badge = widget.walletBadges[c.code];
    return InkWell(
      borderRadius: BorderRadius.circular(8),
      onTap: () => _choose(c),
      child: Container(
        height: 40,
        padding: const EdgeInsets.symmetric(horizontal: 12),
        decoration: BoxDecoration(
          color: selected ? AppColors.menuSelected : Colors.transparent,
          borderRadius: BorderRadius.circular(8),
        ),
        child: Row(
          children: [
            SizedBox(width: 30, child: _symbol(c)),
            Text(
              c.code,
              style: const TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w700,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                c.name,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  fontSize: 13,
                  color: AppColors.textSecondary,
                ),
              ),
            ),
            if (badge != null)
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 8,
                  vertical: 2,
                ),
                decoration: BoxDecoration(
                  color: AppColors.chipBackground,
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Text(
                  badge,
                  style: const TextStyle(
                    fontSize: 11,
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            if (selected) ...const [
              SizedBox(width: 8),
              Icon(Icons.check, size: 16, color: AppColors.primary),
            ],
          ],
        ),
      ),
    );
  }
}

class _GroupHeader extends StatelessWidget {
  final String text;
  const _GroupHeader(this.text);

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 6),
      child: Text(
        text,
        style: const TextStyle(
          fontSize: 11,
          letterSpacing: 0.4,
          color: AppColors.textMuted,
        ),
      ),
    );
  }
}