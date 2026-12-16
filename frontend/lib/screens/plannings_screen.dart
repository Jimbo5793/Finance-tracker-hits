import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/category_repository.dart';
import '../data/plan_repository.dart';
import '../data/recurring_repository.dart';
import '../data/wallet_repository.dart';
import '../widgets/app_shell.dart';
import '../widgets/primary_button.dart';
import 'monthly_plan_tab.dart';
import 'recurring_tab.dart';
import 'plan_vs_actual_tab.dart';

enum _PlanTab { monthly, vsActual, recurring }

class PlanningsScreen extends StatefulWidget {
  final PlanRepository plans;
  final RecurringRepository recurring;
  final WalletRepository wallets;
  final CategoryRepository categories;

  /// "/plannings?tab=recurring" opens the Recurring tab.
  final bool openRecurring;

  /// "/plannings?tab=actual" opens the Plan vs actual tab.
  final bool openActual;

  /// Set by the wizard right after it saved a plan.
  final bool justSaved;
  final String? month;

  const PlanningsScreen({
    super.key,
    required this.plans,
    required this.recurring,
    required this.wallets,
    required this.categories,
    this.openRecurring = false,
    this.openActual = false,
    this.justSaved = false,
    this.month,
  });

  @override
  State<PlanningsScreen> createState() => _PlanningsScreenState();
}

class _PlanningsScreenState extends State<PlanningsScreen> {
  late _PlanTab _tab = widget.openRecurring
      ? _PlanTab.recurring
      : widget.openActual
      ? _PlanTab.vsActual
      : _PlanTab.monthly;
  final _recurringKey = GlobalKey<RecurringTabState>();

  String _label(_PlanTab tab) => switch (tab) {
    _PlanTab.monthly => AppStrings.tabMonthlyPlan,
    _PlanTab.vsActual => AppStrings.tabPlanVsActual,
    _PlanTab.recurring => AppStrings.tabRecurring,
  };

  @override
  Widget build(BuildContext context) {
    // The Monthly plan tab draws its own header (month switcher, Edit plan).
    if (_tab == _PlanTab.monthly) {
      return PageBody(
        child: MonthlyPlanTab(
          plans: widget.plans,
          recurring: widget.recurring,
          tabStrip: _tabStrip(),
          justSaved: widget.justSaved,
          month: widget.month,
        ),
      );
    }

    // Plan vs actual draws its own header too (month switcher).
    if (_tab == _PlanTab.vsActual) {
      return PageBody(
        child: PlanVsActualTab(
          plans: widget.plans,
          month: widget.month,
          tabStrip: _tabStrip(),
        ),
      );
    }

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
    return Align(
      alignment: Alignment.centerLeft,
      child: Container(
        padding: const EdgeInsets.all(4),
        decoration: BoxDecoration(
          color: AppColors.segmentedBackground,
          borderRadius: BorderRadius.circular(10),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [for (final t in _PlanTab.values) _tabButton(t)],
        ),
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
