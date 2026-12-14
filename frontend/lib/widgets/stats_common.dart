import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';

enum StatStatus { loading, ready, error }

/// One section of the page: loading, ready with data, or failed.
/// Each section has its own, so one failing endpoint does not blank the page.
class StatLoad<T> {
  final StatStatus status;
  final T? data;
  final String? message;

  const StatLoad.loading() : status = StatStatus.loading, data = null, message = null;
  const StatLoad.ready(this.data) : status = StatStatus.ready, message = null;
  const StatLoad.error([this.message]) : status = StatStatus.error, data = null;
}

/// White rounded card used by every section.
class StatCard extends StatelessWidget {
  final Widget child;
  final EdgeInsets padding;
  const StatCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(24),
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: padding,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
      ),
      child: child,
    );
  }
}

class StatLoading extends StatelessWidget {
  const StatLoading({super.key});

  @override
  Widget build(BuildContext context) {
    return const Padding(
      padding: EdgeInsets.symmetric(vertical: 24),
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
            AppStrings.statsLoading,
            style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
          ),
        ],
      ),
    );
  }
}

/// A failed section. [message] is the backend's text when it gave one (for
/// example "no exchange rate for IDR"), otherwise a general line.
class StatError extends StatelessWidget {
  final String? message;
  final VoidCallback onRetry;
  const StatError({super.key, this.message, required this.onRetry});

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Row(
        children: [
          const Icon(Icons.cloud_off_outlined, size: 20, color: AppColors.errorIcon),
          const SizedBox(width: 12),
          Expanded(
            child: Text(
              message ?? AppStrings.statsLoadFailed,
              style: const TextStyle(fontSize: 14, color: AppColors.textPrimary),
            ),
          ),
          const SizedBox(width: 12),
          TextButton.icon(
            onPressed: onRetry,
            icon: const Icon(Icons.refresh, size: 16),
            label: const Text(AppStrings.retry),
            style: TextButton.styleFrom(foregroundColor: AppColors.textPrimary),
          ),
        ],
      ),
    );
  }
}

/// Small bordered square button with an icon (month and year arrows).
class StatSquareButton extends StatelessWidget {
  final IconData icon;
  final VoidCallback? onPressed;
  final double size;
  const StatSquareButton({
    super.key,
    required this.icon,
    required this.onPressed,
    this.size = 44,
  });

  @override
  Widget build(BuildContext context) {
    final enabled = onPressed != null;
    return MouseRegion(
      cursor: enabled ? SystemMouseCursors.click : SystemMouseCursors.basic,
      child: GestureDetector(
        onTap: onPressed,
        child: Container(
          width: size,
          height: size,
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(8),
            border: Border.all(color: AppColors.fieldBorder),
          ),
          child: Icon(
            icon,
            size: size > 40 ? 20 : 16,
            color: enabled ? AppColors.textPrimary : AppColors.hint,
          ),
        ),
      ),
    );
  }
}
