import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../models/plan.dart';
import '../utils/money.dart';

enum PlanMonthKind { past, current, upcoming }

/// One month in a list of plans: name, what was spent, how the goal went, and "View".
class PlanMonthRow extends StatelessWidget {
  final String month; // "yyyy-MM"
  final Plan plan;
  final PlanMonthKind kind;
  final VoidCallback onView;

  const PlanMonthRow({
    super.key,
    required this.month,
    required this.plan,
    required this.kind,
    required this.onView,
  });

  Widget _tag(String text, Color background, Color color) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Text(text, style: TextStyle(fontSize: 12, color: color)),
    );
  }

  @override
  Widget build(BuildContext context) {
    final cur = plan.currency;
    final goal = plan.savingsTarget;
    final saved = plan.result;
    final closed = kind == PlanMonthKind.past;
    final reached = goal != null && saved != null && saved >= goal;
    final name = DateFormat('MMMM yyyy').format(
      DateTime(int.parse(month.substring(0, 4)), int.parse(month.substring(5))),
    );
    final sub = kind == PlanMonthKind.upcoming
        ? AppStrings.upcomingSub(
            formatBalance(plan.plannedSpending),
            formatBalance(plan.expectedIncome),
          )
        : AppStrings.pastSpent(
            plan.spent == null ? '—' : formatBalance(plan.spent!),
            formatBalance(plan.plannedSpending),
          );

    Widget? tag;
    if (kind == PlanMonthKind.current) {
      tag = _tag(
        AppStrings.monthCurrent,
        AppColors.successBanner,
        AppColors.income,
      );
    } else if (kind == PlanMonthKind.upcoming) {
      tag = _tag(
        AppStrings.monthUpcoming,
        AppColors.chipBackground,
        AppColors.textSecondary,
      );
    }

    Widget? amounts;
    if (closed && saved != null) {
      amounts = Column(
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          Text(
            AppStrings.pastSaved(formatBalance(saved), cur),
            style: TextStyle(
              fontSize: 15,
              fontWeight: FontWeight.w500,
              color: goal == null
                  ? AppColors.textPrimary
                  : (reached ? AppColors.income : AppColors.expense),
            ),
          ),
          if (goal != null)
            Text(
              AppStrings.pastGoal(formatBalance(goal)),
              style: const TextStyle(
                fontSize: 12.5,
                color: AppColors.textSecondary,
              ),
            ),
        ],
      );
    } else if (!closed && goal != null) {
      amounts = Text(
        AppStrings.planGoalLine(formatBalance(goal), cur),
        style: const TextStyle(
          fontSize: 15,
          fontWeight: FontWeight.w500,
          color: AppColors.textPrimary,
        ),
      );
    }

    return MouseRegion(
      cursor: SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: onView,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 14),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        Text(
                          name,
                          style: const TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w600,
                            color: AppColors.textPrimary,
                          ),
                        ),
                        if (tag != null) ...[const SizedBox(width: 10), tag],
                      ],
                    ),
                    const SizedBox(height: 2),
                    Text(
                      sub,
                      style: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
              ?amounts,
              if (closed && goal != null && saved != null) ...[
                const SizedBox(width: 14),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 12,
                    vertical: 5,
                  ),
                  decoration: BoxDecoration(
                    color: reached
                        ? AppColors.successBanner
                        : AppColors.errorBannerBackground,
                    borderRadius: BorderRadius.circular(999),
                  ),
                  child: Text(
                    reached ? AppStrings.goalReached : AppStrings.goalMissed,
                    style: TextStyle(
                      fontSize: 12.5,
                      color: reached ? AppColors.income : AppColors.expense,
                    ),
                  ),
                ),
              ],
              const SizedBox(width: 18),
              const Text(
                '${AppStrings.viewPlan} ›',
                style: TextStyle(
                  fontSize: 14,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
