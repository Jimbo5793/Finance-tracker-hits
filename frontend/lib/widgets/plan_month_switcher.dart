import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import 'stats_common.dart';

/// "‹  December 2026  ›" with the date line under the title. A null arrow is
/// disabled. Tapping the title opens the list of all plans.
class PlanMonthSwitcher extends StatelessWidget {
  final String title;
  final String subtitle;
  final VoidCallback? onPrev;
  final VoidCallback? onNext;
  final VoidCallback onTitle;

  const PlanMonthSwitcher({
    super.key,
    required this.title,
    required this.subtitle,
    required this.onPrev,
    required this.onNext,
    required this.onTitle,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        StatSquareButton(icon: Icons.chevron_left, onPressed: onPrev),
        MouseRegion(
          cursor: SystemMouseCursors.click,
          child: Tooltip(
            message: AppStrings.seeAllPlans,
            child: GestureDetector(
              behavior: HitTestBehavior.opaque,
              onTap: onTitle,
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: 16),
                child: Column(
                  children: [
                    Text(
                      title,
                      style: const TextStyle(
                        fontSize: 16,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      subtitle,
                      style: const TextStyle(
                        fontSize: 12.5,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
        StatSquareButton(icon: Icons.chevron_right, onPressed: onNext),
      ],
    );
  }
}
