import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';

enum _CategoryAction { edit, delete }

/// The three dots at the end of a category row: Edit and Delete.
class CategoryRowMenu extends StatelessWidget {
  final VoidCallback onEdit;
  final VoidCallback onDelete;
  const CategoryRowMenu({super.key, required this.onEdit, required this.onDelete});

  @override
  Widget build(BuildContext context) {
    return PopupMenuButton<_CategoryAction>(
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
      icon: const Icon(Icons.more_horiz, size: 22, color: AppColors.textPrimary),
      onSelected: (action) {
        switch (action) {
          case _CategoryAction.edit:
            onEdit();
          case _CategoryAction.delete:
            onDelete();
        }
      },
      itemBuilder: (_) => const [
        PopupMenuItem(
          value: _CategoryAction.edit,
          child: Row(
            children: [
              Icon(Icons.edit_outlined, size: 18, color: AppColors.textPrimary),
              SizedBox(width: 12),
              Text(
                AppStrings.categoryMenuEdit,
                style: TextStyle(fontSize: 14, color: AppColors.textPrimary),
              ),
            ],
          ),
        ),
        PopupMenuItem(
          value: _CategoryAction.delete,
          child: Row(
            children: [
              Icon(Icons.delete_outline, size: 18, color: AppColors.errorText),
              SizedBox(width: 12),
              Text(
                AppStrings.categoryMenuDelete,
                style: TextStyle(fontSize: 14, color: AppColors.errorText),
              ),
            ],
          ),
        ),
      ],
    );
  }
}
