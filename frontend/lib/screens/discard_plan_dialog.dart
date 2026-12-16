import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';

/// Completes with true when the user chose "Discard plan".
Future<bool?> showDiscardPlanDialog(
  BuildContext context, {
  required int done,
  required String monthName,
}) {
  return showDialog<bool>(
    context: context,
    barrierColor: AppColors.scrim,
    builder: (context) {
      const padding = EdgeInsets.symmetric(horizontal: 22);
      const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
      final shape = RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(8),
      );
      return Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 480,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(32, 32, 24, 28),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: 48,
                  height: 48,
                  decoration: BoxDecoration(
                    color: AppColors.warningTile,
                    borderRadius: BorderRadius.circular(14),
                  ),
                  child: const Icon(
                    Icons.error_outline,
                    size: 24,
                    color: AppColors.warningIcon,
                  ),
                ),
                const SizedBox(height: 18),
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        AppStrings.discardTitle,
                        style: TextStyle(
                          fontSize: 26,
                          fontWeight: FontWeight.w500,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: () => Navigator.of(context).pop(false),
                      icon: const Icon(Icons.close, size: 20),
                      color: AppColors.textSecondary,
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                Padding(
                  padding: const EdgeInsets.only(right: 8),
                  child: Text(
                    AppStrings.discardMessage(done, monthName),
                    style: const TextStyle(
                      fontSize: 14,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ),
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
                Padding(
                  padding: const EdgeInsets.only(right: 8),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      OutlinedButton(
                        onPressed: () => Navigator.of(context).pop(false),
                        style: OutlinedButton.styleFrom(
                          foregroundColor: AppColors.textPrimary,
                          side: const BorderSide(color: AppColors.fieldBorder),
                          minimumSize: const Size(0, 46),
                          padding: padding,
                          textStyle: textStyle,
                          shape: shape,
                        ),
                        child: const Text(AppStrings.keepEditing),
                      ),
                      const SizedBox(width: 10),
                      FilledButton(
                        onPressed: () => Navigator.of(context).pop(true),
                        style: FilledButton.styleFrom(
                          backgroundColor: AppColors.expense,
                          foregroundColor: AppColors.onPrimary,
                          minimumSize: const Size(0, 46),
                          padding: padding,
                          textStyle: textStyle,
                          shape: shape,
                        ),
                        child: const Text(AppStrings.discardPlan),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    },
  );
}
