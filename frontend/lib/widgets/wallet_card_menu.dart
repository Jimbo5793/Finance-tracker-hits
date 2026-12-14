import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';

enum _WalletAction { edit, delete }

/// The three dots on a wallet card: Edit and Delete.
class WalletCardMenu extends StatelessWidget {
  final VoidCallback? onEdit;
  final VoidCallback? onDelete;
  const WalletCardMenu({super.key, this.onEdit, this.onDelete});

  @override
  Widget build(BuildContext context) {
    return PopupMenuButton<_WalletAction>(
      tooltip: '',
      padding: EdgeInsets.zero,
      offset: const Offset(0, 36),
      color: AppColors.surface,
      surfaceTintColor: Colors.transparent,
      elevation: 6,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: AppColors.border),
      ),
      icon: const Icon(Icons.more_vert, size: 20, color: AppColors.textPrimary),
      onSelected: (action) {
        switch (action) {
          case _WalletAction.edit:
            onEdit?.call();
          case _WalletAction.delete:
            onDelete?.call();
        }
      },
      itemBuilder: (_) => [
        if (onEdit != null)
          const PopupMenuItem(
            value: _WalletAction.edit,
            child: Row(
              children: [
                Icon(Icons.edit_outlined, size: 18, color: AppColors.textPrimary),
                SizedBox(width: 12),
                Text(
                  AppStrings.walletMenuEdit,
                  style: TextStyle(fontSize: 14, color: AppColors.textPrimary),
                ),
              ],
            ),
          ),
        if (onDelete != null)
          const PopupMenuItem(
            value: _WalletAction.delete,
            child: Row(
              children: [
                Icon(Icons.delete_outline, size: 18, color: AppColors.errorText),
                SizedBox(width: 12),
                Text(
                  AppStrings.walletMenuDelete,
                  style: TextStyle(fontSize: 14, color: AppColors.errorText),
                ),
              ],
            ),
          ),
      ],
    );
  }
}