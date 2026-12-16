import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../data/recurring_repository.dart';
import '../data/wallet_repository.dart';
import '../widgets/app_shell.dart';
import '../widgets/primary_button.dart';
import 'recurring_tab.dart';

enum _PlanTab { monthly, vsActual, recurring }

class PlanningsScreen extends StatefulWidget {
  final RecurringRepository recurring;
  final WalletRepository wallets;
  final CategoryRepository categories;

  const PlanningsScreen({
    super.key,
    required this.recurring,
    required this.wallets,
    required this.categories,
  });

  @override
  State<PlanningsScreen> createState() => _PlanningsScreenState();
}

class _PlanningsScreenState extends State<PlanningsScreen> {
  // Recurring is the only built tab for now. Monthly plan comes with US35.
  _PlanTab _tab = _PlanTab.recurring;
  final _recurringKey = GlobalKey<RecurringTabState>();

  String _label(_PlanTab tab) => switch (tab) {
    _PlanTab.monthly => AppStrings.tabMonthlyPlan,
    _PlanTab.vsActual => AppStrings.tabPlanVsActual,
    _PlanTab.recurring => AppStrings.tabRecurring,
  };

  @override
  Widget build(BuildContext context) {
    return PageBody(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const SizedBox(height: 16),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      AppStrings.planningsTitle,
                      style: TextStyle(
                        fontSize: 36,
                        fontWeight: FontWeight.w500,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    SizedBox(height: 6),
                    Text(
                      AppStrings.planningsSubtitle,
                      style: TextStyle(
                        fontSize: 15,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
              if (_tab == _PlanTab.recurring)
                PrimaryButton(
                  label: AppStrings.newRecurring,
                  icon: Icons.add,
                  onPressed: () => _recurringKey.currentState?.openNew(),
                ),
            ],
          ),
          const SizedBox(height: 28),
          _tabStrip(),
          const SizedBox(height: 24),
          _tabBody(),
        ],
      ),
    );
  }

  Widget _tabStrip() {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.segmentedBackground,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [for (final t in _PlanTab.values) _tabButton(t)],
      ),
    );
  }

  Widget _tabButton(_PlanTab tab) {
    final selected = _tab == tab;
    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () => setState(() => _tab = tab),
        child: Container(
          height: 38,
          padding: const EdgeInsets.symmetric(horizontal: 20),
          alignment: Alignment.center,
          decoration: selected
              ? BoxDecoration(
                  color: AppColors.surface,
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: AppColors.border),
                )
              : null,
          child: Text(
            _label(tab),
            style: TextStyle(
              fontSize: 14,
              fontWeight: selected ? FontWeight.w600 : FontWeight.w400,
              color: selected ? AppColors.textPrimary : AppColors.textSecondary,
            ),
          ),
        ),
      ),
    );
  }

  Widget _tabBody() {
    switch (_tab) {
      case _PlanTab.recurring:
        return RecurringTab(
          key: _recurringKey,
          recurring: widget.recurring,
          wallets: widget.wallets,
          categories: widget.categories,
        );
      case _PlanTab.monthly:
      case _PlanTab.vsActual:
        return Container(
          width: double.infinity,
          padding: const EdgeInsets.symmetric(vertical: 72, horizontal: 24),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: AppColors.border),
          ),
          child: const Center(
            child: Text(
              AppStrings.tabComingSoon,
              style: TextStyle(fontSize: 14, color: AppColors.textSecondary),
            ),
          ),
        );
    }
  }
}
