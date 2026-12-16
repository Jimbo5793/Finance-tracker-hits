import '../core/strings.dart';
import '../models/category.dart';
import '../models/wallet.dart';

class RecurringValidators {
  RecurringValidators._();

  static final _amountPattern = RegExp(r'^\d+(\.\d{1,2})?$');
  static final _wholeNumber = RegExp(r'^\d+$');

  static String? title(String raw) {
    final text = raw.trim();
    if (text.isEmpty) return AppStrings.errorRecurringName;
    if (text.length > 100) return AppStrings.errorTitleTooLong;
    return null;
  }

  /// Empty, not a number, 0 and negatives all give the same message (as in the design).
  static String? amount(String raw) {
    final text = raw.trim();
    if (!_amountPattern.hasMatch(text) || double.parse(text) <= 0) {
      return AppStrings.errorRecurringAmount;
    }
    return null;
  }

  static String? wallet(Wallet? value) =>
      value == null ? AppStrings.errorWalletRequired : null;

  static String? category(Category? value) =>
      value == null ? AppStrings.errorCategoryChoose : null;

  /// Required only when the chosen category has subcategories. With no category
  /// chosen yet it is flagged too, like in the design.
  static String? subcategory(Category? category, Subcategory? value) {
    if (category == null) return AppStrings.errorSubCategoryChoose;
    if (category.subcategories.isNotEmpty && value == null) {
      return AppStrings.errorSubCategoryChoose;
    }
    return null;
  }

  static String? day(int? value) =>
      value == null ? AppStrings.errorDayChoose : null;

  /// "After N payments": a whole number from 1 to 1000.
  static String? payments(String raw) {
    final text = raw.trim();
    if (!_wholeNumber.hasMatch(text)) return AppStrings.errorPayments;
    final n = int.parse(text);
    return (n < 1 || n > 1000) ? AppStrings.errorPayments : null;
  }
}
